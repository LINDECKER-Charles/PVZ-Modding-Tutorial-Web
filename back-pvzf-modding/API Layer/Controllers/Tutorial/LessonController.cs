using System.Security.Claims;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Tutorial
{
    [ApiController]
    [Route("api/tutorial")]
    [Authorize]
    public class LessonController : ControllerBase
    {
        private readonly ILessonService _lessonService;

        public LessonController(ILessonService lessonService)
        {
            _lessonService = lessonService;
        }

        [HttpGet("lessons/{slug}")]
        [AllowAnonymous]
        [RateLimit(120, 1)]
        public async Task<IActionResult> GetBySlug(string slug, [FromQuery] bool includeDrafts = false)
        {
            LessonDetail? lesson = await _lessonService.GetBySlug(slug, Roles.RoleOf(User), includeDrafts);
            if (lesson == null)
                return NotFound(new { message = "Mini-cours introuvable." });

            return Ok(lesson);
        }

        [HttpPost("modules/{moduleId}/lessons")]
        [Authorize(Roles = Roles.ModderPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Create(int moduleId, [FromBody] CreateLessonRequest req)
        {
            var result = await _lessonService.Create(GetUserId(), Roles.RoleOf(User), moduleId, req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPatch("lessons/{id}")]
        [Authorize(Roles = Roles.ModderPolicy)]
        [RateLimit(30, 1)]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateLessonRequest req)
        {
            var result = await _lessonService.Update(GetUserId(), Roles.RoleOf(User), id, req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("modules/{moduleId}/lessons/reorder")]
        [Authorize(Roles = Roles.ModderPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Reorder(int moduleId, [FromBody] ReorderRequest req)
        {
            var result = await _lessonService.Reorder(GetUserId(), Roles.RoleOf(User), moduleId, req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpDelete("lessons/{id}")]
        [Authorize(Roles = Roles.AdminPolicy)]
        [RateLimit(10, 1)]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await _lessonService.Delete(GetUserId(), Roles.RoleOf(User), id);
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
