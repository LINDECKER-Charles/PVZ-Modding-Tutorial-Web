using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    public interface IReactionService
    {
        Task<ServiceResult> Toggle(int userId, string? userRole, ToggleReactionRequest req);

        Task<List<ReactionSummary>> SummaryFor(ReactionTarget target, int targetId, int? currentUserId);
    }
}
