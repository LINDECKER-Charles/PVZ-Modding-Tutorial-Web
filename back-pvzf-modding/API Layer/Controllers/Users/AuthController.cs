using System.Security.Claims;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.API_Layer.Middleware;
using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Domain.Factories;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using BoilerplateJWT.Infrastructure.Services.Security.Email;
using BoilerplateJWT.Infrastructure.Services.Security.Password;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using BoilerplateJWT.Infrastructure.Services.Security.Token;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BoilerplateJWT.API_Layer.Controllers.Users
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly JwtService _jwtService;
        private readonly IAsyncAuditLogger _asyncAuditLogger;
        private readonly IRefreshService _refreshService;
        private readonly IWebHostEnvironment _env;
        private readonly ISlugService _slugService;
        private readonly ILanguageResolver _languageResolver;

        public AuthController(AppDbContext context, JwtService jwtService, IAsyncAuditLogger asyncAuditLogger, IRefreshService refreshService, IWebHostEnvironment env, ISlugService slugService, ILanguageResolver languageResolver)
        {
            _context = context;
            _jwtService = jwtService;
            _asyncAuditLogger = asyncAuditLogger;
            _refreshService = refreshService;
            _env = env;
            _slugService = slugService;
            _languageResolver = languageResolver;
        }

        [RateLimit(200, 1)]
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> GetMe()
        {
            var email = User.FindFirst(ClaimTypes.Email)?.Value;
            var role = User.FindFirst(ClaimTypes.Role)?.Value;

            return Ok(new
            {
                email,
                role
            });
        }

        [RateLimit(10, 1)]
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            string? email = EmailNormalizer.Normalize(request.Email);
            if (email is null)
                return Unauthorized(new { message = "Identifiants invalides" });

            User? user = await _context.Users
                .Include(u => u.RefreshToken)
                .FirstOrDefaultAsync(u => u.Email == email);
            // Un compte banni ou inexistant renvoie le même message pour éviter
            // toute énumération côté client.
            if (user == null
                || user.Role == "BANNED"
                || !BCrypt.Net.BCrypt.Verify(request.Password, user.Password))
                return Unauthorized(new { message = "Identifiants invalides" });
                
            string tokenJwt = _jwtService.GenerateToken(user);
            string refreshToken = await _refreshService.RefreshTokenAsync(user);

            Response.Cookies.Append("access_token", tokenJwt, new CookieOptions
            {
                HttpOnly = true,
                Secure = !_env.IsDevelopment(),
                SameSite = _env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
                Expires = DateTime.UtcNow.AddMinutes(5)
            });

            Response.Cookies.Append("refresh_token", refreshToken, new CookieOptions
            {
                HttpOnly = true,
                Secure = !_env.IsDevelopment(),
                SameSite = _env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
                Expires = DateTime.UtcNow.AddDays(7)
            });

            HttpContext.Items[AuditLogMiddleware.AuditUserIdKey] = user.Id;
            _asyncAuditLogger.Log("LOGIN", user.Id, $"User: {user.Email} logged in");

            return Ok(new { role = user.Role });
        }

        [RateLimit(30, 1)]
        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh()
        {
            var refreshToken = Request.Cookies["refresh_token"];

            if (string.IsNullOrEmpty(refreshToken))
                return Unauthorized();

            string tokenHash = TokenHasher.Hash(refreshToken);

            User? user = await _context.Users
                .Include(u => u.RefreshToken)
                .FirstOrDefaultAsync(u =>
                    u.RefreshToken != null &&
                    u.RefreshToken.Token == tokenHash
                );
            // Message unifié : "inexistant / expiré / banni" leakaient chacun
            // une info différente côté client (enumeration, statut de ban).
            if (user == null
                || user.RefreshToken == null
                || user.Role == "BANNED"
                || user.RefreshToken.ExpiresAt < DateTime.UtcNow)
                return Unauthorized(new { message = "Session expirée" });
            
            
            string newJwt = _jwtService.GenerateToken(user);
            string newRefresh = await _refreshService.RefreshTokenAsync(user);

            Response.Cookies.Append("access_token", newJwt, new CookieOptions
            {
                HttpOnly = true,
                Secure = !_env.IsDevelopment(),
                SameSite = _env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
                Expires = DateTime.UtcNow.AddMinutes(5)
            });

            Response.Cookies.Append("refresh_token", newRefresh, new CookieOptions
            {
                HttpOnly = true,
                Secure = !_env.IsDevelopment(),
                SameSite = _env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
                Expires = DateTime.UtcNow.AddDays(7)
            });

            HttpContext.Items[AuditLogMiddleware.AuditUserIdKey] = user.Id;
            _asyncAuditLogger.Log("REFRESH", user.Id, $"User: {user.Email} refreshed token");

            return Ok(new { role = user.Role });
        }

        [RateLimit(30, 1)]
        [HttpPost("logout")]
        public async Task<IActionResult> Logout()
        {
            var refreshToken = Request.Cookies["refresh_token"];

            if (!string.IsNullOrEmpty(refreshToken))
            {
                string tokenHash = TokenHasher.Hash(refreshToken);

                User? user = await _context.Users
                    .Include(u => u.RefreshToken)
                    .FirstOrDefaultAsync(u =>
                        u.RefreshToken != null &&
                        u.RefreshToken.Token == tokenHash
                    );

                if (user != null)
                {
                    await _refreshService.InvalidateRefreshTokenAsync(user);
                    HttpContext.Items[AuditLogMiddleware.AuditUserIdKey] = user.Id;
                    _asyncAuditLogger.Log("LOGOUT", user.Id, $"User: {user.Email} logged out");
                }
            }

            // Les options (Path, Secure, SameSite, HttpOnly) DOIVENT matcher celles
            // utilisées à l'émission — sinon le navigateur traite le Set-Cookie de
            // suppression comme un nouveau cookie distinct et l'ancien reste en place.
            CookieOptions deleteOptions = BuildAuthCookieOptions();
            Response.Cookies.Delete("access_token", deleteOptions);
            Response.Cookies.Delete("refresh_token", deleteOptions);

            return Ok(new { message = "Déconnexion réussie" });
        }

        private CookieOptions BuildAuthCookieOptions() => new()
        {
            HttpOnly = true,
            Secure = !_env.IsDevelopment(),
            SameSite = _env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
            Path = "/"
        };

        [RateLimit(3, 60)]
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            if (!EmailNormalizer.IsValid(request.Email))
                return BadRequest(new { message = "Email invalide." });

            PasswordPolicyResult policy = PasswordPolicy.Validate(request.Password);
            if (!policy.IsValid)
                return BadRequest(new { message = policy.Error });

            string normalizedEmail = EmailNormalizer.Normalize(request.Email)!;

            // Pré-check best-effort : la vraie garantie d'unicité vient de
            // l'index unique DB sur User.Email (cf. migration EmailUniqueIndex),
            // qui couvre aussi le TOCTOU entre deux requêtes concurrentes.
            User? existingUser = await _context.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail);
            if (existingUser != null)
                return BadRequest(new { message = "Un compte avec cet email existe déjà." });

            // Crée l'utilisateur
            // Détection robuste de la langue depuis Accept-Language (cf. spec i18n §5.1).
            // Fixée uniquement à l'inscription ; ensuite seul le switcher la modifie.
            string detectedLanguage = _languageResolver.FromAcceptLanguage(
                Request.Headers.AcceptLanguage.ToString());

            RegisterRequest normalized = request with { Email = normalizedEmail };
            User user;
            try
            {
                user = await UserFactory.CreateNewUserAsync(normalized, _slugService);
                user.PreferredLanguage = detectedLanguage;

                _context.Users.Add(user);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // L'index unique DB a rejeté un doublon inséré entre le pré-check et le SaveChanges.
                if (await _context.Users.AnyAsync(u => u.Email == normalizedEmail))
                    return BadRequest(new { message = "Un compte avec cet email existe déjà." });
                throw;
            }

            // Génére un token directement (auto-login)
            string tokenJwt = _jwtService.GenerateToken(user);
            string refreshToken = await _refreshService.RefreshTokenAsync(user);

            Response.Cookies.Append("access_token", tokenJwt, new CookieOptions
            {
                HttpOnly = true,
                Secure = !_env.IsDevelopment(),
                SameSite = _env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
                Expires = DateTime.UtcNow.AddMinutes(5)
            });

            Response.Cookies.Append("refresh_token", refreshToken, new CookieOptions
            {
                HttpOnly = true,
                Secure = !_env.IsDevelopment(),
                SameSite = _env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
                Expires = DateTime.UtcNow.AddDays(7)
            });

            HttpContext.Items[AuditLogMiddleware.AuditUserIdKey] = user.Id;
            _asyncAuditLogger.Log("REGISTER", user.Id, $"User: {user.Email} registered and logged in (lang={user.PreferredLanguage})");

            return Ok(new { role = user.Role });
        }
    }
}
