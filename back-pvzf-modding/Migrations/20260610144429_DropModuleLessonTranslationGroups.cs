using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backboilerauth.Migrations
{
    /// <inheritdoc />
    public partial class DropModuleLessonTranslationGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Modules_TranslationGroupId",
                table: "Modules");

            migrationBuilder.DropIndex(
                name: "IX_Lessons_TranslationGroupId",
                table: "Lessons");

            migrationBuilder.DropColumn(
                name: "TranslationGroupId",
                table: "Modules");

            migrationBuilder.DropColumn(
                name: "TranslationGroupId",
                table: "Lessons");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TranslationGroupId",
                table: "Modules",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TranslationGroupId",
                table: "Lessons",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Modules_TranslationGroupId",
                table: "Modules",
                column: "TranslationGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Lessons_TranslationGroupId",
                table: "Lessons",
                column: "TranslationGroupId");
        }
    }
}
