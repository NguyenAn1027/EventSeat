using EventSeat.Web.Modules.Catalog;

namespace EventSeat.Web.Modules.Booking;

public sealed class SeatHold
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = "";
    public Guid ShowtimeId { get; set; }
    public Showtime Showtime { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public List<HoldItem> Items { get; set; } = [];
}

public sealed class HoldItem
{
    public Guid HoldId { get; set; }
    public Guid ShowtimeId { get; set; }
    public Guid ShowtimeSeatId { get; set; }
    public ShowtimeSeat ShowtimeSeat { get; set; } = null!;
    public decimal PriceSnapshot { get; set; }
}

public sealed class IdempotencyRecord
{
    public string UserId { get; set; } = "";
    public string Operation { get; set; } = "";
    public Guid Key { get; set; }
    public byte[] RequestHash { get; set; } = [];
    public Guid? ResultId { get; set; }
}

public sealed record HoldRequest(Guid ShowtimeId, Guid[]? SeatIds);
public sealed record HeldSeat(Guid SeatId, string Label, decimal Price);
public sealed record HoldView(Guid HoldId, IReadOnlyList<HeldSeat> Items, decimal Total, DateTime ExpiresAt, DateTime ServerNow);

public sealed class HoldRuleException(int status, string code, string message, Guid[]? seatIds = null) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
    public Guid[]? SeatIds { get; } = seatIds;
}
