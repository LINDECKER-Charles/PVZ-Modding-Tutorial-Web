using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    /// <summary>
    /// Actions de cycle de vie et de modération d'un topic : publication, épinglage,
    /// verrouillage, acceptation de réponse et bookmark.
    /// </summary>
    public interface ITopicControlService
    {
        Task<ServiceResult> Publish(int actorId, int topicId);

        Task<ServiceResult> Pin(int topicId, bool pinned);

        Task<ServiceResult> Lock(int topicId, bool locked);

        Task<ServiceResult> AcceptAnswer(int actorId, string? actorRole, int topicId, int commentId);

        /// <summary>
        /// Bascule l'état « enregistré » (bookmark) du sujet pour l'appelant.
        /// Data = nouvel état (<c>IsSaved</c>) après application.
        /// </summary>
        Task<ServiceResult<BookmarkState>> ToggleBookmark(int actorId, string? actorRole, int topicId);
    }
}
