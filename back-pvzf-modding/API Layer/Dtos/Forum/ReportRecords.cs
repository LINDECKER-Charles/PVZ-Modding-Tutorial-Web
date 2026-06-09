using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Forum;

namespace BoilerplateJWT.API_Layer.Dtos.Forum
{
    /// <summary>Corps d'un signalement polymorphe (motif obligatoire). Cf. feature 26/34.</summary>
    public record ReportRequest(string? Reason);

    /// <summary>Corps de la résolution d'un signalement (note de modération optionnelle). Cf. feature 34.</summary>
    public record ResolveReportRequest(string? Note);

    /// <summary>
    /// Signalement, vue modérateur (liste paginée admin). Contexte minimal et homogène
    /// pour trancher quel que soit le type de cible : extrait + lien navigable + auteur du
    /// signalement + état de résolution. Cf. feature 34.
    /// </summary>
    public record ReportItem(
        int Id,
        ReportTargetType TargetType,
        int TargetId,
        string? TargetExcerpt,
        string? TargetLink,
        UserPreview Reporter,
        string Reason,
        ReportStatus Status,
        DateTime CreatedAt,
        DateTime? ResolvedAt,
        UserPreview? ResolvedBy);
}
