namespace BoilerplateJWT.Infrastructure.Services.Application.I18n
{
    /// <summary>
    /// Résout la langue effective d'une requête selon la chaîne de priorité :
    /// choix explicite (cookie/query) -> préférence du compte -> Accept-Language -> repli.
    /// Sans état : enregistrable en singleton.
    /// </summary>
    public interface ILanguageResolver
    {
        /// <summary>
        /// Applique la chaîne complète de résolution. Le premier code supporté gagne.
        /// Le résultat est toujours un code supporté (canonique), jamais null.
        /// </summary>
        string Resolve(string? explicitChoice, string? userPreference, string? acceptLanguageHeader);

        /// <summary>
        /// Résout uniquement à partir de l'en-tête <c>Accept-Language</c> (cas anonyme).
        /// Retourne <see cref="SupportedLanguages.Default"/> si rien ne matche.
        /// </summary>
        string FromAcceptLanguage(string? header);
    }
}
