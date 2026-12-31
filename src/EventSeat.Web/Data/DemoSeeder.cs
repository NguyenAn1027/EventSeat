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
    public static readonly Guid WorkshopId = Guid.Parse("20000000-0000-0000-0000-000000000004");
    public static readonly Guid StageId = Guid.Parse("20000000-0000-0000-0000-000000000005");
    public static readonly Guid IndieId = Guid.Parse("20000000-0000-0000-0000-000000000006");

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
            for (var row = 1; row <= 6; row++)
            for (var col = 1; col <= 10; col++)
                venue.Seats.Add(new Seat { Id = Guid.Parse($"30000000-0000-0000-0000-{row * 100 + col:000000000000}"), Label = $"{(char)('A' + row - 1)}{col}", Row = row, Column = col });
            db.Venues.Add(venue);
            await db.SaveChangesAsync();
        }
        var seats = await db.Seats.Where(x => x.VenueId == VenueId).ToListAsync();
        var definitions = new[]
        {
            (MusicId, "Đêm nhạc dưới ánh đèn", "dem-nhac-duoi-anh-den", "Âm nhạc", "Một buổi tối dành cho những giai điệu acoustic và những cuộc gặp gỡ. Sự kiện mẫu phục vụ đồ án.", PublicationStatus.Published, 1),
            (TechId, "Công nghệ và những ý tưởng mới", "cong-nghe-va-y-tuong", "Công nghệ", "Cùng khám phá cách những ý tưởng trở thành sản phẩm web. Sự kiện mẫu phục vụ đồ án.", PublicationStatus.Published, 2),
            (DraftId, "Sự kiện nháp", "su-kien-nhap", "Công nghệ", "Dữ liệu kiểm tra: không được xuất hiện trên trang công khai.", PublicationStatus.Draft, 3),
            (WorkshopId, "Workshop Thiết kế UI/UX Thực chiến", "workshop-thiet-ke-ui-ux", "Workshop", "Thực hành xây dựng hệ thống thiết kế và kiểm thử trải nghiệm người dùng cho sản phẩm web.", PublicationStatus.Published, 4),
            (StageId, "Đêm kịch: Ký ức Sài Gòn", "dem-kich-ky-uc-sai-gon", "Sân khấu", "Vở diễn sân khấu đương đại kết hợp ánh sáng và âm thanh sống động.", PublicationStatus.Published, 5),
            (IndieId, "Liên hoan Âm nhạc Indie", "lien-hoan-am-nhac-indie", "Âm nhạc", "Quy tụ các ban nhạc trẻ với những sáng tác mới và không gian giao lưu ngoài trời.", PublicationStatus.Published, 6)
        };
        var today = VietnamTime.ToLocal(DateTime.UtcNow).Date;
        int[] daysAhead = [7, 14, 21, 21, 30, 45]; // Index 3 is the draft.
        foreach (var (id, title, slug, category, description, status, index) in definitions)
        {
            if (await db.Events.AnyAsync(x => x.Id == id)) continue;
            var isFlatPricing = category is "Công nghệ" or "Workshop" or "Hội thảo";
            var start = VietnamTime.ToUtc(today.AddDays(daysAhead[index - 1]).AddHours(19));
            var showtime = new Showtime
            {
                Id = Guid.Parse($"40000000-0000-0000-0000-{index:000000000000}"), VenueId = VenueId,
                StartsAt = start,
                SalesCloseAt = start.AddMinutes(-30),
                Seats = seats.Select(s => new ShowtimeSeat { Id = Guid.NewGuid(), VenueId = VenueId, SeatId = s.Id, Label = s.Label, Row = s.Row, Column = s.Column, Price = isFlatPricing ? 250000 : (s.Row <= 2 ? 450000 : s.Row <= 4 ? 300000 : 180000) }).ToList()
            };
            db.Events.Add(new Event { Id = id, Title = title, Slug = slug, Category = category, Description = description, Status = status, Showtimes = [showtime] });
        }
        await db.SaveChangesAsync();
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
