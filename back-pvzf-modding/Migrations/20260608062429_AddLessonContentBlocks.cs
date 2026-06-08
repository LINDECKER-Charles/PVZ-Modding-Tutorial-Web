using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace backboilerauth.Migrations
{
    /// <inheritdoc />
    public partial class AddLessonContentBlocks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ContentBlocks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LessonId = table.Column<int>(type: "integer", nullable: false),
                    Order = table.Column<int>(type: "integer", nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Markdown = table.Column<string>(type: "text", nullable: true),
                    Code = table.Column<string>(type: "text", nullable: true),
                    Language = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    FileName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    VideoProvider = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    VideoUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    VideoId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    VideoTitle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentBlocks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContentBlocks_Lessons_LessonId",
                        column: x => x.LessonId,
                        principalTable: "Lessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContentBlocks_LessonId_Order",
                table: "ContentBlocks",
                columns: new[] { "LessonId", "Order" });

            // Backfill : chaque mini-cours existant avec un corps Markdown non vide reçoit
            // un unique bloc markdown (Order = 0). La colonne Type stocke la valeur snake_case
            // de l'enum (littéral 'markdown'). On laisse l'identité (IdentityByDefault) assigner
            // les Id, puis on resynchronise la séquence sur MAX(Id).
            migrationBuilder.Sql(@"
                INSERT INTO ""ContentBlocks"" (""LessonId"", ""Order"", ""Type"", ""Markdown"")
                SELECT ""Id"", 0, 'markdown', ""BodyMarkdown""
                FROM ""Lessons""
                WHERE ""BodyMarkdown"" IS NOT NULL
                  AND length(btrim(""BodyMarkdown"")) > 0;");

            // Resynchronise la séquence d'identité de ContentBlocks.Id après l'insertion en masse.
            migrationBuilder.Sql(@"
                SELECT setval(
                    pg_get_serial_sequence('""ContentBlocks""', 'Id'),
                    COALESCE((SELECT MAX(""Id"") FROM ""ContentBlocks""), 1),
                    (SELECT COUNT(*) FROM ""ContentBlocks"") > 0);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContentBlocks");
        }
    }
}
