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

        public async Task<ServiceResult> Toggle(int userId, string? userRole, ToggleReactionRequest req)
        {
            if (userRole == Roles.Banned)
                return ServiceResult.Fail("Action non autorisée.");

            bool targetExists = req.Target switch
            {
                ReactionTarget.Topic => await _context.Topics.AnyAsync(t => t.Id == req.TargetId),
                ReactionTarget.Comment => await _context.Comments.AnyAsync(c => c.Id == req.TargetId),
                _ => false
            };

            if (!targetExists)
                return ServiceResult.Fail("Cible introuvable.");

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

            Reaction reaction = new Reaction
            {
                UserId = userId,
                Type = req.Type,
                TopicId = req.Target == ReactionTarget.Topic ? req.TargetId : null,
                CommentId = req.Target == ReactionTarget.Comment ? req.TargetId : null,
                CreatedAt = DateTime.UtcNow
            };

            _context.Reactions.Add(reaction);
            await _context.SaveChangesAsync();
            return ServiceResult.Ok("Réaction ajoutée.");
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
