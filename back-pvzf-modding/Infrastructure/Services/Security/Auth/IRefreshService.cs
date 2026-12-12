using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Infrastructure.Services.Security.Auth
{
    public interface IRefreshService
    {
        Task<string> RefreshTokenAsync(User user);
        Task InvalidateRefreshTokenAsync(User user);
    }
    
}