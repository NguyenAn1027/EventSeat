using EventSeat.Web.Modules.Catalog;

namespace EventSeat.Web.Modules.Booking;

public enum OrderStatus { Confirmed }

public sealed class Order
{
    public Guid Id { get; set; }
    public Guid HoldId { get; set; }
    public SeatHold Hold { get; set; } = null!;
    public string UserId { get; set; } = "";
    public decimal Total { get; set; }
    public DateTime ConfirmedAt { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Confirmed;
    public List<Ticket> Tickets { get; set; } = [];
}

public sealed class Ticket
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public Guid HoldId { get; set; }
    public HoldItem HoldItem { get; set; } = null!;
    public Guid ShowtimeSeatId { get; set; }
    public ShowtimeSeat ShowtimeSeat { get; set; } = null!;
    public DateTime? CheckedInAt { get; set; }
}

public sealed record OrderReceipt(Guid OrderId, decimal Total, DateTime ConfirmedAt, int TicketCount);
public sealed record OrderConfirmation(OrderReceipt Receipt, bool Created, Guid ShowtimeId = default);

public sealed record OrderSeat(Guid TicketId, string Label, decimal Price);
public sealed record OrderDetails(Guid Id, string EventTitle, DateTime StartsAt, string VenueName,
    string VenueAddress, DateTime ConfirmedAt, decimal Total, IReadOnlyList<OrderSeat> Seats);
