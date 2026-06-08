using System.Globalization;

namespace BoilerplateJWT.Infrastructure.Services.Application.I18n
{
    /// <inheritdoc cref="ILanguageResolver"/>
    public sealed class LanguageResolver : ILanguageResolver
    {
        // Alias région/script -> code supporté. Couvre les pièges navigateurs : toutes les
        // variantes chinoises (y compris le traditionnel zh-TW/zh-HK) replient sur zh-Hans.
        private static readonly IReadOnlyDictionary<string, string> Aliases =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["zh"]      = "zh-Hans",
                ["zh-CN"]   = "zh-Hans",
                ["zh-SG"]   = "zh-Hans",
                ["zh-Hans"] = "zh-Hans",
                ["zh-TW"]   = "zh-Hans", // traditionnel -> simplifié (cf. spec §2)
                ["zh-HK"]   = "zh-Hans",
                ["zh-Hant"] = "zh-Hans",
            };

        public string Resolve(string? explicitChoice, string? userPreference, string? acceptLanguageHeader)
        {
            if (SupportedLanguages.Canonical(explicitChoice) is { } explicitCanonical)
                return explicitCanonical;
            if (SupportedLanguages.Canonical(userPreference) is { } prefCanonical)
                return prefCanonical;
            return FromAcceptLanguage(acceptLanguageHeader);
        }

        public string FromAcceptLanguage(string? header)
        {
            if (string.IsNullOrWhiteSpace(header))
                return SupportedLanguages.Default;

            List<string> ranked = header
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(ParseRange)
                .Where(x => x.Quality > 0 && !string.IsNullOrEmpty(x.Culture))
                // OrderBy stable : préserve l'ordre d'apparition à q égal (l'en-tête est
                // déjà ordonné par préférence quand les q sont identiques).
                .OrderByDescending(x => x.Quality)
                .Select(x => x.Culture)
                .ToList();

            // 1) Match exact / alias direct (fr == fr, zh-CN -> zh-Hans).
            foreach (string culture in ranked)
                if (Normalize(culture) is { } norm)
                    return norm;

            // 2) Match neutre : on retire la région (fr-CA -> fr, en-GB -> en).
            foreach (string culture in ranked)
            {
                string neutral = culture.Split('-')[0];
                if (Normalize(neutral) is { } norm)
                    return norm;
            }

            return SupportedLanguages.Default;
        }

        private static (string Culture, double Quality) ParseRange(string part)
        {
            string[] seg = part.Split(';');
            string culture = seg[0].Trim();
            double quality = 1.0;

            for (int i = 1; i < seg.Length; i++)
            {
                string token = seg[i].Trim();
                if (token.StartsWith("q=", StringComparison.OrdinalIgnoreCase)
                    && double.TryParse(token[2..], NumberStyles.Any, CultureInfo.InvariantCulture, out double parsed))
                {
                    quality = parsed;
                    break;
                }
            }

            return (culture, quality);
        }

        /// <summary>
        /// Normalise une culture vers un code supporté (alias d'abord, puis match direct).
        /// Retourne <c>null</c> si non supportée.
        /// </summary>
        private static string? Normalize(string culture)
        {
            if (Aliases.TryGetValue(culture, out string? mapped))
                return mapped;
            return SupportedLanguages.Canonical(culture);
        }
    }
}
