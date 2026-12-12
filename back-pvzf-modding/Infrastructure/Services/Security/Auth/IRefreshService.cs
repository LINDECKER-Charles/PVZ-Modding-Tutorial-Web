using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Infrastructure.Services.Security.Auth
{
    public interface IRefreshService
    {
        /// <summary>Ouvre une session (connexion, inscription) : nouvelle échéance absolue.</summary>
        Task<string> StartSessionAsync(User user);

        /// <summary>Rotation du refresh token : la session garde son échéance absolue.</summary>
        Task<string> RotateAsync(User user);

        Task InvalidateRefreshTokenAsync(User user);
    }
}