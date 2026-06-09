using System.Security.Claims;
using BoilerplateJWT.Domain.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.Tests.Controllers
{
    /// <summary>
    /// Outils partagés pour les tests unitaires directs de controllers : fabrication d'un
    /// <see cref="ClaimsPrincipal"/> authentifié (NameIdentifier + Role + langue), montage du
    /// <see cref="ControllerContext"/> et raccourcis d'assertion sur les <see cref="IActionResult"/>.
    /// </summary>
    public static class ControllerTestHelpers
    {
        public const string LangClaim = "lang";

        public static ClaimsPrincipal MakePrincipal(int? id, string? role = null, string? language = null)
        {
            List<Claim> claims = new();
            if (id.HasValue)
                claims.Add(new Claim(ClaimTypes.NameIdentifier, id.Value.ToString()));
            if (role != null)
                claims.Add(new Claim(ClaimTypes.Role, role));
            if (language != null)
                claims.Add(new Claim(LangClaim, language));

            return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        }

        /// <summary>Principal anonyme (aucune identité authentifiée).</summary>
        public static ClaimsPrincipal Anonymous() => new(new ClaimsIdentity());

        public static T WithUser<T>(this T controller, ClaimsPrincipal principal, HttpContext? httpContext = null)
            where T : ControllerBase
        {
            HttpContext ctx = httpContext ?? new DefaultHttpContext();
            ctx.User = principal;
            controller.ControllerContext = new ControllerContext { HttpContext = ctx };
            return controller;
        }

        public static T WithHttpContext<T>(this T controller, HttpContext httpContext)
            where T : ControllerBase
        {
            controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
            return controller;
        }

        // ----------------------------- Assertions -----------------------------

        public static TValue OkValue<TValue>(IActionResult result)
        {
            OkObjectResult ok = Xunit.Assert.IsType<OkObjectResult>(result);
            return Xunit.Assert.IsType<TValue>(ok.Value);
        }

        public static object OkBody(IActionResult result)
        {
            OkObjectResult ok = Xunit.Assert.IsType<OkObjectResult>(result);
            return ok.Value!;
        }

        public static TValue BadRequestValue<TValue>(IActionResult result)
        {
            BadRequestObjectResult bad = Xunit.Assert.IsType<BadRequestObjectResult>(result);
            return Xunit.Assert.IsType<TValue>(bad.Value);
        }
    }
}
