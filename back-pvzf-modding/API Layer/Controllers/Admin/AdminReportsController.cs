using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Admin
{
    /// <summary>
    /// File des signalements polymorphes (sujet/commentaire/message), vue modération (MODERATEUR+).
    /// Liste paginée filtrable (statut/type) et traitement (résolution/rejet) avec audit. Cf. feature 34.
    /// </summary>
    [ApiController]
    [Route("api/admin/reports")]
    [Authorize(Roles = Roles.ModerationPolicy)]
    [RateLimit(20, 1)]
    public class AdminReportsController : ControllerBase
    {
        private readonly IReportService _reportService;

        public AdminReportsController(IReportService reportService)
        {
            _reportService = reportService;
        }

        [HttpGet]
        public async Task<IActionResult> List(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] ReportStatus? status = null,
            [FromQuery] ReportTargetType? type = null)
        {
            PagedResult<ReportItem> reports = await _reportService.GetReports(page, pageSize, status, type);
            return Ok(reports);
        }

        [HttpPost("{id:int}/resolve")]
        public async Task<IActionResult> Resolve(int id, [FromBody] ResolveReportRequest? req)
        {
            ServiceResult result = await _reportService.ResolveReport(
                User.GetUserId(), id, approved: true, req?.Note);
            return result.Success ? Ok(result) : BadRequest(result);
        }

        [HttpPost("{id:int}/reject")]
        public async Task<IActionResult> Reject(int id, [FromBody] ResolveReportRequest? req)
        {
            ServiceResult result = await _reportService.ResolveReport(
                User.GetUserId(), id, approved: false, req?.Note);
            return result.Success ? Ok(result) : BadRequest(result);
        }
    }
}
