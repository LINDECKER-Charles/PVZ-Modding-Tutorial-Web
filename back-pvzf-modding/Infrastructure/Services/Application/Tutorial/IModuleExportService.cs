using BoilerplateJWT.API_Layer.Dtos;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// Export d'un module en archive ZIP autoportante (<c>module.json</c> + dossier <c>media/</c>).
    /// Sous-service de <see cref="IModuleTransferService"/> (façade conservée pour les contrôleurs).
    /// </summary>
    public interface IModuleExportService
    {
        /// <summary>Construit l'archive ZIP d'un module (module.json + media/).</summary>
        Task<ServiceResult<ModuleExportFile>> ExportAsync(
            int actorId, string? actorRole, int moduleId);
    }
}
