using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EventSeat.Web.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261225040000_AddTicketCheckedInAt")]
public sealed class AddTicketCheckedInAt : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "Tickets" ADD COLUMN IF NOT EXISTS "CheckedInAt" timestamp with time zone;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "Tickets" DROP COLUMN IF EXISTS "CheckedInAt";
            """);
    }
}
