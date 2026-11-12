using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventSeat.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOrdersAndTickets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Orders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HoldId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    Total = table.Column<decimal>(type: "numeric(13,0)", precision: 13, scale: 0, nullable: false),
                    ConfirmedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Orders", x => x.Id);
                    table.UniqueConstraint("AK_Orders_Id_HoldId", x => new { x.Id, x.HoldId });
                    table.CheckConstraint("CK_Order_Status", "\"Status\" = 'Confirmed'");
                    table.CheckConstraint("CK_Order_Total", "\"Total\" >= 0");
                    table.ForeignKey(
                        name: "FK_Orders_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Orders_SeatHolds_HoldId",
                        column: x => x.HoldId,
                        principalTable: "SeatHolds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Tickets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    HoldId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShowtimeSeatId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tickets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tickets_HoldItems_HoldId_ShowtimeSeatId",
                        columns: x => new { x.HoldId, x.ShowtimeSeatId },
                        principalTable: "HoldItems",
                        principalColumns: new[] { "HoldId", "ShowtimeSeatId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Tickets_Orders_OrderId_HoldId",
                        columns: x => new { x.OrderId, x.HoldId },
                        principalTable: "Orders",
                        principalColumns: new[] { "Id", "HoldId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Tickets_ShowtimeSeats_ShowtimeSeatId",
                        column: x => x.ShowtimeSeatId,
                        principalTable: "ShowtimeSeats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_HoldId",
                table: "Orders",
                column: "HoldId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Orders_UserId_ConfirmedAt",
                table: "Orders",
                columns: new[] { "UserId", "ConfirmedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_HoldId_ShowtimeSeatId",
                table: "Tickets",
                columns: new[] { "HoldId", "ShowtimeSeatId" });

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_OrderId_HoldId",
                table: "Tickets",
                columns: new[] { "OrderId", "HoldId" });

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_ShowtimeSeatId",
                table: "Tickets",
                column: "ShowtimeSeatId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Tickets");

            migrationBuilder.DropTable(
                name: "Orders");
        }
    }
}
