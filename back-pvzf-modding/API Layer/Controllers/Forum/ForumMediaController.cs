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
        // Choix de conception (feature 02) : côté FORUM, l'alt est imposé par le client à l'upload
        // (modale bloquante) et injecté dans le markdown ![alt](url). On NE fait PAS d'enforcement
        // serveur sur le markdown : parser/valider chaque image d'un corps markdown libre serait
        // coûteux et fragile, et le contenu forum n'a pas les mêmes exigences SEO que les tutos
        // (dont les blocs structurés, eux, imposent l'alt côté serveur — cf. LessonService).
        [HttpPost("media")]
        [RateLimit(30, 1)]
        public async Task<IActionResult> UploadMedia([FromForm] IFormFile file, [FromForm] string? alt)
        {
            // Cohérent avec les services d'écriture forum : un utilisateur banni ne produit pas de contenu.
            if (Roles.RoleOf(User) == Roles.Banned)
                return Forbid();

            ForumMediaUploadResult result = await _mediaUploadService.UploadAsync(file, User.GetUserId());
            return Ok(new ForumMediaUploadResponse(result.Url, alt, result.Srcset, result.Width, result.Height));
        }
    }
}
