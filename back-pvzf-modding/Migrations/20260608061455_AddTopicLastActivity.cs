using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backboilerauth.Migrations
{
    /// <inheritdoc />
    public partial class AddTopicLastActivity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LastActivityAt",
                table: "Topics",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            // Backfill des lignes existantes : dernière activité = mise à jour si présente,
            // sinon date de création. Identifiants PascalCase (le mappage snake_case ne concerne
            // que les valeurs d'enum, pas les noms de tables/colonnes — cf. AddForumSystem).
            migrationBuilder.Sql(
                "UPDATE \"Topics\" SET \"LastActivityAt\" = COALESCE(\"UpdatedAt\", \"CreatedAt\");");

            migrationBuilder.CreateIndex(
                name: "IX_Topics_Status_LastActivityAt",
                table: "Topics",
                columns: new[] { "Status", "LastActivityAt" },
                descending: new[] { false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Topics_Status_LastActivityAt",
                table: "Topics");

            migrationBuilder.DropColumn(
                name: "LastActivityAt",
                table: "Topics");
        }
    }
}
