using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;

namespace BoilerplateJWT.Tests.Controllers.Forum
{
    /// <summary>
    /// Implémentation virtuelle d'<see cref="IReportService"/> renvoyant des succès neutres ;
    /// les tests surchargent uniquement la méthode dont ils ont besoin.
    /// </summary>
    public class StubReportService : IReportService
    {
        public virtual Task<ServiceResult> ReportTopic(int reporterId, string? reporterRole, int topicId, string? reason)
            => Task.FromResult(ServiceResult.Ok("ok"));

        public virtual Task<ServiceResult> ReportComment(int reporterId, string? reporterRole, int commentId, string? reason)
            => Task.FromResult(ServiceResult.Ok("ok"));

        public virtual Task<ServiceResult> ReportMessage(int reporterId, string? reporterRole, int messageId, string? reason)
            => Task.FromResult(ServiceResult.Ok("ok"));

        public virtual Task<PagedResult<ReportItem>> GetReports(int page, int pageSize, ReportStatus? status, ReportTargetType? type)
            => Task.FromResult(new PagedResult<ReportItem>(new List<ReportItem>(), 0, pageSize, 0));

        public virtual Task<ServiceResult> ResolveReport(int moderatorId, int reportId, bool approved, string? note)
            => Task.FromResult(ServiceResult.Ok("ok"));
    }
}
