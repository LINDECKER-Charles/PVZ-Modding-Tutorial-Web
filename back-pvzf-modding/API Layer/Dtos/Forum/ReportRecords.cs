using BoilerplateJWT.API_Layer.Dtos.Users;

namespace BoilerplateJWT.API_Layer.Dtos.Forum
{
    /// <summary>Corps du signalement d'un sujet (motif obligatoire). Cf. feature 26.</summary>
    public record ReportTopicRequest(string? Reason);

    /// <summary>
    /// Signalement ouvert, vue modérateur (liste paginée admin). Contexte minimal pour
    /// trancher : sujet visé (slug navigable + titre + auteur) et auteur du signalement.
    /// </summary>
    public record TopicReportItem(
        int Id,
        int TopicId,
        string TopicSlug,
        string TopicTitle,
        UserPreview TopicAuthor,
        UserPreview Reporter,
        string Reason,
        DateTime CreatedAt);
}
