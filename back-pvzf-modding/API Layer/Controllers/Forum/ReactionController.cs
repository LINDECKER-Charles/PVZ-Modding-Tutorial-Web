using System.Security.Claims;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Forum
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    [RateLimit(60, 1)]
    public class ReactionController : ControllerBase
    {
        private readonly IReactionService _reactionService;

        public ReactionController(IReactionService reactionService)
        {
            _reactionService = reactionService;
        }

        [HttpPost]
        public async Task<IActionResult> Toggle([FromBody] ToggleReactionRequest req)
        {
            int userId = GetCurrentUserId();
            string? role = Roles.RoleOf(User);

            var result = await _reactionService.Toggle(userId, role, req);

            return result.Success ? Ok(result) : BadRequest(result);
        }

        private int GetCurrentUserId()
        {
            string? userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
                throw new UnauthorizedAccessException("Utilisateur non authentifié.");

            return int.Parse(userId);
        }
    }
}
