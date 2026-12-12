using BoilerplateJWT.API_Layer.Dtos.Admin;
using BoilerplateJWT.Domain.Entities.Backups;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;
using BoilerplateJWT.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using Xunit;

namespace BoilerplateJWT.IntegrationTests.Backups;

/// <summary>
/// Journal <c>backup_run</c> d'infra-vps : contraintes CHECK réelles (l'écrivain est extérieur à
/// l'API, InMemory ne les connaît pas), <c>recorded_at</c> posé par le serveur, conversion
/// texte ↔ enum de l'étape et lecture triée par <see cref="BackupStatusService"/>.
/// </summary>
public sealed class BackupJournalTests : DatabaseTest
{
    private const string CheckViolation = "23514";
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("NULL", "nightly", "0", "NULL", "ck_backup_run_step")]
    [InlineData("'pvzf'", "retention", "0", "NULL", "ck_backup_run_base")]
    [InlineData("NULL", "backup", "0", "NULL", "ck_backup_run_base")]
    [InlineData("'PVZF'", "restore", "0", "NULL", "ck_backup_run_base")]
    [InlineData("'pvzf'", "backup", "-5", "NULL", "ck_backup_run_period")]
    [InlineData("'pvzf'", "backup", "0", "-1", "ck_backup_run_bytes")]
    public async Task Check_constraints_reject_inconsistent_rows(
        string database, string step, string durationMinutes, string bytesRead, string constraint)
    {
        string sql = $"""
            INSERT INTO public.backup_run (base, step, started_at, finished_at, succeeded, bytes_read)
            VALUES ({database}, '{step}', now(), now() + interval '{durationMinutes} minutes', true, {bytesRead})
            """;

        await using NpgsqlConnection connection = new(Database.ConnectionString);
        await connection.OpenAsync();
        await using NpgsqlCommand insert = new(sql, connection);
        PostgresException violation = await Assert.ThrowsAsync<PostgresException>(() => insert.ExecuteNonQueryAsync());

        Assert.Equal(CheckViolation, violation.SqlState);
        Assert.Equal(constraint, violation.ConstraintName);
    }

    [Fact]
    public async Task Recorded_at_is_set_by_the_server_and_read_back_in_utc()
    {
        DateTimeOffset before = await ServerNowAsync();
        BackupRun run = Run("pvzf", BackupStep.Backup, Now.AddHours(-1), succeeded: true);
        Db.Add(run);
        await Db.SaveChangesAsync();
        DateTimeOffset after = await ServerNowAsync();

        BackupRun stored = await NewContext().Set<BackupRun>().AsNoTracking().SingleAsync(r => r.Id == run.Id);

        Assert.InRange(stored.RecordedAt, before, after);
        Assert.Equal(TimeSpan.Zero, stored.RecordedAt.Offset);
        Assert.Equal(run.StartedAt, stored.StartedAt);
    }

    [Fact]
    public async Task Status_reads_the_journal_newest_first_with_steps_parsed_from_their_text()
    {
        BackupRun dump = Run("pvzf", BackupStep.Backup, Now.AddHours(-10), succeeded: true, bytesRead: 4096);
        BackupRun failed = Run("pvzf", BackupStep.Backup, Now.AddHours(-2), succeeded: false);
        BackupRun otherBase = Run("lodb", BackupStep.Backup, Now.AddHours(-1), succeeded: true);
        BackupRun retention = Run(null, BackupStep.Retention, Now.AddMinutes(-30), succeeded: true, repositoryBytes: 1_000_000);
        BackupRun restore = Run("pvzf", BackupStep.Restore, Now.AddMinutes(-20), succeeded: true, detail: "12 tables restaurées");
        BackupRun sameStartA = Run(null, BackupStep.Retention, Now.AddMinutes(-15), succeeded: true);
        BackupRun sameStartB = Run(null, BackupStep.Retention, Now.AddMinutes(-15), succeeded: true);
        Db.AddRange(dump, failed, otherBase, retention, restore, sameStartA, sameStartB);
        await Db.SaveChangesAsync();

        // Écrit comme le conteneur d'infra-vps : texte brut, sans passer par le convertisseur EF.
        await using (NpgsqlConnection connection = new(Database.ConnectionString))
        {
            await connection.OpenAsync();
            await using NpgsqlCommand insert = new(
                "INSERT INTO public.backup_run (base, step, started_at, finished_at, succeeded) " +
                "VALUES (NULL, 'check', @started, @finished, true)", connection);
            insert.Parameters.AddWithValue("started", Now.AddMinutes(-5));
            insert.Parameters.AddWithValue("finished", Now.AddMinutes(-4));
            await insert.ExecuteNonQueryAsync();
        }

        BackupStatusResponse status = await NewStatusService().GetAsync(CancellationToken.None);

        Assert.Equal(
            [BackupStep.Check, BackupStep.Retention, BackupStep.Retention, BackupStep.Restore,
             BackupStep.Retention, BackupStep.Backup, BackupStep.Backup, BackupStep.Backup],
            status.Journal.Select(j => j.Step));
        // Égalité de StartedAt : départagée par l'identifiant, le plus récent d'abord.
        Assert.Equal(
            [Math.Max(sameStartA.Id, sameStartB.Id), Math.Min(sameStartA.Id, sameStartB.Id)],
            status.Journal.Skip(1).Take(2).Select(j => j.Id));
        Assert.Equal("12 tables restaurées", status.Journal[3].Detail);
        Assert.Equal(1_000_000, status.Journal[4].RepositoryBytes);

        // Fraîcheur : dernière réussite de la base suivie, échecs et autres bases ignorés.
        Assert.False(status.Configured);
        Assert.Equal(dump.FinishedAt, status.Database.LastSuccessAt);
        Assert.Equal(BackupSource.InfraVps, status.Database.Source);
        Assert.Equal(4096, status.Database.Bytes);
        Assert.False(status.Database.Late);
        Assert.Equal(restore.FinishedAt, status.LastRestoreCheckAt);
    }

    private BackupStatusService NewStatusService() => new(
        NewContext(), new UnusedBackupStore(), new IdleBackupService(), Options.Create(new BackupOptions()),
        new FixedTimeProvider(Now), NullLogger<BackupStatusService>.Instance);

    private static BackupRun Run(
        string? database, BackupStep step, DateTimeOffset startedAt, bool succeeded,
        long? bytesRead = null, long? repositoryBytes = null, string? detail = null) => new()
    {
        Database = database,
        Step = step,
        StartedAt = startedAt,
        FinishedAt = startedAt.AddMinutes(1),
        Succeeded = succeeded,
        BytesRead = bytesRead,
        RepositoryBytes = repositoryBytes,
        Detail = detail,
    };

    private async Task<DateTimeOffset> ServerNowAsync()
    {
        await using NpgsqlConnection connection = new(Database.ConnectionString);
        await connection.OpenAsync();
        await using NpgsqlCommand now = new("SELECT clock_timestamp()", connection);
        await using NpgsqlDataReader reader = await now.ExecuteReaderAsync();
        await reader.ReadAsync();
        return reader.GetFieldValue<DateTimeOffset>(0);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
