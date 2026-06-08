namespace BoilerplateJWT.Infrastructure.Services.Application.I18n
{
    /// <summary>
    /// Registre statique des langues supportées. Ajouter une langue = changement de
    /// code, PAS de migration : <see cref="User.PreferredLanguage"/> et
    /// <see cref="Topic.Language"/> stockent simplement un code BCP-47 validé ici.
    /// </summary>
    public static class SupportedLanguages
    {
        /// <summary>Repli ultime quand aucune langue ne matche.</summary>
        public const string Default = "en";

        /// <summary>code BCP-47 -> (nom natif, nom anglais).</summary>
        public static readonly IReadOnlyDictionary<string, (string Native, string English)> All =
            new Dictionary<string, (string Native, string English)>(StringComparer.OrdinalIgnoreCase)
            {
                ["zh-Hans"] = ("简体中文", "Chinese (Simplified)"),
                ["en"]      = ("English", "English"),
                ["es"]      = ("Español", "Spanish"),
                ["fr"]      = ("Français", "French"),
                ["vi"]      = ("Tiếng Việt", "Vietnamese"),
                ["ja"]      = ("日本語", "Japanese"),
                ["ko"]      = ("한국어", "Korean"),
                ["uk"]      = ("Українська", "Ukrainian"),
            };

        public static bool IsSupported(string? code) =>
            !string.IsNullOrWhiteSpace(code) && All.ContainsKey(code);

        /// <summary>
        /// Retourne le code dans sa casse canonique (ex. "FR" -> "fr", "zh-hans" -> "zh-Hans").
        /// Renvoie <c>null</c> si le code n'est pas supporté. À utiliser avant toute
        /// persistance pour éviter de stocker des variantes de casse divergentes.
        /// </summary>
        public static string? Canonical(string? code)
        {
            if (string.IsNullOrWhiteSpace(code))
                return null;
            foreach (string key in All.Keys)
                if (string.Equals(key, code, StringComparison.OrdinalIgnoreCase))
                    return key;
            return null;
        }
    }
}
