using EventSeat.Web.Modules.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace EventSeat.Web.Modules.Booking;

public sealed class SeatHub : Hub
{
    public async Task Watch(Guid showtimeId)
    {
        if (Context.Items.TryGetValue("show", out var value) && value is string previous)
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, previous);
        var group = showtimeId.ToString("D");
        await Groups.AddToGroupAsync(Context.ConnectionId, group);
        Context.Items["show"] = group;
    }
}

[Authorize(Policy = AccountRoles.AdminPolicy)]
public sealed class MonitorHub : Hub { }

public sealed class SeatNotifier(IHubContext<SeatHub> hub, ILogger<SeatNotifier> logger)
{
    // Notifications are invalidations only. Each browser re-reads its own authorized view.
    public async Task ChangedAsync(Guid showtimeId)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            await hub.Clients.Group(showtimeId.ToString("D"))
                .SendAsync("SeatsChanged", showtimeId, timeout.Token);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Committed seat change will be picked up by polling");
        }
    }
}
