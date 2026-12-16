using Microsoft.AspNetCore.SignalR;
using Mingle.API.Hubs;
using Mingle.Contracts;
using Mingle.DAL;

namespace Mingle.API.Rooms;

/// <summary>After a change in a room: everyone gets their own view, and a game that has just ended is recorded.</summary>
public sealed class RoomBroadcaster(IHubContext<GameHub, IGameClient> hub, CardPlayStore cardPlays, XpAwards xp, TimeProvider clock,
    ILogger<RoomBroadcaster> log)
{
    public async Task SendAsync(Room room)
    {
        await SendViews(room);
        await RecordGame(room);
    }

    private Task SendViews(Room room) => Task.WhenAll(room.ViewsForEveryone().Select(v => hub.Clients.Client(v.ConnectionId).RoomUpdated(v.View)));

    /// <summary>A game that has just ended goes into its players' history, and gives XP to those who finished it.</summary>
    private async Task RecordGame(Room room)
    {
        if (room.TakePlayedGame() is not { } played || played.Accounts.Count == 0) return;
        try
        {
            await cardPlays.RecordAsync(played.Accounts, played.CardIds, clock.GetUtcNow(), CancellationToken.None);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Could not record the played cards.");
        }
        if (played.Finished.Count == 0) return;
        try
        {
            room.SetGains(await xp.GiveAsync(room.Settings.GameId(), online: true, played.Finished, played.Bots, CancellationToken.None));
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Could not give XP.");
            return;
        }
        await SendViews(room);
    }
}
