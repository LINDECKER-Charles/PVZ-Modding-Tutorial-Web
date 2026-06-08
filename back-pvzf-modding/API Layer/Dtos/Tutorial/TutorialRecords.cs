using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Tutorial;

namespace BoilerplateJWT.API_Layer.Dtos.Tutorial
{
    // --- Entrées ---

    public record CreateModuleRequest(string Title, string? Summary, string? Language, bool Publish);
    public record UpdateModuleRequest(string? Title, string? Summary, ContentStatus? Status);

    public record CreateLessonRequest(string Title, string? Summary, string BodyMarkdown, bool Publish);
    public record UpdateLessonRequest(string? Title, string? Summary, string? BodyMarkdown, ContentStatus? Status);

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
        IReadOnlyList<LessonListItem> Lessons);

    public record LessonListItem(
        int Id, string Slug, string Title, string? Summary, int Order,
        int? ReadingMinutes, ContentStatus Status);

    public record LessonDetail(
        int Id, string Slug, int ModuleId, string ModuleSlug, string Title, string? Summary,
        string BodyMarkdown, int Order, int? ReadingMinutes, ContentStatus Status,
        string Language, UserPreview Author, DateTime CreatedAt, DateTime? UpdatedAt,
        LessonNav? Previous, LessonNav? Next);

    public record LessonNav(string Slug, string Title);
}
