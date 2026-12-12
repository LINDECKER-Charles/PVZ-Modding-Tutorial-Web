using System.ComponentModel.DataAnnotations;
using BoilerplateJWT.Infrastructure.Services.Security.Password;

namespace BoilerplateJWT.API_Layer.Dtos.Users
{

    public record LoginRequest(
        [Required, EmailAddress, MaxLength(320)] string Email,
        [Required] string Password);

    public record RegisterRequest(
        [Required, EmailAddress, MaxLength(320)] string Email,
        [Required]
        [MinLength(PasswordPolicy.MinLength)]
        [MaxLength(PasswordPolicy.MaxBcryptBytes)]
        string Password,
        [Required, MinLength(3), MaxLength(100)] string Username);

    /// <summary>Jeton de vérification d'e-mail, transmis dans le corps : jamais dans l'URL.</summary>
    public record VerifyEmailRequest([Required, MaxLength(512)] string Token);

    /// <summary>Adresse e-mail transmise dans le corps : jamais dans l'URL (journaux, Referer).</summary>
    public record EmailAddressRequest([Required, MaxLength(320)] string Email);

    public record ResetPasswordRequest(
        [Required] string Token,
        [Required]
        [MinLength(PasswordPolicy.MinLength)]
        [MaxLength(PasswordPolicy.MaxBcryptBytes)]
        string NewPassword);
}
