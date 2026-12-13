using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Moderation
{
    public class ModerationService : IModerationService
    {
        private const int MaxReasonLength = 500;

        // Messages-sentinelles : le controller mappe ces préfixes vers 403/404. Les autres
        // échecs (validation) restent en 400.
        public const string NotFoundMessage = "Ressource introuvable.";
        public const string ForbiddenMessage = "Action non autorisée.";

        private readonly AppDbContext _context;
        private readonly IAuditLogger _auditLogger;
        private readonly INotificationService _notificationService;
        private readonly IAccountSessionRevoker _sessionRevoker;

        public ModerationService(
            AppDbContext context,
            IAuditLogger auditLogger,
            INotificationService notificationService,
            IAccountSessionRevoker sessionRevoker)
        {
            _context = context;
            _auditLogger = auditLogger;
            _notificationService = notificationService;
            _sessionRevoker = sessionRevoker;
        }

        // ----------------------------- Topics -----------------------------

        public async Task<ServiceResult> HideTopic(int actorId, string? actorRole, int topicId, string? reason)
        {
            string? cleanReason = NormalizeReason(reason, out string? reasonError);
            if (reasonError != null)
                return ServiceResult.Fail(reasonError);

            // Brouillon d'un tiers : introuvable pour un modérateur non ADMIN (cf. ContentVisibility).
            Topic? topic = await _context.Topics
                .Include(t => t.Author)
                .Where(ContentVisibility.Topics(ContentViewer.Of(actorId, actorRole)))
                .FirstOrDefaultAsync(t => t.Id == topicId);
            if (topic == null)
                return ServiceResult.NotFound(NotFoundMessage);

            // Un MODDER ne peut pas masquer le contenu d'un pair/supérieur (rang ≥), sauf le sien.
            if (!CanModerateContent(actorRole, actorId, topic.AuthorId, topic.Author.Role))
                return ServiceResult.Fail(ForbiddenMessage);

            topic.HiddenByUserId = actorId;
            topic.HiddenReason = cleanReason;
            topic.HiddenAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("TOPIC_HIDDEN_BY_MOD", actorId,
                $"Topic #{topic.Id} '{topic.Slug}' (auteur #{topic.AuthorId}) masqué. Motif : {cleanReason}");

            await NotifyContentHidden(topic.AuthorId, actorId, cleanReason!, NotificationLinks.Topic(topic.Slug));

            return ServiceResult.Ok("Topic masqué.");
        }

        public async Task<ServiceResult> UnhideTopic(int actorId, string? actorRole, int topicId)
        {
            // Brouillon d'un tiers : introuvable pour un modérateur non ADMIN (cf. ContentVisibility).
            Topic? topic = await _context.Topics
                .Include(t => t.Author)
                .Where(ContentVisibility.Topics(ContentViewer.Of(actorId, actorRole)))
                .FirstOrDefaultAsync(t => t.Id == topicId);
            if (topic == null)
                return ServiceResult.NotFound(NotFoundMessage);

            if (!CanModerateContent(actorRole, actorId, topic.AuthorId, topic.Author.Role))
                return ServiceResult.Fail(ForbiddenMessage);

            topic.HiddenByUserId = null;
            topic.HiddenReason = null;
            topic.HiddenAt = null;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("TOPIC_UNHIDDEN_BY_MOD", actorId,
                $"Topic #{topic.Id} '{topic.Slug}' démasqué.");

            return ServiceResult.Ok("Topic démasqué.");
        }

        // ----------------------------- Comments -----------------------------

        public async Task<ServiceResult> HideComment(int actorId, string? actorRole, int commentId, string? reason)
        {
            string? cleanReason = NormalizeReason(reason, out string? reasonError);
            if (reasonError != null)
                return ServiceResult.Fail(reasonError);

            Comment? comment = await VisibleComments(actorId, actorRole)
                .Include(c => c.Author)
                .Include(c => c.Topic)
                .FirstOrDefaultAsync(c => c.Id == commentId);
            if (comment == null)
                return ServiceResult.NotFound(NotFoundMessage);

            if (!CanModerateContent(actorRole, actorId, comment.AuthorId, comment.Author.Role))
                return ServiceResult.Fail(ForbiddenMessage);

            comment.HiddenByUserId = actorId;
            comment.HiddenReason = cleanReason;
            comment.HiddenAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("COMMENT_HIDDEN_BY_MOD", actorId,
                $"Comment #{comment.Id} (auteur #{comment.AuthorId}) masqué. Motif : {cleanReason}");

            await NotifyContentHidden(comment.AuthorId, actorId, cleanReason!,
                NotificationLinks.Comment(comment.Topic.Slug, comment.Id));

            return ServiceResult.Ok("Commentaire masqué.");
        }

        public async Task<ServiceResult> UnhideComment(int actorId, string? actorRole, int commentId)
        {
            Comment? comment = await VisibleComments(actorId, actorRole)
                .Include(c => c.Author)
                .FirstOrDefaultAsync(c => c.Id == commentId);
            if (comment == null)
                return ServiceResult.NotFound(NotFoundMessage);

            if (!CanModerateContent(actorRole, actorId, comment.AuthorId, comment.Author.Role))
                return ServiceResult.Fail(ForbiddenMessage);

            comment.HiddenByUserId = null;
            comment.HiddenReason = null;
            comment.HiddenAt = null;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("COMMENT_UNHIDDEN_BY_MOD", actorId,
                $"Comment #{comment.Id} démasqué.");

            return ServiceResult.Ok("Commentaire démasqué.");
        }

        /// <summary>
        /// Commentaires dont le sujet est visible du modérateur : un commentaire de brouillon
        /// (auteur + ADMIN+ seulement) est introuvable pour un MODERATEUR.
        /// </summary>
        private IQueryable<Comment> VisibleComments(int actorId, string? actorRole)
        {
            IQueryable<Topic> topics = _context.Topics
                .Where(ContentVisibility.Topics(ContentViewer.Of(actorId, actorRole)));
            return _context.Comments.Where(c => topics.Any(t => t.Id == c.TopicId));
        }

        // ----------------------------- Gel de compte -----------------------------

        public async Task<ServiceResult> FreezeUser(int actorId, string? actorRole, int targetUserId, string? reason)
        {
            string? cleanReason = NormalizeReason(reason, out string? reasonError);
            if (reasonError != null)
                return ServiceResult.Fail(reasonError);

            User? target = await _context.Users.FirstOrDefaultAsync(u => u.Id == targetUserId);
            if (target == null)
                return ServiceResult.Fail(NotFoundMessage);

            // Hiérarchie : l'acteur doit strictement surclasser la cible (interdit self, pair, supérieur).
            if (!Roles.CanActOn(actorRole, target.Role))
                return ServiceResult.Fail(ForbiddenMessage);

            if (target.Role == Roles.Banned)
                return ServiceResult.Fail("Compte déjà gelé.");

            target.PreviousRole = target.Role;
            target.FrozenAt = DateTime.UtcNow;
            target.FrozenReason = cleanReason;
            target.Role = Roles.Banned;
            await _context.SaveChangesAsync();

            // Coupe sessions et jetons MCP ; le jeton d'accès en cours est refusé dès la
            // requête suivante (état de compte relu en base).
            await _sessionRevoker.RevokeAllAsync(target.Id, actorId, "gel du compte");

            await _auditLogger.LogAsync("ADMIN_USER_FROZEN", actorId,
                $"User #{target.Id} ({target.Email}) gelé (rôle précédent {target.PreviousRole}). Motif : {cleanReason}");

            await _notificationService.CreateAsync(
                target.Id,
                NotificationTypes.AccountFrozen,
                link: null,
                new Dictionary<string, string?> { ["reason"] = cleanReason });

            return ServiceResult.Ok("Compte gelé.");
        }

        public async Task<ServiceResult> UnfreezeUser(int actorId, string? actorRole, int targetUserId)
        {
            User? target = await _context.Users.FirstOrDefaultAsync(u => u.Id == targetUserId);
            if (target == null)
                return ServiceResult.Fail(NotFoundMessage);

            if (target.Role != Roles.Banned || target.FrozenAt == null)
                return ServiceResult.Fail("Compte non gelé.");

            string restoredRole = Roles.IsValid(target.PreviousRole) ? target.PreviousRole! : Roles.User;

            // Même hiérarchie que le gel, appliquée au rôle restauré : un compte gelé ne se dégèle
            // pas lui-même avec un jeton d'accès encore valide, et un modérateur ne rend pas ses
            // droits à un administrateur gelé par un rang supérieur.
            if (actorId == target.Id || !Roles.CanActOn(actorRole, restoredRole))
                return ServiceResult.Fail(ForbiddenMessage);

            target.Role = restoredRole;
            target.PreviousRole = null;
            target.FrozenAt = null;
            target.FrozenReason = null;
            await _context.SaveChangesAsync();
            _sessionRevoker.RefreshAccountState(target.Id);

            await _auditLogger.LogAsync("ADMIN_USER_UNFROZEN", actorId,
                $"User #{target.Id} ({target.Email}) dégelé (rôle restauré {restoredRole}).");

            await _notificationService.CreateAsync(
                target.Id,
                NotificationTypes.AccountUnfrozen);

            return ServiceResult.Ok("Compte dégelé.");
        }

        // ----------------------------- Helpers -----------------------------

        /// <summary>
        /// Autorise la modération d'un contenu si l'acteur surclasse strictement l'auteur
        /// (<see cref="Roles.CanActOn"/>), ou s'il agit sur son propre contenu (self-modération).
        /// La protection contre les pairs/supérieurs reste donc en place pour le contenu d'autrui.
        /// </summary>
        private static bool CanModerateContent(string? actorRole, int actorId, int authorId, string? authorRole) =>
            actorId == authorId || Roles.CanActOn(actorRole, authorRole);

        private Task NotifyContentHidden(int authorId, int actorId, string reason, string link)
        {
            if (authorId == actorId)
                return Task.CompletedTask;

            return _notificationService.CreateAsync(
                authorId,
                NotificationTypes.ContentHidden,
                link,
                new Dictionary<string, string?> { ["reason"] = reason });
        }

        /// <summary>
        /// Motif obligatoire pour le masquage/gel : retourne le motif trimé, ou positionne
        /// <paramref name="error"/> si vide/trop long.
        /// </summary>
        private static string? NormalizeReason(string? reason, out string? error)
        {
            error = null;
            string trimmed = (reason ?? string.Empty).Trim();

            if (trimmed.Length == 0)
            {
                error = "Un motif est obligatoire.";
                return null;
            }

            if (trimmed.Length > MaxReasonLength)
            {
                error = $"Le motif ne peut pas dépasser {MaxReasonLength} caractères.";
                return null;
            }

            return trimmed;
        }
    }
}
