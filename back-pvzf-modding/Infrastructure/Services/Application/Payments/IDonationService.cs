using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Payments;

namespace BoilerplateJWT.Infrastructure.Services.Application.Payments
{
    /// <summary>
    /// Lectures applicatives liées aux dons d'un utilisateur (historique paginé,
    /// statut de soutien). Sépare l'accès données EF des controllers.
    /// </summary>
    public interface IDonationService
    {
        /// <summary>
        /// Historique paginé des dons de l'utilisateur, du plus récent au plus ancien.
        /// </summary>
        Task<PagedResult<DonationSummary>> GetMyDonationsAsync(
            int userId, int limit, int offset, CancellationToken ct = default);

        /// <summary>
        /// Statut de soutien de l'utilisateur (calcul de durée inclus). <c>null</c>
        /// si l'utilisateur est introuvable.
        /// </summary>
        Task<SupporterStatusResponse?> GetSupporterStatusAsync(int userId, CancellationToken ct = default);
    }
}
