using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backboilerauth.Migrations
{
    /// <inheritdoc />
    public partial class AddI18nLanguageFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // L'index de listing existant est remplacé par une variante préfixée par
            // Language (filtrage par langue appliqué par défaut sur la liste des topics).
            migrationBuilder.DropIndex(
                name: "IX_Topics_Status_Type_CreatedAt",
                table: "Topics");

            // Colonnes ajoutées avec defaultValue 'en' : couvre le backfill des lignes
            // existantes (users + topics) sans script SQL séparé.
            migrationBuilder.AddColumn<string>(
                name: "PreferredLanguage",
                table: "Users",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "en");

            migrationBuilder.AddColumn<string>(
                name: "Language",
                table: "Topics",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "en");

            migrationBuilder.CreateIndex(
                name: "IX_Topics_Language_Status_Type_CreatedAt",
                table: "Topics",
                columns: new[] { "Language", "Status", "Type", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Topics_Language_Status_Type_CreatedAt",
                table: "Topics");

            migrationBuilder.DropColumn(
                name: "Language",
                table: "Topics");

            migrationBuilder.DropColumn(
                name: "PreferredLanguage",
                table: "Users");

            migrationBuilder.CreateIndex(
                name: "IX_Topics_Status_Type_CreatedAt",
                table: "Topics",
                columns: new[] { "Status", "Type", "CreatedAt" });
        }
    }
}
