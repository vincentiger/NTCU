using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NTCU.Core.Migrations
{
    /// <inheritdoc />
    public partial class CourseClassifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CourseClassifications",
                columns: table => new
                {
                    Key = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: false),
                    ParentCode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CourseClassifications", x => x.Key);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CourseClassifications");
        }
    }
}
