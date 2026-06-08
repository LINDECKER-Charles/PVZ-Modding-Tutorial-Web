using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Forum
{
    [ApiController]
    [Route("api/forum")]
    [Authorize]
    public class ForumMediaController : ControllerBase
    {
        private readonly IForumMediaUploadService _mediaUploadService;

        public ForumMediaController(IForumMediaUploadService mediaUploadService)
        {
            _mediaUploadService = mediaUploadService;
        }

        /// <summary>
        /// Upload d'une image embarquée dans le forum (question/commentaire). Le fichier est
        /// validé (extension + signature binaire + MIME) par <see cref="IFileUploadService"/>.
        /// Renvoie le chemin relatif servi statiquement et l'écho de l'alt fourni.
        /// </summary>
        [HttpPost("media")]
        [RateLimit(30, 1)]
        public async Task<IActionResult> UploadMedia([FromForm] IFormFile file, [FromForm] string? alt)
        {
            // Cohérent avec les services d'écriture forum : un utilisateur banni ne produit pas de contenu.
            if (Roles.RoleOf(User) == Roles.Banned)
                return Forbid();

            string url = await _mediaUploadService.UploadAsync(file);
            return Ok(new ForumMediaUploadResponse(url, alt));
        }
    }
}
