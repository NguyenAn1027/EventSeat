using System.ComponentModel.DataAnnotations;

namespace EventSeat.Web.Modules.Catalog;

public enum PublicationStatus { Draft, Published, Archived }

public sealed class Event
{
    public Guid Id { get; set; }
    [Required, MaxLength(160)] public string Title { get; set; } = "";
    [Required, MaxLength(160)] public string Slug { get; set; } = "";
    [Required, MaxLength(4000)] public string Description { get; set; } = "";
    [Required, MaxLength(60)] public string Category { get; set; } = "";
    public PublicationStatus Status { get; set; }
    public List<Showtime> Showtimes { get; set; } = [];
}

public sealed class Venue
{
    public Guid Id { get; set; }
    [Required, MaxLength(160)] public string Name { get; set; } = "";
    [Required, MaxLength(300)] public string Address { get; set; } = "";
    public List<Seat> Seats { get; set; } = [];
}

public sealed class Seat
{
    public Guid Id { get; set; }
    public Guid VenueId { get; set; }
    public Venue Venue { get; set; } = null!;
    [Required, MaxLength(12)] public string Label { get; set; } = "";
    public int Row { get; set; }
    public int Column { get; set; }
}

public sealed class Showtime
{
    public Guid Id { get; set; }
    public Guid EventId { get; set; }
    public Event Event { get; set; } = null!;
    public Guid VenueId { get; set; }
    public Venue Venue { get; set; } = null!;
    public DateTime StartsAt { get; set; }
    public DateTime SalesCloseAt { get; set; }
    public List<ShowtimeSeat> Seats { get; set; } = [];
}

// Phase 0 inventory: immutable snapshots when published.
// Hold and ticket pointers are introduced by the future booking migration (ADR-002).
public sealed class ShowtimeSeat
{
    public Guid Id { get; set; }
    public Guid VenueId { get; set; }
    public Guid ShowtimeId { get; set; }
    public Showtime Showtime { get; set; } = null!;
    public Guid SeatId { get; set; }
    public Seat Seat { get; set; } = null!;
    [Required, MaxLength(12)] public string Label { get; set; } = "";
    public int Row { get; set; }
    public int Column { get; set; }
    public decimal Price { get; set; }
}
