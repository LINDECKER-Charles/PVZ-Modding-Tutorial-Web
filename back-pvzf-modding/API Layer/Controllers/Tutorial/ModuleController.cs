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
    [Route("api/tutorial/modules")]
    [Authorize]
    public class ModuleController : ControllerBase
    {
        private readonly IModuleService _moduleService;

        public ModuleController(IModuleService moduleService)
        {
            _moduleService = moduleService;
        }

        [HttpGet]
        [AllowAnonymous]
        [RateLimit(120, 1)]
        public async Task<IActionResult> List([FromQuery] TutorialQuery query)
        {
            var curriculum = await _moduleService.ListCurriculum(query, Roles.RoleOf(User));
            return Ok(curriculum);
        }

        [HttpGet("{slug}")]
        [AllowAnonymous]
        [RateLimit(120, 1)]
        public async Task<IActionResult> GetBySlug(string slug, [FromQuery] bool includeDrafts = false)
        {
            ModuleDetail? module = await _moduleService.GetBySlug(slug, Roles.RoleOf(User), includeDrafts);
            if (module == null)
                return NotFound(new { message = "Module introuvable." });

            return Ok(module);
        }

        [HttpPost]
        [Authorize(Roles = Roles.ModderPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Create([FromBody] CreateModuleRequest req)
        {
            var result = await _moduleService.Create(GetUserId(), Roles.RoleOf(User), req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPatch("{id}")]
        [Authorize(Roles = Roles.ModderPolicy)]
        [RateLimit(30, 1)]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateModuleRequest req)
        {
            var result = await _moduleService.Update(GetUserId(), Roles.RoleOf(User), id, req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("reorder")]
        [Authorize(Roles = Roles.ModderPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Reorder([FromBody] ReorderRequest req)
        {
            var result = await _moduleService.Reorder(GetUserId(), Roles.RoleOf(User), req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = Roles.AdminPolicy)]
        [RateLimit(10, 1)]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await _moduleService.Delete(GetUserId(), Roles.RoleOf(User), id);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("{id}/translations/link")]
        [Authorize(Roles = Roles.ModderPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> LinkTranslation(int id, [FromBody] LinkTranslationRequest req)
        {
            var result = await _moduleService.LinkTranslation(GetUserId(), Roles.RoleOf(User), id, req);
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
