using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CDTN.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddTopicDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "code",
                table: "topics",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true,
                collation: "utf8mb4_0900_as_ci")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "max_member",
                table: "topics",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "objective",
                table: "topics",
                type: "text",
                nullable: true,
                collation: "utf8mb4_0900_ai_ci")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "registration_end",
                table: "topics",
                type: "datetime(6)",
                precision: 6,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "registration_start",
                table: "topics",
                type: "datetime(6)",
                precision: 6,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "registration_status",
                table: "topics",
                type: "varchar(30)",
                maxLength: 30,
                nullable: true,
                collation: "utf8mb4_0900_ai_ci")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "supervisor_lecturer_id",
                table: "topics",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_topics_code",
                table: "topics",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_topics_supervisor_lecturer_id",
                table: "topics",
                column: "supervisor_lecturer_id");

            migrationBuilder.AddForeignKey(
                name: "fk_topics_lecturers_supervisor_lecturer_id",
                table: "topics",
                column: "supervisor_lecturer_id",
                principalTable: "lecturers",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_topics_lecturers_supervisor_lecturer_id",
                table: "topics");

            migrationBuilder.DropIndex(
                name: "ix_topics_code",
                table: "topics");

            migrationBuilder.DropIndex(
                name: "ix_topics_supervisor_lecturer_id",
                table: "topics");

            migrationBuilder.DropColumn(
                name: "code",
                table: "topics");

            migrationBuilder.DropColumn(
                name: "max_member",
                table: "topics");

            migrationBuilder.DropColumn(
                name: "objective",
                table: "topics");

            migrationBuilder.DropColumn(
                name: "registration_end",
                table: "topics");

            migrationBuilder.DropColumn(
                name: "registration_start",
                table: "topics");

            migrationBuilder.DropColumn(
                name: "registration_status",
                table: "topics");

            migrationBuilder.DropColumn(
                name: "supervisor_lecturer_id",
                table: "topics");
        }
    }
}
