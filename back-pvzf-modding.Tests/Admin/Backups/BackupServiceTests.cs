using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BoilerplateJWT.Tests.Admin.Backups
{
    /// <summary>
    /// <see cref="BackupService"/> : contenu des passes, clés d'objets, single-flight, nettoyage
    /// du répertoire de travail, rétention (jamais la dernière archive d'un contenu, jamais un
    /// autre environnement) et audit des passes manuelles.
    /// </summary>
    public sealed class BackupServiceTests : IDisposable
    {
        private static readonly DateTimeOffset Now = new(2026, 12, 12, 3, 0, 5, TimeSpan.Zero);

        private readonly string _work = Path.Combine(Path.GetTempPath(), $"backup-svc-{Guid.NewGuid():N}");
        private readonly ManualTimeProvider _time = new(Now);
        private readonly StubArchiver _archiver = new();
        private readonly BackupAuditRecorder _audit = new();
        private readonly InMemoryBackupStore _store;

        public BackupServiceTests()
        {
            _store = new InMemoryBackupStore(() => _time.Now);
        }

        public void Dispose()
        {
            try { if (Directory.Exists(_work)) Directory.Delete(_work, true); }
            catch { /* best-effort cleanup */ }
        }

        private BackupService NewService(Action<BackupOptions>? configure = null)
        {
            BackupOptions options = BackupTestDoubles.ConfiguredOptions(_work);
            configure?.Invoke(options);
            return new BackupService(
                _archiver, _store, BackupTestDoubles.Wrap(options), _audit, _time,
                new StubLifetime(), NullLogger<BackupService>.Instance);
        }

        private static async Task<BackupRunResult> RunManualAsync(BackupService service, int? userId = 7)
        {
            BackupStartOutcome outcome = service.TryStartManual(userId);
            Assert.Equal(BackupStartStatus.Started, outcome.Status);
            await service.Background!;
            return service.GetState().LastRun!;
        }

        [Fact]
        public async Task Manual_UploadsDatabaseAndMedia_UnderEnvironmentPrefix()
        {
            BackupService service = NewService();

            BackupRunResult result = await RunManualAsync(service);

            Assert.True(result.Succeeded);
            Assert.Null(result.Error);
            Assert.Equal([BackupContent.Database, BackupContent.Media], _archiver.Requested);
            Assert.Equal(
                [
                    "test/2026/12/20261212T030005Z-manuelle-base.dump.age",
                    "test/2026/12/20261212T030005Z-manuelle-medias.tar.gz.age",
                ],
                _store.Uploaded);
            Assert.Equal(30, result.Archives.Sum(a => a.Bytes));
            Assert.Equal(7, result.RequestedBy);
        }

        [Fact]
        public async Task Manual_RemovesWorkFiles_AfterUpload()
        {
            await RunManualAsync(NewService());

            Assert.All(_store.FileExistedAtUpload, Assert.True);
            Assert.All(_archiver.Paths, p => Assert.False(File.Exists(p)));
        }

        [Fact]
        public async Task Manual_Success_IsAuditedWithRequester()
        {
            await RunManualAsync(NewService(), userId: 42);

            var entry = Assert.Single(_audit.Entries);
            Assert.Equal("ADMIN_BACKUP_COMPLETED", entry.Action);
            Assert.Equal(42, entry.UserId);
            Assert.Equal("POST", entry.Method);
            Assert.Equal(BackupService.RunPath, entry.Path);
        }

        [Fact]
        public async Task Manual_ArchiverFailure_ReportsError_AuditsFailure_AndCleansUp()
        {
            _archiver.Failure = new BackupException("pg_dump a échoué (code 1) : connexion refusée");
            BackupService service = NewService();

            BackupRunResult result = await RunManualAsync(service);

            Assert.False(result.Succeeded);
            Assert.Equal("pg_dump a échoué (code 1) : connexion refusée", result.Error);
            Assert.Empty(_store.Uploaded);
            Assert.Empty(_store.Deleted);
            Assert.All(_archiver.Paths, p => Assert.False(File.Exists(p)));
            Assert.Equal("ADMIN_BACKUP_FAILED", Assert.Single(_audit.Entries).Action);
        }

        [Fact]
        public async Task Manual_UnexpectedException_HidesDetails()
        {
            _store.UploadFailure = new InvalidOperationException("secret=abc");
            BackupRunResult result = await RunManualAsync(NewService());

            Assert.False(result.Succeeded);
            Assert.DoesNotContain("secret", result.Error);
        }

        [Fact]
        public void Manual_NotConfigured_IsRefused_WithoutAudit()
        {
            BackupService service = NewService(o => o.AgeRecipient = null);

            BackupStartOutcome outcome = service.TryStartManual(1);

            Assert.Equal(BackupStartStatus.NotConfigured, outcome.Status);
            Assert.Null(service.Background);
            Assert.Empty(_audit.Entries);
        }

        [Fact]
        public async Task SecondTrigger_WhileRunning_IsBusy_AndNightlyIsSkipped()
        {
            _archiver.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            BackupService service = NewService();

            Assert.Equal(BackupStartStatus.Started, service.TryStartManual(1).Status);
            await _archiver.Entered.Task;

            BackupStartOutcome second = service.TryStartManual(2);
            Assert.Equal(BackupStartStatus.Busy, second.Status);
            Assert.True(second.State.Running);
            Assert.Equal(BackupTrigger.Manual, second.State.Trigger);
            Assert.Null(await service.RunNightlyAsync(CancellationToken.None));

            _archiver.Gate.SetResult();
            await service.Background!;
            Assert.False(service.GetState().Running);
            Assert.Equal(BackupStartStatus.Started, service.TryStartManual(3).Status);
            await service.Background!;
        }

        [Fact]
        public async Task Nightly_ArchivesMediaOnly_ByDefault_WithoutAudit()
        {
            BackupRunResult? result = await NewService().RunNightlyAsync(CancellationToken.None);

            Assert.NotNull(result);
            Assert.True(result.Succeeded);
            Assert.Equal([BackupContent.Media], _archiver.Requested);
            Assert.Equal(["test/2026/12/20261212T030005Z-nuit-medias.tar.gz.age"], _store.Uploaded);
            Assert.Empty(_audit.Entries);
        }

        [Fact]
        public async Task Nightly_IncludesDatabase_WhenConfigured()
        {
            await NewService(o => o.NightlyDatabase = true).RunNightlyAsync(CancellationToken.None);

            Assert.Equal([BackupContent.Database, BackupContent.Media], _archiver.Requested);
        }

        [Fact]
        public async Task Nightly_NotConfigured_DoesNothing()
        {
            Assert.Null(await NewService(o => o.S3.Bucket = null).RunNightlyAsync(CancellationToken.None));
            Assert.Empty(_archiver.Requested);
        }

        [Fact]
        public async Task Retention_PrunesExpired_KeepsNewestPerContent_AndOtherEnvironments()
        {
            DateTimeOffset old = Now.AddDays(-40);
            DateTimeOffset recent = Now.AddDays(-2);
            _store.Seed("test/2026/11/20261102T030000Z-nuit-medias.tar.gz.age", 5, old);
            _store.Seed("test/2026/12/20261210T030000Z-nuit-medias.tar.gz.age", 5, recent);
            // Seule archive de base, expirée : gardée, c'est la plus récente de son contenu.
            _store.Seed("test/2026/11/20261101T120000Z-manuelle-base.dump.age", 5, old);
            // Ni un autre environnement, ni une clé étrangère au schéma.
            _store.Seed("prod/2026/11/20261102T030000Z-nuit-medias.tar.gz.age", 5, old);
            _store.Seed("test/notes.txt", 5, old);

            BackupRunResult? result = await NewService().RunNightlyAsync(CancellationToken.None);

            Assert.Equal(1, result!.Pruned);
            Assert.Equal(["test/2026/11/20261102T030000Z-nuit-medias.tar.gz.age"], _store.Deleted);
        }

        [Fact]
        public async Task Retention_IsSkipped_WhenUploadFails()
        {
            _store.Seed("test/2026/10/20261001T030000Z-nuit-medias.tar.gz.age", 5, Now.AddDays(-70));
            _store.Seed("test/2026/10/20261002T030000Z-nuit-medias.tar.gz.age", 5, Now.AddDays(-69));
            _store.UploadFailure = new BackupException("Object Storage a refusé la requête (403 AccessDenied).");

            BackupRunResult? result = await NewService().RunNightlyAsync(CancellationToken.None);

            Assert.False(result!.Succeeded);
            Assert.Empty(_store.Deleted);
        }
    }
}
