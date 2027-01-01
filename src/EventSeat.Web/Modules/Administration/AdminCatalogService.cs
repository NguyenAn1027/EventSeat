using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using EventSeat.Web.Data;
using EventSeat.Web.Modules.Catalog;
using Microsoft.EntityFrameworkCore;

namespace EventSeat.Web.Modules.Administration;

public sealed record ArchiveImpact(int Shows, int Tickets, int Orders, int Held)
{
    public bool Blocked => Held > 0 || Tickets > 0;
}

public sealed class AdminCatalogService(ApplicationDbContext db)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false
    };

    private async Task<Event> LockEvent(Guid id, CancellationToken ct) =>
        await db.Events.FromSqlInterpolated($"SELECT * FROM \"Events\" WHERE \"Id\" = {id} FOR UPDATE")
            .SingleOrDefaultAsync(ct) ?? throw new CatalogRuleException("Không tìm thấy sự kiện.", 404);

    private static void RequireDraft(Event item)
    {
        if (item.Status != PublicationStatus.Draft)
            throw new CatalogRuleException("Chỉ sự kiện Nháp mới được sửa cấu trúc suất và ghế.", 409);
    }

    public async Task<Guid> SaveEventAsync(Guid? id, EventInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = id.HasValue ? await LockEvent(id.Value, ct) : new Event { Id = Guid.NewGuid() };
        if (item.Status == PublicationStatus.Archived) throw new CatalogRuleException("Sự kiện đã lưu trữ không được sửa.", 409);
        if (await db.Events.AnyAsync(e => e.Slug == input.Slug && e.Id != item.Id, ct))
            throw new CatalogRuleException("Slug đã được sử dụng. Vui lòng chọn slug khác.", 409);
        item.Title = input.Title.Trim();
        item.Slug = input.Slug;
        item.Description = input.Description.Trim();
        item.Category = input.Category.Trim();
        item.SeatLimit = input.SeatLimit;
        if (!id.HasValue) db.Events.Add(item);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return item.Id;
    }

    private static List<SeatInput> ParseSeats(string json)
    {
        List<SeatInput?>? rows;
        try { rows = JsonSerializer.Deserialize<List<SeatInput?>>(json, JsonOptions); }
        catch (JsonException) { throw new CatalogRuleException("JSON ghế không hợp lệ. Mỗi ghế cần label, row, column và price."); }
        if (rows is null || rows.Count is < 1 or > 300) throw new CatalogRuleException("Sơ đồ cần từ 1 đến 300 ghế.");
        var labels = new HashSet<string>(); var positions = new HashSet<(int, int)>(); var ids = new HashSet<Guid>();
        foreach (var s in rows)
        {
            if (s is null || s.Label is null || !Regex.IsMatch(s.Label, @"\A[A-Z0-9][A-Z0-9-]{0,11}\z") || s.Row is < 1 or > 300 || s.Column is < 1 or > 300)
                throw new CatalogRuleException("Mã ghế gồm 1–12 chữ hoa/số/gạch nối; tọa độ từ 1 đến 300.");
            if (s.Price < 0 || s.Price > 999999999999m || decimal.Truncate(s.Price) != s.Price)
                throw new CatalogRuleException("Giá phải là số nguyên VND từ 0 đến 999999999999.");
            if (!labels.Add(s.Label) || !positions.Add((s.Row, s.Column)) || (s.SeatId is Guid sid && !ids.Add(sid)))
                throw new CatalogRuleException("Trùng mã ghế, tọa độ hoặc SeatId trong sơ đồ.");
        }
        return rows.Select(x => x!).ToList();
    }

    public async Task<Guid> SaveShowtimeAsync(ShowtimeInput input, CancellationToken ct)
    {
        var rows = ParseSeats(input.SeatsJson);
        if (input.Id == Guid.Empty || input.StartsLocal is null || input.SalesCloseLocal is null)
            throw new CatalogRuleException("Thiếu mã suất hoặc thời gian.");
        var starts = VietnamTime.ToUtc(input.StartsLocal.Value);
        var closes = VietnamTime.ToUtc(input.SalesCloseLocal.Value);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        RequireDraft(await LockEvent(input.EventId, ct));
        if (closes > starts || closes <= DateTime.UtcNow)
            throw new CatalogRuleException("Giờ đóng bán phải ở tương lai và không sau giờ bắt đầu.");
        // All administration writers lock Event then Showtime; compatible with future booking's Showtime lock.
        var show = await db.Showtimes.FromSqlInterpolated($"SELECT * FROM \"Showtimes\" WHERE \"Id\" = {input.Id} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        if (show is not null && show.EventId != input.EventId) throw new CatalogRuleException("Suất không thuộc sự kiện.", 404);
        if (show is not null && input.VenueId.HasValue && input.VenueId != show.VenueId)
            throw new CatalogRuleException("Không đổi địa điểm của suất đã tạo; hãy tạo suất mới.");

        Venue venue;
        if ((show?.VenueId ?? input.VenueId) is Guid venueId)
            venue = await db.Venues.Include(v => v.Seats).SingleOrDefaultAsync(v => v.Id == venueId, ct)
                ?? throw new CatalogRuleException("Không tìm thấy địa điểm.");
        else
        {
            if (string.IsNullOrWhiteSpace(input.VenueName) || string.IsNullOrWhiteSpace(input.VenueAddress))
                throw new CatalogRuleException("Nhập tên và địa chỉ cho địa điểm mới.");
            if (rows.Any(s => s.SeatId.HasValue)) throw new CatalogRuleException("Ghế có sẵn không thuộc địa điểm mới.");
            venue = new Venue
            {
                Id = Guid.NewGuid(), Name = input.VenueName.Trim(), Address = input.VenueAddress.Trim(),
                Seats = rows.Select(s => new Seat { Id = Guid.NewGuid(), Label = s.Label, Row = s.Row, Column = s.Column }).ToList()
            };
            db.Venues.Add(venue);
        }
        // Existing venue geometry is immutable; select a subset or create a new venue for another map.
        var selected = new List<(Seat Seat, decimal Price)>();
        foreach (var row in rows)
        {
            var seat = venue.Seats.SingleOrDefault(s => row.SeatId.HasValue ? s.Id == row.SeatId : s.Label == row.Label);
            if (seat is null || seat.Label != row.Label || seat.Row != row.Row || seat.Column != row.Column)
                throw new CatalogRuleException("Ghế phải thuộc đúng địa điểm và khớp mã/tọa độ gốc.");
            selected.Add((seat, row.Price));
        }
        if (show is null)
        {
            show = new Showtime { Id = input.Id, EventId = input.EventId, VenueId = venue.Id };
            db.Showtimes.Add(show);
        }
        else await db.Entry(show).Collection(s => s.Seats).LoadAsync(ct);
        // Preserve inventory IDs for unchanged seats, including on a retried form submission.
        var selectedIds = selected.Select(s => s.Seat.Id).ToHashSet();
        var existing = show.Seats.ToDictionary(s => s.SeatId);
        db.ShowtimeSeats.RemoveRange(existing.Values.Where(s => !selectedIds.Contains(s.SeatId)));
        show.StartsAt = starts;
        show.SalesCloseAt = closes;
        foreach (var (seat, price) in selected)
        {
            if (existing.TryGetValue(seat.Id, out var item)) item.Price = price;
            else db.ShowtimeSeats.Add(new ShowtimeSeat
            {
                Id = Guid.NewGuid(), ShowtimeId = show.Id, VenueId = venue.Id, SeatId = seat.Id,
                Label = seat.Label, Row = seat.Row, Column = seat.Column, Price = price
            });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return show.Id;
    }

    public async Task<ArchiveImpact> ImpactAsync(Guid id, CancellationToken ct)
    {
        var seats = db.ShowtimeSeats.Where(s => s.Showtime.EventId == id);
        var held = await seats.CountAsync(s => s.ActiveHold != null &&
            s.ActiveHold.ExpiresAt > ApplicationDbContext.StatementTimestamp(), ct);
        var pending = await db.Tickets.Where(t => t.ShowtimeSeat.Showtime.EventId == id &&
                t.ShowtimeSeat.Showtime.StartsAt.AddHours(4) > ApplicationDbContext.StatementTimestamp())
            .GroupBy(t => t.ShowtimeSeat.ShowtimeId)
            .Select(g => new { Tickets = g.Count(), Orders = g.Select(t => t.OrderId).Distinct().Count() })
            .ToListAsync(ct);
        return new(pending.Count, pending.Sum(x => x.Tickets), pending.Sum(x => x.Orders), held);
    }

    public async Task SetSalesAsync(Guid id, bool pause, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await LockEvent(id, ct);
        if (item.Status != (pause ? PublicationStatus.Published : PublicationStatus.SalesPaused))
            throw new CatalogRuleException("Trạng thái sự kiện đã thay đổi. Hãy kiểm tra lại.", 409);
        if (!pause && !await db.Showtimes.AnyAsync(s => s.EventId == id &&
                s.SalesCloseAt > ApplicationDbContext.StatementTimestamp(), ct))
            throw new CatalogRuleException("Tất cả suất đã qua hạn bán vé.", 409);
        item.Status = pause ? PublicationStatus.SalesPaused : PublicationStatus.Published;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task ChangeStatusAsync(Guid id, bool archive, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await LockEvent(id, ct);
        var showtimes = await db.Showtimes.FromSqlInterpolated($"""
            SELECT * FROM "Showtimes" WHERE "EventId" = {id} ORDER BY "Id" FOR UPDATE
            """).ToListAsync(ct);
        if (archive)
        {
            // Booking and confirmation take a shared lock on the same event before writing.
            var impact = await ImpactAsync(id, ct);
            if (impact.Blocked)
                throw new CatalogRuleException($"Chưa thể lưu trữ. Còn {impact.Held} ghế đang giữ và {impact.Tickets} vé thuộc {impact.Orders} đơn cho {impact.Shows} suất chưa đóng cổng.", 409);
            item.Status = PublicationStatus.Archived;
        }
        else if (item.Status != PublicationStatus.Published)
        {
            RequireDraft(item);
            var seatCounts = await db.ShowtimeSeats.Where(s => s.Showtime.EventId == id)
                .GroupBy(s => s.ShowtimeId).ToDictionaryAsync(group => group.Key, group => group.Count(), ct);
            var now = DateTime.UtcNow;
            if (showtimes.Count == 0 || showtimes.Any(s => seatCounts.GetValueOrDefault(s.Id) is < 1 or > 300 || s.SalesCloseAt <= now))
                throw new CatalogRuleException("Cần ít nhất một suất diễn. Mỗi suất phải chưa đóng bán và có 1–300 ghế hợp lệ trước khi công bố.");
            item.Status = PublicationStatus.Published;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task DeleteEventAsync(Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await LockEvent(id, ct);
        if (item.Status != PublicationStatus.Draft)
            throw new CatalogRuleException("Chỉ xóa được sự kiện Nháp chưa có suất diễn.", 409);
        if (await db.Showtimes.AnyAsync(s => s.EventId == id, ct)) throw new CatalogRuleException("Sự kiện có suất diễn: hãy lưu trữ thay vì xóa.", 409);
        db.Events.Remove(item);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
