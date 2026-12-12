using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BoilerplateJWT.Tests.Admin.Backups
{
    public sealed class BackupSchedulerTests
    {
        [Theory]
        [InlineData("2026-12-12T02:59:59Z", "2026-12-12T03:00:00Z")]
        [InlineData("2026-12-12T03:00:00Z", "2026-12-13T03:00:00Z")]
        [InlineData("2026-12-31T23:30:00Z", "2027-01-01T03:00:00Z")]
        [InlineData("2026-12-12T05:30:00+02:00", "2026-12-13T03:00:00Z")]
        public void NextRun_IsStrictlyAfterNow_AtScheduledHourUtc(string now, string expected)
        {
            DateTimeOffset next = BackupScheduler.NextRun(DateTimeOffset.Parse(now), 3);

            Assert.Equal(DateTimeOffset.Parse(expected), next);
        }

        [Theory]
        [InlineData(-4, 0)]
        [InlineData(42, 23)]
        public void NextRun_ClampsHour(int hour, int expectedHour)
        {
            Assert.Equal(expectedHour, BackupScheduler.NextRun(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(-1), hour).Hour);
        }

        [Theory]
        [InlineData(false, true)]
        [InlineData(true, false)]
        public async Task Disabled_OrIncomplete_ReturnsWithoutRunning(bool enabled, bool configured)
        {
            string work = Path.Combine(Path.GetTempPath(), $"backup-sched-{Guid.NewGuid():N}");
            BackupOptions options = BackupTestDoubles.ConfiguredOptions(work);
            options.Enabled = enabled;
            if (!configured)
                options.S3.SecretAccessKey = null;
            ManualTimeProvider time = new(DateTimeOffset.UtcNow);
            StubArchiver archiver = new();
            BackupService service = new(
                archiver, new InMemoryBackupStore(() => time.Now), BackupTestDoubles.Wrap(options),
                new BackupAuditRecorder(), time, new StubLifetime(), NullLogger<BackupService>.Instance);
            using BackupScheduler scheduler = new(service, BackupTestDoubles.Wrap(options), time, NullLogger<BackupScheduler>.Instance);

            await scheduler.StartAsync(CancellationToken.None);
            await scheduler.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));

            Assert.True(scheduler.ExecuteTask.IsCompletedSuccessfully);
            Assert.Empty(archiver.Requested);
        }
    }
}
