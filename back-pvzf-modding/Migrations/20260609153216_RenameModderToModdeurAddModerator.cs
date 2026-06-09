using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backboilerauth.Migrations
{
    /// <inheritdoc />
    public partial class RenameModderToModdeurAddModerator : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Renommage du rôle MODDER -> MODDEUR sur les comptes existants
            // (le rôle MODERATEUR est nouveau : attribué manuellement, aucune donnée à migrer).
            migrationBuilder.Sql("UPDATE \"Users\" SET \"Role\" = 'MODDEUR' WHERE \"Role\" = 'MODDER';");
            migrationBuilder.Sql("UPDATE \"Users\" SET \"PreviousRole\" = 'MODDEUR' WHERE \"PreviousRole\" = 'MODDER';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE \"Users\" SET \"Role\" = 'MODDER' WHERE \"Role\" = 'MODDEUR';");
            migrationBuilder.Sql("UPDATE \"Users\" SET \"PreviousRole\" = 'MODDER' WHERE \"PreviousRole\" = 'MODDEUR';");
        }
    }
}
