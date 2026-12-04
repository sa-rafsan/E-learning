using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ELearning.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSemesterIdToCourseBatch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SemesterId",
                table: "CourseBatches",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CourseBatches_SemesterId",
                table: "CourseBatches",
                column: "SemesterId");

            migrationBuilder.AddForeignKey(
                name: "FK_CourseBatches_Semesters_SemesterId",
                table: "CourseBatches",
                column: "SemesterId",
                principalTable: "Semesters",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CourseBatches_Semesters_SemesterId",
                table: "CourseBatches");

            migrationBuilder.DropIndex(
                name: "IX_CourseBatches_SemesterId",
                table: "CourseBatches");

            migrationBuilder.DropColumn(
                name: "SemesterId",
                table: "CourseBatches");
        }
    }
}
