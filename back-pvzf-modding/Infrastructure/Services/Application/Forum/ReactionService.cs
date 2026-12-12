using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    public class ReactionService : IReactionService
    {
        private readonly AppDbContext _context;

        public ReactionService(AppDbContext context)
        {
            _context = context;
        }

        /// <summary>Réaction de type vote (up/down), traitée exclusivement sur un commentaire.</summary>
        private static bool IsVote(ReactionType type) =>
            type is ReactionType.ThumbsUp or ReactionType.ThumbsDown;

        public async Task<ServiceResult> Toggle(int userId, string? userRole, ToggleReactionRequest req)
        {
            if (userRole == Roles.Banned)
                return ServiceResult.Fail("Action non autorisée.");

            // Cible (ou topic parent d'un commentaire) brouillon d'un tiers : introuvable.
            IQueryable<Topic> visibleTopics = _context.Topics
                .Where(ContentVisibility.Topics(ContentViewer.Of(userId, userRole)));
            bool targetExists = req.Target switch
            {
                ReactionTarget.Topic => await visibleTopics.AnyAsync(t => t.Id == req.TargetId),
                ReactionTarget.Comment => await _context.Comments.AnyAsync(c =>
                    c.Id == req.TargetId && visibleTopics.Any(t => t.Id == c.TopicId)),
                _ => false
            };

            if (!targetExists)
                return ServiceResult.NotFound("Cible introuvable.");

            Reaction? existing = await _context.Reactions.FirstOrDefaultAsync(r =>
                r.UserId == userId &&
                r.Type == req.Type &&
                (req.Target == ReactionTarget.Topic
                    ? r.TopicId == req.TargetId
                    : r.CommentId == req.TargetId));

            if (existing != null)
            {
                _context.Reactions.Remove(existing);
                await _context.SaveChangesAsync();
                return ServiceResult.Ok("Réaction retirée.");
            }

            // Vote up/down mutuellement exclusif sur un commentaire (PP-F2) :
            // poser l'un retire l'autre. Le re-clic sur le même type est déjà
            // géré ci-dessus (toggle off). N'affecte que ThumbsUp/ThumbsDown sur
            // une cible commentaire ; les autres réactions ("emoji") cumulent.
            if (req.Target == ReactionTarget.Comment && IsVote(req.Type))
            {
                ReactionType opposite = req.Type == ReactionType.ThumbsUp
                    ? ReactionType.ThumbsDown
                    : ReactionType.ThumbsUp;

                Reaction? oppositeVote = await _context.Reactions.FirstOrDefaultAsync(r =>
                    r.UserId == userId && r.CommentId == req.TargetId && r.Type == opposite);

                if (oppositeVote != null)
                    _context.Reactions.Remove(oppositeVote);
            }

            DateTime now = DateTime.UtcNow;
            Reaction reaction = new Reaction
            {
                UserId = userId,
                Type = req.Type,
                TopicId = req.Target == ReactionTarget.Topic ? req.TargetId : null,
                CommentId = req.Target == ReactionTarget.Comment ? req.TargetId : null,
                CreatedAt = now
            };

            _context.Reactions.Add(reaction);
            await _context.SaveChangesAsync();

            // Bump de l'activité du topic uniquement à l'ajout. Cible commentaire : on remonte
            // au topic parent via son TopicId. ExecuteUpdate = un seul UPDATE ciblé, sans charger
            // l'entité ni interférer avec le tracking de la réaction déjà persistée.
            await BumpTopicActivity(req.Target, req.TargetId, now);

            return ServiceResult.Ok("Réaction ajoutée.");
        }

        private async Task BumpTopicActivity(ReactionTarget target, int targetId, DateTime at)
        {
            IQueryable<Topic> topics = target == ReactionTarget.Topic
                ? _context.Topics.Where(t => t.Id == targetId)
                : _context.Topics.Where(t => t.Comments.Any(c => c.Id == targetId));

            await topics.ExecuteUpdateAsync(s => s.SetProperty(t => t.LastActivityAt, at));
        }

        public async Task<List<ReactionSummary>> SummaryFor(ReactionTarget target, int targetId, int? currentUserId)
        {
            IQueryable<Reaction> query = target == ReactionTarget.Topic
                ? _context.Reactions.Where(r => r.TopicId == targetId)
                : _context.Reactions.Where(r => r.CommentId == targetId);

            return await query
                .GroupBy(r => r.Type)
                .Select(g => new ReactionSummary(
                    g.Key,
                    g.Count(),
                    currentUserId.HasValue && g.Any(r => r.UserId == currentUserId.Value)))
                .ToListAsync();
        }
    }
}
