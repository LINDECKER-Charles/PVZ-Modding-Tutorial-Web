namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups
{
    /// <summary>Objet courant du bucket (dernière version, hors marqueurs de suppression).</summary>
    public sealed record BackupStoredObject(string Key, long Bytes, DateTimeOffset LastModified);

    /// <summary>
    /// Stockage hors hôte des archives. Le bucket verrouille chaque version (COMPLIANCE) : une
    /// suppression ne pose qu'un marqueur, la version reste récupérable jusqu'à l'expiration du
    /// verrou puis du cycle de vie — l'API ne peut détruire aucune archive.
    /// </summary>
    public interface IBackupStore
    {
        Task UploadAsync(string key, string filePath, CancellationToken ct);

        Task<IReadOnlyList<BackupStoredObject>> ListAsync(string prefix, CancellationToken ct);

        Task DeleteAsync(string key, CancellationToken ct);
    }
}
