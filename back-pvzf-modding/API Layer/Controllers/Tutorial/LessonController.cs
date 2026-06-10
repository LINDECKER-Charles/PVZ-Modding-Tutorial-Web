using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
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
        private readonly ITutorialMediaUploadService _mediaUploadService;

        public LessonController(ILessonService lessonService, ITutorialMediaUploadService mediaUploadService)
        {
            _lessonService = lessonService;
            _mediaUploadService = mediaUploadService;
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
        [Authorize(Roles = Roles.ModdeurPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Create(int moduleId, [FromBody] CreateLessonRequest req)
        {
            var result = await _lessonService.Create(User.GetUserId(), Roles.RoleOf(User), moduleId, req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPatch("lessons/{id}")]
        [Authorize(Roles = Roles.ModdeurPolicy)]
        [RateLimit(30, 1)]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateLessonRequest req)
        {
            var result = await _lessonService.Update(User.GetUserId(), Roles.RoleOf(User), id, req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("modules/{moduleId}/lessons/reorder")]
        [Authorize(Roles = Roles.ModdeurPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Reorder(int moduleId, [FromBody] ReorderRequest req)
        {
            var result = await _lessonService.Reorder(User.GetUserId(), Roles.RoleOf(User), moduleId, req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpDelete("lessons/{id}")]
        [Authorize(Roles = Roles.AdminPolicy)]
        [RateLimit(10, 1)]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await _lessonService.Delete(User.GetUserId(), Roles.RoleOf(User), id);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("lessons/{lessonId}/discussion")]
        [RateLimit(10, 1)]
        public async Task<IActionResult> CreateDiscussion(int lessonId)
        {
            var result = await _lessonService.CreateDiscussion(User.GetUserId(), Roles.RoleOf(User), lessonId);
            return result.Success ? Ok(new { slug = result.Data }) : BadRequest(result);
        }

        [HttpPost("media")]
        [Authorize(Roles = Roles.ModdeurPolicy)]
        [RateLimit(30, 1)]
        public async Task<IActionResult> UploadMedia([FromForm] IFormFile file)
        {
            TutorialMediaUploadResult result = await _mediaUploadService.UploadAsync(file);
            return Ok(new MediaUploadResponse(result.Url, result.Srcset, result.Width, result.Height));
        }

        [HttpPost("lessons/{id}/translations/link")]
        [Authorize(Roles = Roles.ModdeurPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> LinkTranslation(int id, [FromBody] LinkTranslationRequest req)
        {
            var result = await _lessonService.LinkTranslation(User.GetUserId(), Roles.RoleOf(User), id, req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        // PP-T3 : duplique un mini-cours dans une langue cible (brouillon, blocs copiés, même groupe).
        [HttpPost("lessons/{id}/translations")]
        [Authorize(Roles = Roles.ModdeurPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Translate(int id, [FromBody] CreateLessonTranslationRequest req)
        {
            var result = await _lessonService.Translate(User.GetUserId(), Roles.RoleOf(User), id, req.TargetLanguage);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpGet("lessons/{slug}/translations")]
        [AllowAnonymous]
        [RateLimit(120, 1)]
        public async Task<IActionResult> ListTranslations(string slug)
        {
            IReadOnlyList<TranslationLink>? translations =
                await _lessonService.ListTranslations(slug, User.GetUserIdOrNull(), Roles.RoleOf(User));
            if (translations == null)
                return NotFound(new { message = "Mini-cours introuvable." });

            return Ok(translations);
        }

        [HttpGet("lessons/{id}/versions")]
        [Authorize(Roles = Roles.ModdeurPolicy)]
        [RateLimit(60, 1)]
        public async Task<IActionResult> GetVersions(int id)
        {
            var result = await _lessonService.GetVersions(Roles.RoleOf(User), id);
            return result.Success ? Ok(result.Data) : BadRequest(result);
        }

        [HttpGet("lessons/{id}/versions/{n}")]
        [Authorize(Roles = Roles.ModdeurPolicy)]
        [RateLimit(60, 1)]
        public async Task<IActionResult> GetVersion(int id, int n)
        {
            var result = await _lessonService.GetVersion(Roles.RoleOf(User), id, n);
            return result.Success ? Ok(result.Data) : BadRequest(result);
        }

        [HttpPost("lessons/{id}/versions/{n}/restore")]
        [Authorize(Roles = Roles.ModdeurPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> RestoreVersion(int id, int n)
        {
            var result = await _lessonService.RestoreVersion(User.GetUserId(), Roles.RoleOf(User), id, n);
            return result.Success ? Ok(result) : BadRequest(result);
        }
    }
}
