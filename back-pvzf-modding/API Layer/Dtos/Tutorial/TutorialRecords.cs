using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Tutorial;

namespace BoilerplateJWT.API_Layer.Dtos.Tutorial
{
    // --- Entrées ---

    public record CreateModuleRequest(string Title, string? Summary, string? Language, bool Publish);
    public record UpdateModuleRequest(string? Title, string? Summary, ContentStatus? Status);

    public record CreateLessonRequest(
        string Title, string? Summary, bool Publish,
        string? BodyMarkdown = null,
        List<ContentBlockInput>? Blocks = null, int? Difficulty = null,
        // PP-T3 : langue du mini-cours. Absent -> défaut = langue du module porteur.
        string? Language = null);

    public record UpdateLessonRequest(
        string? Title, string? Summary, string? BodyMarkdown, ContentStatus? Status,
        List<ContentBlockInput>? Blocks = null, int? Difficulty = null);

    /// <summary>
    /// Bloc de contenu soumis (entrée). <c>Id</c> peut être omis/0 pour un nouveau bloc.
    /// Seuls les champs correspondant au <c>Type</c> sont lus ; les autres sont ignorés.
    /// </summary>
    public record ContentBlockInput(
        int Id,
        int Order,
        ContentBlockType Type,
        string? Markdown = null,
        string? Code = null,
        string? Language = null,
        string? FileName = null,
        VideoProvider? VideoProvider = null,
        string? VideoUrl = null,
        string? VideoTitle = null,
        string? CalloutVariant = null,
        string? Heading = null,
        IReadOnlyList<MediaImage>? Images = null,
        CompareMedia? Compare = null);

    /// <summary>
    /// Image d'un bloc <c>image</c>/<c>gallery</c>. <c>Alt</c> obligatoire (a11y/SEO, refusé si vide).
    /// Feature 02 : <c>Srcset</c>/<c>Width</c>/<c>Height</c> optionnels et rétrocompatibles, fournis
    /// par l'upload (dérivés WebP), pour un rendu &lt;img srcset&gt; responsive sans CLS. Null/0 =
    /// non disponible (média externe ou généré avant la feature) : le front retombe sur <c>Url</c>.
    /// </summary>
    public record MediaImage(
        string Url,
        string? Caption = null,
        string? Alt = null,
        string? Srcset = null,
        int? Width = null,
        int? Height = null);

    /// <summary>
    /// Paire avant/après d'un bloc <c>compare</c>. <c>BeforeAlt</c>/<c>AfterAlt</c> obligatoires
    /// (a11y/SEO, refusés si vides) — distincts des labels (overlay visuel).
    /// </summary>
    public record CompareMedia(
        string BeforeUrl,
        string AfterUrl,
        string? BeforeLabel = null,
        string? AfterLabel = null,
        string? BeforeAlt = null,
        string? AfterAlt = null);

    /// <summary>Cible d'un lien de traduction (slug d'un autre contenu du même groupe).</summary>
    public record LinkTranslationRequest(string TargetSlug);

    /// <summary>
    /// Demande de duplication d'un mini-cours dans <c>TargetLanguage</c> (PP-T3) : crée une copie
    /// brouillon (blocs inclus) dans la langue cible, rattachée au même groupe de traduction.
    /// </summary>
    public record CreateLessonTranslationRequest(string TargetLanguage);

    /// <summary>Mini-cours traduit fraîchement dupliqué (brouillon), de quoi ouvrir son édition.</summary>
    public record CreatedLessonTranslation(int Id, string Slug, string Language);

    /// <summary>
    /// Demande de création d'une version traduite (clone d'amorçage) dans <c>Language</c>
    /// (code BCP-47 ∈ SupportedLanguages). Le contenu profond n'est pas dupliqué (cf. feature 14).
    /// </summary>
    public record CreateTranslationRequest(string Language);

    /// <summary>
    /// Version traduite fraîchement créée (brouillon), de quoi ouvrir l'édition côté front.
    /// </summary>
    public record CreatedTranslation(int Id, string Slug, string Language);

    /// <summary>
    /// Réponse de l'upload de média de tutoriel (POST /api/tutorial/media). <c>Url</c> reste le champ
    /// principal (WebP pleine taille, repli sur l'original si la génération a échoué) pour compat ;
    /// feature 02 ajoute <c>Srcset</c> (vide si repli) + <c>Width</c>/<c>Height</c> de l'original.
    /// </summary>
    public record MediaUploadResponse(string Url, string Srcset = "", int Width = 0, int Height = 0);

    /// <summary>Liste ordonnée d'ids (modules du cursus, ou lessons d'un module).</summary>
    public record ReorderRequest(IReadOnlyList<int> OrderedIds);

    /// <summary>
    /// Filtre de lecture du cursus. <c>AllLanguages</c> ignore le filtre de langue ;
    /// <c>IncludeDrafts</c> n'est honoré que pour un appelant MODDER+.
    /// </summary>
    public record TutorialQuery(string? Language = null, bool AllLanguages = false, bool IncludeDrafts = false);

    // --- Sorties ---

    /// <summary>
    /// <c>Language</c> = langue par défaut du module (PP-T3, pré-remplissage). <c>Languages</c> =
    /// langues réellement couvertes = DISTINCT(lessons.Language) visibles par l'appelant.
    /// </summary>
    public record ModuleListItem(
        int Id, string Slug, string Title, string? Summary, int Order,
        string Language, int LessonCount, ContentStatus Status,
        IReadOnlyList<string> Languages);

    public record ModuleDetail(
        int Id, string Slug, string Title, string? Summary, int Order, string Language,
        ContentStatus Status, UserPreview Author, DateTime CreatedAt, DateTime? UpdatedAt,
        IReadOnlyList<LessonListItem> Lessons,
        Guid? TranslationGroupId, IReadOnlyList<TranslationLink> Translations,
        // PP-T3 : langues dérivées des mini-cours (DISTINCT), pour les badges côté front.
        IReadOnlyList<string> Languages);

    /// <summary>Autre version publiée d'un même groupe de traduction (hors soi-même).</summary>
    public record TranslationLink(string Language, string Slug, string Title);

    /// <summary>
    /// Candidat à lier comme traduction (autocomplete d'édition, feature FIX-5). Vue allégée :
    /// juste de quoi afficher/sélectionner un module cible (id, slug, titre, langue).
    /// </summary>
    public record ModuleTranslationCandidate(int Id, string Slug, string Title, string Language);

    public record LessonListItem(
        int Id, string Slug, string Title, string? Summary, int Order,
        int? ReadingMinutes, int? Difficulty, ContentStatus Status,
        // PP-T3 : langue propre du mini-cours (badge/filtrage côté front).
        string Language);

    public record LessonDetail(
        int Id, string Slug, int ModuleId, string ModuleSlug, string Title, string? Summary,
        string BodyMarkdown, int Order, int? ReadingMinutes, int? Difficulty, ContentStatus Status,
        string Language, UserPreview Author, DateTime CreatedAt, DateTime? UpdatedAt,
        LessonNav? Previous, LessonNav? Next,
        string? DiscussionTopicSlug, int DiscussionModderCount,
        IReadOnlyList<ContentBlockDto> ContentBlocks,
        Guid? TranslationGroupId, IReadOnlyList<TranslationLink> Translations);

    /// <summary>
    /// Bloc de contenu en sortie. Pour une vidéo, <c>VideoId</c> est l'identifiant extrait
    /// (le front construit l'iframe à partir du provider + id) et <c>VideoUrl</c> l'URL canonique.
    /// </summary>
    public record ContentBlockDto(
        int Id,
        int Order,
        ContentBlockType Type,
        string? Markdown,
        string? Code,
        string? Language,
        string? FileName,
        VideoProvider? VideoProvider,
        string? VideoUrl,
        string? VideoId,
        string? VideoTitle,
        string? CalloutVariant,
        string? Heading,
        IReadOnlyList<MediaImage>? Images = null,
        CompareMedia? Compare = null);

    public record LessonNav(string Slug, string Title);

    // --- Historique des versions ---

    /// <summary>Entrée de liste de l'historique des versions d'un mini-cours.</summary>
    public record LessonVersionListItem(int VersionNumber, UserPreview Editor, DateTime CreatedAt);

    /// <summary>Snapshot complet d'une version restaurable.</summary>
    public record LessonVersionDetail(
        int VersionNumber, string Title, string? Summary, int? Difficulty,
        IReadOnlyList<ContentBlockDto> Blocks, DateTime CreatedAt, UserPreview Editor);

    // --- Progression ---

    /// <summary>Corps de l'upsert de progression : état cible (seen/done).</summary>
    public record SetLessonProgressRequest(LessonProgressState State);

    /// <summary>Élément de progression renvoyé au front (camelCase : lessonId/state).</summary>
    public record LessonProgressItem(int LessonId, LessonProgressState State);
}
