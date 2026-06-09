using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Storage;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Admin
{
    /// <summary>
    /// Statistiques d'occupation de <c>wwwroot</c> (feature 19). Lecture mémoïsée et
    /// recalcul forcé audité, réservés ADMIN+.
    /// </summary>
    [Authorize(Roles = Roles.AdminPolicy)]
    [RateLimit(60, 1)]
    [ApiController]
    [Route("api/admin/storage")]
    public class AdminStorageController : ControllerBase
    {
        private readonly IStorageStatsService _storage;
        private readonly IAuditLogger _auditLogger;

        public AdminStorageController(IStorageStatsService storage, IAuditLogger auditLogger)
        {
            _storage = storage;
            _auditLogger = auditLogger;
        }

        [HttpGet]
        public async Task<IActionResult> Get(CancellationToken ct)
        {
            StorageStats stats = await _storage.GetAsync(ct);
            return Ok(stats);
        }

        [HttpPost("recalculate")]
        public async Task<IActionResult> Recalculate(CancellationToken ct)
        {
            StorageStats stats = await _storage.RecalculateAsync(ct);

            await _auditLogger.LogAsync(
                "ADMIN_STORAGE_RECALCULATED",
                User.GetUserIdOrNull(),
                $"Storage recomputed: {stats.TotalFiles} files, {stats.TotalBytes} bytes");

            return Ok(stats);
        }
    }
}
