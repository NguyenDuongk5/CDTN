using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CDTN.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AllowTopicRequestWithoutGroup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_topic_assignments_topic_requests_request_id_student_group_id",
                table: "topic_assignments");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_topic_requests_id_student_group_id",
                table: "topic_requests");

            migrationBuilder.DropIndex(
                name: "ix_topic_assignments_request_id_student_group_id",
                table: "topic_assignments");

            migrationBuilder.AlterColumn<int>(
                name: "student_group_id",
                table: "topic_requests",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddForeignKey(
                name: "fk_topic_assignments_topic_requests_request_id",
                table: "topic_assignments",
                column: "request_id",
                principalTable: "topic_requests",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_topic_assignments_topic_requests_request_id",
                table: "topic_assignments");

            migrationBuilder.AlterColumn<int>(
                name: "student_group_id",
                table: "topic_requests",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "ak_topic_requests_id_student_group_id",
                table: "topic_requests",
                columns: new[] { "id", "student_group_id" });

            migrationBuilder.CreateIndex(
                name: "ix_topic_assignments_request_id_student_group_id",
                table: "topic_assignments",
                columns: new[] { "request_id", "student_group_id" });

            migrationBuilder.AddForeignKey(
                name: "fk_topic_assignments_topic_requests_request_id_student_group_id",
                table: "topic_assignments",
                columns: new[] { "request_id", "student_group_id" },
                principalTable: "topic_requests",
                principalColumns: new[] { "id", "student_group_id" },
                onDelete: ReferentialAction.Restrict);
        }
    }
}
