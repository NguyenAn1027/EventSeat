using EventSeat.Web.Modules.Accounts;
using EventSeat.Web.Modules.Catalog;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EventSeat.Web.Data;

public static class DemoSeeder
{
    public static readonly Guid VenueId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    public static readonly Guid MusicId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    public static readonly Guid TechId = Guid.Parse("20000000-0000-0000-0000-000000000002");
    public static readonly Guid DraftId = Guid.Parse("20000000-0000-0000-0000-000000000003");

    public static async Task SeedAsync(IServiceProvider services, IConfiguration config)
    {
        var password = config["Seed:AdminPassword"];
        var email = config["Seed:AdminEmail"];
        if (string.IsNullOrWhiteSpace(password) != string.IsNullOrWhiteSpace(email))
            throw new InvalidOperationException("Configure both Seed:AdminEmail and Seed:AdminPassword, or leave both empty.");
        var db = services.GetRequiredService<ApplicationDbContext>();
        // Seed is an explicit maintenance command; an advisory transaction lock serializes reruns.
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(3470001)");
        if (!await db.Venues.AnyAsync(x => x.Id == VenueId))
        {
            var venue = new Venue { Id = VenueId, Name = "Hội trường EventSeat", Address = "TP. Hồ Chí Minh · Địa điểm demo" };
            for (var row = 1; row <= 4; row++)
            for (var col = 1; col <= 8; col++)
                venue.Seats.Add(new Seat { Id = Guid.Parse($"30000000-0000-0000-0000-{row * 100 + col:000000000000}"), Label = $"{(char)('A' + row - 1)}{col}", Row = row, Column = col });
            db.Venues.Add(venue);
            await db.SaveChangesAsync();
        }
        var seats = await db.Seats.Where(x => x.VenueId == VenueId).ToListAsync();
        var definitions = new[]
        {
            (MusicId, "Đêm nhạc dưới ánh đèn", "dem-nhac-duoi-anh-den", "Âm nhạc", "Một buổi tối dành cho những giai điệu acoustic và những cuộc gặp gỡ. Sự kiện mẫu phục vụ đồ án.", PublicationStatus.Published, 1),
            (TechId, "Công nghệ và những ý tưởng mới", "cong-nghe-va-y-tuong", "Công nghệ", "Cùng khám phá cách những ý tưởng trở thành sản phẩm web. Sự kiện mẫu phục vụ đồ án.", PublicationStatus.Published, 2),
            (DraftId, "Sự kiện nháp", "su-kien-nhap", "Công nghệ", "Dữ liệu kiểm tra: không được xuất hiện trên trang công khai.", PublicationStatus.Draft, 3)
        };
        foreach (var (id, title, slug, category, description, status, index) in definitions)
        {
            if (await db.Events.AnyAsync(x => x.Id == id)) continue;
            var showtime = new Showtime
            {
                Id = Guid.Parse($"40000000-0000-0000-0000-{index:000000000000}"), VenueId = VenueId,
                StartsAt = new DateTime(2027, 1, 16 + index, 12, 0, 0, DateTimeKind.Utc),
                SalesCloseAt = new DateTime(2027, 1, 16 + index, 11, 30, 0, DateTimeKind.Utc),
                Seats = seats.Select(s => new ShowtimeSeat { Id = Guid.NewGuid(), VenueId = VenueId, SeatId = s.Id, Label = s.Label, Row = s.Row, Column = s.Column, Price = s.Row == 1 ? 350000 : 250000 }).ToList()
            };
            db.Events.Add(new Event { Id = id, Title = title, Slug = slug, Category = category, Description = description, Status = status, Showtimes = [showtime] });
        }
        await db.SaveChangesAsync();
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { AccountRoles.User, AccountRoles.Admin })
            if (!await roles.RoleExistsAsync(role)) Check(await roles.CreateAsync(new IdentityRole(role)));
        if (!string.IsNullOrWhiteSpace(password) && !string.IsNullOrWhiteSpace(email))
        {
            var users = services.GetRequiredService<UserManager<IdentityUser>>();
            var user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
                Check(await users.CreateAsync(user, password));
                Check(await users.AddToRoleAsync(user, AccountRoles.Admin));
            }
            else if (!await users.IsInRoleAsync(user, AccountRoles.Admin))
            {
                throw new InvalidOperationException("Seed:AdminEmail already belongs to a non-admin account. Configure a dedicated demo admin email.");
            }
        }
        await tx.CommitAsync();
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors.Select(x => x.Code)));
    }
}
