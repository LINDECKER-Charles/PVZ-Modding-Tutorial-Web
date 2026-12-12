using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Users
{
    [ApiController]
    [Route("api/[controller]")]
    public class SecurityController : ControllerBase
    {
        private readonly ISecurityService _securityService;

        public SecurityController(ISecurityService securityService)
        {
            _securityService = securityService;
        }

        [RateLimit(3, 60)]
        [HttpPost("send-reset-password")]
        public async Task<IActionResult> ResendPassword([FromBody] EmailAddressRequest request)
        {
            // Réponse constante : le statut d'existence d'un compte ne doit pas fuiter
            // via ce endpoint. Si l'utilisateur n'existe pas, on renvoie quand même 200
            // sans rien faire en arrière-plan.
            await _securityService.RequestPasswordResetAsync(request.Email);
            return Ok(new { message = "Si un compte existe pour cet email, un lien de réinitialisation lui a été envoyé." });
        }

        [RateLimit(5, 1)]
        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
        {
            PasswordResetResult result = await _securityService.ResetPasswordAsync(request);
            if (!result.Succeeded)
                return BadRequest(new { message = result.Message });

            return Ok(new { message = result.Message });
        }

        // Réservé à l'utilisateur authentifié (page "changer d'email").
        // Exposer cet endpoint en anonyme revient à offrir un oracle
        // d'énumération de comptes.
        [Authorize]
        [RateLimit(20, 60)]
        [HttpPost("email-availability")]
        public async Task<IActionResult> CheckEmailAvailability([FromBody] EmailAddressRequest request)
        {
            bool emailExists = await _securityService.IsEmailTakenAsync(request.Email);
            return Ok(emailExists);
        }
    }
}
