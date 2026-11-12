namespace EventSeat.Web.Modules.Booking;

public sealed record TicketLink(Guid Id, string SeatLabel);
public sealed record TicketOrder(Guid Id, string EventTitle, DateTime StartsAt, DateTime ConfirmedAt,
    IReadOnlyList<TicketLink> Tickets);
public sealed record TicketHistory(IReadOnlyList<TicketOrder> Orders, int Page, bool HasNext);

public sealed record TicketDetails(Guid Id, Guid OrderId, string EventTitle, DateTime StartsAt, string VenueName,
    string VenueAddress, DateTime ConfirmedAt, string SeatLabel, decimal Price);
public sealed record TicketDetailsPage(TicketDetails Ticket, string? QrPng);
