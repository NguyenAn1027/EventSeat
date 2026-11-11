using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventSeat.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class EnforceInventoryVenue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ShowtimeSeats_Seats_SeatId",
                table: "ShowtimeSeats");

            migrationBuilder.DropForeignKey(
                name: "FK_ShowtimeSeats_Showtimes_ShowtimeId",
                table: "ShowtimeSeats");

            migrationBuilder.DropIndex(
                name: "IX_ShowtimeSeats_SeatId",
                table: "ShowtimeSeats");

            migrationBuilder.AddColumn<Guid>(
                name: "VenueId",
                table: "ShowtimeSeats",
                type: "uuid",
                nullable: true);

            // Preserve existing inventory IDs, labels and prices. Invalid legacy venue
            // membership fails the FK below and rolls back this entire migration.
            migrationBuilder.Sql("""
                UPDATE "ShowtimeSeats" AS inventory
                SET "VenueId" = showtime."VenueId"
                FROM "Showtimes" AS showtime
                WHERE inventory."ShowtimeId" = showtime."Id";
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "VenueId", table: "ShowtimeSeats", type: "uuid", nullable: false,
                oldClrType: typeof(Guid), oldType: "uuid", oldNullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Showtimes_Id_VenueId",
                table: "Showtimes",
                columns: new[] { "Id", "VenueId" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Seats_Id_VenueId",
                table: "Seats",
                columns: new[] { "Id", "VenueId" });

            migrationBuilder.CreateIndex(
                name: "IX_ShowtimeSeats_SeatId_VenueId",
                table: "ShowtimeSeats",
                columns: new[] { "SeatId", "VenueId" });

            migrationBuilder.CreateIndex(
                name: "IX_ShowtimeSeats_ShowtimeId_VenueId",
                table: "ShowtimeSeats",
                columns: new[] { "ShowtimeId", "VenueId" });

            migrationBuilder.AddForeignKey(
                name: "FK_ShowtimeSeats_Seats_SeatId_VenueId",
                table: "ShowtimeSeats",
                columns: new[] { "SeatId", "VenueId" },
                principalTable: "Seats",
                principalColumns: new[] { "Id", "VenueId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ShowtimeSeats_Showtimes_ShowtimeId_VenueId",
                table: "ShowtimeSeats",
                columns: new[] { "ShowtimeId", "VenueId" },
                principalTable: "Showtimes",
                principalColumns: new[] { "Id", "VenueId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ShowtimeSeats_Seats_SeatId_VenueId",
                table: "ShowtimeSeats");

            migrationBuilder.DropForeignKey(
                name: "FK_ShowtimeSeats_Showtimes_ShowtimeId_VenueId",
                table: "ShowtimeSeats");

            migrationBuilder.DropIndex(
                name: "IX_ShowtimeSeats_SeatId_VenueId",
                table: "ShowtimeSeats");

            migrationBuilder.DropIndex(
                name: "IX_ShowtimeSeats_ShowtimeId_VenueId",
                table: "ShowtimeSeats");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Showtimes_Id_VenueId",
                table: "Showtimes");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Seats_Id_VenueId",
                table: "Seats");

            migrationBuilder.DropColumn(
                name: "VenueId",
                table: "ShowtimeSeats");

            migrationBuilder.CreateIndex(
                name: "IX_ShowtimeSeats_SeatId",
                table: "ShowtimeSeats",
                column: "SeatId");

            migrationBuilder.AddForeignKey(
                name: "FK_ShowtimeSeats_Seats_SeatId",
                table: "ShowtimeSeats",
                column: "SeatId",
                principalTable: "Seats",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ShowtimeSeats_Showtimes_ShowtimeId",
                table: "ShowtimeSeats",
                column: "ShowtimeId",
                principalTable: "Showtimes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
