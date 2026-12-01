using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NTCU.Core.Migrations
{
    /// <inheritdoc />
    public partial class CourseStartReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CourseReminderNotices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MemberId = table.Column<int>(type: "int", nullable: false),
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    StartsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    HoursBefore = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    EmailTo = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                    InApp = table.Column<bool>(type: "bit", nullable: false),
                    EmailRequested = table.Column<bool>(type: "bit", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReadUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EmailSentUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LeaseUntilUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Attempts = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CourseReminderNotices", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CourseReminderPreferences",
                columns: table => new
                {
                    MemberId = table.Column<int>(type: "int", nullable: false),
                    DayBefore = table.Column<bool>(type: "bit", nullable: false),
                    ThreeHoursBefore = table.Column<bool>(type: "bit", nullable: false),
                    Email = table.Column<bool>(type: "bit", nullable: false),
                    InApp = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CourseReminderPreferences", x => x.MemberId);
                    table.ForeignKey(
                        name: "FK_CourseReminderPreferences_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CourseReminderNotices_MemberId_CourseId_StartsAt_HoursBefore",
                table: "CourseReminderNotices",
                columns: new[] { "MemberId", "CourseId", "StartsAt", "HoursBefore" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CourseReminderNotices_MemberId_ReadUtc",
                table: "CourseReminderNotices",
                columns: new[] { "MemberId", "ReadUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CourseReminderNotices");

            migrationBuilder.DropTable(
                name: "CourseReminderPreferences");
        }
    }
}
