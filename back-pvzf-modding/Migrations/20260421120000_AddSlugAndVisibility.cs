using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backboilerauth.Migrations
{
    /// <inheritdoc />
    public partial class AddSlugAndVisibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Slug",
                table: "Users",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsPublic",
                table: "Users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "SlugChangedAt",
                table: "Users",
                type: "timestamp with time zone",
                nullable: true);

            // Backfill: dérive un slug depuis Username (ou local-part de l'email) puis ajoute un suffixe
            // aléatoire garantissant l'unicité sans coûteuse gestion de collisions SQL.
            migrationBuilder.Sql(@"
                UPDATE ""Users""
                SET ""Slug"" = COALESCE(
                        NULLIF(
                            SUBSTRING(
                                REGEXP_REPLACE(
                                    REGEXP_REPLACE(
                                        LOWER(COALESCE(NULLIF(""Username"", ''), SPLIT_PART(""Email"", '@', 1))),
                                        '[^a-z0-9-]+', '-', 'g'
                                    ),
                                    '(^-+|-+$|--+)', '', 'g'
                                ),
                            1, 20),
                            ''
                        ),
                        'user'
                    ) || '-' || SUBSTRING(MD5(RANDOM()::TEXT || ""Id""::TEXT), 1, 6);
            ");

            migrationBuilder.AlterColumn<string>(
                name: "Slug",
                table: "Users",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_Slug",
                table: "Users",
                column: "Slug",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_Slug",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Slug",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "IsPublic",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "SlugChangedAt",
                table: "Users");
        }
    }
}
