using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace backboilerauth.Migrations
{
    /// <inheritdoc />
    public partial class AddTranslationsMediaVersioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TranslationGroupId",
                table: "Topics",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TranslationGroupId",
                table: "Lessons",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompareAfterLabel",
                table: "ContentBlocks",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompareAfterUrl",
                table: "ContentBlocks",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompareBeforeLabel",
                table: "ContentBlocks",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompareBeforeUrl",
                table: "ContentBlocks",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImagesJson",
                table: "ContentBlocks",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "LessonVersions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LessonId = table.Column<int>(type: "integer", nullable: false),
                    VersionNumber = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Summary = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Difficulty = table.Column<int>(type: "integer", nullable: true),
                    BlocksJson = table.Column<string>(type: "text", nullable: false),
                    EditorId = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LessonVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LessonVersions_Lessons_LessonId",
                        column: x => x.LessonId,
                        principalTable: "Lessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LessonVersions_Users_EditorId",
                        column: x => x.EditorId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Topics_TranslationGroupId",
                table: "Topics",
                column: "TranslationGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Modules_TranslationGroupId",
                table: "Modules",
                column: "TranslationGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Lessons_TranslationGroupId",
                table: "Lessons",
                column: "TranslationGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_LessonVersions_EditorId",
                table: "LessonVersions",
                column: "EditorId");

            migrationBuilder.CreateIndex(
                name: "IX_LessonVersions_LessonId_VersionNumber",
                table: "LessonVersions",
                columns: new[] { "LessonId", "VersionNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LessonVersions");

            migrationBuilder.DropIndex(
                name: "IX_Topics_TranslationGroupId",
                table: "Topics");

            migrationBuilder.DropIndex(
                name: "IX_Modules_TranslationGroupId",
                table: "Modules");

            migrationBuilder.DropIndex(
                name: "IX_Lessons_TranslationGroupId",
                table: "Lessons");

            migrationBuilder.DropColumn(
                name: "TranslationGroupId",
                table: "Topics");

            migrationBuilder.DropColumn(
                name: "TranslationGroupId",
                table: "Lessons");

            migrationBuilder.DropColumn(
                name: "CompareAfterLabel",
                table: "ContentBlocks");

            migrationBuilder.DropColumn(
                name: "CompareAfterUrl",
                table: "ContentBlocks");

            migrationBuilder.DropColumn(
                name: "CompareBeforeLabel",
                table: "ContentBlocks");

            migrationBuilder.DropColumn(
                name: "CompareBeforeUrl",
                table: "ContentBlocks");

            migrationBuilder.DropColumn(
                name: "ImagesJson",
                table: "ContentBlocks");
        }
    }
}
