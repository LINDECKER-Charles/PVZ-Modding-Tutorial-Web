namespace BoilerplateJWT.API_Layer.Errors
{
    /// <summary>
    /// Contrat d'erreur normalisé exposé au client, aligné sur RFC 7807
    /// (ProblemDetails). On conserve un record dédié plutôt que de sérialiser
    /// directement <see cref="Microsoft.AspNetCore.Mvc.ProblemDetails"/> afin de
    /// figer le schéma JSON du contrat d'API indépendamment du type framework.
    /// </summary>
    /// <param name="Status">Code HTTP (ex. 400, 401, 500).</param>
    /// <param name="Title">Libellé court et stable de la catégorie d'erreur.</param>
    /// <param name="Detail">
    /// Message métier en 4xx ; message générique en 5xx (jamais d'<c>ex.Message</c> brut).
    /// </param>
    public record ApiError(
        int Status,
        string Title,
        string Detail
    );
}
