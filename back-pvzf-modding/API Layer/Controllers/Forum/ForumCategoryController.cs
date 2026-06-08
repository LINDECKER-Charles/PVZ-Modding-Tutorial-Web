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
    [Route("api/forum-categories")]
    public class ForumCategoryController : ControllerBase
    {
        private readonly ICategoryService _categoryService;

        public ForumCategoryController(ICategoryService categoryService)
        {
            _categoryService = categoryService;
        }

        [HttpGet]
        [AllowAnonymous]
        [RateLimit(120, 1)]
        public async Task<IActionResult> List()
        {
            List<CategoryDto> categories = await _categoryService.List();
            return Ok(categories);
        }

        [HttpPost]
        [Authorize(Roles = Roles.AdminPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Create([FromBody] CreateCategoryRequest req)
        {
            var result = await _categoryService.Create(GetCurrentUserId(), req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPatch("{id}")]
        [Authorize(Roles = Roles.AdminPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateCategoryRequest req)
        {
            var result = await _categoryService.Update(GetCurrentUserId(), id, req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = Roles.AdminPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await _categoryService.Delete(GetCurrentUserId(), id);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpGet("tags")]
        [AllowAnonymous]
        [RateLimit(120, 1)]
        public async Task<IActionResult> ListTags()
        {
            List<TagDto> tags = await _categoryService.ListTags();
            return Ok(tags);
        }

        [HttpPost("tags")]
        [Authorize(Roles = Roles.AdminPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> CreateTag([FromBody] CreateTagRequest req)
        {
            var result = await _categoryService.CreateTag(GetCurrentUserId(), req);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpDelete("tags/{id}")]
        [Authorize(Roles = Roles.AdminPolicy)]
        [RateLimit(20, 1)]
        public async Task<IActionResult> DeleteTag(int id)
        {
            var result = await _categoryService.DeleteTag(GetCurrentUserId(), id);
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
