using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin
{
    public interface IAdminContentService
    {
        /// <summary>
        /// Flux chronologique fusionné (topics + commentaires) d'un utilisateur, du plus
        /// récent au plus ancien, paginé. Inclut les contenus soft-deletés (vue modération).
        /// </summary>
        Task<PagedResult<AdminUserContentItem>> GetUserContent(int userId, int page, int pageSize);

        /// <summary>
        /// Soft-delete d'un contenu (topic ou commentaire). Retourne false si introuvable.
        /// </summary>
        Task<bool> SoftDelete(AdminContentType type, int id);

        /// <summary>
        /// File de modération ADMIN : brouillons à relire (rédigés par d'autres que
        /// <paramref name="actorId"/>) et brouillons d'équipe (tous), mini-cours + topics.
        /// </summary>
        Task<AdminModerationDashboard> GetModerationDashboard(int actorId);
    }
}
