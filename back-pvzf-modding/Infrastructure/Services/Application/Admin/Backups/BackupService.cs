using BoilerplateJWT.Infrastructure.Services.External.Logger;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups
{
    /// <summary>
    /// Orchestration d'une passe : chaque archive est produite chiffrée dans le répertoire de
    /// travail, envoyée, puis effacée du disque ; la rétention n'élague qu'après des envois
    /// tous réussis, et garde toujours la plus récente archive de chaque contenu.
    /// </summary>
    public sealed class BackupService : IBackupService
    {
        public const string RunPath = "/api/admin/backups/run";
        private const int MaxErrorLength = 500;

        private static readonly BackupContent[] ManualContents = [BackupContent.Database, BackupContent.Media];

        private readonly IBackupArchiver _archiver;
        private readonly IBackupStore _store;
        private readonly BackupOptions _options;
        private readonly IAuditLogger _audit;
        private readonly TimeProvider _time;
        private readonly IHostApplicationLifetime _lifetime;
        private readonly ILogger<BackupService> _logger;

        // Une passe à la fois, nocturne comme manuelle : deux pg_dump ou deux tar des médias en
        // parallèle doubleraient la charge sans rien apporter.
        private readonly SemaphoreSlim _gate = new(1, 1);
        private readonly object _stateLock = new();
        private (BackupTrigger Trigger, DateTimeOffset StartedAt)? _current;
        private BackupRunResult? _last;

        public BackupService(
            IBackupArchiver archiver,
            IBackupStore store,
            IOptions<BackupOptions> options,
            IAuditLogger audit,
            TimeProvider time,
            IHostApplicationLifetime lifetime,
            ILogger<BackupService> logger)
        {
            _archiver = archiver;
            _store = store;
            _options = options.Value;
            _audit = audit;
            _time = time;
            _lifetime = lifetime;
            _logger = logger;
        }

        /// <summary>Passe manuelle en cours, pour les tests qui en attendent la fin.</summary>
        internal Task? Background { get; private set; }

        public BackupRunState GetState()
        {
            lock (_stateLock)
            {
                return new BackupRunState(_current.HasValue, _current?.Trigger, _current?.StartedAt, _last);
            }
        }

        public BackupStartOutcome TryStartManual(int? userId)
        {
            if (!_options.IsConfigured)
                return new BackupStartOutcome(BackupStartStatus.NotConfigured, GetState());
            if (!_gate.Wait(0))
                return new BackupStartOutcome(BackupStartStatus.Busy, GetState());

            DateTimeOffset startedAt = MarkStarted(BackupTrigger.Manual);
            CancellationToken stopping = _lifetime.ApplicationStopping;
            Background = Task.Run(async () =>
            {
                try
                {
                    await ExecuteAsync(BackupTrigger.Manual, startedAt, ManualContents, userId, stopping);
                }
                finally
                {
                    _gate.Release();
                }
            }, CancellationToken.None);

            return new BackupStartOutcome(BackupStartStatus.Started, GetState());
        }

        public async Task<BackupRunResult?> RunNightlyAsync(CancellationToken ct)
        {
            if (!_options.IsConfigured)
                return null;
            if (!await _gate.WaitAsync(0, ct))
            {
                _logger.LogWarning("Sauvegarde nocturne sautée : une passe est déjà en cours.");
                return null;
            }

            try
            {
                BackupContent[] contents = _options.NightlyDatabase
                    ? ManualContents
                    : [BackupContent.Media];
                return await ExecuteAsync(BackupTrigger.Nightly, MarkStarted(BackupTrigger.Nightly), contents, null, ct);
            }
            finally
            {
                _gate.Release();
            }
        }

        private DateTimeOffset MarkStarted(BackupTrigger trigger)
        {
            DateTimeOffset now = _time.GetUtcNow();
            lock (_stateLock)
            {
                _current = (trigger, now);
            }
            return now;
        }

        private async Task<BackupRunResult> ExecuteAsync(
            BackupTrigger trigger,
            DateTimeOffset startedAt,
            IReadOnlyList<BackupContent> contents,
            int? userId,
            CancellationToken ct)
        {
            List<BackupUploadedArchive> uploaded = new();
            int pruned = 0;
            string? error = null;

            try
            {
                string workDirectory = _options.ResolveWorkDirectory();
                Directory.CreateDirectory(workDirectory);

                foreach (BackupContent content in contents)
                {
                    BackupObjectKey key = new(_options.Environment!, startedAt, trigger, content);
                    uploaded.Add(await ArchiveAndUploadAsync(key, workDirectory, ct));
                }

                pruned = await PruneAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                error = "Passe interrompue par l'arrêt de l'API.";
            }
            catch (BackupException ex)
            {
                error = ex.Message;
                _logger.LogWarning(ex, "Sauvegarde {Trigger} en échec : {Error}", trigger, ex.Message);
            }
            catch (Exception ex)
            {
                error = "Erreur inattendue, voir les journaux de l'API.";
                _logger.LogError(ex, "Sauvegarde {Trigger} : erreur inattendue", trigger);
            }

            BackupRunResult result = new(
                trigger,
                startedAt,
                _time.GetUtcNow(),
                error == null,
                uploaded,
                pruned,
                Truncate(error),
                userId);

            lock (_stateLock)
            {
                _last = result;
                _current = null;
            }

            if (result.Succeeded)
            {
                _logger.LogInformation(
                    "Sauvegarde {Trigger} réussie : {Count} archive(s), {Bytes} octets envoyés, {Pruned} élaguée(s)",
                    trigger, uploaded.Count, uploaded.Sum(a => a.Bytes), pruned);
            }

            if (trigger == BackupTrigger.Manual)
                await AuditCompletionAsync(result);

            return result;
        }

        private async Task<BackupUploadedArchive> ArchiveAndUploadAsync(BackupObjectKey key, string workDirectory, CancellationToken ct)
        {
            string path = Path.Combine(workDirectory, $"{Guid.NewGuid():N}.age");
            try
            {
                BackupArchiveStats stats = await _archiver.CreateAsync(key.Content, path, ct);
                long bytes = new FileInfo(path).Length;
                await _store.UploadAsync(key.Key, path, ct);
                return new BackupUploadedArchive(key.Key, key.Content, bytes, stats.PlainBytes, stats.Files);
            }
            finally
            {
                TryDelete(path);
            }
        }

        /// <summary>
        /// Pose un marqueur de suppression sur les archives courantes plus vieilles que la
        /// rétention, sauf la plus récente de chaque contenu : une passe nocturne en panne
        /// pendant des semaines ne vide jamais le bucket. Les versions restent verrouillées
        /// (COMPLIANCE) puis expirent par le cycle de vie du bucket.
        /// </summary>
        private async Task<int> PruneAsync(CancellationToken ct)
        {
            DateTimeOffset cutoff = _time.GetUtcNow().AddDays(-Math.Max(1, _options.RetentionDays));
            IReadOnlyList<BackupStoredObject> objects =
                await _store.ListAsync(BackupObjectKey.PrefixOf(_options.Environment!), ct);

            var ours = objects
                .Select(o => (Object: o, Parsed: BackupObjectKey.TryParse(o.Key, out BackupObjectKey k) ? k : null))
                .Where(x => x.Parsed != null && x.Parsed.Environment == _options.Environment)
                .ToList();

            int pruned = 0;
            foreach (var group in ours.GroupBy(x => x.Parsed!.Content))
            {
                string newest = group.MaxBy(x => x.Object.LastModified).Object.Key;
                foreach (var item in group)
                {
                    if (item.Object.Key == newest || item.Object.LastModified >= cutoff)
                        continue;
                    await _store.DeleteAsync(item.Object.Key, ct);
                    pruned++;
                }
            }
            return pruned;
        }

        private Task AuditCompletionAsync(BackupRunResult result)
        {
            string message = result.Succeeded
                ? $"Manual backup completed: {result.Archives.Count} archive(s), "
                    + $"{result.Archives.Sum(a => a.Bytes)} bytes, {result.Pruned} pruned"
                : $"Manual backup failed: {result.Error}";

            return _audit.LogAsync(new AuditLogEntry
            {
                Action = result.Succeeded ? "ADMIN_BACKUP_COMPLETED" : "ADMIN_BACKUP_FAILED",
                UserId = result.RequestedBy,
                Method = "POST",
                Path = RunPath,
                Message = message,
            });
        }

        private void TryDelete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException ex)
            {
                _logger.LogWarning(ex, "Archive temporaire non effacée : {Path}", path);
            }
        }

        private static string? Truncate(string? value) =>
            value is { Length: > MaxErrorLength } ? value[..MaxErrorLength] : value;
    }
}
