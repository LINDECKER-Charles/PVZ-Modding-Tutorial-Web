using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backboilerauth.Migrations
{
    /// <inheritdoc />
    public partial class AddLessonLanguage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // PP-T3 : la langue passe du module au mini-cours. Le modèle déclare la colonne NOT NULL,
            // mais on doit d'abord la créer NULLABLE pour backfiller les données existantes depuis la
            // langue du module porteur, puis la passer NOT NULL. (Hand-edit de la migration générée.)

            // (a) Colonne ajoutée NULLABLE (temporairement) pour permettre le backfill.
            migrationBuilder.AddColumn<string>(
                name: "Language",
                table: "Lessons",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            // (b) Backfill : chaque mini-cours hérite de la langue de son module.
            migrationBuilder.Sql(
                "UPDATE \"Lessons\" SET \"Language\" = m.\"Language\" " +
                "FROM \"Modules\" m WHERE \"Lessons\".\"ModuleId\" = m.\"Id\";");

            // Filet de sécurité : aucune leçon orpheline ne doit rester NULL (langue par défaut).
            migrationBuilder.Sql(
                "UPDATE \"Lessons\" SET \"Language\" = 'en' WHERE \"Language\" IS NULL;");

            // (c) Passage en NOT NULL après backfill (aligne le schéma sur le modèle).
            migrationBuilder.AlterColumn<string>(
                name: "Language",
                table: "Lessons",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(10)",
                oldMaxLength: 10,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Lessons_ModuleId_Language_Status_Order",
                table: "Lessons",
                columns: new[] { "ModuleId", "Language", "Status", "Order" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Lessons_ModuleId_Language_Status_Order",
                table: "Lessons");

            migrationBuilder.DropColumn(
                name: "Language",
                table: "Lessons");
        }
    }
}
