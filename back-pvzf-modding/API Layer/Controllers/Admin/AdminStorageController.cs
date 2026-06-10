using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Storage;
using BoilerplateJWT.Infrastructure.Services.External.Logger;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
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

        /// <summary>
        /// Liste paginée des images servies statiquement sous un sous-dossier de <c>wwwroot</c>
        /// (visualisation, feature FIX-4). Tri par date de modification décroissante.
        /// Anti-path-traversal côté service : un <paramref name="folder"/> sortant de
        /// <c>wwwroot</c> renvoie 400. Les médias de message (gatés) sont exclus.
        /// </summary>
        [HttpGet("images")]
        public async Task<IActionResult> Images(
            [FromQuery] string? folder = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 24,
            CancellationToken ct = default)
        {
            PagedResult<StorageImageItem>? result = await _storage.ListImagesAsync(folder, page, pageSize, ct);
            if (result == null)
                return BadRequest(new { message = "Dossier invalide." });

            return Ok(result);
        }

        /// <summary>
        /// Explorateur de fichiers (feature 38) : parcourt un répertoire de <c>wwwroot</c>
        /// (sous-dossiers + fichiers), trié et paginé, avec fil d'Ariane. <paramref name="path"/>
        /// vide = racine. Anti-path-traversal côté service : un chemin sortant de <c>wwwroot</c>
        /// renvoie 400 (ProblemDetails). Chaque parcours est journalisé dans l'audit (RGPD).
        /// </summary>
        [HttpGet("browse")]
        public async Task<IActionResult> Browse(
            [FromQuery] string? path = null,
            [FromQuery] string? sortBy = null,
            [FromQuery] bool desc = false,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50,
            CancellationToken ct = default)
        {
            StorageBrowseResult? result = await _storage.BrowseAsync(path, sortBy, desc, page, pageSize, ct);
            if (result == null)
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Chemin invalide.",
                    Detail = "Le chemin demandé sort de wwwroot ou n'existe pas."
                });

            await _auditLogger.LogAsync(new AuditLogEntry
            {
                Action = "ADMIN_STORAGE_BROWSE",
                UserId = User.GetUserIdOrNull(),
                Method = "VIEW",
                Path = path,
                Ip = HttpContext.Connection.RemoteIpAddress?.ToString(),
                Message = $"Storage browse: path='{result.CurrentPath}', {result.TotalCount} entries"
            });

            return Ok(result);
        }

        /// <summary>
        /// Téléchargement / aperçu d'un fichier de <c>wwwroot</c> (feature 38), en STREAMING
        /// (FileStream asynchrone, pas de chargement intégral en mémoire). Par défaut
        /// <c>Content-Disposition: attachment</c> ; avec <paramref name="inline"/>=true et un
        /// type aperçuable sous la borne de taille texte, <c>Content-Disposition: inline</c>.
        /// Anti-path-traversal / fichier inexistant : 400 (ProblemDetails). Accès journalisé.
        /// </summary>
        [HttpGet("file")]
        public async Task<IActionResult> File(
            [FromQuery] string? path = null,
            [FromQuery] bool inline = false,
            CancellationToken ct = default)
        {
            if (!_storage.TryResolveFile(path, out StorageFileResolved file))
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Fichier introuvable ou chemin invalide.",
                    Detail = "Le chemin demandé ne désigne pas un fichier valide sous wwwroot."
                });

            await _auditLogger.LogAsync(new AuditLogEntry
            {
                Action = "ADMIN_STORAGE_FILE_ACCESS",
                UserId = User.GetUserIdOrNull(),
                Method = "EXPORT",
                Path = path,
                Ip = HttpContext.Connection.RemoteIpAddress?.ToString(),
                Message = $"Storage file access: '{file.FileName}' ({file.Bytes} bytes, inline={inline})"
            });

            // Aperçu inline autorisé uniquement pour les types affichables et sous la borne de taille
            // (texte) : au-delà, ou type non aperçuable, on force le téléchargement (attachment).
            bool serveInline = inline && IsInlinePreviewable(file.ContentType, file.Bytes);

            var stream = new FileStream(
                file.FullPath, FileMode.Open, FileAccess.Read, FileShare.Read,
                bufferSize: 81920, options: FileOptions.Asynchronous);

            // fileDownloadName non null -> attachment ; null + Content-Disposition inline -> aperçu.
            if (serveInline)
            {
                Response.Headers.ContentDisposition = $"inline; filename=\"{file.FileName}\"";
                return base.File(stream, file.ContentType);
            }

            return base.File(stream, file.ContentType, file.FileName);
        }

        /// <summary>
        /// Aperçuable inline : images (tout type), ou texte/JSON sous la borne de taille (évite
        /// de streamer un énorme fichier texte dans une balise d'aperçu). Le reste -> téléchargement.
        /// </summary>
        private bool IsInlinePreviewable(string contentType, long bytes)
        {
            if (contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                return true;

            bool textual =
                contentType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
                || contentType.Equals("application/json", StringComparison.OrdinalIgnoreCase)
                || contentType.Equals("application/xml", StringComparison.OrdinalIgnoreCase)
                || contentType.EndsWith("+json", StringComparison.OrdinalIgnoreCase)
                || contentType.EndsWith("+xml", StringComparison.OrdinalIgnoreCase);

            return textual && bytes <= _storage.InlinePreviewMaxBytes;
        }
    }
}
