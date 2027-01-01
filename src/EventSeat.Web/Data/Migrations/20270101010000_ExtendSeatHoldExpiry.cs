using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EventSeat.Web.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20270101010000_ExtendSeatHoldExpiry")]
public sealed class ExtendSeatHoldExpiry : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint("CK_SeatHold_Expiry", "SeatHolds");
        migrationBuilder.AddCheckConstraint("CK_SeatHold_Expiry", "SeatHolds",
            "\"ExpiresAt\" > \"CreatedAt\" AND \"ExpiresAt\" <= \"CreatedAt\" + interval '10 minutes'");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Preserve historical ten-minute holds while enforcing the old limit on new writes.
        migrationBuilder.DropCheckConstraint("CK_SeatHold_Expiry", "SeatHolds");
        migrationBuilder.Sql("""
            ALTER TABLE "SeatHolds" ADD CONSTRAINT "CK_SeatHold_Expiry"
            CHECK ("ExpiresAt" > "CreatedAt" AND "ExpiresAt" <= "CreatedAt" + interval '5 minutes') NOT VALID;
            """);
    }
}
