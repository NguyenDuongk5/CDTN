using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CDTN.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddTopicClassFaculty : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "faculty_id",
                table: "topic_classes",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_topic_classes_faculty_id",
                table: "topic_classes",
                column: "faculty_id");

            migrationBuilder.AddForeignKey(
                name: "fk_topic_classes_faculties_faculty_id",
                table: "topic_classes",
                column: "faculty_id",
                principalTable: "faculties",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_topic_classes_faculties_faculty_id",
                table: "topic_classes");

            migrationBuilder.DropIndex(
                name: "ix_topic_classes_faculty_id",
                table: "topic_classes");

            migrationBuilder.DropColumn(
                name: "faculty_id",
                table: "topic_classes");
        }
    }
}
