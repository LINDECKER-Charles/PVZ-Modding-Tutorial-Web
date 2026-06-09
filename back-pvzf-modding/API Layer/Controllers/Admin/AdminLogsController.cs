using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Logs;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Admin
{
    /// <summary>
    /// Export des logs applicatifs (feature 17). Réservé ADMIN+ : les logs peuvent
    /// contenir des données sensibles, l'accès est strictement tracé. L'archive est
    /// streamée (ZIP en flux) pour ne pas saturer la mémoire sur de gros volumes.
    /// </summary>
    [Authorize(Roles = Roles.AdminPolicy)]
    [RateLimit(10, 1)]
    [ApiController]
    [Route("api/admin/logs")]
    public class AdminLogsController : ControllerBase
    {
        private readonly ILogArchiveService _archive;
        private readonly IAuditLogger _auditLogger;

        public AdminLogsController(ILogArchiveService archive, IAuditLogger auditLogger)
        {
            _archive = archive;
            _auditLogger = auditLogger;
        }

        [HttpGet("download")]
        public async Task<IActionResult> Download(
            [FromQuery] DateTime? from,
            [FromQuery] DateTime? to,
            CancellationToken ct)
        {
            if (from.HasValue && to.HasValue && from.Value.Date > to.Value.Date)
                return BadRequest(new { message = "La date de début doit précéder la date de fin." });

            // Journalisation explicite : LogAsync(action,…) construit une entrée avec
            // Method=GET qui serait filtrée par FileAuditLogger (GET ignoré). On passe
            // donc une entrée manuelle marquée EXPORT pour garantir la trace.
            await _auditLogger.LogAsync(new AuditLogEntry
            {
                Action = "ADMIN_LOGS_DOWNLOADED",
                UserId = User.GetUserIdOrNull(),
                Method = "EXPORT",
                Path = HttpContext.Request.Path.Value,
                Ip = HttpContext.Connection.RemoteIpAddress?.ToString(),
                Message = $"Logs export requested (from={from:yyyy-MM-dd}, to={to:yyyy-MM-dd})"
            });

            string filename = $"logs-{DateTime.UtcNow:yyyyMMdd-HHmmss}.zip";
            Response.ContentType = "application/zip";
            Response.Headers.ContentDisposition = $"attachment; filename=\"{filename}\"";

            // Écriture directe dans le flux de réponse : pas de buffer intermédiaire.
            await _archive.WriteArchiveAsync(Response.Body, from, to, ct);
            return new EmptyResult();
        }
    }
}
