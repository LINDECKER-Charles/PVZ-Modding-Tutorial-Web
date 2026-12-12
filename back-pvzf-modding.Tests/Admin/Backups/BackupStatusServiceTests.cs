using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Entities.Backups;
using BoilerplateJWT.Infrastructure.Data;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BoilerplateJWT.Tests.Admin.Backups
{
    /// <summary>
    /// <see cref="BackupStatusService"/> : fraîcheur par la copie la plus récente toutes sources
    /// confondues (journal d'infra-vps, archives de l'application), retard, liste des archives,
    /// journal, et tolérance à un bucket injoignable.
    /// </summary>
    public sealed class BackupStatusServiceTests : IDisposable
    {
        private static readonly DateTimeOffset Now = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

        private readonly AppDbContext _db;
        private readonly ManualTimeProvider _time = new(Now);
        private readonly InMemoryBackupStore _store;
        private readonly string _work = Path.Combine(Path.GetTempPath(), $"backup-status-{Guid.NewGuid():N}");

        public BackupStatusServiceTests()
        {
            _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"backup-status-{Guid.NewGuid()}")
                .Options);
            _store = new InMemoryBackupStore(() => _time.Now);
        }

        public void Dispose() => _db.Dispose();

        private BackupStatusService NewService(Action<BackupOptions>? configure = null)
        {
            BackupOptions options = BackupTestDoubles.ConfiguredOptions(_work, "prod");
            configure?.Invoke(options);
            BackupService backups = new(
                new StubArchiver(), _store, BackupTestDoubles.Wrap(options), new BackupAuditRecorder(),
                _time, new StubLifetime(), NullLogger<BackupService>.Instance);
            return new BackupStatusService(
                _db, _store, backups, BackupTestDoubles.Wrap(options), _time, NullLogger<BackupStatusService>.Instance);
        }

        private void AddRun(string? database, BackupStep step, DateTimeOffset finishedAt, bool succeeded, long? bytesRead = null)
        {
            _db.Set<BackupRun>().Add(new BackupRun
            {
                Database = database,
                Step = step,
                StartedAt = finishedAt.AddMinutes(-1),
                FinishedAt = finishedAt,
                Succeeded = succeeded,
                BytesRead = bytesRead,
            });
            _db.SaveChanges();
        }

        [Fact]
        public async Task Database_UsesLatestInfraVpsSuccess_IgnoringFailuresAndOtherBases()
        {
            AddRun("pvzf", BackupStep.Backup, Now.AddHours(-10), succeeded: true, bytesRead: 4096);
            AddRun("pvzf", BackupStep.Backup, Now.AddHours(-2), succeeded: false);
            AddRun("lodb", BackupStep.Backup, Now.AddHours(-1), succeeded: true);

            BackupStatusResponse status = await NewService().GetAsync(CancellationToken.None);

            Assert.Equal(Now.AddHours(-10), status.Database.LastSuccessAt);
            Assert.Equal(BackupSource.InfraVps, status.Database.Source);
            Assert.Equal(4096, status.Database.Bytes);
            Assert.Equal(10, status.Database.AgeHours);
            Assert.False(status.Database.Late);
        }

        [Fact]
        public async Task Database_PrefersNewerApplicationArchive()
        {
            AddRun("pvzf", BackupStep.Backup, Now.AddHours(-30), succeeded: true);
            _store.Seed("prod/2026/12/20261212T100000Z-manuelle-base.dump.age", 512, Now.AddHours(-2));

            BackupStatusResponse status = await NewService().GetAsync(CancellationToken.None);

            Assert.Equal(BackupSource.Application, status.Database.Source);
            Assert.Equal(512, status.Database.Bytes);
            Assert.False(status.Database.Late);
        }

        [Fact]
        public async Task Freshness_IsLate_PastThreshold_OrWhenNeverBackedUp()
        {
            AddRun("pvzf", BackupStep.Backup, Now.AddHours(-27), succeeded: true);

            BackupStatusResponse status = await NewService().GetAsync(CancellationToken.None);

            Assert.True(status.Database.Late);
            Assert.True(status.Media.Late);
            Assert.Null(status.Media.LastSuccessAt);
        }

        [Fact]
        public async Task Archives_AreParsed_NewestFirst_ForeignKeysIgnored()
        {
            _store.Seed("prod/2026/12/20261210T030000Z-nuit-medias.tar.gz.age", 10, Now.AddDays(-2));
            _store.Seed("prod/2026/12/20261212T030000Z-nuit-medias.tar.gz.age", 20, Now.AddHours(-9));
            _store.Seed("prod/readme.txt", 1, Now);
            _store.Seed("local/2026/12/20261212T110000Z-manuelle-base.dump.age", 1, Now);

            BackupStatusResponse status = await NewService().GetAsync(CancellationToken.None);

            Assert.Equal(
                ["prod/2026/12/20261212T030000Z-nuit-medias.tar.gz.age", "prod/2026/12/20261210T030000Z-nuit-medias.tar.gz.age"],
                status.Archives.Select(a => a.Key));
            Assert.Equal(BackupTrigger.Nightly, status.Archives[0].Trigger);
            Assert.Equal(20, status.Media.Bytes);
            Assert.Equal(9, status.Media.AgeHours);
            Assert.Equal("prod", status.Environment);
            Assert.Equal("bucket", status.Bucket);
        }

        [Fact]
        public async Task Journal_NewestFirst_AndLastRestoreCheck()
        {
            AddRun(null, BackupStep.Retention, Now.AddHours(-5), succeeded: true);
            AddRun("pvzf", BackupStep.Restore, Now.AddDays(-3), succeeded: true);
            AddRun("pvzf", BackupStep.Backup, Now.AddHours(-6), succeeded: true);

            BackupStatusResponse status = await NewService().GetAsync(CancellationToken.None);

            Assert.Equal([BackupStep.Retention, BackupStep.Backup, BackupStep.Restore], status.Journal.Select(j => j.Step));
            Assert.Equal(Now.AddDays(-3), status.LastRestoreCheckAt);
        }

        [Fact]
        public async Task UnreachableStore_StillReturnsJournal_WithError()
        {
            AddRun("pvzf", BackupStep.Backup, Now.AddHours(-1), succeeded: true);
            _store.ListFailure = new BackupException("Object Storage injoignable.");

            BackupStatusResponse status = await NewService().GetAsync(CancellationToken.None);

            Assert.Equal("Object Storage injoignable.", status.StoreError);
            Assert.Empty(status.Archives);
            Assert.Single(status.Journal);
            Assert.False(status.Database.Late);
        }

        [Fact]
        public async Task NotConfigured_HidesBucket_AndSkipsListing()
        {
            _store.ListFailure = new InvalidOperationException("must not be called");

            BackupStatusResponse status = await NewService(o => o.S3.AccessKeyId = null).GetAsync(CancellationToken.None);

            Assert.False(status.Configured);
            Assert.False(status.NightlyEnabled);
            Assert.Null(status.Bucket);
            Assert.Null(status.Environment);
            Assert.Null(status.StoreError);
        }
    }
}
