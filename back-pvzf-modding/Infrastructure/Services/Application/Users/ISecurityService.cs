using BoilerplateJWT.API_Layer.Dtos.Users;

namespace BoilerplateJWT.Infrastructure.Services.Application.Users
{
    /// <summary>
    /// Flux de sécurité hors authentification directe : envoi du lien de réinitialisation,
    /// réinitialisation effective du mot de passe et vérification de disponibilité d'email.
    /// </summary>
    public interface ISecurityService
    {
        /// <summary>
        /// Programme (en tâche de fond) l'envoi d'un email de réinitialisation si un compte
        /// existe pour l'email fourni. Ne révèle jamais l'existence du compte à l'appelant.
        /// </summary>
        Task RequestPasswordResetAsync(string? email, CancellationToken ct = default);

        /// <summary>
        /// Réinitialise le mot de passe à partir d'un token. Invalide les sessions actives.
        /// </summary>
        Task<PasswordResetResult> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default);

        /// <summary>
        /// Indique si un compte existe déjà pour l'email fourni (réservé à l'utilisateur authentifié).
        /// </summary>
        Task<bool> IsEmailTakenAsync(string? email, CancellationToken ct = default);
    }

    public sealed record PasswordResetResult(bool Succeeded, string Message)
    {
        public static PasswordResetResult Ok(string message) => new(true, message);
        public static PasswordResetResult Fail(string message) => new(false, message);
    }
}
