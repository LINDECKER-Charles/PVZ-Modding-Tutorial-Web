using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;
using BoilerplateJWT.Domain.Authorization;
using BoilerplateJWT.Infrastructure.Services.Application.Tutorial;
using BoilerplateJWT.Infrastructure.Services.Security.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.API_Layer.Controllers.Tutorial
{
    /// <summary>
    /// Export/import d'un module au format ZIP (feature 14). Réservé à <c>ModdeurPolicy</c>.
    /// </summary>
    [ApiController]
    [Route("api/tutorial/modules")]
    [Authorize(Roles = Roles.ModdeurPolicy)]
    public class ModuleTransferController : ControllerBase
    {
        // Limite de taille pour les uploads d'import (50 Mo) : borne l'archive entrante.
        private const long MaxImportBytes = 50L * 1024 * 1024;

        private readonly IModuleTransferService _transfer;

        public ModuleTransferController(IModuleTransferService transfer)
        {
            _transfer = transfer;
        }

        /// <summary>
        /// GET /api/tutorial/modules/{id}/export
        /// → archive ZIP (module.json + media/). 200 application/zip, 404 (module absent ou
        /// brouillon d'un tiers) ou 400.
        /// </summary>
        [HttpGet("{id:int}/export")]
        [RateLimit(20, 1)]
        public async Task<IActionResult> Export(int id)
        {
            ServiceResult<ModuleExportFile> result =
                await _transfer.ExportAsync(User.GetUserId(), Roles.RoleOf(User), id);

            if (result.Success && result.Data != null)
                return File(result.Data.Bytes, "application/zip", result.Data.FileName);

            return result.ErrorKind == ServiceErrorKind.NotFound
                ? NotFound(new { message = result.Message })
                : BadRequest(new { message = result.Message });
        }

        /// <summary>
        /// POST /api/tutorial/modules/import/preview (multipart: file)
        /// → ImportPreview (sans persistance). 200 ou 400.
        /// </summary>
        [HttpPost("import/preview")]
        [RateLimit(30, 1)]
        [RequestSizeLimit(MaxImportBytes)]
        public async Task<IActionResult> Preview([FromForm] IFormFile? file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { message = "Aucun fichier fourni." });

            await using Stream stream = file.OpenReadStream();
            ServiceResult<ImportPreview> result =
                await _transfer.PreviewAsync(Roles.RoleOf(User), stream, file.FileName);

            return result.Success && result.Data != null
                ? Ok(result.Data)
                : BadRequest(new { message = result.Message });
        }

        /// <summary>
        /// POST /api/tutorial/modules/import (multipart: file, mode=upsert|create)
        /// → ImportReport. Transactionnel. 200 ou 400.
        /// </summary>
        [HttpPost("import")]
        [RateLimit(10, 1)]
        [RequestSizeLimit(MaxImportBytes)]
        public async Task<IActionResult> Import([FromForm] IFormFile? file, [FromForm] string mode = "upsert")
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { message = "Aucun fichier fourni." });

            await using Stream stream = file.OpenReadStream();
            ServiceResult<ImportReport> result =
                await _transfer.ImportAsync(User.GetUserId(), Roles.RoleOf(User), stream, file.FileName, mode);

            return result.Success && result.Data != null
                ? Ok(result.Data)
                : BadRequest(new { message = result.Message });
        }
    }
}
