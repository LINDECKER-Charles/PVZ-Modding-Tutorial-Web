using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backboilerauth.Migrations
{
    /// <inheritdoc />
    public partial class AddLessonDifficultyDiscussion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Difficulty",
                table: "Lessons",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DiscussionTopicId",
                table: "Lessons",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Lessons_DiscussionTopicId",
                table: "Lessons",
                column: "DiscussionTopicId");

            migrationBuilder.AddForeignKey(
                name: "FK_Lessons_Topics_DiscussionTopicId",
                table: "Lessons",
                column: "DiscussionTopicId",
                principalTable: "Topics",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Lessons_Topics_DiscussionTopicId",
                table: "Lessons");

            migrationBuilder.DropIndex(
                name: "IX_Lessons_DiscussionTopicId",
                table: "Lessons");

            migrationBuilder.DropColumn(
                name: "Difficulty",
                table: "Lessons");

            migrationBuilder.DropColumn(
                name: "DiscussionTopicId",
                table: "Lessons");
        }
    }
}
