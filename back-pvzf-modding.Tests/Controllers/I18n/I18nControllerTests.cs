using BoilerplateJWT.API_Layer.Controllers.I18n;
using BoilerplateJWT.API_Layer.Dtos.I18n;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Xunit;

namespace BoilerplateJWT.Tests.Controllers.I18n
{
    public class I18nControllerTests
    {
        private sealed class FakeLanguageResolver : ILanguageResolver
        {
            public (string? explicitChoice, string? userPreference, string? acceptLanguage) LastResolve;
            public string ResolveReturn = "en";

            public string Resolve(string? explicitChoice, string? userPreference, string? acceptLanguageHeader)
            {
                LastResolve = (explicitChoice, userPreference, acceptLanguageHeader);
                return ResolveReturn;
            }

            public string FromAcceptLanguage(string? header) => "en";
        }

        [Fact]
        public void GetLanguages_ReturnsAllSupportedLanguages()
        {
            I18nController controller = new(new FakeLanguageResolver());

            IActionResult result = controller.GetLanguages();

            OkObjectResult ok = Assert.IsType<OkObjectResult>(result);
            List<LanguageDto> body = Assert.IsAssignableFrom<IEnumerable<LanguageDto>>(ok.Value).ToList();
            Assert.Equal(SupportedLanguages.All.Count, body.Count);
            Assert.Contains(body, l => l.Code == SupportedLanguages.Default);
        }

        [Fact]
        public void Detect_UsesQueryThenCookie_AndUserClaim()
        {
            FakeLanguageResolver resolver = new() { ResolveReturn = "fr" };
            I18nController controller = new(resolver);

            DefaultHttpContext ctx = new();
            ctx.Request.QueryString = new QueryString("?lang=fr");
            ctx.Request.Headers.AcceptLanguage = "de,en;q=0.5";
            ctx.User = new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(JwtService.LangClaim, "es") }, "test"));
            controller.ControllerContext = new ControllerContext { HttpContext = ctx };

            IActionResult result = controller.Detect();

            DetectedLanguageResponse body = ControllerTestHelpers.OkValue<DetectedLanguageResponse>(result);
            Assert.Equal("fr", body.Language);
            Assert.Equal(("fr", "es", "de,en;q=0.5"), resolver.LastResolve);
        }

        [Fact]
        public void Detect_FallsBackToCookie_WhenNoQuery()
        {
            FakeLanguageResolver resolver = new();
            I18nController controller = new(resolver);

            DefaultHttpContext ctx = new();
            ctx.Request.Headers.Cookie = "lang=pl";
            controller.ControllerContext = new ControllerContext { HttpContext = ctx };

            IActionResult result = controller.Detect();

            ControllerTestHelpers.OkValue<DetectedLanguageResponse>(result);
            // explicitChoice should be the cookie value (no query present)
            Assert.Equal("pl", resolver.LastResolve.explicitChoice);
        }
    }
}
