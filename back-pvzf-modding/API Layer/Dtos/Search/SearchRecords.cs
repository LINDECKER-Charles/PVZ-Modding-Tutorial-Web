using BoilerplateJWT.API_Layer.Dtos.Forum;

namespace BoilerplateJWT.API_Layer.Dtos.Search
{
    /// <summary>Périmètre de la recherche unifiée.</summary>
    public enum SearchScope
    {
        All,
        Tutorial,
        Forum
    }

    /// <summary>
    /// Mini-cours renvoyé par la recherche (publié). <c>ReadingMinutes</c> reflète
    /// l'estimation stockée sur le mini-cours.
    /// </summary>
    public record SearchLessonItem(
        string Slug,
        string Title,
        string ModuleSlug,
        string ModuleTitle,
        string Language,
        int? ReadingMinutes);

    /// <summary>Entrée du nuage de tags : libellé du tag + nombre de topics associés.</summary>
    public record SearchTagItem(string Tag, int Count);

    /// <summary>
    /// Résultat agrégé de la recherche unifiée. Les <c>Topics</c> réutilisent la
    /// projection de liste du forum (<see cref="TopicListItem"/>) sans duplication.
    /// </summary>
    public record SearchResult(
        IReadOnlyList<SearchLessonItem> Lessons,
        IReadOnlyList<TopicListItem> Topics,
        IReadOnlyList<SearchTagItem> Tags);
}
