using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.API_Layer.Hubs;
using BoilerplateJWT.API_Layer.Hubs.Core;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Messaging
{
    /// <summary>
    /// Messagerie privée réservée aux amis. Toute lecture/écriture vérifie l'appartenance
    /// à la conversation côté service : le front n'est jamais une source de confiance.
    /// </summary>
    public class MessagingService : IMessagingService
    {
        private const int PreviewLength = 140;

        // Throttle anti-burst aligné sur Discord (5 messages / 5 s par salon).
        // Le RateLimit(30,1) de l'endpoint plafonne le débit moyen à la minute mais
        // laisse passer un pic de spam ; ce garde-fou attrape la rafale courte.
        private const int BurstMaxMessages = 5;
        private static readonly TimeSpan BurstWindow = TimeSpan.FromSeconds(5);

        // --- Médias de message (photos) ---
        private const string MediaRootFolder = "uploads/messages";
        private const long MaxImageSizeBytes = 10 * 1024 * 1024; // 10 Mo
        private static readonly string[] AllowedImageExtensions = { ".png", ".jpg", ".jpeg", ".webp", ".gif" };
        // Aperçu textuel des messages image dans la liste de conversations (pas de corps).
        private const string ImagePreviewToken = "📷";
        private static readonly FileExtensionContentTypeProvider MimeProvider = new();

        private readonly AppDbContext _context;
        private readonly INotificationService _notificationService;
        private readonly IPresenceTracker _presence;
        private readonly IHubContext<NotificationHub> _hub;
        private readonly IRateLimiter _rateLimiter;
        private readonly IFileUploadService _fileUpload;
        private readonly IWebHostEnvironment _env;
        private readonly IHttpContextAccessor _httpContext;

        public MessagingService(
            AppDbContext context,
            INotificationService notificationService,
            IPresenceTracker presence,
            IHubContext<NotificationHub> hub,
            IRateLimiter rateLimiter,
            IFileUploadService fileUpload,
            IWebHostEnvironment env,
            IHttpContextAccessor httpContext)
        {
            _context = context;
            _notificationService = notificationService;
            _presence = presence;
            _hub = hub;
            _rateLimiter = rateLimiter;
            _fileUpload = fileUpload;
            _env = env;
            _httpContext = httpContext;
        }

        public async Task<ServiceResult<ConversationDto>> GetOrCreateConversation(int actorId, int otherUserId)
        {
            if (actorId == otherUserId)
                return ServiceResult<ConversationDto>.Fail("Impossible de démarrer une conversation avec vous-même.");

            bool otherExists = await _context.Users.AnyAsync(u => u.Id == otherUserId);
            if (!otherExists)
                return ServiceResult<ConversationDto>.Fail("Utilisateur introuvable.");

            if (!await AreFriends(actorId, otherUserId))
                return ServiceResult<ConversationDto>.Fail("Vous devez être amis pour échanger des messages.");

            (int aId, int bId) = OrderPair(actorId, otherUserId);

            Conversation? conversation = await _context.Conversations
                .FirstOrDefaultAsync(c => c.ParticipantAId == aId && c.ParticipantBId == bId);

            if (conversation == null)
            {
                DateTime now = DateTime.UtcNow;
                conversation = new Conversation
                {
                    ParticipantAId = aId,
                    ParticipantBId = bId,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                _context.Conversations.Add(conversation);
                await _context.SaveChangesAsync();
            }

            ConversationDto dto = await ProjectConversation(actorId, conversation.Id);
            return ServiceResult<ConversationDto>.Ok("Conversation prête.", dto);
        }

        public async Task<ServiceResult<MessageDto>> SendMessage(int actorId, string? actorRole, int conversationId, string body)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult<MessageDto>.Fail("Action non autorisée.");

            string? trimmed = body?.Trim();
            if (string.IsNullOrEmpty(trimmed))
                return ServiceResult<MessageDto>.Fail("Le message est vide.");

            if (trimmed.Length > Message.MaxBodyLength)
                return ServiceResult<MessageDto>.Fail($"Le message dépasse {Message.MaxBodyLength} caractères.");

            Conversation? conversation = await _context.Conversations
                .FirstOrDefaultAsync(c => c.Id == conversationId);

            if (conversation == null || !IsMember(conversation, actorId))
                return ServiceResult<MessageDto>.Fail("Conversation introuvable.");

            // Garde-fou anti-spam en rafale (5 / 5 s par expéditeur et par conversation),
            // évalué après les validations métier pour ne pas consommer le quota sur un
            // message rejeté. La fenêtre courte complète le RateLimit(30,1) de l'endpoint.
            string burstKey = $"msg-burst:{actorId}:{conversation.Id}";
            if (!_rateLimiter.IsAllowed(burstKey, BurstMaxMessages, BurstWindow))
                return ServiceResult<MessageDto>.Fail(
                    "Tu envoies des messages trop vite, ralentis un instant.",
                    ServiceErrorKind.RateLimited);

            DateTime now = DateTime.UtcNow;
            Message message = new()
            {
                ConversationId = conversation.Id,
                SenderId = actorId,
                Type = MessageType.Text,
                Body = trimmed,
                CreatedAt = now
            };

            _context.Messages.Add(message);
            conversation.UpdatedAt = now;
            await _context.SaveChangesAsync();

            await DispatchAsync(conversation, actorId, message);
            return ServiceResult<MessageDto>.Ok("Message envoyé.", ToDto(message));
        }

        public async Task<ServiceResult<MessageDto>> SendImageMessage(int actorId, string? actorRole, int conversationId, IFormFile file)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult<MessageDto>.Fail("Action non autorisée.");

            if (file == null || file.Length == 0)
                return ServiceResult<MessageDto>.Fail("Aucune image fournie.");

            if (file.Length > MaxImageSizeBytes)
                return ServiceResult<MessageDto>.Fail("L'image dépasse la taille maximale autorisée (10 Mo).");

            Conversation? conversation = await _context.Conversations
                .FirstOrDefaultAsync(c => c.Id == conversationId);

            if (conversation == null || !IsMember(conversation, actorId))
                return ServiceResult<MessageDto>.Fail("Conversation introuvable.");

            // Même garde-fou anti-burst que le texte (par expéditeur et par conversation).
            string burstKey = $"msg-burst:{actorId}:{conversation.Id}";
            if (!_rateLimiter.IsAllowed(burstKey, BurstMaxMessages, BurstWindow))
                return ServiceResult<MessageDto>.Fail(
                    "Tu envoies des messages trop vite, ralentis un instant.",
                    ServiceErrorKind.RateLimited);

            // Upload sécurisé (extension + magic-number + MIME) dans le dossier de l'expéditeur,
            // sous-bucketé par conversation (uploads/users/{senderId}/messages/{convId}, feature 40),
            // HORS arborescence statique : l'accès reste gaté par l'endpoint média.
            string targetFolder = UserUploadPaths.ForMessages(actorId, conversation.Id);
            string originalPath;
            try
            {
                originalPath = await _fileUpload.UploadAsync(
                    file, targetFolder, AllowedImageExtensions, MaxImageSizeBytes);
            }
            catch (ArgumentException ex)
            {
                // Fichier invalide (format/signature/MIME) : échec métier 400, pas une 500.
                return ServiceResult<MessageDto>.Fail(ex.Message);
            }

            // Pas de dérivés WebP/srcset ici : une image de message privé est servie via un endpoint
            // gaté à un seul destinataire (jamais publique ni indexée SEO), affichée dans une bulle de
            // conversation. Le coût ImageSharp + les variantes responsive seraient sans bénéfice — on
            // sert l'original tel quel.
            DateTime now = DateTime.UtcNow;
            Message message = new()
            {
                ConversationId = conversation.Id,
                SenderId = actorId,
                Type = MessageType.Image,
                Body = string.Empty,
                ImageUrl = originalPath,
                Srcset = null,
                CreatedAt = now
            };

            _context.Messages.Add(message);
            conversation.UpdatedAt = now;
            await _context.SaveChangesAsync();

            await DispatchAsync(conversation, actorId, message);
            return ServiceResult<MessageDto>.Ok("Image envoyée.", ToDto(message));
        }

        /// <summary>
        /// Notification commune après persistance d'un message (texte ou image) : calcule le compteur
        /// autoritatif, pousse l'event SignalR "message_received" au destinataire, et persiste une
        /// notification hors-ligne. Centralise le contrat temps réel pour les deux modes d'envoi.
        /// </summary>
        private async Task DispatchAsync(Conversation conversation, int actorId, Message message)
        {
            int recipientId = conversation.ParticipantAId == actorId
                ? conversation.ParticipantBId
                : conversation.ParticipantAId;

            string? senderName = await _context.Users
                .Where(u => u.Id == actorId)
                .Select(u => u.Username)
                .FirstOrDefaultAsync();

            // Compteur AUTORITATIF : total des non-lus du destinataire calculé après
            // persistance. Rend le badge front robuste aux events ratés / reconnexions
            // (le front applique cette valeur plutôt qu'un simple incrément optimiste).
            int recipientUnreadTotal = await CountUnread(recipientId);

            // PUSH TEMPS RÉEL — contrat front "message_received". Les URL média sont déjà
            // résolues en endpoint gaté (absolu) pour être directement consommables côté front.
            await _hub.Clients.User(recipientId.ToString())
                .SendAsync("message_received", new
                {
                    message.Id,
                    ConversationId = conversation.Id,
                    SenderId = actorId,
                    SenderName = senderName,
                    Type = TypeToken(message.Type),
                    message.Body,
                    ImageUrl = MediaUrl(message.ImageUrl),
                    Srcset = RewriteSrcset(message.Srcset),
                    message.CreatedAt,
                    UnreadTotal = recipientUnreadTotal
                });

            // Hors-ligne -> notification persistée (badge / centre de notifications).
            if (!_presence.IsOnline(recipientId))
            {
                await _notificationService.CreateAsync(
                    recipientId,
                    NotificationTypes.NewMessage,
                    $"/messages/{conversation.Id}",
                    new Dictionary<string, string?> { ["actorName"] = senderName });
            }
        }

        public async Task<PagedResult<ConversationDto>> ListConversations(int actorId, int limit, int offset)
        {
            limit = limit <= 0 ? 20 : limit;
            offset = offset < 0 ? 0 : offset;

            IQueryable<Conversation> query = _context.Conversations
                .AsNoTracking()
                .Where(c => c.ParticipantAId == actorId || c.ParticipantBId == actorId);

            int total = await query.CountAsync();

            List<int> ids = await query
                .OrderByDescending(c => c.UpdatedAt)
                .Skip(offset)
                .Take(limit)
                .Select(c => c.Id)
                .ToListAsync();

            List<ConversationDto> items = new(ids.Count);
            foreach (int id in ids)
                items.Add(await ProjectConversation(actorId, id));

            return new PagedResult<ConversationDto>(items, total, limit, offset);
        }

        public async Task<ServiceResult<PagedResult<MessageDto>>> ListMessages(int actorId, int conversationId, int limit, int offset)
        {
            limit = limit <= 0 ? 30 : limit;
            offset = offset < 0 ? 0 : offset;

            if (!await IsMemberAsync(conversationId, actorId))
                return ServiceResult<PagedResult<MessageDto>>.Fail("Conversation introuvable.");

            IQueryable<Message> query = _context.Messages
                .AsNoTracking()
                .Where(m => m.ConversationId == conversationId);

            int total = await query.CountAsync();

            // Tri CreatedAt DESC : la fenêtre paginée renvoie les messages les plus récents
            // (offset=0 = dernière page). Le front réordonne en ASC pour l'affichage du fil.
            // Projection en deux temps : raw (traduisible SQL) puis mapping en mémoire (résolution
            // des URL média en endpoint gaté, non exprimable dans l'arbre EF).
            var rows = await query
                .OrderByDescending(m => m.CreatedAt)
                .ThenByDescending(m => m.Id)
                .Skip(offset)
                .Take(limit)
                .Select(m => new { m.Id, m.ConversationId, m.SenderId, m.Type, m.Body, m.ImageUrl, m.Srcset, m.CreatedAt, m.ReadAt })
                .ToListAsync();

            List<MessageDto> items = rows
                .Select(m => new MessageDto(
                    m.Id, m.ConversationId, m.SenderId,
                    TypeToken(m.Type), m.Body,
                    MediaUrl(m.ImageUrl), RewriteSrcset(m.Srcset),
                    m.CreatedAt, m.ReadAt))
                .ToList();

            return ServiceResult<PagedResult<MessageDto>>.Ok(
                "OK", new PagedResult<MessageDto>(items, total, limit, offset));
        }

        public async Task<int?> MarkConversationRead(int actorId, int conversationId)
        {
            if (!await IsMemberAsync(conversationId, actorId))
                return null;

            DateTime now = DateTime.UtcNow;
            List<Message> unread = await _context.Messages
                .Where(m => m.ConversationId == conversationId
                            && m.SenderId != actorId
                            && m.ReadAt == null)
                .ToListAsync();

            foreach (Message m in unread)
                m.ReadAt = now;

            if (unread.Count > 0)
                await _context.SaveChangesAsync();

            return unread.Count;
        }

        public Task<int> CountUnread(int actorId) =>
            _context.Messages
                .AsNoTracking()
                .CountAsync(m => m.SenderId != actorId
                                 && m.ReadAt == null
                                 && (m.Conversation.ParticipantAId == actorId
                                     || m.Conversation.ParticipantBId == actorId));

        // ----------------------------- helpers -----------------------------

        private static (int a, int b) OrderPair(int x, int y) =>
            x < y ? (x, y) : (y, x);

        private static bool IsMember(Conversation c, int userId) =>
            c.ParticipantAId == userId || c.ParticipantBId == userId;

        private Task<bool> IsMemberAsync(int conversationId, int userId) =>
            _context.Conversations.AsNoTracking().AnyAsync(c =>
                c.Id == conversationId &&
                (c.ParticipantAId == userId || c.ParticipantBId == userId));

        private Task<bool> AreFriends(int a, int b) =>
            _context.FriendRequests.AsNoTracking().AnyAsync(fr =>
                fr.IsAccepted == true &&
                ((fr.RequestSenderId == a && fr.RequestGetterId == b) ||
                 (fr.RequestSenderId == b && fr.RequestGetterId == a)));

        private MessageDto ToDto(Message m) =>
            new(m.Id, m.ConversationId, m.SenderId,
                TypeToken(m.Type), m.Body,
                MediaUrl(m.ImageUrl), RewriteSrcset(m.Srcset),
                m.CreatedAt, m.ReadAt);

        // ------------------------- médias de message -------------------------

        /// <summary>Jeton public du type (aligné sur la persistance snake_case) : "text" | "image".</summary>
        private static string TypeToken(MessageType type) =>
            type == MessageType.Image ? "image" : "text";

        /// <summary>
        /// Transforme un chemin de stockage relatif en URL ABSOLUE de l'endpoint média gaté.
        /// Délègue le mapping des deux schémas (par utilisateur / hérité) à
        /// <see cref="MessageMediaPath"/>. Retourne null si l'entrée est vide ou hors d'un dossier
        /// de médias de message (jamais une URL statique exploitable).
        /// </summary>
        private string? MediaUrl(string? relativePath)
        {
            string? gatedPath = MessageMediaPath.ToGatedUrlPath(relativePath);
            return gatedPath == null ? null : $"{BaseUrl()}/{gatedPath}";
        }

        /// <summary>
        /// Réécrit chaque URL d'un <c>srcset</c> (entrées <c>url 480w, ...</c>) vers l'endpoint média gaté.
        /// Préserve l'ordre et les descripteurs de largeur. Retourne null si vide.
        /// </summary>
        private string? RewriteSrcset(string? srcset)
        {
            if (string.IsNullOrWhiteSpace(srcset))
                return null;

            IEnumerable<string> rewritten = srcset
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(entry =>
                {
                    int sep = entry.LastIndexOf(' ');
                    if (sep < 0)
                        return MediaUrl(entry) ?? entry;
                    string url = entry[..sep];
                    string descriptor = entry[sep..]; // inclut l'espace + "<w>w"
                    return (MediaUrl(url) ?? url) + descriptor;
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

        public async Task<MessageMediaFile?> ResolveMediaAsync(
            int actorId, int ownerId, int conversationId, string fileName)
        {
            if (conversationId <= 0 || ownerId <= 0 || string.IsNullOrWhiteSpace(fileName))
                return null;

            // Confidentialité : l'acteur ET le propriétaire du fichier (dans le dossier duquel il
            // réside) doivent être membres de la conversation. Le propriétaire est un participant
            // par construction ; on le revérifie pour ne jamais servir un dossier arbitraire.
            if (!await IsMemberAsync(conversationId, actorId)
                || !await IsMemberAsync(conversationId, ownerId))
                return null;

            string mediaDir = Path.GetFullPath(Path.Combine(
                _env.WebRootPath,
                UserUploadPaths.ForMessages(ownerId, conversationId).Replace('/', Path.DirectorySeparatorChar)));

            return ResolveFile(mediaDir, fileName);
        }

        public async Task<MessageMediaFile?> ResolveMediaAsync(int actorId, int conversationId, string fileName)
        {
            if (conversationId <= 0 || string.IsNullOrWhiteSpace(fileName))
                return null;

            // Confidentialité : seul un membre de la conversation accède aux médias.
            if (!await IsMemberAsync(conversationId, actorId))
                return null;

            // Schéma hérité (pré-migration feature 40) : uploads/messages/{convId}/{file}.
            string mediaDir = Path.GetFullPath(Path.Combine(
                _env.WebRootPath, MediaRootFolder, conversationId.ToString()));

            return ResolveFile(mediaDir, fileName);
        }

        /// <summary>
        /// Résout un fichier média dans <paramref name="mediaDir"/> (chemin absolu) : refuse tout
        /// nom de fichier composé (anti path-traversal), vérifie que le chemin reste sous le dossier
        /// et l'existence du fichier, puis déduit le content-type. Retourne null sinon.
        /// </summary>
        private static MessageMediaFile? ResolveFile(string mediaDir, string fileName)
        {
            // Anti path-traversal : on n'accepte qu'un nom de fichier simple (pas de séparateur).
            string safeName = Path.GetFileName(fileName);
            if (string.IsNullOrEmpty(safeName) || safeName != fileName)
                return null;

            string fullPath = Path.GetFullPath(Path.Combine(mediaDir, safeName));

            string dirWithSep = mediaDir.EndsWith(Path.DirectorySeparatorChar)
                ? mediaDir
                : mediaDir + Path.DirectorySeparatorChar;
            if (!fullPath.StartsWith(dirWithSep, StringComparison.OrdinalIgnoreCase))
                return null;

            if (!File.Exists(fullPath))
                return null;

            if (!MimeProvider.TryGetContentType(fullPath, out string? contentType))
                contentType = "application/octet-stream";

            return new MessageMediaFile(fullPath, contentType);
        }

        /// <summary>
        /// Projette une conversation pour l'acteur : autre participant, dernier message
        /// (aperçu tronqué + date) et compteur de non-lus reçus.
        /// </summary>
        private async Task<ConversationDto> ProjectConversation(int actorId, int conversationId)
        {
            var head = await _context.Conversations
                .AsNoTracking()
                .Where(c => c.Id == conversationId)
                .Select(c => new
                {
                    c.Id,
                    c.UpdatedAt,
                    OtherId = c.ParticipantAId == actorId ? c.ParticipantBId : c.ParticipantAId,
                    Other = c.ParticipantAId == actorId ? c.ParticipantB : c.ParticipantA
                })
                .SingleAsync();

            // Présence : instantané via le registre in-memory du hub (IPresenceTracker, singleton).
            // Aucune persistance — l'état reflète le moment de la projection (chargement / resync).
            bool otherOnline = _presence.IsOnline(head.OtherId);
            // Dernier vu persistant : pertinent uniquement hors-ligne (la présence live prime).
            DateTime? otherLastSeenAt = otherOnline ? null : head.Other.LastSeenAt;

            var last = await _context.Messages
                .AsNoTracking()
                .Where(m => m.ConversationId == conversationId)
                .OrderByDescending(m => m.CreatedAt)
                .ThenByDescending(m => m.Id)
                .Select(m => new { m.Type, m.Body, m.CreatedAt })
                .FirstOrDefaultAsync();

            int unread = await _context.Messages
                .AsNoTracking()
                .CountAsync(m => m.ConversationId == conversationId
                                 && m.SenderId != actorId
                                 && m.ReadAt == null);

            // Aperçu : un message image n'a pas de corps -> jeton dédié pour la liste.
            string? lastPreview = last == null
                ? null
                : last.Type == MessageType.Image ? ImagePreviewToken : Preview(last.Body);

            return new ConversationDto(
                head.Id,
                new ConversationUserDto(head.Other.Id, head.Other.Username, head.Other.Slug, head.Other.Role, otherOnline, otherLastSeenAt),
                lastPreview,
                last?.CreatedAt,
                unread,
                head.UpdatedAt);
        }

        private static string Preview(string body) =>
            body.Length <= PreviewLength ? body : body[..PreviewLength] + "…";
    }
}
