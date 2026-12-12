namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups
{
    public sealed record BackupUploadedArchive(string Key, BackupContent Content, long Bytes, long PlainBytes, int Files);

    public sealed record BackupRunResult(
        BackupTrigger Trigger,
        DateTimeOffset StartedAt,
        DateTimeOffset FinishedAt,
        bool Succeeded,
        IReadOnlyList<BackupUploadedArchive> Archives,
        int Pruned,
        string? Error,
        int? RequestedBy);

    public sealed record BackupRunState(
        bool Running,
        BackupTrigger? Trigger,
        DateTimeOffset? StartedAt,
        BackupRunResult? LastRun);

    public enum BackupStartStatus
    {
        Started,
        Busy,
        NotConfigured
    }

    public sealed record BackupStartOutcome(BackupStartStatus Status, BackupRunState State);

    /// <summary>
    /// Passes applicatives : une seule à la fois (nocturne ou manuelle), état en mémoire pour
    /// le panneau. Le bucket reste la source de vérité des archives : un redémarrage perd l'état
    /// de la dernière passe, jamais ce qu'elle a envoyé.
    /// </summary>
    public interface IBackupService
    {
        BackupRunState GetState();

        /// <summary>
        /// Lance en arrière-plan un instantané complet (base + médias) et rend la main tout de
        /// suite ; refuse si une passe tourne déjà ou si rien n'est configuré.
        /// </summary>
        BackupStartOutcome TryStartManual(int? userId);

        /// <summary>Passe nocturne (médias, et base si configuré) ; <c>null</c> si une passe tourne déjà.</summary>
        Task<BackupRunResult?> RunNightlyAsync(CancellationToken ct);
    }
}
