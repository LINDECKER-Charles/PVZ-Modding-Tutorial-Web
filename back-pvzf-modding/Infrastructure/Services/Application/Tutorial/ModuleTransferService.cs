using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// FAÇADE de l'export/import/duplication d'un module. Voir <see cref="IModuleTransferService"/>.
    /// Le contrat public (contrôleurs) est inchangé ; l'implémentation est découpée par
    /// responsabilité :
    /// - <see cref="IModuleExportService"/> : construction de l'archive ZIP (module.json + media/).
    /// - <see cref="IModuleImportService"/> : prévisualisation + import transactionnel.
    /// - <see cref="IModuleDuplicationService"/> : duplication locale (clonage profond + médias).
    /// La lecture/validation de l'archive (parse, compat, normalisation legacy, bornes, enums) est
    /// centralisée dans <see cref="ModuleArchiveCodec"/> (sans état), et la plomberie média partagée
    /// (copie physique, rollback, réécriture d'URLs) dans <see cref="ModuleMediaTransfer"/>.
    /// </summary>
    public class ModuleTransferService : IModuleTransferService
    {
        /// <summary>Version courante du schéma d'archive (détail : <see cref="ModuleArchiveCodec"/>).</summary>
        public const string SchemaVersion = ModuleArchiveCodec.SchemaVersion;

        private readonly IModuleExportService _export;
        private readonly IModuleImportService _import;
        private readonly IModuleDuplicationService _duplication;

        public ModuleTransferService(
            IModuleExportService export,
            IModuleImportService import,
            IModuleDuplicationService duplication)
        {
            _export = export;
            _import = import;
            _duplication = duplication;
        }

        public Task<ServiceResult<ModuleExportFile>> ExportAsync(
            int actorId, string? actorRole, int moduleId)
            => _export.ExportAsync(actorId, actorRole, moduleId);

        public Task<ServiceResult<ImportPreview>> PreviewAsync(
            string? actorRole, Stream fileStream, string fileName)
            => _import.PreviewAsync(actorRole, fileStream, fileName);

        public Task<ServiceResult<ImportReport>> ImportAsync(
            int actorId, string? actorRole, Stream fileStream, string fileName, string mode)
            => _import.ImportAsync(actorId, actorRole, fileStream, fileName, mode);

        public Task<ServiceResult<string>> DuplicateModuleAsync(
            int actorId, string? actorRole, int sourceModuleId, CancellationToken ct = default)
            => _duplication.DuplicateModuleAsync(actorId, actorRole, sourceModuleId, ct);
    }
}
