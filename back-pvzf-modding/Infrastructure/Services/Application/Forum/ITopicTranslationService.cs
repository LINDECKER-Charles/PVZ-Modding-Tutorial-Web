using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    /// <summary>Liaison et lecture des traductions d'un topic (groupes de traduction).</summary>
    public interface ITopicTranslationService
    {
        /// <summary>
        /// Rattache le topic <paramref name="topicId"/> au groupe de traduction du topic cible
        /// (créé si besoin). Refuse deux topics de même langue. MODDER+ ou auteur.
        /// </summary>
        Task<ServiceResult> LinkTranslation(int actorId, string? actorRole, int topicId, string targetSlug);

        /// <summary>
        /// Autres topics PUBLIÉS partageant le même groupe de traduction non-null, soi-même exclu.
        /// Groupe null -> liste vide.
        /// </summary>
        Task<IReadOnlyList<TopicTranslationLink>> GetTopicTranslations(Guid? groupId, int selfId);
    }
}
