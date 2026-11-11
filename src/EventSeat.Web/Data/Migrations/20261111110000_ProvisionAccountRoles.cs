using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EventSeat.Web.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261111110000_ProvisionAccountRoles")]
public sealed class ProvisionAccountRoles : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            INSERT INTO "AspNetRoles" ("Id", "Name", "NormalizedName", "ConcurrencyStamp")
            VALUES
                (gen_random_uuid()::text, 'User', 'USER', gen_random_uuid()::text),
                (gen_random_uuid()::text, 'Admin', 'ADMIN', gen_random_uuid()::text)
            ON CONFLICT ("NormalizedName") DO NOTHING;

            INSERT INTO "AspNetUserRoles" ("UserId", "RoleId")
            SELECT account."Id", role."Id"
            FROM "AspNetUsers" AS account
            CROSS JOIN "AspNetRoles" AS role
            WHERE role."NormalizedName" = 'USER'
              AND NOT EXISTS (
                  SELECT 1
                  FROM "AspNetUserRoles" AS membership
                  WHERE membership."UserId" = account."Id"
              )
            ON CONFLICT ("UserId", "RoleId") DO NOTHING;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Keep memberships because the previous schema supports them and some predate this migration.
    }
}
