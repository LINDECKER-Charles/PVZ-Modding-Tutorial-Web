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
    }
}
