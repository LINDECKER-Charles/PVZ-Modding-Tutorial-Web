using System.Security.Claims;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using Microsoft.AspNetCore.Localization;

namespace BoilerplateJWT.Infrastructure.Services.Application.I18n
{
    /// <summary>
    /// Provider <see cref="RequestLocalization"/> qui réutilise la chaîne de résolution
    /// applicative (cookie/query -> claim <c>lang</c> -> Accept-Language) afin que
    /// <see cref="System.Globalization.CultureInfo.CurrentUICulture"/> reflète la langue
    /// effective. Placé en tête des providers, donc avant les providers par défaut.
    /// </summary>
    public sealed class ResolvedLanguageCultureProvider : RequestCultureProvider
    {
        private readonly ILanguageResolver _resolver;

        public ResolvedLanguageCultureProvider(ILanguageResolver resolver) => _resolver = resolver;

        public override Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
        {
            string? explicitChoice = httpContext.Request.Query["lang"].FirstOrDefault()
                ?? httpContext.Request.Cookies["lang"];
            string? userPreference = httpContext.User?.FindFirst(JwtService.LangClaim)?.Value;
            string? acceptLanguage = httpContext.Request.Headers.AcceptLanguage.ToString();

            string resolved = _resolver.Resolve(explicitChoice, userPreference, acceptLanguage);
            return Task.FromResult<ProviderCultureResult?>(new ProviderCultureResult(resolved, resolved));
        }
    }
}
