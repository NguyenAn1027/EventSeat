using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EventSeat.Web.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20270101000000_AddEventSeatLimit")]
public sealed class AddEventSeatLimit : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>("SeatLimit", "Events", type: "integer", nullable: false, defaultValue: 4);
        migrationBuilder.AddCheckConstraint("CK_Events_SeatLimit", "Events", "\"SeatLimit\" IN (2, 4, 6, 8)");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint("CK_Events_SeatLimit", "Events");
        migrationBuilder.DropColumn("SeatLimit", "Events");
    }
}
