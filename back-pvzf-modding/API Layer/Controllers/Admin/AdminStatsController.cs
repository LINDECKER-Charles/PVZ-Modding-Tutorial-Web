using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Stats;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Admin
{
    /// <summary>
    /// Couche analytique du back-office (feature 35) : KPIs, séries temporelles, distributions
    /// et trafic agrégés. Lecture seule, réservée ADMIN+. Ces endpoints renvoient des
    /// <b>données</b> anonymisées (aucun texte d'UI, aucun PII) ; les libellés sont traduits
    /// côté front. Le paramètre <c>days</c> est borné [1..90] ; hors borne -&gt; ProblemDetails.
    /// </summary>
    [Authorize(Roles = Roles.AdminPolicy)]
    [RateLimit(60, 1)]
    [ApiController]
    [Route("api/admin/stats")]
    public class AdminStatsController : ControllerBase
    {
        private const int MinDays = 1;
        private const int MaxDays = 90;

        private readonly IAdminStatsService _stats;

        public AdminStatsController(IAdminStatsService stats) => _stats = stats;

        [HttpGet("overview")]
        public async Task<IActionResult> Overview(CancellationToken ct) =>
            Ok(await _stats.GetOverviewAsync(ct));

        [HttpGet("signups")]
        public async Task<IActionResult> Signups([FromQuery] int days = 30, CancellationToken ct = default)
        {
            if (!IsValidDays(days)) return InvalidDays();
            return Ok(await _stats.GetSignupsAsync(days, ct));
        }

        [HttpGet("content")]
        public async Task<IActionResult> Content([FromQuery] int days = 14, CancellationToken ct = default)
        {
            if (!IsValidDays(days)) return InvalidDays();
            return Ok(await _stats.GetContentTrendAsync(days, ct));
        }

        [HttpGet("reports")]
        public async Task<IActionResult> Reports([FromQuery] int days = 14, CancellationToken ct = default)
        {
            if (!IsValidDays(days)) return InvalidDays();
            return Ok(await _stats.GetReportsTrendAsync(days, ct));
        }

        [HttpGet("distributions")]
        public async Task<IActionResult> Distributions(CancellationToken ct) =>
            Ok(await _stats.GetDistributionsAsync(ct));

        [HttpGet("traffic")]
        public async Task<IActionResult> Traffic([FromQuery] int days = 30, CancellationToken ct = default)
        {
            if (!IsValidDays(days)) return InvalidDays();

            IReadOnlyList<MethodCount> methods = await _stats.GetTrafficByMethodAsync(days, ct);
            IReadOnlyList<EndpointHit> top = await _stats.GetTopEndpointsAsync(days, 7, ct);
            return Ok(new AdminTraffic(methods, top));
        }

        private static bool IsValidDays(int days) => days is >= MinDays and <= MaxDays;

        private IActionResult InvalidDays() =>
            Problem(
                detail: $"Le paramètre 'days' doit être compris entre {MinDays} et {MaxDays}.",
                statusCode: StatusCodes.Status400BadRequest,
                title: "Paramètre invalide");
    }
}
