using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin
{
    /// <summary>
    /// Agrégation en LECTURE SEULE des données sensibles d'un utilisateur pour la modération
    /// (feature 20) : messages privés et médias (forum, tutoriel, message privé, avatar).
    /// <para>
    /// Aucune écriture, aucune table de tracking : tout est requêté sur les tables existantes
    /// (Messages, Topics, Comments, ContentBlocks, Users). Les gardes d'autorisation (rang,
    /// <c>CanActOn</c>) et la journalisation d'audit restent à la charge de l'appelant (controller).
    /// </para>
    /// </summary>
    public interface IAdminModerationService
    {
        /// <summary>
        /// Messages privés ENVOYÉS par <paramref name="userId"/>, du plus récent au plus ancien,
        /// paginés, avec contexte de conversation (interlocuteur). Lecture seule.
        /// </summary>
        Task<PagedResult<AdminUserMessageItem>> GetUserMessages(int userId, int page, int pageSize);

        /// <summary>
        /// Toutes les images uploadées par <paramref name="userId"/>, toutes sources confondues
        /// (forum, tutoriel, message privé, avatar), du plus récent au plus ancien, paginées.
        /// Lecture seule.
        /// </summary>
        Task<PagedResult<AdminUserMediaItem>> GetUserMedia(int userId, int page, int pageSize);
    }
}
