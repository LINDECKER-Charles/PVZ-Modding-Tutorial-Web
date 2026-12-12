using BoilerplateJWT.Infrastructure.Services.Application.I18n;

namespace BoilerplateJWT.Infrastructure.Services.Application.Payments
{
    /// <summary>
    /// URL de retour des pages Stripe (Checkout, portail de facturation), dérivées de l'origine
    /// publique du site (<c>App:BaseUrl</c>) et de la langue du donateur : une seule source de
    /// vérité par environnement, et le donateur revient dans la langue où il a commencé.
    /// </summary>
    public sealed record DonationReturnUrls(string Success, string Cancel, string History)
    {
        /// <summary>Gabarit Stripe substitué par l'identifiant de session au retour.</summary>
        public const string SessionIdPlaceholder = "{CHECKOUT_SESSION_ID}";

        /// <param name="baseUrl">Origine publique du site (sans chemin), ex. <c>https://exemple.org</c>.</param>
        /// <param name="language">Code langue demandé ; repli sur <paramref name="fallbackLanguage"/> puis la langue par défaut.</param>
        /// <param name="fallbackLanguage">Langue de repli (préférence du compte).</param>
        public static DonationReturnUrls For(string baseUrl, string? language, string? fallbackLanguage = null)
        {
            string lang = SupportedLanguages.Canonical(language)
                ?? SupportedLanguages.Canonical(fallbackLanguage)
                ?? SupportedLanguages.Default;
            string root = $"{baseUrl.TrimEnd('/')}/{Uri.EscapeDataString(lang)}/donation";

            return new DonationReturnUrls(
                Success: $"{root}/success?session_id={SessionIdPlaceholder}",
                Cancel: $"{root}/cancel",
                History: $"{root}/history");
        }
    }
}
