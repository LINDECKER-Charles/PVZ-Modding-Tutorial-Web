namespace BoilerplateJWT.API_Layer.Dtos.Seo
{
    /// <summary>
    /// Item d'inventaire du contenu publié pour le sitemap dynamique généré par le
    /// front SSR (feature 09). <c>Type</c> est l'une des valeurs attendues côté
    /// front : <c>module</c>, <c>lesson</c> ou <c>topic</c>.
    /// <c>TranslationGroupId</c> permet au front de regrouper les variantes
    /// traduites (hreflang réciproques avec les slugs réels par langue).
    /// </summary>
    public record SitemapInventoryItem(
        string Type,
        string Slug,
        string Language,
        Guid? TranslationGroupId,
        DateTime? UpdatedAt);
}
