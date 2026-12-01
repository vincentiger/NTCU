using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NTCU.Core.Migrations
{
    /// <inheritdoc />
    public partial class LearnerApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LearnerStatus",
                table: "Members",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Approved");

            migrationBuilder.AddColumn<int>(
                name: "LearnerStatusBy",
                table: "Members",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LearnerStatusReason",
                table: "Members",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LearnerStatusUtc",
                table: "Members",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Members_LearnerStatus",
                table: "Members",
                column: "LearnerStatus");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Members_LearnerStatus",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "LearnerStatus",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "LearnerStatusBy",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "LearnerStatusReason",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "LearnerStatusUtc",
                table: "Members");
        }
    }
}
