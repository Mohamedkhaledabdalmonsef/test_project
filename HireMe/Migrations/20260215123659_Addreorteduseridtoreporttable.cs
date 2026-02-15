using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HireMe.Migrations
{
    /// <inheritdoc />
    public partial class Addreorteduseridtoreporttable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReportedId",
                table: "Reports",
                type: "nvarchar(450)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Report_ReportedId",
                table: "Reports",
                column: "ReportedId");

            migrationBuilder.AddForeignKey(
                name: "FK_Reports_AspNetUsers_ReportedId",
                table: "Reports",
                column: "ReportedId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Reports_AspNetUsers_ReportedId",
                table: "Reports");

            migrationBuilder.DropIndex(
                name: "IX_Report_ReportedId",
                table: "Reports");

            migrationBuilder.DropColumn(
                name: "ReportedId",
                table: "Reports");
        }
    }
}
