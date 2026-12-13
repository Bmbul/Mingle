namespace Mingle.API.Rooms;

/// <summary>Once a second, lets the bots in every room make their moves.</summary>
public sealed class BotService(RoomRegistry rooms, IServiceScopeFactory scopes, ILogger<BotService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            foreach (var room in rooms.All)
            {
                try
                {
                    if (!room.PlayBots(Random.Shared)) continue;
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<RoomBroadcaster>().SendAsync(room);
                }
                catch (Exception ex)
                {
                    log.LogWarning(ex, "The bots of a room could not play.");
                }
            }
        }
    }
}
