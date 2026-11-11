using EventSeat.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace EventSeat.Web.Modules.Catalog;

public sealed record EventCard(Guid Id, string Title, string Category, DateTime? StartsAt, decimal? FromPrice);
public sealed record EventListPage(IReadOnlyList<EventCard> Items, string Query, string Category, int Page, bool HasNext);

public sealed class CatalogService(ApplicationDbContext db)
{
    public const int PageSize = 12;
    public async Task<EventListPage> SearchAsync(string? q, string? category, int page, CancellationToken ct)
    {
        q = q?.Trim() ?? "";
        category = category?.Trim() ?? "";
        var query = db.Events.AsNoTracking().Where(e => e.Status == PublicationStatus.Published);
        if (q.Length > 0) query = query.Where(e => e.Title.ToLower().Contains(q.ToLower()));
        if (category.Length > 0) query = query.Where(e => e.Category == category);
        var items = await query.OrderBy(e => e.Title).ThenBy(e => e.Id)
            .Skip((page - 1) * PageSize).Take(PageSize + 1)
            .Select(e => new EventCard(e.Id, e.Title, e.Category,
                e.Showtimes.Select(s => (DateTime?)s.StartsAt).Min(),
                e.Showtimes.SelectMany(s => s.Seats).Select(s => (decimal?)s.Price).Min()))
            .ToListAsync(ct);
        return new EventListPage(items.Take(PageSize).ToList(), q, category, page, items.Count > PageSize);
    }

    public Task<Event?> DetailAsync(Guid id, CancellationToken ct) => db.Events.AsNoTracking()
        .Include(e => e.Showtimes).ThenInclude(s => s.Venue)
        .Include(e => e.Showtimes).ThenInclude(s => s.Seats)
        .SingleOrDefaultAsync(e => e.Id == id && e.Status == PublicationStatus.Published, ct);
}
