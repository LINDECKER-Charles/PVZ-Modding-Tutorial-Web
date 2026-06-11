using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    /// <summary>Lectures du forum : détail par slug, listes triées/paginées, compteur de vues.</summary>
    public interface ITopicQueryService
    {
        Task<TopicDetail?> GetBySlug(string slug, int? currentUserId, string? currentRole);

        Task<PagedResult<TopicListItem>> List(TopicQuery query, int? currentUserId);

        Task IncrementView(string slug);
    }
}
