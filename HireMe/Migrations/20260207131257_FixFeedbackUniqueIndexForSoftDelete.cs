using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HireMe.Migrations
{
    /// <inheritdoc />
    public partial class FixFeedbackUniqueIndexForSoftDelete : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Feedback_JobConnection_FromUser_Unique",
                table: "Feedbacks");

            migrationBuilder.DropIndex(
                name: "IX_Answers_QuestionId",
                table: "Answers");

            migrationBuilder.CreateIndex(
                name: "IX_Feedback_JobConnection_FromUser_Unique",
                table: "Feedbacks",
                columns: new[] { "JobConnectionId", "FromUserId" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Answers_QuestionId",
                table: "Answers",
                column: "QuestionId",
                unique: true,
                filter: "[IsDeleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Feedback_JobConnection_FromUser_Unique",
                table: "Feedbacks");

            migrationBuilder.DropIndex(
                name: "IX_Answers_QuestionId",
                table: "Answers");

            migrationBuilder.CreateIndex(
                name: "IX_Feedback_JobConnection_FromUser_Unique",
                table: "Feedbacks",
                columns: new[] { "JobConnectionId", "FromUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Answers_QuestionId",
                table: "Answers",
                column: "QuestionId",
                unique: true);
        }
    }
}
