using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NTCU.Core.Migrations
{
    /// <inheritdoc />
    public partial class CourseVideoChapterAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllChapters",
                table: "CourseVideos",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "CourseVideoChapter",
                columns: table => new
                {
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    VideoId = table.Column<int>(type: "int", nullable: false),
                    ChapterId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CourseVideoChapter", x => new { x.CourseId, x.VideoId, x.ChapterId });
                    table.ForeignKey(
                        name: "FK_CourseVideoChapter_CourseChapters_ChapterId",
                        column: x => x.ChapterId,
                        principalTable: "CourseChapters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CourseVideoChapter_CourseVideos_CourseId_VideoId",
                        columns: x => new { x.CourseId, x.VideoId },
                        principalTable: "CourseVideos",
                        principalColumns: new[] { "CourseId", "VideoId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CourseVideoChapter_ChapterId",
                table: "CourseVideoChapter",
                column: "ChapterId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CourseVideoChapter");

            migrationBuilder.DropColumn(
                name: "AllChapters",
                table: "CourseVideos");
        }
    }
}
