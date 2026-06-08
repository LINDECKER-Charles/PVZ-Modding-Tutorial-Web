using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Infrastructure.Services.Application.Users
{
    /// <summary>
    /// Logique applicative du compte de l'utilisateur courant (profil, slug, visibilité,
    /// langue, photo de profil, vérification d'email). Le controller ne fait qu'extraire
    /// l'identité (slug claim), appeler ce service et mapper en réponse HTTP / fichier.
    /// </summary>
    public interface IUserAccountService
    {
        Task<User?> GetBySlugAsync(string? slug, CancellationToken ct = default);

        Task<UpdateProfileResult> UpdateProfileAsync(string? slug, UpdateUserRequest request, CancellationToken ct = default);

        Task<bool> DeleteAsync(string? slug, CancellationToken ct = default);

        Task<UpdateSlugResult> UpdateSlugAsync(string? slug, UpdateSlugRequest request, CancellationToken ct = default);

        Task<UpdateVisibilityResult> UpdateVisibilityAsync(string? slug, bool isPublic, CancellationToken ct = default);

        Task<UpdateLanguageResult> UpdateLanguageAsync(string? slug, string? language, CancellationToken ct = default);

        Task<PublicProfileResponse?> GetPublicProfileAsync(string slug, CancellationToken ct = default);

        /// <summary>Renvoie l'utilisateur public par slug, ou null si introuvable/privé.</summary>
        Task<User?> GetPublicUserAsync(string slug, CancellationToken ct = default);

        /// <summary>Persiste le nouveau chemin de photo de profil. Retourne false si l'utilisateur est introuvable.</summary>
        Task<bool> UpdatePdpPathAsync(string? slug, string filePath, CancellationToken ct = default);

        Task<SendVerificationResult> SendVerificationEmailAsync(string? slug, CancellationToken ct = default);

        Task<VerifyEmailResult> VerifyEmailAsync(string? token, CancellationToken ct = default);
    }

    public sealed record UpdateProfileResult(
        UpdateProfileStatus Status,
        bool PasswordChanged,
        int UserId,
        string Email,
        string? PolicyError)
    {
        public static UpdateProfileResult InvalidPassword(string error) => new(UpdateProfileStatus.InvalidPassword, false, 0, string.Empty, error);
        public static UpdateProfileResult NotFound() => new(UpdateProfileStatus.NotFound, false, 0, string.Empty, null);
        public static UpdateProfileResult EmailConflict() => new(UpdateProfileStatus.EmailConflict, false, 0, string.Empty, null);
        public static UpdateProfileResult Updated(bool passwordChanged, int userId, string email) => new(UpdateProfileStatus.Ok, passwordChanged, userId, email, null);
    }

    public enum UpdateProfileStatus { InvalidPassword, NotFound, EmailConflict, Ok }

    public sealed record UpdateSlugResult(UpdateSlugStatus Status, string? Slug, string? Message, DateTime? NextAllowedAt)
    {
        public static UpdateSlugResult NotFound() => new(UpdateSlugStatus.NotFound, null, null, null);
        public static UpdateSlugResult BadRequest(string message) => new(UpdateSlugStatus.BadRequest, null, message, null);
        public static UpdateSlugResult Cooldown(string message, DateTime nextAllowedAt) => new(UpdateSlugStatus.Cooldown, null, message, nextAllowedAt);
        public static UpdateSlugResult Conflict(string message) => new(UpdateSlugStatus.Conflict, null, message, null);
        public static UpdateSlugResult Ok(string slug) => new(UpdateSlugStatus.Ok, slug, null, null);
    }

    public enum UpdateSlugStatus { NotFound, BadRequest, Cooldown, Conflict, Ok }

    public sealed record UpdateVisibilityResult(bool Found, bool IsPublic)
    {
        public static UpdateVisibilityResult NotFound() => new(false, false);
        public static UpdateVisibilityResult Updated(bool isPublic) => new(true, isPublic);
    }

    public sealed record UpdateLanguageResult(bool Found, bool Unsupported, string? Language)
    {
        public static UpdateLanguageResult NotSupported() => new(false, true, null);
        public static UpdateLanguageResult NotFound() => new(false, false, null);
        public static UpdateLanguageResult Updated(string language) => new(true, false, language);
    }

    public sealed record SendVerificationResult(SendVerificationStatus Status)
    {
        public static SendVerificationResult NotFound() => new(SendVerificationStatus.NotFound);
        public static SendVerificationResult AlreadyVerified() => new(SendVerificationStatus.AlreadyVerified);
        public static SendVerificationResult Queued() => new(SendVerificationStatus.Queued);
    }

    public enum SendVerificationStatus { NotFound, AlreadyVerified, Queued }

    public sealed record VerifyEmailResult(VerifyEmailStatus Status)
    {
        public static VerifyEmailResult Invalid() => new(VerifyEmailStatus.Invalid);
        public static VerifyEmailResult Expired() => new(VerifyEmailStatus.Expired);
        public static VerifyEmailResult UserMissing() => new(VerifyEmailStatus.UserMissing);
        public static VerifyEmailResult Ok() => new(VerifyEmailStatus.Ok);
    }

    public enum VerifyEmailStatus { Invalid, Expired, UserMissing, Ok }
}
