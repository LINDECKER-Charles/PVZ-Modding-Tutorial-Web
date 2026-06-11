using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Tutorial;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// Prévisualisation et import transactionnel d'une archive de module (.zip ou .json).
    /// Identité par slug+langue, IDs régénérés, médias réécrits. Sous-service de
    /// <see cref="IModuleTransferService"/> (façade conservée pour les contrôleurs).
    /// </summary>
    public interface IModuleImportService
    {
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
}
