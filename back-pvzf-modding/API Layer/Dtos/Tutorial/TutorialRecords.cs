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
        List<ContentBlockInput>? Blocks = null, int? Difficulty = null);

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

    /// <summary>Image d'un bloc <c>image</c>/<c>gallery</c>. <c>Alt</c> obligatoire (a11y).</summary>
    public record MediaImage(string Url, string? Caption = null, string? Alt = null);

    /// <summary>Paire avant/après d'un bloc <c>compare</c>.</summary>
    public record CompareMedia(string BeforeUrl, string AfterUrl, string? BeforeLabel = null, string? AfterLabel = null);

    /// <summary>Cible d'un lien de traduction (slug d'un autre contenu du même groupe).</summary>
    public record LinkTranslationRequest(string TargetSlug);

    /// <summary>URL renvoyée par l'upload de média de tutoriel (POST /api/tutorial/media).</summary>
    public record MediaUploadResponse(string Url);

    /// <summary>Liste ordonnée d'ids (modules du cursus, ou lessons d'un module).</summary>
    public record ReorderRequest(IReadOnlyList<int> OrderedIds);

    /// <summary>
    /// Filtre de lecture du cursus. <c>AllLanguages</c> ignore le filtre de langue ;
    /// <c>IncludeDrafts</c> n'est honoré que pour un appelant MODDER+.
    /// </summary>
    public record TutorialQuery(string? Language = null, bool AllLanguages = false, bool IncludeDrafts = false);

    // --- Sorties ---

    public record ModuleListItem(
        int Id, string Slug, string Title, string? Summary, int Order,
        string Language, int LessonCount, ContentStatus Status);

    public record ModuleDetail(
        int Id, string Slug, string Title, string? Summary, int Order, string Language,
        ContentStatus Status, UserPreview Author, DateTime CreatedAt, DateTime? UpdatedAt,
        IReadOnlyList<LessonListItem> Lessons,
        Guid? TranslationGroupId, IReadOnlyList<TranslationLink> Translations);

    /// <summary>Autre version publiée d'un même groupe de traduction (hors soi-même).</summary>
    public record TranslationLink(string Language, string Slug, string Title);

    public record LessonListItem(
        int Id, string Slug, string Title, string? Summary, int Order,
        int? ReadingMinutes, int? Difficulty, ContentStatus Status);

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
