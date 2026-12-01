using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NTCU.Core.Migrations
{
    /// <inheritdoc />
    public partial class SharedVideoCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CourseId",
                table: "PlaybackGrants",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "VideoId",
                table: "PlaybackGrants",
                type: "int",
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "CourseId",
                table: "MediaJobs",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "VideoId",
                table: "MediaJobs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Capacity",
                table: "Courses",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Classroom",
                table: "Courses",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Courses",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EndsAt",
                table: "Courses",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Hours",
                table: "Courses",
                type: "decimal(8,2)",
                precision: 8,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "Instructor",
                table: "Courses",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Organizer",
                table: "Courses",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "PublishDate",
                table: "Courses",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RegistrationDeadline",
                table: "Courses",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartsAt",
                table: "Courses",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Subcategory",
                table: "Courses",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Tag",
                table: "Courses",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Types",
                table: "Courses",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "VideoMaterials",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OwnerId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Hours = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Subcategory = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Tag = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PlaybackScope = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RequireWatch = table.Column<bool>(type: "bit", nullable: false),
                    RequireExam = table.Column<bool>(type: "bit", nullable: false),
                    PublicationDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AvailableFrom = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AvailableUntil = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ActiveMediaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DurationSeconds = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VideoMaterials", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CatalogFiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseId = table.Column<int>(type: "int", nullable: true),
                    VideoId = table.Column<int>(type: "int", nullable: true),
                    Kind = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Content = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    Downloadable = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CatalogFiles_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CatalogFiles_VideoMaterials_VideoId",
                        column: x => x.VideoId,
                        principalTable: "VideoMaterials",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CourseVideos",
                columns: table => new
                {
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    VideoId = table.Column<int>(type: "int", nullable: false),
                    Order = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CourseVideos", x => new { x.CourseId, x.VideoId });
                    table.ForeignKey(
                        name: "FK_CourseVideos_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CourseVideos_VideoMaterials_VideoId",
                        column: x => x.VideoId,
                        principalTable: "VideoMaterials",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MediaJobs_VideoId",
                table: "MediaJobs",
                column: "VideoId");

            migrationBuilder.CreateIndex(
                name: "IX_Courses_Code",
                table: "Courses",
                column: "Code",
                unique: true,
                filter: "[Code] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogFiles_CourseId_Kind",
                table: "CatalogFiles",
                columns: new[] { "CourseId", "Kind" },
                unique: true,
                filter: "[CourseId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogFiles_VideoId_Kind",
                table: "CatalogFiles",
                columns: new[] { "VideoId", "Kind" },
                unique: true,
                filter: "[VideoId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CourseVideos_VideoId",
                table: "CourseVideos",
                column: "VideoId");

            migrationBuilder.CreateIndex(
                name: "IX_VideoMaterials_Code",
                table: "VideoMaterials",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_MediaJobs_VideoMaterials_VideoId",
                table: "MediaJobs",
                column: "VideoId",
                principalTable: "VideoMaterials",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Preserve existing course/job identities and HLS files.
            migrationBuilder.Sql("""
                UPDATE Courses SET Code=CONCAT('LEGACY-C',Id), Types=4, Classroom='N' WHERE Code IS NULL;
                INSERT INTO VideoMaterials (OwnerId,Code,Name,Description,Source,Hours,Category,Subcategory,Tag,PlaybackScope,RequireWatch,RequireExam,PublicationDate,AvailableFrom,AvailableUntil,ActiveMediaId,DurationSeconds)
                SELECT c.OwnerId,CONCAT('LEGACY-V',c.Id),c.Name,c.Description,'',0,c.Category,'','','AssignedCourses',1,0,NULL,NULL,NULL,c.ActiveMediaId,c.DurationSeconds
                FROM Courses c WHERE c.OwnerId IS NOT NULL AND EXISTS(SELECT 1 FROM MediaJobs j WHERE j.CourseId=c.Id);
                INSERT INTO CourseVideos(CourseId,VideoId,[Order])
                SELECT c.Id,v.Id,0 FROM Courses c JOIN VideoMaterials v ON v.Code=CONCAT('LEGACY-V',c.Id);
                UPDATE j SET VideoId=v.Id FROM MediaJobs j JOIN VideoMaterials v ON v.Code=CONCAT('LEGACY-V',j.CourseId);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MediaJobs_VideoMaterials_VideoId",
                table: "MediaJobs");

            migrationBuilder.DropTable(
                name: "CatalogFiles");

            migrationBuilder.DropTable(
                name: "CourseVideos");

            migrationBuilder.DropTable(
                name: "VideoMaterials");

            migrationBuilder.DropIndex(
                name: "IX_MediaJobs_VideoId",
                table: "MediaJobs");

            migrationBuilder.DropIndex(
                name: "IX_Courses_Code",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "CourseId",
                table: "PlaybackGrants");

            migrationBuilder.DropColumn(
                name: "VideoId",
                table: "PlaybackGrants");

            migrationBuilder.DropColumn(
                name: "VideoId",
                table: "MediaJobs");

            migrationBuilder.DropColumn(
                name: "Capacity",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "Classroom",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "EndsAt",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "Hours",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "Instructor",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "Organizer",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "PublishDate",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "RegistrationDeadline",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "StartsAt",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "Subcategory",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "Tag",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "Types",
                table: "Courses");

            migrationBuilder.AlterColumn<int>(
                name: "CourseId",
                table: "MediaJobs",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
