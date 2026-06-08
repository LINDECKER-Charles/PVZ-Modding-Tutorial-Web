using BoilerplateJWT.API_Layer.Dtos.Tutorial;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    public interface IModerationService
    {
        /// <summary>
        /// Tableau de bord MODDER+. <c>myDrafts</c> = brouillons de l'appelant ;
        /// <c>needsReview</c> = brouillons d'autres auteurs (ADMIN+ uniquement, vide pour MODDER) ;
        /// <c>recentlyUpdated</c> = contenus publiés mis à jour dans les 30 derniers jours.
        /// </summary>
        Task<ModerationDashboard> GetDashboard(int actorId, string? actorRole);
    }
}
