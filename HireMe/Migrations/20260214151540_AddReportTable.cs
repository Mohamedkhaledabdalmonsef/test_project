using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HireMe.Migrations
{
    /// <inheritdoc />
    public partial class AddReportTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Reports",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReporterId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    TargetType = table.Column<int>(type: "int", nullable: false, comment: "Type of entity being reported (Job, Message, etc.)"),
                    TargetId = table.Column<int>(type: "int", nullable: false, comment: "ID of the reported entity"),
                    ReportedContent = table.Column<string>(type: "nvarchar(max)", maxLength: 5000, nullable: false, comment: "Snapshot of content at time of report"),
                    Status = table.Column<int>(type: "int", nullable: false, defaultValue: 0, comment: "Current status of the report"),
                    IsViolation = table.Column<bool>(type: "bit", nullable: true, comment: "LLM's decision on whether content violates policies"),
                    ConfidenceScore = table.Column<double>(type: "float", nullable: true, comment: "LLM confidence score (0-1)"),
                    ViolationCategories = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true, comment: "Comma-separated list of violation categories"),
                    DetailedAnalysisInArabic = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true, comment: "Detailed Arabic analysis for user display"),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "When the report was processed by the system"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Reports_AspNetUsers_ReporterId",
                        column: x => x.ReporterId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Report_CreatedAt",
                table: "Reports",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Report_IsViolation",
                table: "Reports",
                column: "IsViolation");

            migrationBuilder.CreateIndex(
                name: "IX_Report_ReporterId",
                table: "Reports",
                column: "ReporterId");

            migrationBuilder.CreateIndex(
                name: "IX_Report_Status",
                table: "Reports",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Report_Status_CreatedAt",
                table: "Reports",
                columns: new[] { "Status", "CreatedAt" },
                filter: "[Status] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Report_Target",
                table: "Reports",
                columns: new[] { "TargetType", "TargetId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Reports");
        }
    }
}
