using BoilerplateJWT.API_Layer.Dtos;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>
    /// Duplication locale d'un module (clonage profond leçons + blocs + fichiers médias).
    /// Sous-service de <see cref="IModuleTransferService"/> (façade conservée pour les contrôleurs).
    /// </summary>
    public interface IModuleDuplicationService
    {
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
}
