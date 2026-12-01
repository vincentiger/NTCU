using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NTCU.Core.Migrations
{
    /// <inheritdoc />
    public partial class AdminRegistrationApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AdminApprovalStatus",
                table: "Members",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AdminApprovedRole",
                table: "Members",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AdminReviewNote",
                table: "Members",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AdminReviewedBy",
                table: "Members",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AdminReviewedUtc",
                table: "Members",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LoginName",
                table: "Members",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Members_LoginName",
                table: "Members",
                column: "LoginName",
                unique: true,
                filter: "[LoginName] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Members_LoginName",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "AdminApprovalStatus",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "AdminApprovedRole",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "AdminReviewNote",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "AdminReviewedBy",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "AdminReviewedUtc",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "LoginName",
                table: "Members");
        }
    }
}
