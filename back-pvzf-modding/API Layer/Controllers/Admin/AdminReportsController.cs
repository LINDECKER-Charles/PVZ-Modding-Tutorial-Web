using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Forum;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Admin
{
    /// <summary>
    /// File des signalements de sujets, vue modération (MODDER+). Lecture seule paginée :
    /// le traitement (masquer/résoudre) passe par les endpoints de modération existants. Cf. feature 26.
    /// </summary>
    [ApiController]
    [Route("api/admin/reports")]
    [Authorize(Roles = Roles.ModerationPolicy)]
    [RateLimit(60, 1)]
    public class AdminReportsController : ControllerBase
    {
        private readonly IReportService _reportService;

        public AdminReportsController(IReportService reportService)
        {
            _reportService = reportService;
        }

        [HttpGet]
        public async Task<IActionResult> ListOpen([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            PagedResult<TopicReportItem> reports = await _reportService.GetOpenReports(page, pageSize);
            return Ok(reports);
        }
    }
}
