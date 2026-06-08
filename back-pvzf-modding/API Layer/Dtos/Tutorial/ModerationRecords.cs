using BoilerplateJWT.API_Layer.Dtos.Forum;

namespace BoilerplateJWT.API_Layer.Dtos.Tutorial
{
    /// <summary>Buckets de contenus (mini-cours + topics) d'une section de la modération admin.</summary>
    public record ModerationBucket(
        IReadOnlyList<LessonListItem> Lessons,
        IReadOnlyList<TopicListItem> Topics);

    /// <summary>
    /// File de modération ADMIN. <c>NeedsReview</c> = brouillons rédigés par d'autres que
    /// l'admin appelant (à relire) ; <c>TeamDrafts</c> = tous les brouillons en attente
    /// (vue d'ensemble de l'équipe), mini-cours et topics confondus.
    /// </summary>
    public record AdminModerationDashboard(
        ModerationBucket NeedsReview,
        ModerationBucket TeamDrafts);
}
