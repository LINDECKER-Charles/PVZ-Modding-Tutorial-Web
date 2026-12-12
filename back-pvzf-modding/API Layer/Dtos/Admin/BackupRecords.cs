using BoilerplateJWT.Domain.Entities.Backups;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;

namespace BoilerplateJWT.API_Layer.Dtos.Admin
{
    /// <summary>
    /// État de l'onglet Sauvegardes (super-admin) : fraîcheur de la dernière copie hors hôte de
    /// la base et des médias, passe applicative en cours ou dernière passe, archives du bucket,
    /// journal de la sauvegarde nocturne d'infra-vps.
    /// </summary>
    public sealed record BackupStatusResponse(
        bool Configured,
        bool NightlyEnabled,
        bool NightlyDatabase,
        string? Environment,
        string? Bucket,
        int ScheduleHourUtc,
        int RetentionDays,
        int LateAfterHours,
        BackupFreshness Database,
        BackupFreshness Media,
        BackupRunStateResponse Run,
        IReadOnlyList<BackupArchiveItem> Archives,
        IReadOnlyList<BackupJournalItem> Journal,
        DateTimeOffset? LastRestoreCheckAt,
        string? StoreError);

    /// <summary>
    /// Dernière copie réussie d'une donnée, quelle qu'en soit la source : l'âge mesure la
    /// fenêtre de perte réelle. <paramref name="Late"/> au-delà du seuil, ou si aucune copie.
    /// </summary>
    public sealed record BackupFreshness(
        DateTimeOffset? LastSuccessAt,
        BackupSource? Source,
        long? Bytes,
        double? AgeHours,
        bool Late);

    public enum BackupSource
    {
        InfraVps,
        Application
    }

    public sealed record BackupArchiveItem(
        string Key,
        BackupContent Content,
        BackupTrigger Trigger,
        long Bytes,
        DateTimeOffset CreatedAt);

    public sealed record BackupJournalItem(
        long Id,
        string? Base,
        BackupStep Step,
        DateTimeOffset StartedAt,
        DateTimeOffset FinishedAt,
        bool Succeeded,
        long? BytesRead,
        long? BytesAdded,
        long? RepositoryBytes,
        string? Detail);

    public sealed record BackupRunStateResponse(
        bool Running,
        BackupTrigger? Trigger,
        DateTimeOffset? StartedAt,
        BackupLastRunResponse? LastRun);

    public sealed record BackupLastRunResponse(
        BackupTrigger Trigger,
        DateTimeOffset StartedAt,
        DateTimeOffset FinishedAt,
        bool Succeeded,
        int Archives,
        long Bytes,
        int Pruned,
        string? Error);
}
