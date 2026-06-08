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
    public class CommentController : ControllerBase
    {
        private readonly ICommentService _commentService;

        public CommentController(ICommentService commentService)
        {
            _commentService = commentService;
        }

        [HttpGet("/api/topics/{topicId:int}/comments")]
        [RateLimit(120, 1)]
        public async Task<IActionResult> ListForTopic(int topicId)
        {
            int? currentUserId = TryGetCurrentUserId();
            List<CommentDto> comments = await _commentService.ListForTopic(topicId, currentUserId);
            return Ok(comments);
        }

        [HttpPost("/api/topics/{topicId:int}/comments")]
        [Authorize]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Create(int topicId, [FromBody] CreateCommentRequest req)
        {
            int actorId = GetCurrentUserId();
            string? actorRole = Roles.RoleOf(User);

            var result = await _commentService.Create(actorId, actorRole, topicId, req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPatch("/api/comments/{id:int}")]
        [Authorize]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateCommentRequest req)
        {
            int actorId = GetCurrentUserId();

            var result = await _commentService.Update(actorId, id, req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpDelete("/api/comments/{id:int}")]
        [Authorize]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Delete(int id)
        {
            int actorId = GetCurrentUserId();
            string? actorRole = Roles.RoleOf(User);

            var result = await _commentService.Delete(actorId, actorRole, id);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        private int GetCurrentUserId()
        {
            string? userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
                throw new UnauthorizedAccessException("Utilisateur non authentifié.");

            return int.Parse(userId);
        }

        private int? TryGetCurrentUserId()
        {
            string? userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
                return null;

            return int.TryParse(userId, out int id) ? id : null;
        }
    }
}
