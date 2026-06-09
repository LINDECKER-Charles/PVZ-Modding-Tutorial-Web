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

            // ZipArchive flushe son répertoire central de façon SYNCHRONE au Dispose. Kestrel
            // interdit l'IO synchrone sur le corps de réponse : écrire directement dans
            // Response.Body lève une exception APRÈS le début du stream et coupe la connexion
            // (ERR_INCOMPLETE_CHUNKED_ENCODING côté client). On assemble donc l'archive dans un
            // fichier temporaire (IO synchrone autorisée sur disque), puis on la renvoie en flux
            // asynchrone. DeleteOnClose purge le fichier dès la fin de l'envoi. Pas de chargement
            // intégral en mémoire : staging disque -> stream async.
            string tempPath = Path.GetTempFileName();
            try
            {
                await using var staging = new FileStream(
                    tempPath, FileMode.Create, FileAccess.Write, FileShare.None,
                    bufferSize: 81920, useAsync: true);
                await _archive.WriteArchiveAsync(staging, from, to, ct);
            }
            catch
            {
                System.IO.File.Delete(tempPath);
                throw;
            }

            var download = new FileStream(
                tempPath, FileMode.Open, FileAccess.Read, FileShare.Read,
                bufferSize: 81920, options: FileOptions.Asynchronous | FileOptions.DeleteOnClose);
            return File(download, "application/zip", filename);
        }
    }
}
