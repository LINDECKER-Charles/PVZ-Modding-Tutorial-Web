using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// Export d'un module en archive ZIP autoportante (<c>module.json</c> + dossier <c>media/</c>)
    /// et réimport transactionnel sur une autre instance. Identité par slug+langue, IDs régénérés,
    /// médias réécrits. Inclut aussi la duplication locale d'un module.
    /// </summary>
    public interface IModuleTransferService
    {
        /// <summary>Construit l'archive ZIP d'un module (module.json + media/).</summary>
        Task<ServiceResult<ModuleExportFile>> ExportAsync(
            int actorId, string? actorRole, int moduleId);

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

        /// <summary>
        /// Duplique un module existant en une copie locale indépendante. Le contenu profond du module
        /// source (leçons + blocs ordonnés + fichiers médias) est cloné dans un nouveau module forcé
        /// en brouillon, dans la MÊME langue, dont l'auteur est l'appelant. Les fichiers médias sont
        /// COPIÉS physiquement (indépendance : supprimer un module ne casse pas l'autre) et leurs URLs
        /// réécrites. Réservé MODDER+ ou auteur de la source. Transactionnel (tout ou rien).
        /// Data = slug du module créé (pour redirection vers l'édition, où la langue pourra être changée).
        /// </summary>
        Task<ServiceResult<string>> DuplicateModuleAsync(
            int actorId, string? actorRole, int sourceModuleId, CancellationToken ct = default);
    }

    /// <summary>Archive prête à être téléchargée : octets du ZIP + nom de fichier suggéré.</summary>
    public record ModuleExportFile(byte[] Bytes, string FileName);
}
