using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Entities.Forum;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    /// <summary>
    /// Signalements polymorphes par les membres (sujet, commentaire, message privé) :
    /// enregistrement (anti-doublon par reporter/type/cible ouvert), consultation modérateur
    /// paginée et résolution. Alimente la file de modération (cf. feature 26/34). Audit et
    /// validation appliqués dans le service.
    /// </summary>
    public interface IReportService
    {
        /// <summary>Enregistre un signalement de sujet. Motif obligatoire ; doublon ouvert ignoré (succès idempotent).</summary>
        Task<ServiceResult> ReportTopic(int reporterId, string? reporterRole, int topicId, string? reason);

        /// <summary>Enregistre un signalement de commentaire. Motif obligatoire ; doublon ouvert ignoré (succès idempotent).</summary>
        Task<ServiceResult> ReportComment(int reporterId, string? reporterRole, int commentId, string? reason);

        /// <summary>
        /// Enregistre un signalement de message privé. Le reporter doit être participant de la
        /// conversation. Motif obligatoire ; doublon ouvert ignoré (succès idempotent).
        /// </summary>
        Task<ServiceResult> ReportMessage(int reporterId, string? reporterRole, int messageId, string? reason);

        /// <summary>
        /// File de signalements paginée, du plus récent au plus ancien, avec contexte enrichi
        /// (extrait + lien navigable). Filtres optionnels par statut et type de cible (MODERATEUR+).
        /// </summary>
        Task<PagedResult<ReportItem>> GetReports(int page, int pageSize, ReportStatus? status, ReportTargetType? type);

        /// <summary>
        /// Traite un signalement : <paramref name="approved"/> ⇒ Resolved, sinon Rejected.
        /// Renseigne résolveur, horodatage et note. Idempotent : échoue si déjà traité.
        /// </summary>
        Task<ServiceResult> ResolveReport(int moderatorId, int reportId, bool approved, string? note);
    }
}
