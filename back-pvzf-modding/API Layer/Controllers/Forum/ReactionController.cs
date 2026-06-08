using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Forum
{
    [ApiController]
    [Route("api/reactions")]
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
            int userId = User.GetUserId();
            string? role = Roles.RoleOf(User);

            var result = await _reactionService.Toggle(userId, role, req);

            return result.Success ? Ok(result) : BadRequest(result);
        }
    }
}
