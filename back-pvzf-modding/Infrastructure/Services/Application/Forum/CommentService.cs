using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    public class CommentService : ICommentService
    {
        private const int MaxBodyLength = 50_000;

        private readonly AppDbContext _context;
        private readonly INotificationService _notificationService;
        private readonly IAuditLogger _auditLogger;
        private readonly IFileUploadService _fileUploadService;

        public CommentService(
            AppDbContext context,
            INotificationService notificationService,
            IAuditLogger auditLogger,
            IFileUploadService fileUploadService)
        {
            _context = context;
            _notificationService = notificationService;
            _auditLogger = auditLogger;
            _fileUploadService = fileUploadService;
        }

        public async Task<ServiceResult> Create(int actorId, string? actorRole, int topicId, CreateCommentRequest req)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult.Fail("Action non autorisée.");

            // Brouillon d'un tiers : introuvable (aucun commentaire, donc aucune notification).
            Topic? topic = await VisibleTopics(actorId, actorRole)
                .FirstOrDefaultAsync(t => t.Id == topicId);

            if (topic == null)
                return ServiceResult.NotFound("Topic introuvable.");

            if (topic.IsLocked)
                return ServiceResult.Fail("Topic verrouillé.");

            string? body = ValidateBody(req.BodyMarkdown);
            if (body == null)
                return ServiceResult.Fail("Le contenu du commentaire est vide ou trop long (50 000 caractères max).");

            int? parentCommentId = null;

            if (req.ParentCommentId != null)
            {
                Comment? parent = await _context.Comments
                    .FirstOrDefaultAsync(c => c.Id == req.ParentCommentId.Value);

                if (parent == null)
                    return ServiceResult.Fail("Commentaire parent introuvable.");

                if (parent.TopicId != topicId)
                    return ServiceResult.Fail("Le commentaire parent n'appartient pas à ce topic.");

                // 1 niveau de profondeur : une réponse à une réponse est rattachée au commentaire racine.
                parentCommentId = parent.ParentCommentId ?? parent.Id;
            }

            DateTime now = DateTime.UtcNow;
            Comment comment = new Comment
            {
                TopicId = topicId,
                AuthorId = actorId,
                ParentCommentId = parentCommentId,
                BodyMarkdown = body,
                CreatedAt = now
            };

            _context.Comments.Add(comment);
            topic.LastActivityAt = now;   // remonte le topic dans les tris « Recent »/« Hot »
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync(
                "COMMENT_CREATED",
                actorId,
                $"Comment {comment.Id} created on topic {topicId}.");

            // Nom d'affichage de l'acteur, chargé une fois pour les params d'interpolation i18n.
            string? actorName = await _context.Users
                .Where(u => u.Id == actorId)
                .Select(u => u.Username)
                .FirstOrDefaultAsync();

            // Notification à l'auteur du topic (jamais auto-notification).
            if (topic.AuthorId != actorId)
            {
                await _notificationService.CreateAsync(
                    topic.AuthorId,
                    NotificationTypes.TopicComment,
                    NotificationLinks.Topic(topic.Slug),
                    new Dictionary<string, string?>
                    {
                        ["actorName"] = actorName,
                        ["topicTitle"] = topic.Title
                    });
            }

            // Notification à l'auteur du commentaire parent en cas de réponse.
            if (parentCommentId != null)
            {
                int parentAuthorId = await _context.Comments
                    .Where(c => c.Id == parentCommentId.Value)
                    .Select(c => c.AuthorId)
                    .FirstAsync();

                if (parentAuthorId != actorId)
                {
                    await _notificationService.CreateAsync(
                        parentAuthorId,
                        NotificationTypes.CommentReply,
                        NotificationLinks.Comment(topic.Slug, comment.Id),
                        new Dictionary<string, string?> { ["actorName"] = actorName });
                }
            }

            return ServiceResult.Ok("Commentaire publié.");
        }

        /// <summary>Topics visibles de l'appelant (cf. <see cref="ContentVisibility"/>).</summary>
        private IQueryable<Topic> VisibleTopics(int? userId, string? role) =>
            _context.Topics.Where(ContentVisibility.Topics(ContentViewer.Of(userId, role)));

        /// <summary>Commentaires dont le topic est visible de l'appelant.</summary>
        private IQueryable<Comment> VisibleComments(int? userId, string? role)
        {
            IQueryable<Topic> topics = VisibleTopics(userId, role);
            return _context.Comments.Where(c => topics.Any(t => t.Id == c.TopicId));
        }

        public async Task<ServiceResult> Update(int actorId, string? actorRole, int commentId, UpdateCommentRequest req)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult.Fail("Action non autorisée.");

            Comment? comment = await VisibleComments(actorId, actorRole)
                .FirstOrDefaultAsync(c => c.Id == commentId);

            if (comment == null)
                return ServiceResult.NotFound("Commentaire introuvable.");

            if (comment.AuthorId != actorId)
                return ServiceResult.Fail("Action non autorisée.");

            if (comment.IsDeleted)
                return ServiceResult.Fail("Commentaire supprimé.");

            string? body = ValidateBody(req.BodyMarkdown);
            if (body == null)
                return ServiceResult.Fail("Le contenu du commentaire est vide ou trop long (50 000 caractères max).");

            comment.BodyMarkdown = body;
            comment.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync(
                "COMMENT_UPDATED",
                actorId,
                $"Comment {comment.Id} updated.");

            return ServiceResult.Ok("Commentaire mis à jour.");
        }

        public async Task<ServiceResult> Delete(int actorId, string? actorRole, int commentId)
        {
            Comment? comment = await VisibleComments(actorId, actorRole)
                .FirstOrDefaultAsync(c => c.Id == commentId);

            if (comment == null)
                return ServiceResult.NotFound("Commentaire introuvable.");

            if (comment.IsDeleted)
                return ServiceResult.Fail("Commentaire déjà supprimé.");

            if (comment.AuthorId == actorId)
            {
                comment.IsDeleted = true;
                await _context.SaveChangesAsync();
                await CleanupUploadedMediaAsync(comment.AuthorId, comment.BodyMarkdown);

                await _auditLogger.LogAsync(
                    "COMMENT_DELETED_SELF",
                    actorId,
                    $"Comment {comment.Id} deleted by its author.");

                return ServiceResult.Ok("Commentaire supprimé.");
            }

            if (Roles.Rank(actorRole) >= Roles.Rank(Roles.Moddeur))
            {
                comment.IsDeleted = true;
                await _context.SaveChangesAsync();
                await CleanupUploadedMediaAsync(comment.AuthorId, comment.BodyMarkdown);

                await _auditLogger.LogAsync(
                    "COMMENT_DELETED_BY_MOD",
                    actorId,
                    $"Comment {comment.Id} (author {comment.AuthorId}) deleted by moderator {actorId}.");

                return ServiceResult.Ok("Commentaire supprimé (modération).");
            }

            return ServiceResult.Fail("Action non autorisée.");
        }

        /// <summary>
        /// Supprime physiquement les images de l'AUTEUR du commentaire (<c>uploads/users/{auteur}/…</c>)
        /// embarquées dans son corps. Trade-off assumé sur ce soft-delete : il n'existe pas
        /// d'endpoint de restauration de commentaire et le corps n'est plus jamais rendu une fois
        /// <c>IsDeleted</c>, donc les fichiers sont définitivement orphelins — on les libère.
        /// Les médias d'autres membres cités par URL ne sont jamais touchés.
        /// Best-effort post-commit : un échec d'I/O ne doit pas invalider le succès métier.
        /// </summary>
        private async Task CleanupUploadedMediaAsync(int authorId, string? markdown)
        {
            // Supprime l'original ET ses dérivés WebP (feature 02) générés dans le même dossier.
            foreach (string path in UploadReferenceScanner.ScanOwnedBy(authorId, markdown))
                await _fileUploadService.DeleteWithDerivativesAsync(path);
        }

        /// <summary>
        /// Liste paginée des commentaires d'un topic. La pagination s'applique aux
        /// commentaires racines (un fil = un commentaire racine + ses réponses de
        /// profondeur 1, cf. <see cref="Create"/>). <see cref="PagedResult{T}.Total"/>
        /// reflète le nombre total de racines, et chaque racine de la page est
        /// retournée avec l'intégralité de ses réponses.
        /// </summary>
        public async Task<PagedResult<CommentDto>?> ListForTopic(int topicId, int? currentUserId, string? viewerRole, int limit, int offset, CommentSort sort = CommentSort.Top)
        {
            limit = limit <= 0 ? 20 : limit;
            offset = offset < 0 ? 0 : offset;

            // Staff (MODDER+) : voit le corps des commentaires masqués. Non-staff : corps caché.
            bool isStaff = Roles.Rank(viewerRole) >= Roles.Rank(Roles.Moddeur);

            // Topic absent ou brouillon d'un tiers : null (404), ses commentaires restent privés.
            var topic = await VisibleTopics(currentUserId, viewerRole)
                .AsNoTracking()
                .Where(t => t.Id == topicId)
                .Select(t => new { t.AcceptedAnswerId })
                .FirstOrDefaultAsync();
            if (topic == null)
                return null;

            int? acceptedAnswerId = topic.AcceptedAnswerId;

            IQueryable<Comment> rootsBase = _context.Comments
                .AsNoTracking()
                .Where(c => c.TopicId == topicId && c.ParentCommentId == null);

            int totalRoots = await rootsBase.CountAsync();

            // Top = réactions desc puis ancienneté (départage stable) ; Newest = plus récents d'abord.
            // Le tri ne porte que sur les commentaires racines (unité de pagination des fils).
            IOrderedQueryable<Comment> roots = sort == CommentSort.Newest
                ? rootsBase.OrderByDescending(c => c.CreatedAt)
                : rootsBase.OrderByDescending(c => c.Reactions.Count).ThenBy(c => c.CreatedAt);

            List<int> pageRootIds = await roots
                .Skip(offset)
                .Take(limit)
                .Select(c => c.Id)
                .ToListAsync();

            // Racines de la page + leurs réponses (profondeur 1) en une seule requête.
            // On projette une forme plate (CommentRow) avec les réactions brutes : le
            // filtrage et la pagination restent côté base, et l'agrégation des réactions
            // s'effectue sur l'ensemble déjà borné par la page (pas de matérialisation
            // d'entités trackées ni de chargement non paginé).
            List<CommentRow> rows = await _context.Comments
                .AsNoTracking()
                .Where(c => c.TopicId == topicId
                    && (pageRootIds.Contains(c.Id) || (c.ParentCommentId != null && pageRootIds.Contains(c.ParentCommentId.Value))))
                .OrderBy(c => c.CreatedAt)
                .Select(c => new CommentRow(
                    c.Id,
                    c.ParentCommentId,
                    new UserPreview(
                        c.Author.Id,
                        c.Author.Slug,
                        c.Author.Username,
                        c.Author.PdpPath,
                        c.Author.Role,
                        c.Author.SupporterSince),
                    // Corps masqué si soft-delete, ou masquage modération vu par un non-staff.
                    c.IsDeleted || (c.HiddenAt != null && !isStaff) ? null : c.BodyMarkdown,
                    c.IsDeleted,
                    c.HiddenAt != null,
                    c.HiddenReason,
                    c.CreatedAt,
                    c.UpdatedAt,
                    c.Reactions
                        .Select(r => new ReactionRow(r.Type, r.UserId))
                        .ToList()))
                .ToListAsync();

            List<CommentDto> page = rows
                .Select(r => MapToDto(r, acceptedAnswerId, currentUserId))
                .ToList();

            Dictionary<int, CommentDto> byId = page.ToDictionary(d => d.Id);

            // Rattache les réponses (ordre chronologique, conservé depuis la requête) à leur racine.
            foreach (CommentDto dto in page)
            {
                if (dto.ParentCommentId is int parentId && byId.TryGetValue(parentId, out CommentDto? parentDto))
                    ((List<CommentDto>)parentDto.Replies).Add(dto);
            }

            // Restaure l'ordre de tri des racines (pageRootIds), perdu par la requête plate (CreatedAt).
            List<CommentDto> items = pageRootIds
                .Where(byId.ContainsKey)
                .Select(id => byId[id])
                .ToList();

            return new PagedResult<CommentDto>(items, totalRoots, limit, offset);
        }

        // Forme plate matérialisée depuis la base (projection EF, AsNoTracking).
        private sealed record CommentRow(
            int Id, int? ParentCommentId, UserPreview Author, string? BodyMarkdown,
            bool IsDeleted, bool IsHidden, string? HiddenReason,
            DateTime CreatedAt, DateTime? UpdatedAt,
            List<ReactionRow> Reactions);

        private sealed record ReactionRow(ReactionType Type, int UserId);

        private static CommentDto MapToDto(CommentRow row, int? acceptedAnswerId, int? currentUserId)
        {
            List<ReactionSummary> reactions = row.Reactions
                .GroupBy(r => r.Type)
                .Select(g => new ReactionSummary(
                    g.Key,
                    g.Count(),
                    currentUserId != null && g.Any(r => r.UserId == currentUserId.Value)))
                .ToList();

            // Score = #ThumbsUp − #ThumbsDown, agrégé sur les réactions déjà
            // matérialisées pour la page (pas de requête supplémentaire / N+1).
            int upCount = row.Reactions.Count(r => r.Type == ReactionType.ThumbsUp);
            int downCount = row.Reactions.Count(r => r.Type == ReactionType.ThumbsDown);
            int score = upCount - downCount;

            // Vote up/down mutuellement exclusif (cf. ReactionService) → au plus
            // l'un des deux est posé par l'utilisateur courant.
            CommentVote myVote = CommentVote.None;
            if (currentUserId is int uid)
            {
                if (row.Reactions.Any(r => r.Type == ReactionType.ThumbsUp && r.UserId == uid))
                    myVote = CommentVote.Up;
                else if (row.Reactions.Any(r => r.Type == ReactionType.ThumbsDown && r.UserId == uid))
                    myVote = CommentVote.Down;
            }

            return new CommentDto(
                row.Id,
                row.ParentCommentId,
                row.Author,
                row.BodyMarkdown,
                row.IsDeleted,
                row.Id == acceptedAnswerId,
                reactions,
                row.CreatedAt,
                row.UpdatedAt,
                new List<CommentDto>(),
                score,
                myVote,
                row.IsHidden,
                row.HiddenReason);
        }

        private static string? ValidateBody(string? bodyMarkdown)
        {
            if (string.IsNullOrWhiteSpace(bodyMarkdown))
                return null;

            string trimmed = bodyMarkdown.Trim();

            if (trimmed.Length == 0 || trimmed.Length > MaxBodyLength)
                return null;

            return trimmed;
        }
    }
}
