using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Infrastructure.Services.Security.Auth
{
    public interface IRefreshService
    {
        Task<string> RefreshTokenAsync(User user);
        Task InvalidateRefreshTokenAsync(User user);

        /// <summary>
        /// Révoque tous les refresh tokens d'un utilisateur (par id), invalidant ses
        /// sessions au prochain refresh. Utilisé lors du gel de compte (feature 05).
        /// </summary>
        Task RevokeAllForUserAsync(int userId);
    }
    
}