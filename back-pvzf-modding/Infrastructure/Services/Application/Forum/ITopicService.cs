using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    public interface ITopicService
    {
        /// <summary>Crée un topic. Data = slug généré.</summary>
        Task<ServiceResult<string>> Create(int actorId, string? actorRole, CreateTopicRequest req);

        Task<ServiceResult> Update(int actorId, string? actorRole, int topicId, UpdateTopicRequest req);

        Task<ServiceResult> Delete(int actorId, string? actorRole, int topicId);

        Task<TopicDetail?> GetBySlug(string slug, int? currentUserId, string? currentRole);

        Task<PagedResult<TopicListItem>> List(TopicQuery query, int? currentUserId);

        Task<ServiceResult> Publish(int actorId, int topicId);

        Task<ServiceResult> Pin(int topicId, bool pinned);

        Task<ServiceResult> Lock(int topicId, bool locked);

        Task<ServiceResult> AcceptAnswer(int actorId, string? actorRole, int topicId, int commentId);

        Task IncrementView(string slug);

        /// <summary>
        /// Bascule l'état « enregistré » (bookmark) du sujet pour l'appelant.
        /// Data = nouvel état (<c>IsSaved</c>) après application.
        /// </summary>
        Task<ServiceResult<BookmarkState>> ToggleBookmark(int actorId, string? actorRole, int topicId);

        /// <summary>
        /// Rattache le topic <paramref name="topicId"/> au groupe de traduction du topic cible
        /// (créé si besoin). Refuse deux topics de même langue. MODDER+ ou auteur.
        /// </summary>
        Task<ServiceResult> LinkTranslation(int actorId, string? actorRole, int topicId, string targetSlug);
    }
}
