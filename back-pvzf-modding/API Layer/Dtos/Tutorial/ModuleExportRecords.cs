namespace BoilerplateJWT.API_Layer.Dtos.Tutorial
{
    // =====================================================================================
    // Contrat d'échange export/import d'un module (feature 14). Versionné par SchemaVersion.
    // Identité par slug (+ langue) ; les IDs auto-incrémentés ne sont JAMAIS transportés et
    // sont régénérés à l'import. L'ordre des leçons/blocs est préservé via les champs Order.
    // =====================================================================================

    /// <summary>
    /// Racine de l'archive <c>module.json</c>. <see cref="SchemaVersion"/> est obligatoire et
    /// vérifié à l'import (refus net si incompatible). <see cref="Modules"/> contient le module
    /// exporté et, si <c>withTranslations</c>, les autres versions de son groupe de traduction.
    /// </summary>
    public record ModuleExport(
        string SchemaVersion,
        ExportMetadata Metadata,
        IReadOnlyList<ModuleNode> Modules);

    /// <summary>Métadonnées informatives d'export (non utilisées pour la logique d'import).</summary>
    public record ExportMetadata(
        DateTime ExportedAt,
        string? AppVersion,
        string? SourceInstance);

    /// <summary>
    /// Module sérialisé. <see cref="TranslationKey"/> est une clé opaque (l'ancien
    /// <c>TranslationGroupId</c> en string) servant UNIQUEMENT à re-lier les modules d'un même
    /// groupe au sein de l'archive ; l'ancien Guid n'est jamais réinjecté tel quel en base.
    /// </summary>
    /// <summary>
    /// Module sérialisé. Depuis SchemaVersion 2.0 (PP-T3), la langue n'est plus portée ici mais
    /// sur chaque <see cref="LessonNode"/> ; <see cref="Language"/> est conservé en lecture pour
    /// la rétro-compat des archives 1.x (langue propagée à chaque leçon à l'import). En écriture il
    /// reflète <c>Module.Language</c> (langue par défaut) à titre informatif.
    /// </summary>
    public record ModuleNode(
        string Slug,
        string Title,
        string? Summary,
        int Order,
        string Status,
        string? Language,
        string? TranslationKey,
        IReadOnlyList<LessonNode> Lessons);

    /// <summary>
    /// Mini-cours sérialisé avec ses blocs ordonnés. <see cref="Language"/> (PP-T3, SchemaVersion 2.0)
    /// porte la langue du mini-cours ; nullable pour ingérer les archives 1.x (langue alors héritée
    /// du module à l'import).
    /// </summary>
    public record LessonNode(
        string Slug,
        string Title,
        string? Summary,
        string? BodyMarkdown,
        int Order,
        string Status,
        int? ReadingMinutes,
        int? Difficulty,
        string? TranslationKey,
        IReadOnlyList<BlockNode> Blocks,
        string? Language = null);

    /// <summary>
    /// Bloc de contenu sérialisé : reflet fidèle des colonnes de <c>ContentBlock</c>. Les URLs
    /// médias (<see cref="ImagesJson"/>, <see cref="CompareBeforeUrl"/>, <see cref="CompareAfterUrl"/>)
    /// sont réécrites à l'import selon la table de remappage des fichiers de l'archive.
    /// </summary>
    public record BlockNode(
        string Type,
        int Order,
        string? Markdown = null,
        string? Code = null,
        string? Language = null,
        string? FileName = null,
        string? ImagesJson = null,
        string? VideoProvider = null,
        string? VideoUrl = null,
        string? VideoId = null,
        string? VideoTitle = null,
        string? CalloutVariant = null,
        string? Heading = null,
        string? CompareBeforeUrl = null,
        string? CompareAfterUrl = null,
        string? CompareBeforeLabel = null,
        string? CompareAfterLabel = null,
        string? CompareBeforeAlt = null,
        string? CompareAfterAlt = null);

    // --- Rapport d'import ---

    public record ImportReport(
        string SchemaVersion,
        IReadOnlyList<ModuleImportResult> Modules,
        int MediaImported,
        IReadOnlyList<string> Warnings);

    /// <summary><see cref="Action"/> ∈ { created, updated }.</summary>
    public record ModuleImportResult(
        string Slug,
        string Action,
        int Lessons,
        int Blocks);

    // --- Prévisualisation (sans persistance) ---

    public record ImportPreview(
        string SchemaVersion,
        bool Compatible,
        IReadOnlyList<ModulePreview> Modules,
        int MediaCount);

    public record ModulePreview(
        string Slug,
        string Title,
        string Language,
        int LessonCount);
}
