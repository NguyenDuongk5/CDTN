using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CDTN.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddReservationDeadlines : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "reservation_duration_hours",
                table: "topic_classes",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "reservation_expires_at",
                table: "topic_assignments",
                type: "datetime(6)",
                precision: 6,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_topic_classes_reservation_duration",
                table: "topic_classes",
                sql: "`reservation_duration_hours` IS NULL OR (`reservation_duration_hours` >= 1 AND `reservation_duration_hours` <= 2160)");

            migrationBuilder.CreateIndex(
                name: "ix_topic_assignments_reservation_expires_at_unassigned_at_progr",
                table: "topic_assignments",
                columns: new[] { "reservation_expires_at", "unassigned_at", "progress_status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_topic_classes_reservation_duration",
                table: "topic_classes");

            migrationBuilder.DropIndex(
                name: "ix_topic_assignments_reservation_expires_at_unassigned_at_progr",
                table: "topic_assignments");

            migrationBuilder.DropColumn(
                name: "reservation_duration_hours",
                table: "topic_classes");

            migrationBuilder.DropColumn(
                name: "reservation_expires_at",
                table: "topic_assignments");
        }
    }
}
