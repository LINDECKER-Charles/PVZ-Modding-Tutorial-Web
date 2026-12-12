using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Entities.Backups;
using BoilerplateJWT.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups
{
    public interface IBackupStatusService
    {
        Task<BackupStatusResponse> GetAsync(CancellationToken ct);
    }

    /// <summary>
    /// Assemble l'état de l'onglet : journal d'infra-vps (<c>backup_run</c>), archives du bucket,
    /// passe applicative en mémoire. Un bucket injoignable n'empêche pas d'afficher le reste.
    /// </summary>
    public sealed class BackupStatusService : IBackupStatusService
    {
        public const int JournalSize = 30;
        public const int ArchiveListSize = 100;

        private readonly AppDbContext _db;
        private readonly IBackupStore _store;
        private readonly IBackupService _backups;
        private readonly BackupOptions _options;
        private readonly TimeProvider _time;
        private readonly ILogger<BackupStatusService> _logger;

        public BackupStatusService(
            AppDbContext db,
            IBackupStore store,
            IBackupService backups,
            IOptions<BackupOptions> options,
            TimeProvider time,
            ILogger<BackupStatusService> logger)
        {
            _db = db;
            _store = store;
            _backups = backups;
            _options = options.Value;
            _time = time;
            _logger = logger;
        }

        public async Task<BackupStatusResponse> GetAsync(CancellationToken ct)
        {
            DateTimeOffset now = _time.GetUtcNow();
            IQueryable<BackupRun> runs = _db.Set<BackupRun>().AsNoTracking();

            List<BackupRun> journal = await runs
                .OrderByDescending(r => r.StartedAt)
                .ThenByDescending(r => r.Id)
                .Take(JournalSize)
                .ToListAsync(ct);
            BackupRun? lastNightlyDump = await LastSucceededAsync(runs, BackupStep.Backup, ct);
            BackupRun? lastRestoreCheck = await LastSucceededAsync(runs, BackupStep.Restore, ct);

            (List<BackupArchiveItem> archives, string? storeError) = await ListArchivesAsync(ct);

            BackupArchiveItem? newestDatabase = archives.FirstOrDefault(a => a.Content == BackupContent.Database);
            BackupArchiveItem? newestMedia = archives.FirstOrDefault(a => a.Content == BackupContent.Media);

            BackupFreshness database = Freshest(
                now,
                lastNightlyDump == null
                    ? null
                    : new Copy(lastNightlyDump.FinishedAt, BackupSource.InfraVps, lastNightlyDump.BytesRead),
                newestDatabase == null
                    ? null
                    : new Copy(newestDatabase.CreatedAt, BackupSource.Application, newestDatabase.Bytes));
            BackupFreshness media = Freshest(
                now,
                newestMedia == null
                    ? null
                    : new Copy(newestMedia.CreatedAt, BackupSource.Application, newestMedia.Bytes));

            BackupRunState state = _backups.GetState();

            return new BackupStatusResponse(
                _options.IsConfigured,
                _options.Enabled && _options.IsConfigured,
                _options.NightlyDatabase,
                _options.IsConfigured ? _options.Environment : null,
                _options.IsConfigured ? _options.S3.Bucket : null,
                _options.ScheduleHourUtc,
                _options.RetentionDays,
                _options.LateAfterHours,
                database,
                media,
                ToResponse(state),
                archives.Take(ArchiveListSize).ToList(),
                journal.Select(ToItem).ToList(),
                lastRestoreCheck?.FinishedAt,
                storeError);
        }

        private Task<BackupRun?> LastSucceededAsync(IQueryable<BackupRun> runs, BackupStep step, CancellationToken ct) =>
            runs.Where(r => r.Database == _options.JournalBase && r.Step == step && r.Succeeded)
                .OrderByDescending(r => r.FinishedAt)
                .FirstOrDefaultAsync(ct);

        private async Task<(List<BackupArchiveItem> Archives, string? Error)> ListArchivesAsync(CancellationToken ct)
        {
            if (!_options.IsConfigured)
                return ([], null);

            try
            {
                IReadOnlyList<BackupStoredObject> objects =
                    await _store.ListAsync(BackupObjectKey.PrefixOf(_options.Environment!), ct);
                List<BackupArchiveItem> archives = objects
                    .Select(o => BackupObjectKey.TryParse(o.Key, out BackupObjectKey key)
                        ? new BackupArchiveItem(o.Key, key.Content, key.Trigger, o.Bytes, key.CreatedAt)
                        : null)
                    .OfType<BackupArchiveItem>()
                    .OrderByDescending(a => a.CreatedAt)
                    .ThenBy(a => a.Key, StringComparer.Ordinal)
                    .ToList();
                return (archives, null);
            }
            catch (BackupException ex)
            {
                _logger.LogWarning(ex, "Liste des archives indisponible : {Error}", ex.Message);
                return ([], ex.Message);
            }
        }

        /// <summary>La copie réussie la plus récente parmi les sources ; en retard au-delà du seuil.</summary>
        private BackupFreshness Freshest(DateTimeOffset now, params Copy?[] copies)
        {
            Copy? newest = copies.OfType<Copy>().MaxBy(c => c.At);
            if (newest == null)
                return new BackupFreshness(null, null, null, null, Late: true);

            double ageHours = Math.Round(Math.Max(0, (now - newest.At).TotalHours), 1);
            return new BackupFreshness(newest.At, newest.Source, newest.Bytes, ageHours, Late: ageHours > _options.LateAfterHours);
        }

        private sealed record Copy(DateTimeOffset At, BackupSource Source, long? Bytes);

        private static BackupRunStateResponse ToResponse(BackupRunState state) => new(
            state.Running,
            state.Trigger,
            state.StartedAt,
            state.LastRun == null
                ? null
                : new BackupLastRunResponse(
                    state.LastRun.Trigger,
                    state.LastRun.StartedAt,
                    state.LastRun.FinishedAt,
                    state.LastRun.Succeeded,
                    state.LastRun.Archives.Count,
                    state.LastRun.Archives.Sum(a => a.Bytes),
                    state.LastRun.Pruned,
                    state.LastRun.Error));

        private static BackupJournalItem ToItem(BackupRun run) => new(
            run.Id,
            run.Database,
            run.Step,
            run.StartedAt,
            run.FinishedAt,
            run.Succeeded,
            run.BytesRead,
            run.BytesAdded,
            run.RepositoryBytes,
            run.Detail);
    }
}
