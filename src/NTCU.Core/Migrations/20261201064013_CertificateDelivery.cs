using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NTCU.Core.Migrations
{
    /// <inheritdoc />
    public partial class CertificateDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CertificateRevokeReason",
                table: "Enrollments",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CertificateRevokedUtc",
                table: "Enrollments",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CertificateDeliveries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MemberId = table.Column<int>(type: "int", nullable: false),
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    PassedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    EmailTo = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                    DueUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SentUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LeaseUntilUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    Error = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    RequestedBy = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CertificateDeliveries", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CertificateDeliveries_MemberId_CourseId_PassedUtc",
                table: "CertificateDeliveries",
                columns: new[] { "MemberId", "CourseId", "PassedUtc" },
                unique: true,
                filter: "[Kind]='auto'");

            migrationBuilder.CreateIndex(
                name: "IX_CertificateDeliveries_Status_DueUtc",
                table: "CertificateDeliveries",
                columns: new[] { "Status", "DueUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CertificateDeliveries");

            migrationBuilder.DropColumn(
                name: "CertificateRevokeReason",
                table: "Enrollments");

            migrationBuilder.DropColumn(
                name: "CertificateRevokedUtc",
                table: "Enrollments");
        }
    }
}
