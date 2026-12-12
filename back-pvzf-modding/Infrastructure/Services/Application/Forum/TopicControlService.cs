using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Notification;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    public class TopicControlService : ITopicControlService
    {
        private readonly AppDbContext _context;
        private readonly INotificationService _notificationService;
        private readonly IAuditLogger _auditLogger;

        public TopicControlService(
            AppDbContext context,
            INotificationService notificationService,
            IAuditLogger auditLogger)
        {
            _context = context;
            _notificationService = notificationService;
            _auditLogger = auditLogger;
        }

        public async Task<ServiceResult> Publish(int actorId, int topicId)
        {
            // Publication réservée à l'auteur : le brouillon d'un tiers est introuvable (même pour
            // un ADMIN, qui n'a pas à publier à la place de l'auteur).
            Topic? topic = await _context.Topics
                .Where(ContentVisibility.Topics(ContentViewer.Of(actorId, null)))
                .FirstOrDefaultAsync(t => t.Id == topicId);
            if (topic == null)
                return ServiceResult.NotFound("Topic introuvable.");

            if (topic.AuthorId != actorId)
                return ServiceResult.Fail("Action non autorisée.");

            if (topic.Status == TopicStatus.Published)
                return ServiceResult.Fail("Topic déjà publié.");

            topic.Status = TopicStatus.Published;
            topic.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("TOPIC_PUBLISHED", actorId, $"Topic #{topic.Id} '{topic.Slug}' publié.");

            return ServiceResult.Ok("Topic publié.");
        }

        public async Task<ServiceResult> Pin(int topicId, bool pinned)
        {
            Topic? topic = await _context.Topics.FirstOrDefaultAsync(t => t.Id == topicId);
            if (topic == null)
                return ServiceResult.Fail("Topic introuvable.");

            topic.IsPinned = pinned;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("TOPIC_PINNED", null,
                $"Topic #{topic.Id} '{topic.Slug}' {(pinned ? "épinglé" : "désépinglé")}.");

            return ServiceResult.Ok(pinned ? "Topic épinglé." : "Topic désépinglé.");
        }

        public async Task<ServiceResult> Lock(int topicId, bool locked)
        {
            Topic? topic = await _context.Topics.FirstOrDefaultAsync(t => t.Id == topicId);
            if (topic == null)
                return ServiceResult.Fail("Topic introuvable.");

            topic.IsLocked = locked;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("TOPIC_LOCKED", null,
                $"Topic #{topic.Id} '{topic.Slug}' {(locked ? "verrouillé" : "déverrouillé")}.");

            return ServiceResult.Ok(locked ? "Topic verrouillé." : "Topic déverrouillé.");
        }

        public async Task<ServiceResult> AcceptAnswer(int actorId, string? actorRole, int topicId, int commentId)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult.Fail("Action non autorisée.");

            Topic? topic = await _context.Topics
                .Where(ContentVisibility.Topics(ContentViewer.Of(actorId, actorRole)))
                .FirstOrDefaultAsync(t => t.Id == topicId);
            if (topic == null)
                return ServiceResult.NotFound("Topic introuvable.");

            Comment? comment = await _context.Comments.FirstOrDefaultAsync(c => c.Id == commentId);
            if (comment == null)
                return ServiceResult.Fail("Commentaire introuvable.");

            if (comment.TopicId != topicId)
                return ServiceResult.Fail("Le commentaire n'appartient pas à ce topic.");

            bool isOwner = topic.AuthorId == actorId;
            if (!isOwner && Roles.Rank(actorRole) < Roles.Rank(Roles.Moddeur))
                return ServiceResult.Fail("Action non autorisée.");

            topic.AcceptedAnswerId = commentId;
            topic.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            if (comment.AuthorId != actorId)
                await _notificationService.CreateAsync(
                    comment.AuthorId,
                    "answer_accepted",
                    "Votre réponse a été acceptée",
                    NotificationLinks.Comment(topic.Slug, comment.Id));

            await _auditLogger.LogAsync("ANSWER_ACCEPTED", actorId,
                $"Commentaire #{commentId} accepté comme solution du topic #{topicId} '{topic.Slug}'.");

            return ServiceResult.Ok("Réponse acceptée.");
        }

        public async Task<ServiceResult<BookmarkState>> ToggleBookmark(int actorId, string? actorRole, int topicId)
        {
            if (actorRole == Roles.Banned)
                return ServiceResult<BookmarkState>.Fail("Action non autorisée.");

            // Le sujet doit exister et être lisible publiquement (pas de favori sur un contenu retiré).
            bool topicExists = await _context.Topics
                .Where(ContentVisibility.Topics(ContentViewer.Anonymous))
                .AnyAsync(t => t.Id == topicId && !t.IsDeleted);
            if (!topicExists)
                return ServiceResult<BookmarkState>.NotFound("Topic introuvable.");

            TopicBookmark? existing = await _context.TopicBookmarks
                .FirstOrDefaultAsync(b => b.TopicId == topicId && b.UserId == actorId);

            bool isSaved;
            if (existing != null)
            {
                _context.TopicBookmarks.Remove(existing);
                isSaved = false;
            }
            else
            {
                _context.TopicBookmarks.Add(new TopicBookmark
                {
                    UserId = actorId,
                    TopicId = topicId,
                    CreatedAt = DateTime.UtcNow
                });
                isSaved = true;
            }

            await _context.SaveChangesAsync();

            return ServiceResult<BookmarkState>.Ok(
                isSaved ? "Sujet enregistré." : "Sujet retiré.",
                new BookmarkState(isSaved));
        }
    }
}
