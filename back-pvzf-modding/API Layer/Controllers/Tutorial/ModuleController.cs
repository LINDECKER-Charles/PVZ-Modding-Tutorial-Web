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
        private readonly IModuleTransferService _moduleTransferService;

        public ModuleController(IModuleService moduleService, IModuleTransferService moduleTransferService)
        {
            _moduleService = moduleService;
            _moduleTransferService = moduleTransferService;
        }

        [HttpGet]
        [AllowAnonymous]
        [RateLimit(120, 1)]
        public async Task<IActionResult> List([FromQuery] TutorialQuery query)
        {
            var curriculum = await _moduleService.ListCurriculum(query, Roles.RoleOf(User));
            return Ok(curriculum);
        }

        [HttpGet("by-author/{slug}")]
        [AllowAnonymous]
        [RateLimit(120, 1)]
        public async Task<IActionResult> ListByAuthor(string slug)
        {
            IReadOnlyList<ModuleListItem> modules = await _moduleService.ListByAuthor(slug);
            return Ok(modules);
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
        [Authorize(Roles = Roles.ModdeurPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Create([FromBody] CreateModuleRequest req)
        {
            var result = await _moduleService.Create(User.GetUserId(), Roles.RoleOf(User), req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPatch("{id}")]
        [Authorize(Roles = Roles.ModdeurPolicy)]
        [RateLimit(30, 1)]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateModuleRequest req)
        {
            var result = await _moduleService.Update(User.GetUserId(), Roles.RoleOf(User), id, req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("reorder")]
        [Authorize(Roles = Roles.ModdeurPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Reorder([FromBody] ReorderRequest req)
        {
            var result = await _moduleService.Reorder(User.GetUserId(), Roles.RoleOf(User), req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = Roles.AdminPolicy)]
        [RateLimit(10, 1)]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await _moduleService.Delete(User.GetUserId(), Roles.RoleOf(User), id);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        // Duplique un module en une copie locale indépendante (leçons + blocs + médias copiés) forcée
        // en brouillon, même langue, auteur = appelant. Data = slug de la copie (redirection édition,
        // où la langue pourra être changée). Réservé MODDER+ ou auteur de la source.
        [HttpPost("{id}/duplicate")]
        [Authorize(Roles = Roles.ModdeurPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Duplicate(int id)
        {
            var result = await _moduleTransferService.DuplicateModuleAsync(
                User.GetUserId(), Roles.RoleOf(User), id, HttpContext.RequestAborted);
            return result.Success ? Ok(result) : BadRequest(result);
        }
    }
}
