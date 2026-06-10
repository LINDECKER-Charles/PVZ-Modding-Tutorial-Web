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

        // Autocomplete des modules candidats à lier comme traduction (feature FIX-5) : remplace la
        // saisie manuelle de slug côté édition. Route absolue alignée sur le contrat front.
        [HttpGet("/api/modules/search-for-translation")]
        [Authorize(Roles = Roles.ModdeurPolicy)]
        [RateLimit(60, 1)]
        public async Task<IActionResult> SearchForTranslation(
            [FromQuery] int sourceModuleId,
            [FromQuery] string? language = null,
            [FromQuery] string? search = null)
        {
            IReadOnlyList<ModuleTranslationCandidate> candidates =
                await _moduleService.SearchModulesForTranslation(sourceModuleId, language, search);
            return Ok(candidates);
        }

        // Feature 37 : traduction d'un module par copie liée. Clone TOUT le contenu de la source
        // (leçons + blocs + fichiers médias copiés) dans un nouveau module brouillon dans la langue
        // cible, rattaché au groupe de traduction. Data = slug du module créé (redirection édition).
        [HttpPost("{id}/translate")]
        [Authorize(Roles = Roles.ModdeurPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Translate(int id, [FromBody] TranslateModuleRequest req)
        {
            var result = await _moduleTransferService.TranslateModuleAsync(
                User.GetUserId(), Roles.RoleOf(User), id, req.TargetLanguage, HttpContext.RequestAborted);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpGet("{slug}/translations")]
        [AllowAnonymous]
        [RateLimit(120, 1)]
        public async Task<IActionResult> ListTranslations(string slug)
        {
            IReadOnlyList<TranslationLink>? translations =
                await _moduleService.ListTranslations(slug, User.GetUserIdOrNull(), Roles.RoleOf(User));
            if (translations == null)
                return NotFound(new { message = "Module introuvable." });

            return Ok(translations);
        }
    }
}
