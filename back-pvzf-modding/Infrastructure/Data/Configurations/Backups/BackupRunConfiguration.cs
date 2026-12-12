using BoilerplateJWT.Domain.Entities.Backups;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Backups
{
    /// <summary>
    /// Table <c>public.backup_run</c> au schéma exact du contrat infra-vps (APPLICATIONS §7) :
    /// noms snake_case imposés (le conteneur insère par nom de colonne), contraintes CHECK qui
    /// tiennent les lignes d'un écrivain extérieur à l'API.
    /// </summary>
    public class BackupRunConfiguration : IEntityTypeConfiguration<BackupRun>
    {
        public const string TableName = "backup_run";
        private const int StepMaxLength = 16;

        /// <summary>Orthographe stockée des étapes : celle du conteneur d'infra-vps.</summary>
        public static readonly ValueConverter<BackupStep, string> StepConverter = new(
            step => ToText(step),
            value => ParseStep(value));

        public void Configure(EntityTypeBuilder<BackupRun> builder)
        {
            builder.ToTable(TableName, static table =>
            {
                table.HasCheckConstraint(
                    "ck_backup_run_step",
                    "step IN ('backup', 'retention', 'restore', 'check')");
                table.HasCheckConstraint(
                    "ck_backup_run_base",
                    "(base IS NOT NULL) = (step IN ('backup', 'restore'))"
                        + " AND (base IS NULL OR base ~ '^[a-z0-9]+$')");
                table.HasCheckConstraint("ck_backup_run_period", "finished_at >= started_at");
                table.HasCheckConstraint(
                    "ck_backup_run_bytes",
                    "bytes_read >= 0 AND bytes_added >= 0 AND repository_bytes >= 0");
            });

            builder.HasKey(run => run.Id).HasName("pk_backup_run");

            builder.Property(run => run.Id).HasColumnName("id").UseIdentityByDefaultColumn();
            builder.Property(run => run.Database)
                .HasColumnName("base")
                .HasMaxLength(BackupRun.DatabaseMaxLength);
            builder.Property(run => run.Step)
                .HasColumnName("step")
                .HasMaxLength(StepMaxLength)
                .HasConversion(StepConverter);
            builder.Property(run => run.StartedAt).HasColumnName("started_at");
            builder.Property(run => run.FinishedAt).HasColumnName("finished_at");
            builder.Property(run => run.Succeeded).HasColumnName("succeeded");
            builder.Property(run => run.BytesRead).HasColumnName("bytes_read");
            builder.Property(run => run.BytesAdded).HasColumnName("bytes_added");
            builder.Property(run => run.RepositoryBytes).HasColumnName("repository_bytes");
            builder.Property(run => run.Detail)
                .HasColumnName("detail")
                .HasMaxLength(BackupRun.DetailMaxLength);
            builder.Property(run => run.RecordedAt)
                .HasColumnName("recorded_at")
                .HasDefaultValueSql("now()");

            // Le panneau lit l'historique du plus récent au plus ancien.
            builder.HasIndex(run => run.StartedAt).HasDatabaseName("ix_backup_run_started_at");
        }

        public static string ToText(BackupStep step) => step switch
        {
            BackupStep.Backup => "backup",
            BackupStep.Retention => "retention",
            BackupStep.Restore => "restore",
            BackupStep.Check => "check",
            _ => throw new ArgumentOutOfRangeException(nameof(step), step, null),
        };

        public static BackupStep ParseStep(string value) => value switch
        {
            "backup" => BackupStep.Backup,
            "retention" => BackupStep.Retention,
            "restore" => BackupStep.Restore,
            "check" => BackupStep.Check,
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
        };
    }
}
