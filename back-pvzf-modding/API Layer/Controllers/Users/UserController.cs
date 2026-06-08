using System.Security.Claims;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Domain.Factories;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Email;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.External.Upload;
using BoilerplateJWT.Infrastructure.Services.External.Worker;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using BoilerplateJWT.Infrastructure.Services.Security.Email;
using BoilerplateJWT.Infrastructure.Services.Security.Password;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using BoilerplateJWT.Infrastructure.Services.Security.Token;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.API_Layer.Controllers.Users
{
    [ApiController]
    [Route("api/[controller]")]
    public class UserController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IBackgroundTaskQueue _backgroundTaskQueue;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IAuditLogger _auditLogger;
        private readonly IUserUploadService _userUploadService;
        private readonly IWebHostEnvironment _env;
        private readonly ISlugService _slugService;
        private readonly IRefreshService _refreshService;

        private static readonly TimeSpan SlugChangeCooldown = TimeSpan.FromHours(24);

        public UserController(AppDbContext context, IConfiguration config, IBackgroundTaskQueue backgroundTaskQueue, IServiceScopeFactory scopeFactory, IAuditLogger auditLogger, IUserUploadService userUploadService, IWebHostEnvironment env, ISlugService slugService, IRefreshService refreshService)
        {
            _context = context;
            _config = config;
            _backgroundTaskQueue = backgroundTaskQueue;
            _scopeFactory = scopeFactory;
            _auditLogger = auditLogger;
            _userUploadService = userUploadService;
            _env = env;
            _slugService = slugService;
            _refreshService = refreshService;
        }


        [RateLimit(200, 1)]
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> GetMe()
        {
            string? slug = User.FindFirst(JwtService.SlugClaim)?.Value;
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Slug == slug);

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
                user.PreferredLanguage
            });
        }

        [RateLimit(30, 1)]
        [Authorize]
        [HttpPatch]
        public async Task<IActionResult> PatchUser([FromBody] UpdateUserRequest request)
        {
            if (!string.IsNullOrEmpty(request.Password))
            {
                PasswordPolicyResult policy = PasswordPolicy.Validate(request.Password);
                if (!policy.IsValid)
                    return BadRequest(new { message = policy.Error });
            }

            if (!string.IsNullOrWhiteSpace(request.Email) && !EmailNormalizer.IsValid(request.Email))
                return BadRequest(new { message = "Email invalide." });

            bool passwordChange = !string.IsNullOrEmpty(request.Password);

            string? slug = User.FindFirst(JwtService.SlugClaim)?.Value;
            User? user = await _context.Users
                .Include(u => u.RefreshToken)
                .FirstOrDefaultAsync(u => u.Slug == slug);
            if (user == null)
                return NotFound(new { message = "Utilisateur introuvable" });

            try
            {
                user.UpdateProfile(request);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return BadRequest(new { message = "Un compte avec cet email existe déjà." });
            }

            // Un changement de mot de passe invalide le refresh token : les autres sessions
            // éventuelles (device volé, backup compromis) perdent leur accès à l'expiration
            // de l'access_token (5 min). Les cookies du device courant sont nettoyés ici
            // pour forcer un re-login explicite.
            if (passwordChange)
            {
                await _refreshService.InvalidateRefreshTokenAsync(user);
                CookieOptions deleteOptions = BuildAuthCookieOptions();
                Response.Cookies.Delete("access_token", deleteOptions);
                Response.Cookies.Delete("refresh_token", deleteOptions);
            }

            await _auditLogger.LogAsync("USER_PROFILE_UPDATED", user.Id, $"User: {user.Email} updated their profile");
            return Ok(new { message = "Profil mis à jour avec succès." });
        }

        private CookieOptions BuildAuthCookieOptions() => new()
        {
            HttpOnly = true,
            Secure = !_env.IsDevelopment(),
            SameSite = _env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
            Path = "/"
        };

        [RateLimit(5, 60)]
        [Authorize]
        [HttpDelete]
        public async Task<IActionResult> DeleteUser()
        {
            string? slug = User.FindFirst(JwtService.SlugClaim)?.Value;
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Slug == slug);
            if (user == null)
                return NotFound(new { message = "Utilisateur introuvable" });

            _context.Users.Remove(user);
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("USER_ACCOUNT_DELETED", user.Id, $"User: {user.Email} deleted their account");
            return Ok(new { message = "Compte utilisateur supprimé avec succès." });
        }


        [RateLimit(10, 1)]
        [Authorize]
        [HttpPatch("slug")]
        public async Task<IActionResult> PatchSlug([FromBody] UpdateSlugRequest request)
        {
            string? slug = User.FindFirst(JwtService.SlugClaim)?.Value;
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Slug == slug);
            if (user == null)
                return NotFound(new { message = "Utilisateur introuvable" });

            string requested = (request.Slug ?? string.Empty).Trim().ToLowerInvariant();

            if (!_slugService.IsValidUserProvidedSlug(requested))
                return BadRequest(new { message = "Slug invalide : 3-30 caractères, a-z, 0-9 ou tirets, sans tirets consécutifs ni en début/fin." });

            if (requested == user.Slug)
                return BadRequest(new { message = "Ce slug est déjà le vôtre." });

            bool isAdmin = Roles.Rank(user.Role) >= Roles.Rank(Roles.Admin);

            if (!isAdmin && user.SlugChangedAt.HasValue)
            {
                DateTime nextAllowed = user.SlugChangedAt.Value.Add(SlugChangeCooldown);
                if (nextAllowed > DateTime.UtcNow)
                    return BadRequest(new { message = $"Vous pourrez changer votre slug à nouveau le {nextAllowed:yyyy-MM-dd HH:mm} UTC.", nextAllowedAt = nextAllowed });
            }

            if (await _slugService.IsSlugTakenAsync(requested, excludeUserId: user.Id))
                return Conflict(new { message = "Ce slug est déjà pris." });

            user.Slug = requested;
            user.SlugChangedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("USER_SLUG_UPDATED", user.Id, $"User: {user.Email} updated slug to {requested}");
            return Ok(new { message = "Slug mis à jour.", slug = user.Slug });
        }

        [RateLimit(30, 1)]
        [Authorize]
        [HttpPatch("visibility")]
        public async Task<IActionResult> PatchVisibility([FromBody] UpdateVisibilityRequest request)
        {
            string? slug = User.FindFirst(JwtService.SlugClaim)?.Value;
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Slug == slug);
            if (user == null)
                return NotFound(new { message = "Utilisateur introuvable" });

            user.IsPublic = request.IsPublic;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("USER_VISIBILITY_UPDATED", user.Id, $"User: {user.Email} set IsPublic={user.IsPublic}");
            return Ok(new { message = "Visibilité mise à jour.", isPublic = user.IsPublic });
        }

        [RateLimit(30, 1)]
        [Authorize]
        [HttpPatch("language")]
        public async Task<IActionResult> PatchLanguage([FromBody] UpdateLanguageRequest request)
        {
            // On valide systématiquement contre la whitelist : ne jamais faire confiance
            // au code envoyé par le client (cf. spec i18n §7). Canonical normalise la casse.
            string? code = SupportedLanguages.Canonical(request.Language?.Trim());
            if (code == null)
                return BadRequest(new { message = "Langue non supportée." });

            string? slug = User.FindFirst(JwtService.SlugClaim)?.Value;
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Slug == slug);
            if (user == null)
                return NotFound(new { message = "Utilisateur introuvable" });

            user.PreferredLanguage = code;
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("USER_LANGUAGE_UPDATED", user.Id, $"User: {user.Email} -> {code}");
            return Ok(new { message = "Langue mise à jour.", language = code });
        }

        [RateLimit(60, 1)]
        [HttpGet("public/{slug}")]
        public async Task<IActionResult> GetPublicProfile(string slug)
        {
            string normalized = (slug ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(normalized))
                return NotFound();

            User? user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Slug == normalized && u.IsPublic);

            if (user == null)
                return NotFound(new { message = "Profil introuvable ou privé." });

            // Réputation = réactions reçues sur les topics et commentaires de l'utilisateur.
            // Deux comptes paramétrés (pas de N+1), agrégés côté base.
            int topicReactions = await _context.Reactions
                .CountAsync(r => r.Topic != null && r.Topic.AuthorId == user.Id);
            int commentReactions = await _context.Reactions
                .CountAsync(r => r.Comment != null && r.Comment.AuthorId == user.Id);

            return Ok(new PublicProfileResponse(
                user.Slug,
                user.Username,
                user.PdpPath,
                user.CreatedAt,
                user.SupporterSince,
                topicReactions + commentReactions
            ));
        }

        [RateLimit(60, 1)]
        [HttpGet("public/{slug}/pdp")]
        public async Task<IActionResult> GetPublicPdp(string slug)
        {
            string normalized = (slug ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(normalized))
                return NotFound();

            User? user = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Slug == normalized && u.IsPublic);

            if (user == null || string.IsNullOrEmpty(user.PdpPath))
                return NotFound();

            string filePath = Path.Combine(_env.WebRootPath, user.PdpPath);

            if (!System.IO.File.Exists(filePath))
                return NotFound();

            FileExtensionContentTypeProvider provider = new();
            if (!provider.TryGetContentType(filePath, out string? contentType))
                contentType = "application/octet-stream";

            return PhysicalFile(filePath, contentType);
        }

        [RateLimit(10, 1)]
        [Authorize]
        [HttpPatch("pdp")]
        public async Task<IActionResult> UploadFile([FromForm] IFormFile file)
        {
            try
            {
                string? slug = User.FindFirst(JwtService.SlugClaim)?.Value;
                User? user = await _context.Users.FirstOrDefaultAsync(u => u.Slug == slug);
                if (user == null)
                    return NotFound(new { message = "Utilisateur introuvable" });

                string filePath = await _userUploadService.UpdatePdpAsync(file, user);
                user.PdpPath = filePath;
                await _context.SaveChangesAsync();

                await _auditLogger.LogAsync("USER_PDP_UPDATED", user.Id, $"User: {user.Email} updated their profile picture");
                return Ok(new { message = "Fichier téléchargé avec succès.", filePath });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception)
            {
                return StatusCode(500, new { message = "Une erreur est survenue lors du téléchargement du fichier." });
            }
        }

        [RateLimit(120, 1)]
        [Authorize]
        [HttpGet("pdp")]
        public async Task<IActionResult> GetUserPdp()
        {
            string? slug = User.FindFirst(JwtService.SlugClaim)?.Value;
            User? user = await _context.Users.FirstOrDefaultAsync(u => u.Slug == slug);

            if (user == null || string.IsNullOrEmpty(user.PdpPath))
                return NotFound();

            var filePath = Path.Combine(
                _env.WebRootPath,
                user.PdpPath
            );

            if (!System.IO.File.Exists(filePath))
                return NotFound();

            var provider = new FileExtensionContentTypeProvider();

            if (!provider.TryGetContentType(filePath, out var contentType))
            {
                contentType = "application/octet-stream";
            }
            
            return PhysicalFile(filePath, contentType);
        }

        /* Verify */
        [RateLimit(3, 60)]
        [Authorize]
        [HttpPost("send-verify")]
        public async Task<IActionResult> SendVerificationEmail()
        {

            string? slug = User.FindFirst(JwtService.SlugClaim)?.Value;
            User? user = await _context.Users
                .Include(u => u.VerificationToken)
                .FirstOrDefaultAsync(u => u.Slug == slug);

            if (user == null)
                return NotFound(new { message = "Utilisateur introuvable" });

            if (user.IsVerified)
                return BadRequest(new { message = "Votre compte est déjà vérifié." });

            int userId = user.Id;
            string userEmail = user.Email;

            _backgroundTaskQueue.Enqueue(async token =>
            {
                using IServiceScope scope = _scopeFactory.CreateScope();

                AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                IMailSender mailSender = scope.ServiceProvider.GetRequiredService<IMailSender>();
                
                User? persistedUser = await db.Users
                    .Include(u => u.VerificationToken)
                    .FirstOrDefaultAsync(u => u.Id == userId, token);
                
                if( persistedUser == null) return;
                    
                if (persistedUser.VerificationToken != null)
                {
                    db.VerificationTokens.Remove(persistedUser.VerificationToken);
                }
                

                // Crée un verification-token : le plain token part dans l'email, seul le hash SHA-256 est stocké
                (string plainToken, VerificationToken verificationToken) = VerifyTokenFactory.CreateVerifyToken(persistedUser);
                db.VerificationTokens.Add(verificationToken);
                await db.SaveChangesAsync();

                // Envoie l’email de vérification
                string baseUrl = _config["App:BaseUrl"]
                    ?? throw new Exception("App:BaseUrl manquant");
                string appName = _config["App:Name"]
                    ?? throw new Exception("App:Name manquant");

                EmailContent emailContent = EmailFormateur.FormateVerificationEmail(
                    appName,
                    baseUrl,
                    persistedUser,
                    plainToken
                );
                
                await mailSender.SendEmailAsync(persistedUser.Email, emailContent.Subject, emailContent.Body);   
            });
            
            await _auditLogger.LogAsync("VERIFY_EMAIL_SENT", userId, $"User: {userEmail} received verification email");
            return Ok(new { message = "Email de vérification envoyé." });
        }

        [RateLimit(20, 1)]
        [HttpPost("verify")]
        public async Task<IActionResult> VerifyEmail([FromQuery] string token)
        {
            if (string.IsNullOrWhiteSpace(token))
                return BadRequest(new { message = "Token de vérification invalide." });

            string tokenHash = TokenHasher.Hash(token);

            var verifyToken = await _context.VerificationTokens
                .Include(vt => vt.User)
                .FirstOrDefaultAsync(vt => vt.Token == tokenHash);

            if (verifyToken == null)
                return BadRequest(new { message = "Token de vérification invalide." });

            if(verifyToken.IsExpired())
                return BadRequest(new { message = "Token de vérification expiré." });
            
            User user = verifyToken.User;
            if (user == null)
                return NotFound(new { message = "Utilisateur introuvable pour ce token." });

            user.IsVerified = true;
            _context.VerificationTokens.Remove(verifyToken);
            await _context.SaveChangesAsync();

            await _auditLogger.LogAsync("USER_EMAIL_VERIFIED", user.Id, $"User: {user.Email} verified their email");
            return Ok(new { message = "Compte vérifié avec succès." });
        }
    }

    
}
