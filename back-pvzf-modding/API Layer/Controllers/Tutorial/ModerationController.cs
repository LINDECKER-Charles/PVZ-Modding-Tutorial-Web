using System.Security.Claims;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Tutorial
{
    [ApiController]
    [Route("api/moderation")]
    [Authorize(Roles = Roles.ModderPolicy)]
    public class ModerationController : ControllerBase
    {
        private readonly IModerationService _moderationService;

        public ModerationController(IModerationService moderationService)
        {
            _moderationService = moderationService;
        }

        [HttpGet("dashboard")]
        [RateLimit(60, 1)]
        public async Task<IActionResult> Dashboard()
        {
            var dashboard = await _moderationService.GetDashboard(GetUserId(), Roles.RoleOf(User));
            return Ok(dashboard);
        }

        private int GetUserId()
        {
            string? raw = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(raw, out int id))
                throw new UnauthorizedAccessException("Utilisateur non authentifié.");
            return id;
        }
    }
}
