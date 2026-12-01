using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NTCU.Core.Migrations
{
    /// <inheritdoc />
    public partial class PerCourseReminderPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_CourseReminderPreferences",
                table: "CourseReminderPreferences");

            migrationBuilder.AddColumn<int>(
                name: "CourseId",
                table: "CourseReminderPreferences",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddPrimaryKey(
                name: "PK_CourseReminderPreferences",
                table: "CourseReminderPreferences",
                columns: new[] { "MemberId", "CourseId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_CourseReminderPreferences",
                table: "CourseReminderPreferences");

            migrationBuilder.DropColumn(
                name: "CourseId",
                table: "CourseReminderPreferences");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CourseReminderPreferences",
                table: "CourseReminderPreferences",
                column: "MemberId");
        }
    }
}
