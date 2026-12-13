using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;

namespace BoilerplateJWT.API_Layer.Controllers.Users
{
    [ApiController]
    [Route("api/[controller]")]
    public class UserController : ControllerBase
    {
        /// <summary>Code d'erreur stable (traduit côté front) : mot de passe actuel refusé.</summary>
        public const string CurrentPasswordInvalidCode = "current_password_invalid";

        /// <summary>
        /// Côté long (px) de la vignette servie PAR DÉFAUT par l'endpoint pdp public (forum,
        /// listes : rendu 32–40 px, marge HiDPI incluse). Évite de servir l'original plein
        /// format (jusqu'à plusieurs Mo pour les avatars historiques) en vignette —
        /// cf. FIX-12 P2-Lighthouse-1. Le plein format reste accessible via <c>?size=full</c>.
        /// </summary>
        private const int DefaultThumbnailWidth = 128;

        /// <summary>
        /// Stratégie de cache de l'endpoint pdp PUBLIC : l'URL n'est PAS versionnée côté front
        /// (avatar-url.ts construit <c>/api/user/public/{slug}/pdp</c> sans paramètre de version),
        /// donc pas de <c>immutable</c>/max-age long — un avatar remplacé doit se propager.
        /// Compromis : max-age modéré (24 h) + validation conditionnelle ETag/Last-Modified
        /// (304 quasi gratuit après expiration, cf. <see cref="ServePhysicalFile"/>).
        /// </summary>
        private const string PublicPdpCacheControl = "public, max-age=86400";

        /// <summary>
        /// Endpoint pdp AUTHENTIFIÉ (aperçu de son propre avatar) : réponse dépendante de la
        /// session, jamais de cache partagé ; <c>no-cache</c> = stockable mais toujours revalidé
        /// (304 si inchangé), fraîcheur immédiate après changement d'avatar.
        /// </summary>
        private const string PrivatePdpCacheControl = "private, no-cache";

        private readonly IUserAccountService _accountService;
        private readonly IUserUploadService _userUploadService;
        private readonly IImageProcessingService _imageProcessingService;
        private readonly IWebHostEnvironment _env;

        public UserController(
            IUserAccountService accountService,
            IUserUploadService userUploadService,
            IImageProcessingService imageProcessingService,
            IWebHostEnvironment env)
        {
            _accountService = accountService;
            _userUploadService = userUploadService;
            _imageProcessingService = imageProcessingService;
            _env = env;
        }

        // Identité par l'id immuable du JWT : le claim slug devient périmé dès un changement de
        // slug (404 jusqu'au refresh) et pourrait désigner le compte qui reprend l'ancien slug.
        private int CurrentUserId => User.GetUserId();

        [RateLimit(200, 1)]
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> GetMe()
        {
            User? user = await _accountService.GetByIdAsync(CurrentUserId);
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
                user.FrozenReason,
                // Sans photo uploadée, GET /user/pdp répond 404 : le front ne l'appelle pas.
                HasAvatar = UserUploadPaths.IsUploadedAvatar(user.PdpPath)
            });
        }

        [RateLimit(30, 1)]
        [Authorize]
        [HttpPatch]
        public async Task<IActionResult> PatchUser([FromBody] UpdateUserRequest request)
        {
            UpdateProfileResult result = await _accountService.UpdateProfileAsync(CurrentUserId, request);

            switch (result.Status)
            {
                case UpdateProfileStatus.InvalidPassword:
                    return BadRequest(new { message = result.PolicyError });
                case UpdateProfileStatus.NotFound:
                    return NotFound(new { message = "Utilisateur introuvable" });
                case UpdateProfileStatus.EmailConflict:
                    return BadRequest(new { message = "Un compte avec cet email existe déjà." });
                // 400 et non 401 : un 401 déclencherait le rafraîchissement de session du front.
                case UpdateProfileStatus.WrongCurrentPassword:
                    return BadRequest(new { message = "Mot de passe actuel incorrect.", code = CurrentPasswordInvalidCode });
            }

            // Le refresh token a été invalidé côté service ; on nettoie ici les cookies du
            // device courant pour forcer un re-login explicite. Les options de suppression
            // DOIVENT matcher celles de l'émission (cf. AuthCookieOptionsFactory).
            if (result.PasswordChanged)
            {
                CookieOptions deleteOptions = AuthCookieOptionsFactory.BuildDeleteCookieOptions(_env);
                Response.Cookies.Delete(AuthCookieNames.AccessToken(_env), deleteOptions);
                Response.Cookies.Delete(AuthCookieNames.RefreshToken(_env), deleteOptions);
            }

            return Ok(new { message = "Profil mis à jour avec succès." });
        }

        [RateLimit(5, 60)]
        [Authorize]
        [HttpDelete]
        public async Task<IActionResult> DeleteUser()
        {
            bool deleted = await _accountService.DeleteAsync(CurrentUserId);
            if (!deleted)
                return NotFound(new { message = "Utilisateur introuvable" });

            return Ok(new { message = "Compte utilisateur supprimé avec succès." });
        }

        [RateLimit(10, 1)]
        [Authorize]
        [HttpPatch("slug")]
        public async Task<IActionResult> PatchSlug([FromBody] UpdateSlugRequest request)
        {
            UpdateSlugResult result = await _accountService.UpdateSlugAsync(CurrentUserId, request);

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
            UpdateVisibilityResult result = await _accountService.UpdateVisibilityAsync(CurrentUserId, request.IsPublic);
            if (!result.Found)
                return NotFound(new { message = "Utilisateur introuvable" });

            return Ok(new { message = "Visibilité mise à jour.", isPublic = result.IsPublic });
        }

        [RateLimit(30, 1)]
        [Authorize]
        [HttpPatch("language")]
        public async Task<IActionResult> PatchLanguage([FromBody] UpdateLanguageRequest request)
        {
            UpdateLanguageResult result = await _accountService.UpdateLanguageAsync(CurrentUserId, request.Language);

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

        /// <summary>
        /// Avatar public par slug. Sert par DÉFAUT une vignette WebP (côté long
        /// <see cref="DefaultThumbnailWidth"/> px) — cas d'usage dominant : vignettes forum/listes.
        /// <c>?w=</c> sert la variante bornée à l'échelle des dérivés (snapping) ; <c>?size=full</c>
        /// préserve l'accès au plein format (page profil, anciens clients).
        /// </summary>
        [RateLimit(60, 1)]
        [HttpGet("public/{slug}/pdp")]
        public async Task<IActionResult> GetPublicPdp(
            string slug,
            [FromQuery] int? w = null,
            [FromQuery] string? size = null)
        {
            User? user = await _accountService.GetPublicUserAsync(slug);
            if (user == null || string.IsNullOrEmpty(user.PdpPath))
                return NotFound();

            string path = await ResolvePdpVariantAsync(user.PdpPath, w, size, thumbnailByDefault: true);
            return ServePhysicalFile(path, PublicPdpCacheControl);
        }

        [RateLimit(10, 1)]
        [Authorize]
        [HttpPatch("pdp")]
        public async Task<IActionResult> UploadFile([FromForm] IFormFile file)
        {
            User? user = await _accountService.GetByIdAsync(CurrentUserId);
            if (user == null)
                return NotFound(new { message = "Utilisateur introuvable" });

            // ArgumentException (fichier invalide) est mappée en 400 par le GlobalExceptionHandler ;
            // levée avant toute écriture, elle laisse l'avatar courant intact.
            string? previousPdp = user.PdpPath;
            AvatarUploadResult result = await _userUploadService.UpdatePdpAsync(file, user);

            bool updated = await _accountService.UpdatePdpPathAsync(CurrentUserId, result.StoredPath);
            if (!updated)
            {
                await _userUploadService.DeletePdpAsync(result.StoredPath);
                return NotFound(new { message = "Utilisateur introuvable" });
            }

            // L'ancien avatar n'est libéré qu'une fois le nouveau chemin enregistré.
            await _userUploadService.DeletePdpAsync(previousPdp);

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

        /// <summary>
        /// Avatar de l'utilisateur courant. CONSERVE le plein format par défaut (aperçu de la page
        /// profil, comportement historique) ; <c>?w=</c> sert une variante bornée comme l'endpoint
        /// public. Réponse liée à la session : cache privé revalidé (cf. <see cref="PrivatePdpCacheControl"/>).
        /// </summary>
        [RateLimit(120, 1)]
        [Authorize]
        [HttpGet("pdp")]
        public async Task<IActionResult> GetUserPdp([FromQuery] int? w = null, [FromQuery] string? size = null)
        {
            User? user = await _accountService.GetByIdAsync(CurrentUserId);
            if (user == null || string.IsNullOrEmpty(user.PdpPath))
                return NotFound();

            string path = await ResolvePdpVariantAsync(user.PdpPath, w, size, thumbnailByDefault: false);
            return ServePhysicalFile(path, PrivatePdpCacheControl);
        }

        /* Verify */
        [RateLimit(3, 60)]
        [Authorize]
        [HttpPost("send-verify")]
        public async Task<IActionResult> SendVerificationEmail()
        {
            SendVerificationResult result = await _accountService.SendVerificationEmailAsync(CurrentUserId);

            return result.Status switch
            {
                SendVerificationStatus.NotFound => NotFound(new { message = "Utilisateur introuvable" }),
                SendVerificationStatus.AlreadyVerified => BadRequest(new { message = "Votre compte est déjà vérifié." }),
                _ => Ok(new { message = "Email de vérification envoyé." })
            };
        }

        [RateLimit(20, 1)]
        [HttpPost("verify")]
        public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailRequest request)
        {
            VerifyEmailResult result = await _accountService.VerifyEmailAsync(request.Token);

            return result.Status switch
            {
                VerifyEmailStatus.Invalid => BadRequest(new { message = "Token de vérification invalide." }),
                VerifyEmailStatus.Expired => BadRequest(new { message = "Token de vérification expiré." }),
                VerifyEmailStatus.UserMissing => NotFound(new { message = "Utilisateur introuvable pour ce token." }),
                _ => Ok(new { message = "Compte vérifié avec succès." })
            };
        }

        /// <summary>
        /// Résout le chemin de l'avatar à servir : plein format si <c>size=full</c> (ou si aucune
        /// largeur n'est applicable), sinon la variante WebP bornée par
        /// <see cref="SnapToServedWidth"/>. La variante est résolue par
        /// <see cref="IImageProcessingService.GetOrCreateVariantAsync"/> : dérivé d'upload existant
        /// réutilisé tel quel (cache disque), génération à la demande pour les avatars historiques
        /// jamais passés par le pipeline (cf. FIX-12 P2-Lighthouse-1). Repli gracieux sur le chemin
        /// stocké en cas d'échec (original corrompu, I/O) : on sert l'original plutôt que d'échouer.
        /// </summary>
        private async Task<string> ResolvePdpVariantAsync(
            string storedPath,
            int? requestedWidth,
            string? size,
            bool thumbnailByDefault)
        {
            if (string.Equals(size, "full", StringComparison.OrdinalIgnoreCase))
                return storedPath;

            int? target = requestedWidth is > 0
                ? SnapToServedWidth(requestedWidth.Value)
                : thumbnailByDefault ? DefaultThumbnailWidth : null;

            if (target is not { } width)
                return storedPath;

            return await _imageProcessingService.GetOrCreateVariantAsync(storedPath, width) ?? storedPath;
        }

        /// <summary>
        /// Borne une largeur demandée à l'échelle des dérivés avatar (<see cref="UserUploadService.AvatarWidths"/>,
        /// croissante) : plus petite valeur de l'échelle couvrant la demande, plafonnée au maximum.
        /// Garde la cardinalité des fichiers générés à la demande bornée (pas de dérivé arbitraire
        /// par valeur de <c>?w=</c>) tout en restant net-supérieur pour l'affichage.
        /// </summary>
        private static int SnapToServedWidth(int requested)
        {
            foreach (int width in UserUploadService.AvatarWidths)
            {
                if (requested <= width)
                    return width;
            }

            return UserUploadService.AvatarWidths[^1];
        }

        /// <summary>
        /// Sert un fichier physique sous <see cref="IWebHostEnvironment.WebRootPath"/> à partir
        /// d'un chemin relatif stocké en base, avec détection du content-type et cache HTTP :
        /// <paramref name="cacheControl"/> + ETag (longueur + mtime) + Last-Modified. Les requêtes
        /// conditionnelles (<c>If-None-Match</c>/<c>If-Modified-Since</c> → 304) et les Range sont
        /// gérées par <see cref="PhysicalFileResult"/> via la surcharge avec ETag.
        /// </summary>
        private IActionResult ServePhysicalFile(string relativePath, string cacheControl)
        {
            string filePath = Path.Combine(_env.WebRootPath, relativePath);
            FileInfo fileInfo = new(filePath);
            if (!fileInfo.Exists)
                return NotFound();

            FileExtensionContentTypeProvider provider = new();
            if (!provider.TryGetContentType(filePath, out string? contentType))
                contentType = "application/octet-stream";

            // ETag faible-équivalent dérivé des métadonnées fichier (longueur + mtime ticks) :
            // change dès que le fichier est remplacé, stable sinon — suffisant pour un 304 fiable
            // sans hacher le contenu à chaque requête.
            EntityTagHeaderValue etag = new(
                $"\"{fileInfo.Length:x}-{fileInfo.LastWriteTimeUtc.Ticks:x}\"");

            Response.Headers.CacheControl = cacheControl;
            return PhysicalFile(filePath, contentType, fileInfo.LastWriteTimeUtc, etag);
        }
    }
}
