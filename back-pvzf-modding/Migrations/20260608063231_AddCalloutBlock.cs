using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backboilerauth.Migrations
{
    /// <inheritdoc />
    public partial class AddCalloutBlock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CalloutVariant",
                table: "ContentBlocks",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Heading",
                table: "ContentBlocks",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CalloutVariant",
                table: "ContentBlocks");

            migrationBuilder.DropColumn(
                name: "Heading",
                table: "ContentBlocks");
        }
    }
}
