using BoilerplateJWT.API_Layer.Dtos;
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
        private readonly IReportService _reportService;

        public CommentController(ICommentService commentService, IReportService reportService)
        {
            _commentService = commentService;
            _reportService = reportService;
        }

        [HttpGet("/api/topics/{topicId:int}/comments")]
        [RateLimit(120, 1)]
        public async Task<IActionResult> ListForTopic(int topicId, [FromQuery] int limit = 20, [FromQuery] int offset = 0, [FromQuery] CommentSort sort = CommentSort.Top)
        {
            int? currentUserId = User.GetUserIdOrNull();
            string? viewerRole = Roles.RoleOf(User);
            PagedResult<CommentDto>? comments = await _commentService.ListForTopic(topicId, currentUserId, viewerRole, limit, offset, sort);
            return comments == null ? NotFound(new { message = "Topic introuvable." }) : Ok(comments);
        }

        [HttpPost("/api/topics/{topicId:int}/comments")]
        [Authorize]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Create(int topicId, [FromBody] CreateCommentRequest req)
        {
            int actorId = User.GetUserId();
            string? actorRole = Roles.RoleOf(User);

            var result = await _commentService.Create(actorId, actorRole, topicId, req);
            return this.ToHttpResult(result);
        }

        [HttpPatch("/api/comments/{id:int}")]
        [Authorize]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateCommentRequest req)
        {
            int actorId = User.GetUserId();
            string? actorRole = Roles.RoleOf(User);

            var result = await _commentService.Update(actorId, actorRole, id, req);
            return this.ToHttpResult(result);
        }

        [HttpDelete("/api/comments/{id:int}")]
        [Authorize]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Delete(int id)
        {
            int actorId = User.GetUserId();
            string? actorRole = Roles.RoleOf(User);

            var result = await _commentService.Delete(actorId, actorRole, id);
            return this.ToHttpResult(result);
        }

        [HttpPost("/api/comments/{id:int}/report")]
        [Authorize]
        [RateLimit(5, 1)]
        public async Task<IActionResult> Report(int id, [FromBody] ReportRequest req)
        {
            ServiceResult result = await _reportService.ReportComment(
                User.GetUserId(), Roles.RoleOf(User), id, req.Reason);
            return result.Success ? Ok(result) : BadRequest(result);
        }
    }
}
