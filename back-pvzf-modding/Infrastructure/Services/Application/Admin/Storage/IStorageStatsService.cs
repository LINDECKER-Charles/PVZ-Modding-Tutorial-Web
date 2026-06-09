using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Admin;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Storage
{
    /// <summary>
    /// Calcule l'occupation disque de <c>wwwroot</c> (total, répartition dossier/extension,
    /// top fichiers). Le scan récursif étant I/O-lourd, le résultat est mémoïsé
    /// (<see cref="IMemoryCache"/>) avec un TTL ; <see cref="RecalculateAsync"/> force le refresh.
    /// </summary>
    public interface IStorageStatsService
    {
        /// <summary>Renvoie l'instantané, depuis le cache s'il est encore valide.</summary>
        Task<StorageStats> GetAsync(CancellationToken ct = default);

        /// <summary>Recalcule de force et remplace l'entrée de cache.</summary>
        Task<StorageStats> RecalculateAsync(CancellationToken ct = default);

        /// <summary>
        /// Énumère (récursivement) les fichiers image servis statiquement sous le sous-dossier
        /// <paramref name="folder"/> de <c>wwwroot</c>, triés par date de modification décroissante,
        /// paginés. <paramref name="folder"/> vide = racine de <c>wwwroot</c>. Anti-path-traversal :
        /// retourne null si <paramref name="folder"/> sort de <c>wwwroot</c> (rooted / <c>..</c>).
        /// </summary>
        Task<PagedResult<StorageImageItem>?> ListImagesAsync(
            string? folder, int page, int pageSize, CancellationToken ct = default);
    }
}
