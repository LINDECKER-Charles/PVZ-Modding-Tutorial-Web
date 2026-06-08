using System.Security.Claims;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Tutorial
{
    [ApiController]
    [Route("api/tutorial")]
    [Authorize]
    public class ProgressController : ControllerBase
    {
        private readonly IProgressService _progressService;

        public ProgressController(IProgressService progressService)
        {
            _progressService = progressService;
        }

        [HttpGet("progress")]
        [RateLimit(120, 1)]
        public async Task<IActionResult> GetForUser([FromQuery] string? moduleSlug = null)
        {
            IReadOnlyList<LessonProgressItem> items =
                await _progressService.GetForUser(GetUserId(), moduleSlug);
            return Ok(items);
        }

        [HttpPost("lessons/{lessonId}/progress")]
        [RateLimit(60, 1)]
        public async Task<IActionResult> Set(int lessonId, [FromBody] SetLessonProgressRequest req)
        {
            var result = await _progressService.Set(GetUserId(), lessonId, req.State);
            return result.Success ? Ok(result) : NotFound(result);
        }

        [HttpPost("lessons/{lessonId}/complete")]
        [RateLimit(60, 1)]
        public async Task<IActionResult> Complete(int lessonId)
        {
            var result = await _progressService.Set(GetUserId(), lessonId, LessonProgressState.Done);
            return result.Success ? Ok(result) : NotFound(result);
        }

        [HttpDelete("lessons/{lessonId}/progress")]
        [RateLimit(60, 1)]
        public async Task<IActionResult> Clear(int lessonId)
        {
            var result = await _progressService.Clear(GetUserId(), lessonId);
            return result.Success ? Ok(result) : BadRequest(result);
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
