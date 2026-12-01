using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NTCU.Core.Migrations
{
    /// <inheritdoc />
    public partial class CourseManagementB02B07 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExternalUrl",
                table: "VideoMaterials",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "IsLearner",
                table: "PlaybackGrants",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Deleted",
                table: "ExamQuestions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Enabled",
                table: "ExamQuestions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Explanation",
                table: "ExamQuestions",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Score",
                table: "ExamQuestions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Type",
                table: "ExamQuestions",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "ExamQuestions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "AdjustedSeconds",
                table: "Enrollments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "AwardedHours",
                table: "Enrollments",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "PassedUtc",
                table: "Enrollments",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Revision",
                table: "Enrollments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RuleId",
                table: "Enrollments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AvailableFrom",
                table: "CourseVideos",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AvailableUntil",
                table: "CourseVideos",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ChapterId",
                table: "CourseVideos",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Published",
                table: "CourseVideos",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Subtitle",
                table: "CourseVideos",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "Archived",
                table: "Courses",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "DrawCount",
                table: "Courses",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ExamMinutes",
                table: "Courses",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Revision",
                table: "Courses",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "ShuffleOptions",
                table: "Courses",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ShuffleQuestions",
                table: "Courses",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "UnpublishDate",
                table: "Courses",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedUtc",
                table: "Courses",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "VideoDescription",
                table: "Courses",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "CourseChapters",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Order = table.Column<int>(type: "int", nullable: false),
                    Enabled = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CourseChapters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CourseChapters_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CourseRules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    WatchSeconds = table.Column<int>(type: "int", nullable: false),
                    ScoreMin = table.Column<int>(type: "int", nullable: false),
                    ScorePolicy = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RetakeLimit = table.Column<int>(type: "int", nullable: false),
                    PassMode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Sequential = table.Column<bool>(type: "bit", nullable: false),
                    RequireSurvey = table.Column<bool>(type: "bit", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CourseRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CourseRules_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExamPapers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    MemberId = table.Column<int>(type: "int", nullable: false),
                    QuestionsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    StartedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SubmittedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Score = table.Column<int>(type: "int", nullable: true),
                    Revision = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamPapers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VideoWatches",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EnrollmentId = table.Column<int>(type: "int", nullable: false),
                    VideoId = table.Column<int>(type: "int", nullable: false),
                    Seconds = table.Column<int>(type: "int", nullable: false),
                    RangesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LastPosition = table.Column<double>(type: "float", nullable: false),
                    LastPingUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    HasBaseline = table.Column<bool>(type: "bit", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VideoWatches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VideoWatches_Enrollments_EnrollmentId",
                        column: x => x.EnrollmentId,
                        principalTable: "Enrollments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_RuleId",
                table: "Enrollments",
                column: "RuleId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseVideos_ChapterId",
                table: "CourseVideos",
                column: "ChapterId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseChapters_CourseId",
                table: "CourseChapters",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseRules_CourseId_Version",
                table: "CourseRules",
                columns: new[] { "CourseId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamPapers_MemberId_CourseId",
                table: "ExamPapers",
                columns: new[] { "MemberId", "CourseId" });

            migrationBuilder.CreateIndex(
                name: "IX_VideoWatches_EnrollmentId_VideoId",
                table: "VideoWatches",
                columns: new[] { "EnrollmentId", "VideoId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_CourseVideos_CourseChapters_ChapterId",
                table: "CourseVideos",
                column: "ChapterId",
                principalTable: "CourseChapters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Enrollments_CourseRules_RuleId",
                table: "Enrollments",
                column: "RuleId",
                principalTable: "CourseRules",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.Sql(@"
UPDATE Courses SET Revision=1, UpdatedUtc=GETUTCDATE(), DrawCount=5, ExamMinutes=60, ShuffleOptions=1, ShuffleQuestions=1;
UPDATE Enrollments SET Revision=1;
UPDATE e SET PassedUtc=GETUTCDATE(),AwardedHours=c.Hours FROM Enrollments e JOIN Courses c ON c.Id=e.CourseId WHERE e.WatchedSeconds>=c.RequiredSeconds AND e.BestScore>=c.PassingScore;
UPDATE ExamQuestions SET Enabled=1, Score=20, Version=1, Type=CASE WHEN (SELECT COUNT(*) FROM OPENJSON(OptionsJson))=2 THEN 'tf' ELSE 'single' END;
UPDATE CourseVideos SET Published=1;
INSERT INTO CourseChapters(CourseId,Title,Description,[Order],Enabled)
SELECT DISTINCT CourseId,N'課程影片',N'由既有課程影片關聯保留',0,1 FROM CourseVideos;
UPDATE v SET ChapterId=c.Id FROM CourseVideos v JOIN CourseChapters c ON c.CourseId=v.CourseId;
UPDATE c SET DrawCount=CASE WHEN q.n>50 THEN 50 ELSE q.n END FROM Courses c JOIN (SELECT CourseId,COUNT(*) n FROM ExamQuestions GROUP BY CourseId) q ON c.Id=q.CourseId;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CourseVideos_CourseChapters_ChapterId",
                table: "CourseVideos");

            migrationBuilder.DropForeignKey(
                name: "FK_Enrollments_CourseRules_RuleId",
                table: "Enrollments");

            migrationBuilder.DropTable(
                name: "CourseChapters");

            migrationBuilder.DropTable(
                name: "CourseRules");

            migrationBuilder.DropTable(
                name: "ExamPapers");

            migrationBuilder.DropTable(
                name: "VideoWatches");

            migrationBuilder.DropIndex(
                name: "IX_Enrollments_RuleId",
                table: "Enrollments");

            migrationBuilder.DropIndex(
                name: "IX_CourseVideos_ChapterId",
                table: "CourseVideos");

            migrationBuilder.DropColumn(
                name: "ExternalUrl",
                table: "VideoMaterials");

            migrationBuilder.DropColumn(
                name: "IsLearner",
                table: "PlaybackGrants");

            migrationBuilder.DropColumn(
                name: "Deleted",
                table: "ExamQuestions");

            migrationBuilder.DropColumn(
                name: "Enabled",
                table: "ExamQuestions");

            migrationBuilder.DropColumn(
                name: "Explanation",
                table: "ExamQuestions");

            migrationBuilder.DropColumn(
                name: "Score",
                table: "ExamQuestions");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "ExamQuestions");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "ExamQuestions");

            migrationBuilder.DropColumn(
                name: "AdjustedSeconds",
                table: "Enrollments");

            migrationBuilder.DropColumn(
                name: "AwardedHours",
                table: "Enrollments");

            migrationBuilder.DropColumn(
                name: "PassedUtc",
                table: "Enrollments");

            migrationBuilder.DropColumn(
                name: "Revision",
                table: "Enrollments");

            migrationBuilder.DropColumn(
                name: "RuleId",
                table: "Enrollments");

            migrationBuilder.DropColumn(
                name: "AvailableFrom",
                table: "CourseVideos");

            migrationBuilder.DropColumn(
                name: "AvailableUntil",
                table: "CourseVideos");

            migrationBuilder.DropColumn(
                name: "ChapterId",
                table: "CourseVideos");

            migrationBuilder.DropColumn(
                name: "Published",
                table: "CourseVideos");

            migrationBuilder.DropColumn(
                name: "Subtitle",
                table: "CourseVideos");

            migrationBuilder.DropColumn(
                name: "Archived",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "DrawCount",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "ExamMinutes",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "Revision",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "ShuffleOptions",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "ShuffleQuestions",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "UnpublishDate",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "UpdatedUtc",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "VideoDescription",
                table: "Courses");
        }
    }
}
