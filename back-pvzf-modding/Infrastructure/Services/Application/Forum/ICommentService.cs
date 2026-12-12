using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    public interface ICommentService
    {
        Task<ServiceResult> Create(int actorId, string? actorRole, int topicId, CreateCommentRequest req);

        Task<ServiceResult> Update(int actorId, string? actorRole, int commentId, UpdateCommentRequest req);

        Task<ServiceResult> Delete(int actorId, string? actorRole, int commentId);

        /// <summary>
        /// Commentaires paginés d'un topic ; null si le topic est absent ou invisible pour
        /// l'appelant (brouillon d'un tiers, cf. ContentVisibility).
        /// </summary>
        Task<PagedResult<CommentDto>?> ListForTopic(int topicId, int? currentUserId, string? viewerRole, int limit, int offset, CommentSort sort = CommentSort.Top);
    }
}
