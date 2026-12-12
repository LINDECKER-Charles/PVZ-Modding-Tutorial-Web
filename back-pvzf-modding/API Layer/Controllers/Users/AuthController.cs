using System.Security.Claims;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.API_Layer.Middleware;
using BoilerplateJWT.Infrastructure.Services.Application.Users;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Users
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private static readonly TimeSpan AccessTokenLifetime = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(7);

        private readonly IAuthService _authService;
        private readonly IWebHostEnvironment _env;

        public AuthController(IAuthService authService, IWebHostEnvironment env)
        {
            _authService = authService;
            _env = env;
        }

        [RateLimit(200, 1)]
        [Authorize]
        [HttpGet]
        public IActionResult GetMe()
        {
            string? email = User.FindFirst(ClaimTypes.Email)?.Value;
            string? role = User.FindFirst(ClaimTypes.Role)?.Value;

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
            AuthResult result = await _authService.LoginAsync(request);
            if (!result.Succeeded)
                return Unauthorized(new { message = result.ErrorMessage });

            return CompleteAuth(result.Tokens!);
        }

        [RateLimit(30, 1)]
        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh()
        {
            string? refreshToken = Request.Cookies[AuthCookieNames.RefreshToken(_env)];

            AuthResult result = await _authService.RefreshAsync(refreshToken);
            if (!result.Succeeded)
                return Unauthorized(new { message = result.ErrorMessage });

            return CompleteAuth(result.Tokens!);
        }

        [RateLimit(30, 1)]
        [HttpPost("logout")]
        public async Task<IActionResult> Logout()
        {
            string? refreshToken = Request.Cookies[AuthCookieNames.RefreshToken(_env)];
            await _authService.LogoutAsync(refreshToken);

            // Les options (Path, Secure, SameSite, HttpOnly) DOIVENT matcher celles
            // utilisées à l'émission — sinon le navigateur traite le Set-Cookie de
            // suppression comme un nouveau cookie distinct et l'ancien reste en place.
            CookieOptions deleteOptions = AuthCookieOptionsFactory.BuildDeleteCookieOptions(_env);
            Response.Cookies.Delete(AuthCookieNames.AccessToken(_env), deleteOptions);
            Response.Cookies.Delete(AuthCookieNames.RefreshToken(_env), deleteOptions);

            return Ok(new { message = "Déconnexion réussie" });
        }

        [RateLimit(3, 60)]
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            AuthResult result = await _authService.RegisterAsync(request, Request.Headers.AcceptLanguage.ToString());
            if (!result.Succeeded)
                return BadRequest(new { message = result.ErrorMessage });

            return CompleteAuth(result.Tokens!);
        }

        /// <summary>
        /// Pose les cookies d'auth, propage l'identité pour l'audit et renvoie le rôle.
        /// </summary>
        private OkObjectResult CompleteAuth(AuthTokens tokens)
        {
            Response.Cookies.Append(
                AuthCookieNames.AccessToken(_env),
                tokens.AccessToken,
                AuthCookieOptionsFactory.BuildAuthCookieOptions(_env, AccessTokenLifetime));

            Response.Cookies.Append(
                AuthCookieNames.RefreshToken(_env),
                tokens.RefreshToken,
                AuthCookieOptionsFactory.BuildAuthCookieOptions(_env, RefreshTokenLifetime));

            HttpContext.Items[AuditLogMiddleware.AuditUserIdKey] = tokens.UserId;

            return Ok(new { role = tokens.Role });
        }
    }
}
