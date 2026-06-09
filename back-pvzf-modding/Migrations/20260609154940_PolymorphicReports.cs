using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace backboilerauth.Migrations
{
    /// <inheritdoc />
    public partial class PolymorphicReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Transformation IN-PLACE de TopicReports -> Reports (polymorphe), sans perte des
            // signalements existants : on relâche le couplage relationnel au topic, on backfill
            // la cible (TargetType='topic', TargetId=TopicId), puis on recrée les contraintes.

            // 1. Détacher les artefacts spécifiques au topic (FK + index sur TopicId, anciens index).
            migrationBuilder.DropForeignKey(
                name: "FK_TopicReports_Topics_TopicId",
                table: "TopicReports");

            migrationBuilder.DropIndex(
                name: "IX_TopicReports_TopicId",
                table: "TopicReports");

            migrationBuilder.DropIndex(
                name: "IX_TopicReports_ReporterId_TopicId",
                table: "TopicReports");

            migrationBuilder.DropIndex(
                name: "IX_TopicReports_Status_CreatedAt",
                table: "TopicReports");

            // 2. Drop des contraintes nommées (FK reporter/résolveur + PK), puis rename de la
            //    table et de la colonne reporter. Les FK/PK seront recréées avec les nouveaux noms
            //    (RenameForeignKey/RenamePrimaryKey n'existent pas dans l'API MigrationBuilder).
            migrationBuilder.DropForeignKey(
                name: "FK_TopicReports_Users_ReporterId",
                table: "TopicReports");

            migrationBuilder.DropForeignKey(
                name: "FK_TopicReports_Users_ResolvedByUserId",
                table: "TopicReports");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TopicReports",
                table: "TopicReports");

            migrationBuilder.RenameTable(
                name: "TopicReports",
                newName: "Reports");

            migrationBuilder.RenameColumn(
                name: "ReporterId",
                table: "Reports",
                newName: "ReporterUserId");

            migrationBuilder.RenameIndex(
                name: "IX_TopicReports_ResolvedByUserId",
                table: "Reports",
                newName: "IX_Reports_ResolvedByUserId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Reports",
                table: "Reports",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Reports_Users_ReporterUserId",
                table: "Reports",
                column: "ReporterUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Reports_Users_ResolvedByUserId",
                table: "Reports",
                column: "ResolvedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // 3. Nouvelles colonnes polymorphes + note de résolution.
            migrationBuilder.AddColumn<string>(
                name: "TargetType",
                table: "Reports",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "topic");

            migrationBuilder.AddColumn<int>(
                name: "TargetId",
                table: "Reports",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ResolutionNote",
                table: "Reports",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            // 4. Backfill : les lignes existantes ciblent toutes un topic.
            migrationBuilder.Sql(
                "UPDATE \"Reports\" SET \"TargetType\" = 'topic', \"TargetId\" = \"TopicId\";");

            // 5. La cible n'est plus une FK : on supprime TopicId.
            migrationBuilder.DropColumn(
                name: "TopicId",
                table: "Reports");

            // 6. Recréer les index (anti-doublon filtré + listing).
            migrationBuilder.CreateIndex(
                name: "IX_Reports_ReporterUserId_TargetType_TargetId",
                table: "Reports",
                columns: new[] { "ReporterUserId", "TargetType", "TargetId" },
                unique: true,
                filter: "\"Status\" = 'open'");

            migrationBuilder.CreateIndex(
                name: "IX_Reports_Status_CreatedAt",
                table: "Reports",
                columns: new[] { "Status", "CreatedAt" },
                descending: new[] { false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Reconstitution de TopicReports : on ne conserve que les signalements de type 'topic'
            // (les commentaires/messages n'existaient pas dans l'ancien schéma) — les autres lignes
            // sont supprimées avant la réintroduction de la contrainte NOT NULL + FK sur TopicId.

            migrationBuilder.DropIndex(
                name: "IX_Reports_ReporterUserId_TargetType_TargetId",
                table: "Reports");

            migrationBuilder.DropIndex(
                name: "IX_Reports_Status_CreatedAt",
                table: "Reports");

            // Purge des cibles non-topic (incompatibles avec l'ancien schéma à FK topic obligatoire).
            migrationBuilder.Sql("DELETE FROM \"Reports\" WHERE \"TargetType\" <> 'topic';");

            // Réintroduire TopicId et backfill depuis TargetId.
            migrationBuilder.AddColumn<int>(
                name: "TopicId",
                table: "Reports",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql("UPDATE \"Reports\" SET \"TopicId\" = \"TargetId\";");

            migrationBuilder.DropColumn(
                name: "TargetType",
                table: "Reports");

            migrationBuilder.DropColumn(
                name: "TargetId",
                table: "Reports");

            migrationBuilder.DropColumn(
                name: "ResolutionNote",
                table: "Reports");

            migrationBuilder.DropForeignKey(
                name: "FK_Reports_Users_ReporterUserId",
                table: "Reports");

            migrationBuilder.DropForeignKey(
                name: "FK_Reports_Users_ResolvedByUserId",
                table: "Reports");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Reports",
                table: "Reports");

            migrationBuilder.RenameColumn(
                name: "ReporterUserId",
                table: "Reports",
                newName: "ReporterId");

            migrationBuilder.RenameIndex(
                name: "IX_Reports_ResolvedByUserId",
                table: "Reports",
                newName: "IX_TopicReports_ResolvedByUserId");

            migrationBuilder.RenameTable(
                name: "Reports",
                newName: "TopicReports");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TopicReports",
                table: "TopicReports",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_TopicReports_Users_ReporterId",
                table: "TopicReports",
                column: "ReporterId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TopicReports_Users_ResolvedByUserId",
                table: "TopicReports",
                column: "ResolvedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_TopicReports_Topics_TopicId",
                table: "TopicReports",
                column: "TopicId",
                principalTable: "Topics",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.CreateIndex(
                name: "IX_TopicReports_ReporterId_TopicId",
                table: "TopicReports",
                columns: new[] { "ReporterId", "TopicId" },
                unique: true,
                filter: "\"Status\" = 'open'");

            migrationBuilder.CreateIndex(
                name: "IX_TopicReports_Status_CreatedAt",
                table: "TopicReports",
                columns: new[] { "Status", "CreatedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_TopicReports_TopicId",
                table: "TopicReports",
                column: "TopicId");
        }
    }
}
