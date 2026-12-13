using System.ComponentModel.DataAnnotations;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using BoilerplateJWT.Infrastructure.Services.Security.Password;

namespace BoilerplateJWT.API_Layer.Dtos.Users
{
    // Mises à jour partielles : tous les champs sont optionnels. Les validateurs de
    // format/longueur ne se déclenchent que sur les valeurs non nulles fournies.
    /// <param name="CurrentPassword">Exigé pour changer l'e-mail ou le mot de passe.</param>
    public record UpdateUserRequest(
        [MinLength(3), MaxLength(100)] string? Username,
        [MinLength(PasswordPolicy.MinLength), MaxLength(PasswordPolicy.MaxBcryptBytes)] string? Password,
        [EmailAddress, MaxLength(320)] string? Email,
        [MaxLength(PasswordPolicy.MaxBcryptBytes)] string? CurrentPassword = null);

    public record UpdateUserAdminRequest(
        [MinLength(3), MaxLength(100)] string? Username,
        [MinLength(PasswordPolicy.MinLength), MaxLength(PasswordPolicy.MaxBcryptBytes)] string? Password,
        [EmailAddress, MaxLength(320)] string? Email);

    public record UpdateUserRoleRequest([Required] string Role);
    public record UsersInfo(
        int Id,
        string Email,
        string? Username,
        string Role,
        bool IsVerified,
        DateTime CreatedAt
    );

    /// <param name="SearchEmail">
    /// Faux : la recherche ne porte que sur le pseudo (appelants qui ne doivent pas pouvoir
    /// tester l'existence d'une adresse e-mail, ex. serveur MCP).
    /// </param>
    public record AdminUsersQuery(
        int Limit,
        int Offset,
        string? Search,
        string? Role,
        bool? Verified,
        bool SearchEmail = true
    );

    public record UpdateSlugRequest([Required, MinLength(3), MaxLength(30)] string Slug);
    public record UpdateVisibilityRequest(bool IsPublic);
    public record UpdateLanguageRequest([Required, MaxLength(30)] string Language);

    // Role est SANITISÉ avant exposition (cf. Roles.PublicRole) : seul MODDER est révélé
    // publiquement, ADMIN/SUPER_ADMIN/BANNED sont masqués en USER pour ne pas divulguer
    // la hiérarchie privilégiée sur un profil public.
    public record PublicProfileResponse(
        string Slug,
        string? Username,
        string? PdpPath,
        DateTime CreatedAt,
        DateTime? SupporterSince,
        int Reputation,
        string Role
    )
    {
        /// <summary>Photo de profil uploadée : sinon le front n'appelle pas l'endpoint d'avatar (404).</summary>
        public bool HasAvatar => UserUploadPaths.IsUploadedAvatar(PdpPath);
    }

    public record UserPreview(
        int Id,
        string Slug,
        string? Username,
        string? PdpPath,
        string Role,
        DateTime? SupporterSince
    )
    {
        /// <summary>Photo de profil uploadée : sinon le front n'appelle pas l'endpoint d'avatar (404).</summary>
        public bool HasAvatar => UserUploadPaths.IsUploadedAvatar(PdpPath);
    }

    public record FriendRequestDto(
        int RequestSenderId,
        int RequestGetterId,
        DateTime CreatedAt,
        bool? IsAccepted,
        UserPreview? RequestSender,
        UserPreview? RequestGetter
    );
}
