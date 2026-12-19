using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CDTN.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddReservationReminderMarker : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "reservation_reminded_for_expires_at",
                table: "topic_assignments",
                type: "datetime(6)",
                precision: 6,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_topic_assignments_reservation_expires_at_reservation_reminde",
                table: "topic_assignments",
                columns: new[] { "reservation_expires_at", "reservation_reminded_for_expires_at", "unassigned_at", "progress_status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_topic_assignments_reservation_expires_at_reservation_reminde",
                table: "topic_assignments");

            migrationBuilder.DropColumn(
                name: "reservation_reminded_for_expires_at",
                table: "topic_assignments");
        }
    }
}
