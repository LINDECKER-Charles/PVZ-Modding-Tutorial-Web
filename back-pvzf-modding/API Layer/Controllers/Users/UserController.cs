using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;

namespace BoilerplateJWT.API_Layer.Controllers.Users
{
    [ApiController]
    [Route("api/[controller]")]
    public class UserController : ControllerBase
    {
        private readonly IUserAccountService _accountService;
        private readonly IUserUploadService _userUploadService;
        private readonly IWebHostEnvironment _env;

        public UserController(IUserAccountService accountService, IUserUploadService userUploadService, IWebHostEnvironment env)
        {
            _accountService = accountService;
            _userUploadService = userUploadService;
            _env = env;
        }

        private string? CurrentSlug => User.FindFirst(JwtService.SlugClaim)?.Value;

        [RateLimit(200, 1)]
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> GetMe()
        {
            User? user = await _accountService.GetBySlugAsync(CurrentSlug);
            if (user == null)
                return NotFound(new { message = "Utilisateur introuvable" });

            return Ok(new
            {
                user.Id,
                user.Email,
                user.Username,
                user.Slug,
                user.IsPublic,
                user.Role,
                user.IsVerified,
                user.CreatedAt,
                user.SlugChangedAt,
                user.SupporterSince,
                user.PreferredLanguage,
                // Bandeau « compte gelé » : non-null si le compte est gelé (rôle déjà BANNED).
                user.FrozenReason
            });
        }

        [RateLimit(30, 1)]
        [Authorize]
        [HttpPatch]
        public async Task<IActionResult> PatchUser([FromBody] UpdateUserRequest request)
        {
            UpdateProfileResult result = await _accountService.UpdateProfileAsync(CurrentSlug, request);

            switch (result.Status)
            {
                case UpdateProfileStatus.InvalidPassword:
                    return BadRequest(new { message = result.PolicyError });
                case UpdateProfileStatus.NotFound:
                    return NotFound(new { message = "Utilisateur introuvable" });
                case UpdateProfileStatus.EmailConflict:
                    return BadRequest(new { message = "Un compte avec cet email existe déjà." });
            }

            // Le refresh token a été invalidé côté service ; on nettoie ici les cookies du
            // device courant pour forcer un re-login explicite. Les options de suppression
            // DOIVENT matcher celles de l'émission (cf. AuthCookieOptionsFactory).
            if (result.PasswordChanged)
            {
                CookieOptions deleteOptions = AuthCookieOptionsFactory.BuildDeleteCookieOptions(_env);
                Response.Cookies.Delete(AuthCookieNames.AccessToken, deleteOptions);
                Response.Cookies.Delete(AuthCookieNames.RefreshToken, deleteOptions);
            }

            return Ok(new { message = "Profil mis à jour avec succès." });
        }

        [RateLimit(5, 60)]
        [Authorize]
        [HttpDelete]
        public async Task<IActionResult> DeleteUser()
        {
            bool deleted = await _accountService.DeleteAsync(CurrentSlug);
            if (!deleted)
                return NotFound(new { message = "Utilisateur introuvable" });

            return Ok(new { message = "Compte utilisateur supprimé avec succès." });
        }

        [RateLimit(10, 1)]
        [Authorize]
        [HttpPatch("slug")]
        public async Task<IActionResult> PatchSlug([FromBody] UpdateSlugRequest request)
        {
            UpdateSlugResult result = await _accountService.UpdateSlugAsync(CurrentSlug, request);

            return result.Status switch
            {
                UpdateSlugStatus.NotFound => NotFound(new { message = "Utilisateur introuvable" }),
                UpdateSlugStatus.BadRequest => BadRequest(new { message = result.Message }),
                UpdateSlugStatus.Cooldown => BadRequest(new { message = result.Message, nextAllowedAt = result.NextAllowedAt }),
                UpdateSlugStatus.Conflict => Conflict(new { message = result.Message }),
                _ => Ok(new { message = "Slug mis à jour.", slug = result.Slug })
            };
        }

        [RateLimit(30, 1)]
        [Authorize]
        [HttpPatch("visibility")]
        public async Task<IActionResult> PatchVisibility([FromBody] UpdateVisibilityRequest request)
        {
            UpdateVisibilityResult result = await _accountService.UpdateVisibilityAsync(CurrentSlug, request.IsPublic);
            if (!result.Found)
                return NotFound(new { message = "Utilisateur introuvable" });

            return Ok(new { message = "Visibilité mise à jour.", isPublic = result.IsPublic });
        }

        [RateLimit(30, 1)]
        [Authorize]
        [HttpPatch("language")]
        public async Task<IActionResult> PatchLanguage([FromBody] UpdateLanguageRequest request)
        {
            UpdateLanguageResult result = await _accountService.UpdateLanguageAsync(CurrentSlug, request.Language);

            if (result.Unsupported)
                return BadRequest(new { message = "Langue non supportée." });
            if (!result.Found)
                return NotFound(new { message = "Utilisateur introuvable" });

            return Ok(new { message = "Langue mise à jour.", language = result.Language });
        }

        [RateLimit(60, 1)]
        [HttpGet("public/{slug}")]
        public async Task<IActionResult> GetPublicProfile(string slug)
        {
            PublicProfileResult result = await _accountService.GetPublicProfileAsync(slug);

            return result.Status switch
            {
                // 403 distinct du 404 : on assume de révéler l'existence d'un compte privé pour
                // afficher un message « profil privé » non ambigu (cf. fiche PP-S1).
                PublicProfileStatus.Private => Problem(
                    detail: "Ce profil est privé.",
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Profil privé"),
                PublicProfileStatus.NotFound => Problem(
                    detail: "Profil introuvable.",
                    statusCode: StatusCodes.Status404NotFound,
                    title: "Profil introuvable"),
                _ => Ok(result.Profile)
            };
        }

        [RateLimit(60, 1)]
        [HttpGet("public/{slug}/pdp")]
        public async Task<IActionResult> GetPublicPdp(string slug, [FromQuery] int? w = null)
        {
            User? user = await _accountService.GetPublicUserAsync(slug);
            if (user == null || string.IsNullOrEmpty(user.PdpPath))
                return NotFound();

            return ServePhysicalFile(ResolveVariantPath(user.PdpPath, w));
        }

        [RateLimit(10, 1)]
        [Authorize]
        [HttpPatch("pdp")]
        public async Task<IActionResult> UploadFile([FromForm] IFormFile file)
        {
            User? user = await _accountService.GetBySlugAsync(CurrentSlug);
            if (user == null)
                return NotFound(new { message = "Utilisateur introuvable" });

            // ArgumentException (fichier invalide) est mappée en 400 par le GlobalExceptionHandler.
            AvatarUploadResult result = await _userUploadService.UpdatePdpAsync(file, user);

            bool updated = await _accountService.UpdatePdpPathAsync(CurrentSlug, result.StoredPath);
            if (!updated)
                return NotFound(new { message = "Utilisateur introuvable" });

            // L'avatar est servi via l'endpoint blob par slug (pas de chemin statique exposé).
            // primaryUrl = pleine taille, srcset = variantes blob `?w=` reconstruites sur le slug.
            string baseUrl = $"/api/user/public/{Uri.EscapeDataString(user.Slug)}/pdp";
            string srcset = string.Join(", ",
                result.VariantWidths.Select(w => $"{baseUrl}?w={w} {w}w"));

            return Ok(new
            {
                message = "Fichier téléchargé avec succès.",
                filePath = result.StoredPath,
                primaryUrl = baseUrl,
                srcset,
                width = result.Width,
                height = result.Height
            });
        }

        [RateLimit(120, 1)]
        [Authorize]
        [HttpGet("pdp")]
        public async Task<IActionResult> GetUserPdp([FromQuery] int? w = null)
        {
            User? user = await _accountService.GetBySlugAsync(CurrentSlug);
            if (user == null || string.IsNullOrEmpty(user.PdpPath))
                return NotFound();

            return ServePhysicalFile(ResolveVariantPath(user.PdpPath, w));
        }

        /* Verify */
        [RateLimit(3, 60)]
        [Authorize]
        [HttpPost("send-verify")]
        public async Task<IActionResult> SendVerificationEmail()
        {
            SendVerificationResult result = await _accountService.SendVerificationEmailAsync(CurrentSlug);

            return result.Status switch
            {
                SendVerificationStatus.NotFound => NotFound(new { message = "Utilisateur introuvable" }),
                SendVerificationStatus.AlreadyVerified => BadRequest(new { message = "Votre compte est déjà vérifié." }),
                _ => Ok(new { message = "Email de vérification envoyé." })
            };
        }

        [RateLimit(20, 1)]
        [HttpPost("verify")]
        public async Task<IActionResult> VerifyEmail([FromQuery] string token)
        {
            VerifyEmailResult result = await _accountService.VerifyEmailAsync(token);

            return result.Status switch
            {
                VerifyEmailStatus.Invalid => BadRequest(new { message = "Token de vérification invalide." }),
                VerifyEmailStatus.Expired => BadRequest(new { message = "Token de vérification expiré." }),
                VerifyEmailStatus.UserMissing => NotFound(new { message = "Utilisateur introuvable pour ce token." }),
                _ => Ok(new { message = "Compte vérifié avec succès." })
            };
        }

        /// <summary>
        /// Résout le chemin de la variante d'avatar à servir pour une largeur demandée
        /// <paramref name="width"/>. Le nommage des dérivés est déterministe (cf.
        /// <c>ImageProcessingService</c>) : <c>&lt;base&gt;.webp</c> pour la pleine taille et
        /// <c>&lt;base&gt;.&lt;w&gt;.webp</c> pour une variante. Repli gracieux sur le chemin
        /// stocké si aucune largeur n'est demandée, si l'avatar n'est pas un WebP (ancien
        /// avatar non converti) ou si le fichier de variante est absent.
        /// </summary>
        private string ResolveVariantPath(string storedPath, int? width)
        {
            if (width is not { } w || w <= 0)
                return storedPath;

            // On ne dérive des variantes que d'un WebP pleine taille géré par le pipeline.
            if (!storedPath.EndsWith(".webp", StringComparison.OrdinalIgnoreCase))
                return storedPath;

            string baseName = storedPath[..^".webp".Length]; // retire l'extension
            string variantRelative = $"{baseName}.{w}.webp";

            string variantFull = Path.Combine(_env.WebRootPath, variantRelative);
            return System.IO.File.Exists(variantFull) ? variantRelative : storedPath;
        }

        /// <summary>
        /// Sert un fichier physique sous <see cref="IWebHostEnvironment.WebRootPath"/> à partir
        /// d'un chemin relatif stocké en base, avec détection du content-type.
        /// </summary>
        private IActionResult ServePhysicalFile(string relativePath)
        {
            string filePath = Path.Combine(_env.WebRootPath, relativePath);
            if (!System.IO.File.Exists(filePath))
                return NotFound();

            FileExtensionContentTypeProvider provider = new();
            if (!provider.TryGetContentType(filePath, out string? contentType))
                contentType = "application/octet-stream";

            return PhysicalFile(filePath, contentType);
        }
    }
}
