using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Support;
using BoilerplateJWT.Domain.Entities.Support;

namespace BoilerplateJWT.Infrastructure.Services.Application.Support
{
    public interface IContactService
    {
        /// <summary>
        /// Valide et persiste une demande de contact, puis tente la notification email
        /// aux admins (best-effort : un échec d'envoi ne fait pas échouer la soumission).
        /// </summary>
        Task<ServiceResult> SubmitAsync(CreateContactRequest request, int? userId);

        /// <summary>Liste paginée des demandes (filtres type/statut optionnels), vue admin.</summary>
        Task<PagedResult<ContactRequestItem>> GetRequestsAsync(
            int page, int pageSize, ContactRequestType? type, ContactRequestStatus? status);

        /// <summary>Change le statut d'une demande (marquer traité / rouvrir), audité.</summary>
        Task<ServiceResult> SetStatusAsync(int adminId, int requestId, ContactRequestStatus status);
    }
}
