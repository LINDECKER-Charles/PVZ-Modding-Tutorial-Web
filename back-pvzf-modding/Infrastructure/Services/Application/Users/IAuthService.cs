using BoilerplateJWT.API_Layer.Dtos.Users;

namespace BoilerplateJWT.Infrastructure.Services.Application.Users
{
    /// <summary>
    /// Logique applicative d'authentification (login / refresh / logout / register).
    /// Encapsule tout l'accès EF, l'émission de jetons et l'audit. Le controller se
    /// limite à extraire l'entrée HTTP, appeler ce service et poser les cookies.
    /// </summary>
    public interface IAuthService
    {
        Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken ct = default);

        Task<AuthResult> RefreshAsync(string? refreshToken, CancellationToken ct = default);

        /// <summary>
        /// Invalide le refresh token associé au cookie fourni (best-effort) et journalise.
        /// Ne renvoie rien : la suppression des cookies reste à la charge du controller.
        /// </summary>
        Task LogoutAsync(string? refreshToken, CancellationToken ct = default);

        /// <summary>
        /// Crée le compte (auto-login). <paramref name="acceptLanguageHeader"/> sert à
        /// figer la langue préférée à l'inscription.
        /// </summary>
        Task<AuthResult> RegisterAsync(RegisterRequest request, string? acceptLanguageHeader, CancellationToken ct = default);
    }
}
