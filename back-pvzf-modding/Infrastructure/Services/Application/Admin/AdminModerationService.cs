using System.Text.RegularExpressions;
using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin
{
    /// <summary>
    /// Agrégation en lecture seule des données sensibles d'un utilisateur pour la modération
    /// (feature 20). Aucune entité ni table de tracking : tout est dérivé des tables existantes.
    /// <para>
    /// Les médias forum/tuto ne sont pas stockés en colonnes dédiées : ils sont EMBARQUÉS dans
    /// du texte libre (markdown d'un topic/commentaire, JSON/URLs des blocs de leçon). On charge
    /// donc les colonnes textuelles bornées (AsNoTracking) puis on en extrait les chemins
    /// <c>uploads/...</c> via <see cref="UploadReferenceScanner"/> en mémoire. Le volume par
    /// utilisateur est borné ; voir NOTES de la feature pour les limites.
    /// </para>
    /// </summary>
    public class AdminModerationService : IAdminModerationService
    {
        private const int DefaultPageSize = 20;
        private const int MaxPageSize = 100;
        private const int PreviewLength = 140;

        private static readonly FileExtensionContentTypeProvider MimeProvider = new();

        // Médias PUBLICS (servis statiquement par ailleurs) : forum/leçon/avatar, schémas
        // hérités par type ET rangés par utilisateur. Aucune restriction d'appartenance.
        private static readonly Regex PublicMediaPath = new(
            @"^uploads/(?:forum-media|lesson-media|profile-pictures)/|^uploads/users/\d+/(?:forum|lesson|avatar)/",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // Médias de message (confidentiels) : nouveau schéma par utilisateur et schéma hérité.
        private static readonly Regex UserScopedMessagePath = new(
            @"^uploads/users/(?<owner>\d+)/messages/(?<conv>\d+)/",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex LegacyMessagePath = new(
            @"^uploads/messages/(?<conv>\d+)/",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private readonly AppDbContext _context;
        private readonly IHttpContextAccessor _httpContext;
        private readonly IWebHostEnvironment _env;

        public AdminModerationService(
            AppDbContext context, IHttpContextAccessor httpContext, IWebHostEnvironment env)
        {
            _context = context;
            _httpContext = httpContext;
            _env = env;
        }

        public async Task<PagedResult<AdminUserMessageItem>> GetUserMessages(int userId, int page, int pageSize)
        {
            (page, pageSize) = Normalize(page, pageSize);
            int offset = (page - 1) * pageSize;

            int total = await _context.Messages
                .AsNoTracking()
                .CountAsync(m => m.SenderId == userId);

            // L'interlocuteur = l'autre participant de la conversation que l'expéditeur inspecté.
            List<MessageRow> rows = await _context.Messages
                .AsNoTracking()
                .Where(m => m.SenderId == userId)
                .OrderByDescending(m => m.CreatedAt)
                .Skip(offset)
                .Take(pageSize)
                .Select(m => new MessageRow(
                    m.Id,
                    m.ConversationId,
                    m.Type,
                    m.Body,
                    m.ImageUrl,
                    m.Srcset,
                    m.CreatedAt,
                    m.ReadAt,
                    m.Conversation.ParticipantAId == userId
                        ? m.Conversation.ParticipantBId
                        : m.Conversation.ParticipantAId,
                    m.Conversation.ParticipantAId == userId
                        ? m.Conversation.ParticipantB.Username
                        : m.Conversation.ParticipantA.Username,
                    m.Conversation.ParticipantAId == userId
                        ? m.Conversation.ParticipantB.Slug
                        : m.Conversation.ParticipantA.Slug))
                .ToListAsync();

            List<AdminUserMessageItem> items = rows
                .Select(r => new AdminUserMessageItem(
                    r.Id,
                    r.ConversationId,
                    TypeToken(r.Type),
                    r.Body,
                    MessageMediaUrl(r.ImageUrl),
                    RewriteMessageSrcset(r.Srcset),
                    r.CreatedAt,
                    r.ReadAt,
                    r.OtherParticipantId,
                    r.OtherParticipantUsername,
                    r.OtherParticipantSlug))
                .ToList();

            return new PagedResult<AdminUserMessageItem>(items, total, pageSize, offset);
        }

        public async Task<PagedResult<AdminUserMediaItem>> GetUserMedia(ContentViewer viewer, int userId, int page, int pageSize)
        {
            (page, pageSize) = Normalize(page, pageSize);
            int offset = (page - 1) * pageSize;

            // Agrégation toutes sources puis tri global + pagination en mémoire : le volume de
            // médias par utilisateur est borné, et les sources forum/tuto exigent un scan texte
            // non traduisible en SQL. On matérialise donc l'ensemble une fois, trié par date desc.
            var all = new List<AdminUserMediaItem>();

            all.AddRange(await CollectForumMedia(viewer, userId));
            all.AddRange(await CollectTutorialMedia(viewer, userId));
            all.AddRange(await CollectMessageMedia(userId));
            all.AddRange(await CollectAvatarMedia(userId));

            List<AdminUserMediaItem> ordered = all
                .OrderByDescending(m => m.CreatedAt)
                .ToList();

            int total = ordered.Count;

            List<AdminUserMediaItem> items = ordered
                .Skip(offset)
                .Take(pageSize)
                .ToList();

            return new PagedResult<AdminUserMediaItem>(items, total, pageSize, offset);
        }

        public async Task<PagedResult<AdminUserConversationItem>> GetUserConversations(int userId, int page, int pageSize)
        {
            (page, pageSize) = Normalize(page, pageSize);
            int offset = (page - 1) * pageSize;

            IQueryable<Conversation> query = _context.Conversations
                .AsNoTracking()
                .Where(c => c.ParticipantAId == userId || c.ParticipantBId == userId);

            int total = await query.CountAsync();

            // Projection bornée + tri par dernière activité (UpdatedAt) : aperçu du dernier message
            // résolu en mémoire pour distinguer texte/image (l'image n'a pas de corps exploitable).
            var rows = await query
                .OrderByDescending(c => c.UpdatedAt)
                .ThenByDescending(c => c.Id)
                .Skip(offset)
                .Take(pageSize)
                .Select(c => new
                {
                    c.Id,
                    OtherId = c.ParticipantAId == userId ? c.ParticipantBId : c.ParticipantAId,
                    OtherUsername = c.ParticipantAId == userId ? c.ParticipantB.Username : c.ParticipantA.Username,
                    OtherSlug = c.ParticipantAId == userId ? c.ParticipantB.Slug : c.ParticipantA.Slug,
                    MessageCount = c.Messages.Count,
                    Last = c.Messages
                        .OrderByDescending(m => m.CreatedAt)
                        .ThenByDescending(m => m.Id)
                        .Select(m => new { m.Type, m.Body, m.CreatedAt })
                        .FirstOrDefault()
                })
                .ToListAsync();

            List<AdminUserConversationItem> items = rows
                .Select(r => new AdminUserConversationItem(
                    r.Id,
                    r.OtherId,
                    r.OtherUsername,
                    r.OtherSlug,
                    r.Last == null
                        ? null
                        : r.Last.Type == MessageType.Image ? null : Preview(r.Last.Body),
                    r.Last?.CreatedAt,
                    r.MessageCount))
                .ToList();

            return new PagedResult<AdminUserConversationItem>(items, total, pageSize, offset);
        }

        public async Task<PagedResult<AdminConversationMessageItem>?> GetConversationMessages(
            int userId, int conversationId, int page, int pageSize)
        {
            (page, pageSize) = Normalize(page, pageSize);
            int offset = (page - 1) * pageSize;

            // L'utilisateur inspecté DOIT être participant : sinon on ne révèle rien (null -> 404).
            bool participates = await _context.Conversations
                .AsNoTracking()
                .AnyAsync(c => c.Id == conversationId
                    && (c.ParticipantAId == userId || c.ParticipantBId == userId));
            if (!participates)
                return null;

            IQueryable<Message> query = _context.Messages
                .AsNoTracking()
                .Where(m => m.ConversationId == conversationId);

            int total = await query.CountAsync();

            // Fil COMPLET (envoyés ET reçus), du plus récent au plus ancien. Projection en deux
            // temps : raw SQL puis mapping mémoire (URL média -> endpoint gaté, non traduisible EF).
            var rows = await query
                .OrderByDescending(m => m.CreatedAt)
                .ThenByDescending(m => m.Id)
                .Skip(offset)
                .Take(pageSize)
                .Select(m => new
                {
                    m.Id,
                    m.SenderId,
                    SenderUsername = m.Sender.Username,
                    SenderSlug = m.Sender.Slug,
                    m.Type,
                    m.Body,
                    m.ImageUrl,
                    m.Srcset,
                    m.CreatedAt,
                    m.ReadAt
                })
                .ToListAsync();

            List<AdminConversationMessageItem> items = rows
                .Select(m => new AdminConversationMessageItem(
                    m.Id,
                    m.SenderId,
                    m.SenderUsername,
                    m.SenderSlug,
                    TypeToken(m.Type),
                    m.Body,
                    MessageMediaUrl(m.ImageUrl),
                    m.ImageUrl == null ? null : NormalizeRelative(m.ImageUrl),
                    RewriteMessageSrcset(m.Srcset),
                    m.CreatedAt,
                    m.ReadAt))
                .ToList();

            return new PagedResult<AdminConversationMessageItem>(items, total, pageSize, offset);
        }

        public async Task<AdminUserMediaFile?> ResolveUserMediaFileAsync(int userId, string? relativePath)
        {
            if (userId <= 0 || string.IsNullOrWhiteSpace(relativePath))
                return null;

            string normalized = NormalizeRelative(relativePath);

            // Anti path-traversal : aucun segment relatif ni chemin enraciné/lecteur.
            if (normalized.Contains("..", StringComparison.Ordinal)
                || normalized.Contains(':', StringComparison.Ordinal)
                || Path.IsPathRooted(normalized))
                return null;

            if (!await IsAllowedUserMediaPathAsync(userId, normalized))
                return null;

            string webRoot = Path.GetFullPath(_env.WebRootPath);
            string fullPath = Path.GetFullPath(Path.Combine(
                webRoot, normalized.Replace('/', Path.DirectorySeparatorChar)));

            string rootWithSep = webRoot.EndsWith(Path.DirectorySeparatorChar)
                ? webRoot
                : webRoot + Path.DirectorySeparatorChar;
            if (!fullPath.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
                return null;

            if (!File.Exists(fullPath))
                return null;

            // L'aperçu modération ne sert QUE des images : tout autre type est refusé.
            if (!MimeProvider.TryGetContentType(fullPath, out string? contentType)
                || contentType == null
                || !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                return null;

            return new AdminUserMediaFile(fullPath, contentType);
        }

        /// <summary>
        /// Politique d'accès par catégorie d'upload : médias publics (forum/leçon/avatar, anciens
        /// schémas inclus) librement consultables par la modération ; médias de message
        /// (confidentiels) uniquement si l'utilisateur INSPECTÉ est membre de la conversation —
        /// même règle d'appartenance que <c>GetConversationMessages</c>, qui liste ces images.
        /// </summary>
        private async Task<bool> IsAllowedUserMediaPathAsync(int userId, string normalizedPath)
        {
            Match userScoped = UserScopedMessagePath.Match(normalizedPath);
            if (userScoped.Success)
            {
                // Le propriétaire du dossier doit aussi être membre (cf. MessageMediaService) :
                // on ne sert jamais un dossier rattaché à une conversation étrangère.
                if (!int.TryParse(userScoped.Groups["owner"].Value, out int ownerId)
                    || !int.TryParse(userScoped.Groups["conv"].Value, out int conversationId))
                    return false;
                return await IsConversationMemberAsync(conversationId, userId)
                    && await IsConversationMemberAsync(conversationId, ownerId);
            }

            Match legacy = LegacyMessagePath.Match(normalizedPath);
            if (legacy.Success)
            {
                return int.TryParse(legacy.Groups["conv"].Value, out int conversationId)
                    && await IsConversationMemberAsync(conversationId, userId);
            }

            return PublicMediaPath.IsMatch(normalizedPath);
        }

        private async Task<bool> IsConversationMemberAsync(int conversationId, int memberId)
        {
            return await _context.Conversations
                .AsNoTracking()
                .AnyAsync(c => c.Id == conversationId
                    && (c.ParticipantAId == memberId || c.ParticipantBId == memberId));
        }

        // ------------------------- collecte média par source -------------------------

        // Forum : images embarquées dans le markdown des topics + commentaires de l'utilisateur.
        // On scanne le texte (uploads/forum-media/...) faute de colonne média dédiée.
        // Sources forum/tutoriel bornées par la règle de visibilité du modérateur appelant : un
        // MODERATEUR ne voit ni les médias ni le titre d'un brouillon (un ADMIN+ voit tout).
        private async Task<IEnumerable<AdminUserMediaItem>> CollectForumMedia(ContentViewer viewer, int userId)
        {
            var media = new List<AdminUserMediaItem>();
            IQueryable<Topic> visibleTopics = _context.Topics.Where(ContentVisibility.Topics(viewer));

            var topics = await visibleTopics
                .AsNoTracking()
                .Where(t => t.AuthorId == userId)
                .Select(t => new { t.BodyMarkdown, t.Slug, t.Title, t.CreatedAt })
                .ToListAsync();

            foreach (var t in topics)
            {
                foreach (string path in UploadReferenceScanner.Scan(t.BodyMarkdown))
                    media.Add(new AdminUserMediaItem(
                        AdminMediaSource.Forum, StaticUrl(path), NormalizeRelative(path), null, t.CreatedAt, t.Slug, t.Title));
            }

            var comments = await _context.Comments
                .AsNoTracking()
                .Where(c => c.AuthorId == userId && visibleTopics.Any(t => t.Id == c.TopicId))
                .Select(c => new { c.BodyMarkdown, TopicSlug = c.Topic.Slug, c.CreatedAt })
                .ToListAsync();

            foreach (var c in comments)
            {
                foreach (string path in UploadReferenceScanner.Scan(c.BodyMarkdown))
                    media.Add(new AdminUserMediaItem(
                        AdminMediaSource.Forum, StaticUrl(path), NormalizeRelative(path), null, c.CreatedAt, c.TopicSlug, null));
            }

            return media;
        }

        // Tutoriel : images embarquées dans les blocs de contenu des leçons rédigées par l'utilisateur
        // (markdown, ImagesJson de bloc image/gallery, URLs compare avant/après).
        private async Task<IEnumerable<AdminUserMediaItem>> CollectTutorialMedia(ContentViewer viewer, int userId)
        {
            var media = new List<AdminUserMediaItem>();
            IQueryable<Lesson> visibleLessons = _context.Lessons.Where(ContentVisibility.Lessons(viewer));

            var blocks = await _context.ContentBlocks
                .AsNoTracking()
                .Where(b => b.Lesson.AuthorId == userId && visibleLessons.Any(l => l.Id == b.LessonId))
                .Select(b => new
                {
                    b.Markdown,
                    b.ImagesJson,
                    b.CompareBeforeUrl,
                    b.CompareAfterUrl,
                    LessonSlug = b.Lesson.Slug,
                    LessonTitle = b.Lesson.Title,
                    // Le bloc n'a pas de date propre ; on rattache la date de la leçon.
                    Created = b.Lesson.UpdatedAt ?? b.Lesson.CreatedAt
                })
                .ToListAsync();

            foreach (var b in blocks)
            {
                foreach (string path in UploadReferenceScanner.Scan(
                    b.Markdown, b.ImagesJson, b.CompareBeforeUrl, b.CompareAfterUrl))
                {
                    media.Add(new AdminUserMediaItem(
                        AdminMediaSource.Tutorial, StaticUrl(path), NormalizeRelative(path), null, b.Created, b.LessonSlug, b.LessonTitle));
                }
            }

            return media;
        }

        // Messages privés : images jointes (feature 16). URL via l'endpoint média gaté.
        private async Task<IEnumerable<AdminUserMediaItem>> CollectMessageMedia(int userId)
        {
            var rows = await _context.Messages
                .AsNoTracking()
                .Where(m => m.SenderId == userId
                    && m.Type == MessageType.Image
                    && m.ImageUrl != null)
                .Select(m => new { m.ConversationId, m.ImageUrl, m.Srcset, m.CreatedAt })
                .ToListAsync();

            return rows
                .Select(m =>
                {
                    string? url = MessageMediaUrl(m.ImageUrl);
                    return url == null
                        ? null
                        : new AdminUserMediaItem(
                            AdminMediaSource.Message,
                            url,
                            NormalizeRelative(m.ImageUrl!),
                            RewriteMessageSrcset(m.Srcset),
                            m.CreatedAt,
                            null,
                            m.ConversationId.ToString());
                })
                .Where(x => x != null)
                .Select(x => x!)
                .ToList();
        }

        // Avatar : photo de profil courante (User.PdpPath), hors placeholder par défaut.
        private async Task<IEnumerable<AdminUserMediaItem>> CollectAvatarMedia(int userId)
        {
            var user = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.PdpPath, u.CreatedAt })
                .FirstOrDefaultAsync();

            // Avatar auto-hébergé : schéma hérité (uploads/profile-pictures) OU par utilisateur
            // (uploads/users/{id}/avatar, feature 40). Le placeholder par défaut est exclu.
            if (user == null
                || string.IsNullOrWhiteSpace(user.PdpPath)
                || !IsUploadedAvatar(user.PdpPath))
            {
                return Array.Empty<AdminUserMediaItem>();
            }

            return new[]
            {
                new AdminUserMediaItem(
                    AdminMediaSource.Avatar, StaticUrl(user.PdpPath), NormalizeRelative(user.PdpPath),
                    null, user.CreatedAt, null, null)
            };
        }

        // ------------------------- helpers URL -------------------------

        // forum/tuto/avatar : chemins servis statiquement -> URL absolue directe.
        private string StaticUrl(string relativePath) =>
            $"{BaseUrl()}/{NormalizeRelative(relativePath)}";

        /// <summary>Chemin de stockage canonique relatif à <c>wwwroot</c> (séparateurs /, sans slash de tête).</summary>
        private static string NormalizeRelative(string relativePath) =>
            relativePath.Replace('\\', '/').TrimStart('/');

        // Médias de message : transforme un chemin de stockage relatif (schéma par utilisateur ou
        // hérité) en URL de l'endpoint gaté. Logique partagée avec MessagingService via
        // MessageMediaPath (jamais d'URL statique exploitable).
        private string? MessageMediaUrl(string? relativePath)
        {
            string? gatedPath = MessageMediaPath.ToGatedUrlPath(relativePath);
            return gatedPath == null ? null : $"{BaseUrl()}/{gatedPath}";
        }

        private string? RewriteMessageSrcset(string? srcset)
        {
            if (string.IsNullOrWhiteSpace(srcset))
                return null;

            IEnumerable<string> rewritten = srcset
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(entry =>
                {
                    int sep = entry.LastIndexOf(' ');
                    if (sep < 0)
                        return MessageMediaUrl(entry) ?? entry;
                    string url = entry[..sep];
                    string descriptor = entry[sep..];
                    return (MessageMediaUrl(url) ?? url) + descriptor;
                });

            string result = string.Join(", ", rewritten);
            return string.IsNullOrEmpty(result) ? null : result;
        }

        private string BaseUrl()
        {
            HttpRequest? req = _httpContext.HttpContext?.Request;
            if (req == null)
                return string.Empty;
            return $"{req.Scheme}://{req.Host}{req.PathBase}";
        }

        // Avatar effectivement uploadé (hérité OU rangé par utilisateur), hors placeholder par défaut.
        private static bool IsUploadedAvatar(string path) =>
            path.Contains("uploads/profile-pictures", StringComparison.OrdinalIgnoreCase)
            || System.Text.RegularExpressions.Regex.IsMatch(
                path.Replace('\\', '/'), @"uploads/users/\d+/avatar/",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        private static string TypeToken(MessageType type) =>
            type == MessageType.Image ? "image" : "text";

        private static string Preview(string body) =>
            body.Length <= PreviewLength ? body : body[..PreviewLength] + "…";

        private static (int page, int pageSize) Normalize(int page, int pageSize)
        {
            page = page < 1 ? 1 : page;
            pageSize = pageSize <= 0 ? DefaultPageSize : Math.Min(pageSize, MaxPageSize);
            return (page, pageSize);
        }

        private sealed record MessageRow(
            int Id,
            int ConversationId,
            MessageType Type,
            string Body,
            string? ImageUrl,
            string? Srcset,
            DateTime CreatedAt,
            DateTime? ReadAt,
            int OtherParticipantId,
            string? OtherParticipantUsername,
            string? OtherParticipantSlug);
    }
}
