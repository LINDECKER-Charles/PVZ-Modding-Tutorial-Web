using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    /// <summary>
    /// Signalements de sujets par les membres : enregistrement (anti-doublon par
    /// reporter/topic ouvert) et consultation modérateur paginée. Alimente la file de
    /// modération (cf. feature 05/26). Audit et validation appliqués dans le service.
    /// </summary>
    public interface IReportService
    {
        /// <summary>Enregistre un signalement de sujet. Motif obligatoire ; doublon ouvert ignoré (succès idempotent).</summary>
        Task<ServiceResult> ReportTopic(int reporterId, string? reporterRole, int topicId, string? reason);

        /// <summary>Signalements OUVERTS, du plus récent au plus ancien, paginés, avec contexte (MODDER+).</summary>
        Task<PagedResult<TopicReportItem>> GetOpenReports(int page, int pageSize);
    }
}
