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

    public record ResetPasswordRequest(
        [Required] string Token,
        [Required]
        [MinLength(PasswordPolicy.MinLength)]
        [MaxLength(PasswordPolicy.MaxBcryptBytes)]
        string NewPassword);
}
