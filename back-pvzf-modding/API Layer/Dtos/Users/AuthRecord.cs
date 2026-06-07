
namespace BoilerplateJWT.API_Layer.Dtos.Users
{

    public record LoginRequest(string Email, string Password);
    public record RegisterRequest(string Email, string Password, string Username);
    public record ResetPasswordRequest(string Token, string NewPassword);
}