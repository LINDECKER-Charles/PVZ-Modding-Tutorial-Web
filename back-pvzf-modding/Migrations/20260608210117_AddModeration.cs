using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backboilerauth.Migrations
{
    /// <inheritdoc />
    public partial class AddModeration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "FrozenAt",
                table: "Users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FrozenReason",
                table: "Users",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreviousRole",
                table: "Users",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "HiddenAt",
                table: "Topics",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HiddenByUserId",
                table: "Topics",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HiddenReason",
                table: "Topics",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "HiddenAt",
                table: "Comments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HiddenByUserId",
                table: "Comments",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HiddenReason",
                table: "Comments",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Topics_HiddenByUserId",
                table: "Topics",
                column: "HiddenByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Comments_HiddenByUserId",
                table: "Comments",
                column: "HiddenByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Comments_Users_HiddenByUserId",
                table: "Comments",
                column: "HiddenByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Topics_Users_HiddenByUserId",
                table: "Topics",
                column: "HiddenByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Comments_Users_HiddenByUserId",
                table: "Comments");

            migrationBuilder.DropForeignKey(
                name: "FK_Topics_Users_HiddenByUserId",
                table: "Topics");

            migrationBuilder.DropIndex(
                name: "IX_Topics_HiddenByUserId",
                table: "Topics");

            migrationBuilder.DropIndex(
                name: "IX_Comments_HiddenByUserId",
                table: "Comments");

            migrationBuilder.DropColumn(
                name: "FrozenAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "FrozenReason",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PreviousRole",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "HiddenAt",
                table: "Topics");

            migrationBuilder.DropColumn(
                name: "HiddenByUserId",
                table: "Topics");

            migrationBuilder.DropColumn(
                name: "HiddenReason",
                table: "Topics");

            migrationBuilder.DropColumn(
                name: "HiddenAt",
                table: "Comments");

            migrationBuilder.DropColumn(
                name: "HiddenByUserId",
                table: "Comments");

            migrationBuilder.DropColumn(
                name: "HiddenReason",
                table: "Comments");
        }
    }
}
