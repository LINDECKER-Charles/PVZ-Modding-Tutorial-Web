using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    public class VoteService : IVoteService
    {
        private readonly AppDbContext _context;

        public VoteService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<ServiceResult<VoteState>> Cast(int userId, string? userRole, int topicId, short value)
        {
            if (userRole == Roles.Banned)
                return ServiceResult<VoteState>.Fail("Action non autorisée.");

            if (value != 1 && value != -1)
                return ServiceResult<VoteState>.Fail("Valeur de vote invalide.");

            Topic? topic = await _context.Topics.FirstOrDefaultAsync(t => t.Id == topicId && !t.IsDeleted);
            if (topic == null)
                return ServiceResult<VoteState>.Fail("Topic introuvable.");

            Vote? existing = await _context.Votes
                .FirstOrDefaultAsync(v => v.UserId == userId && v.TopicId == topicId);

            int? myVote;

            if (existing == null)
            {
                _context.Votes.Add(new Vote
                {
                    UserId = userId,
                    TopicId = topicId,
                    Value = value,
                    CreatedAt = DateTime.UtcNow
                });
                topic.Score += value;
                myVote = value;
            }
            else if (existing.Value == value)
            {
                // Même valeur : on retire le vote (clear).
                _context.Votes.Remove(existing);
                topic.Score -= value;
                myVote = null;
            }
            else
            {
                // Valeur opposée : bascule. Le delta sur le score est 2 * nouvelle valeur.
                topic.Score += 2 * value;
                existing.Value = value;
                myVote = value;
            }

            topic.LastActivityAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return ServiceResult<VoteState>.Ok("Vote pris en compte.", new VoteState(topic.Score, myVote));
        }
    }
}
