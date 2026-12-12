using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace backboilerauth.Migrations
{
    /// <inheritdoc />
    public partial class BackupRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "backup_run",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    @base = table.Column<string>(name: "base", type: "character varying(63)", maxLength: 63, nullable: true),
                    step = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    succeeded = table.Column<bool>(type: "boolean", nullable: false),
                    bytes_read = table.Column<long>(type: "bigint", nullable: true),
                    bytes_added = table.Column<long>(type: "bigint", nullable: true),
                    repository_bytes = table.Column<long>(type: "bigint", nullable: true),
                    detail = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_backup_run", x => x.id);
                    table.CheckConstraint("ck_backup_run_base", "(base IS NOT NULL) = (step IN ('backup', 'restore')) AND (base IS NULL OR base ~ '^[a-z0-9]+$')");
                    table.CheckConstraint("ck_backup_run_bytes", "bytes_read >= 0 AND bytes_added >= 0 AND repository_bytes >= 0");
                    table.CheckConstraint("ck_backup_run_period", "finished_at >= started_at");
                    table.CheckConstraint("ck_backup_run_step", "step IN ('backup', 'retention', 'restore', 'check')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_backup_run_started_at",
                table: "backup_run",
                column: "started_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "backup_run");
        }
    }
}
