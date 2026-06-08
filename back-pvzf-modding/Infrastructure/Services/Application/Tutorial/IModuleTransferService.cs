using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// Export d'un module (+ ses traductions optionnelles) en archive ZIP autoportante
    /// (<c>module.json</c> + dossier <c>media/</c>) et réimport transactionnel sur une autre
    /// instance. Identité par slug+langue, IDs régénérés, médias réécrits. Feature 14.
    /// </summary>
    public interface IModuleTransferService
    {
        /// <summary>
        /// Construit l'archive ZIP d'un module. Si <paramref name="withTranslations"/> et que le
        /// module appartient à un groupe de traduction, exporte toutes ses versions.
        /// </summary>
        Task<ServiceResult<ModuleExportFile>> ExportAsync(
            int actorId, string? actorRole, int moduleId, bool withTranslations);

        /// <summary>
        /// Analyse un fichier (.zip ou .json) sans rien persister : parse <c>module.json</c>,
        /// valide le <c>schemaVersion</c> et renvoie un résumé (modules, leçons, médias).
        /// </summary>
        Task<ServiceResult<ImportPreview>> PreviewAsync(
            string? actorRole, Stream fileStream, string fileName);

        /// <summary>
        /// Importe un fichier (.zip ou .json) de façon transactionnelle (tout ou rien).
        /// <paramref name="mode"/> ∈ { <c>upsert</c>, <c>create</c> }. Idempotent en upsert.
        /// </summary>
        Task<ServiceResult<ImportReport>> ImportAsync(
            int actorId, string? actorRole, Stream fileStream, string fileName, string mode);
    }

    /// <summary>Archive prête à être téléchargée : octets du ZIP + nom de fichier suggéré.</summary>
    public record ModuleExportFile(byte[] Bytes, string FileName);
}
