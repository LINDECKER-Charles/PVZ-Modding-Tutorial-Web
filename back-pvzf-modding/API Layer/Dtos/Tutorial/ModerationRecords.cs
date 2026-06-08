using BoilerplateJWT.API_Layer.Dtos.Forum;

namespace BoilerplateJWT.API_Layer.Dtos.Tutorial
{
    /// <summary>Buckets de contenus (mini-cours + topics) d'une section du dashboard MODDER.</summary>
    public record ModerationBucket(
        IReadOnlyList<LessonListItem> Lessons,
        IReadOnlyList<TopicListItem> Topics);

    /// <summary>
    /// Tableau de bord MODDER+. <c>MyDrafts</c> = brouillons de l'appelant ;
    /// <c>NeedsReview</c> = brouillons d'autrui (ADMIN+ uniquement, vide sinon) ;
    /// <c>RecentlyUpdated</c> = contenus publiés mis à jour dans les 30 derniers jours.
    /// </summary>
    public record ModerationDashboard(
        ModerationBucket MyDrafts,
        ModerationBucket NeedsReview,
        ModerationBucket RecentlyUpdated);
}
