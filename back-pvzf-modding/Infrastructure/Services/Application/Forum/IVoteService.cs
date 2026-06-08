using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    public interface IVoteService
    {
        /// <summary>
        /// Applique un vote (+1/-1) d'un utilisateur sur un topic avec sémantique toggle :
        /// aucun vote -> insertion ; même valeur -> retrait ; valeur opposée -> bascule.
        /// Met à jour le score dénormalisé du topic et son activité. Data = état résultant.
        /// </summary>
        Task<ServiceResult<VoteState>> Cast(int userId, string? userRole, int topicId, short value);
    }
}
