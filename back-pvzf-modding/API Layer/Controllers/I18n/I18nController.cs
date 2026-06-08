using BoilerplateJWT.API_Layer.Dtos.I18n;
using BoilerplateJWT.Infrastructure.Services.Application.I18n;
using BoilerplateJWT.Infrastructure.Services.Security.Auth;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.I18n
{
    [ApiController]
    [Route("api/i18n")]
    public class I18nController : ControllerBase
    {
        private readonly ILanguageResolver _languageResolver;

        public I18nController(ILanguageResolver languageResolver)
        {
            _languageResolver = languageResolver;
        }

        /// <summary>Liste des langues supportées (code, nom natif, nom anglais) pour le switcher.</summary>
        [HttpGet("languages")]
        [RateLimit(120, 1)]
        public IActionResult GetLanguages()
        {
            IEnumerable<LanguageDto> languages = SupportedLanguages.All
                .Select(kv => new LanguageDto(kv.Key, kv.Value.Native, kv.Value.English));
            return Ok(languages);
        }

        /// <summary>
        /// Renvoie la langue résolue pour la requête courante (cookie/query -> claim -> Accept-Language).
        /// Filet de sécurité pour le tout premier chargement anonyme côté front.
        /// </summary>
        [HttpGet("detect")]
        [RateLimit(120, 1)]
        public IActionResult Detect()
        {
            string? explicitChoice = Request.Query["lang"].FirstOrDefault() ?? Request.Cookies["lang"];
            string? userPreference = User.FindFirst(JwtService.LangClaim)?.Value;
            string acceptLanguage = Request.Headers.AcceptLanguage.ToString();

            string resolved = _languageResolver.Resolve(explicitChoice, userPreference, acceptLanguage);
            return Ok(new DetectedLanguageResponse(resolved));
        }
    }
}
