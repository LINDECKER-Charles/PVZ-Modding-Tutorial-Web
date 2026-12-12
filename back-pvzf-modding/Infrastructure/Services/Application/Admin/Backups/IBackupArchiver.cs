namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups
{
    /// <summary>Ce qu'une archive contient en clair : octets lus et nombre de fichiers.</summary>
    public sealed record BackupArchiveStats(long PlainBytes, int Files);

    /// <summary>
    /// Produit une archive chiffrée sur disque, en flux : jamais l'archive entière en mémoire
    /// (l'API tourne sous une limite mémoire stricte).
    /// </summary>
    public interface IBackupArchiver
    {
        Task<BackupArchiveStats> CreateAsync(BackupContent content, string destinationPath, CancellationToken ct);
    }

    /// <summary>
    /// Échec attendu d'une passe (outil absent, code de sortie, refus du bucket) : son message ne
    /// porte aucun secret et peut être montré au super-admin.
    /// </summary>
    public sealed class BackupException : Exception
    {
        public BackupException(string message, Exception? inner = null) : base(message, inner) { }
    }
}
