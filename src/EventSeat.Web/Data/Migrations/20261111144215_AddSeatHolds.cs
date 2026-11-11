using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventSeat.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSeatHolds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ActiveHoldId",
                table: "ShowtimeSeats",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_ShowtimeSeats_ShowtimeId_Id",
                table: "ShowtimeSeats",
                columns: new[] { "ShowtimeId", "Id" });

            migrationBuilder.CreateTable(
                name: "IdempotencyRecords",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "text", nullable: false),
                    Operation = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Key = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestHash = table.Column<byte[]>(type: "bytea", nullable: false),
                    ResultId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdempotencyRecords", x => new { x.UserId, x.Operation, x.Key });
                    table.ForeignKey(
                        name: "FK_IdempotencyRecords_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SeatHolds",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    ShowtimeId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SeatHolds", x => x.Id);
                    table.UniqueConstraint("AK_SeatHolds_ShowtimeId_Id", x => new { x.ShowtimeId, x.Id });
                    table.CheckConstraint("CK_SeatHold_Expiry", "\"ExpiresAt\" > \"CreatedAt\" AND \"ExpiresAt\" <= \"CreatedAt\" + interval '5 minutes'");
                    table.ForeignKey(
                        name: "FK_SeatHolds_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SeatHolds_Showtimes_ShowtimeId",
                        column: x => x.ShowtimeId,
                        principalTable: "Showtimes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HoldItems",
                columns: table => new
                {
                    HoldId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShowtimeSeatId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShowtimeId = table.Column<Guid>(type: "uuid", nullable: false),
                    PriceSnapshot = table.Column<decimal>(type: "numeric(12,0)", precision: 12, scale: 0, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HoldItems", x => new { x.HoldId, x.ShowtimeSeatId });
                    table.CheckConstraint("CK_HoldItem_Price", "\"PriceSnapshot\" >= 0");
                    table.ForeignKey(
                        name: "FK_HoldItems_SeatHolds_ShowtimeId_HoldId",
                        columns: x => new { x.ShowtimeId, x.HoldId },
                        principalTable: "SeatHolds",
                        principalColumns: new[] { "ShowtimeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HoldItems_ShowtimeSeats_ShowtimeId_ShowtimeSeatId",
                        columns: x => new { x.ShowtimeId, x.ShowtimeSeatId },
                        principalTable: "ShowtimeSeats",
                        principalColumns: new[] { "ShowtimeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ShowtimeSeats_ShowtimeId_ActiveHoldId",
                table: "ShowtimeSeats",
                columns: new[] { "ShowtimeId", "ActiveHoldId" });

            migrationBuilder.CreateIndex(
                name: "IX_HoldItems_ShowtimeId_HoldId",
                table: "HoldItems",
                columns: new[] { "ShowtimeId", "HoldId" });

            migrationBuilder.CreateIndex(
                name: "IX_HoldItems_ShowtimeId_ShowtimeSeatId",
                table: "HoldItems",
                columns: new[] { "ShowtimeId", "ShowtimeSeatId" });

            migrationBuilder.CreateIndex(
                name: "IX_SeatHolds_ExpiresAt",
                table: "SeatHolds",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_SeatHolds_UserId_ShowtimeId_ExpiresAt",
                table: "SeatHolds",
                columns: new[] { "UserId", "ShowtimeId", "ExpiresAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_ShowtimeSeats_SeatHolds_ShowtimeId_ActiveHoldId",
                table: "ShowtimeSeats",
                columns: new[] { "ShowtimeId", "ActiveHoldId" },
                principalTable: "SeatHolds",
                principalColumns: new[] { "ShowtimeId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ShowtimeSeats_SeatHolds_ShowtimeId_ActiveHoldId",
                table: "ShowtimeSeats");

            migrationBuilder.DropTable(
                name: "HoldItems");

            migrationBuilder.DropTable(
                name: "IdempotencyRecords");

            migrationBuilder.DropTable(
                name: "SeatHolds");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_ShowtimeSeats_ShowtimeId_Id",
                table: "ShowtimeSeats");

            migrationBuilder.DropIndex(
                name: "IX_ShowtimeSeats_ShowtimeId_ActiveHoldId",
                table: "ShowtimeSeats");

            migrationBuilder.DropColumn(
                name: "ActiveHoldId",
                table: "ShowtimeSeats");
        }
    }
}
