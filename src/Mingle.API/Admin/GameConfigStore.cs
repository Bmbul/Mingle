using System.Text.Json;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.DAL.Entities;

namespace Mingle.API.Admin;

public sealed class GameConfigException(IReadOnlyList<string> problems) : Exception(string.Join(" ", problems))
{
    public IReadOnlyList<string> Problems { get; } = problems;
}

/// <summary>
/// The admin's game settings: kept in memory for every room and request, loaded from the database at startup and
/// saved there when the admin changes them. Until a value is saved, the defaults in <see cref="GameConfig"/> apply.
/// </summary>
public sealed class GameConfigStore(IServiceScopeFactory scopes, TimeProvider clock, ILogger<GameConfigStore> log)
{
    public const string Key = "game-config";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private volatile GameConfig current = new();

    public GameConfig Current => current;

    /// <summary>Plays with these settings from now on, without saving them.</summary>
    public void Use(GameConfig config) => current = config;

    public async Task LoadAsync(CancellationToken ct = default)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<MingleDbContext>();
            if (await db.Settings.FindAsync([Key], ct) is { } row)
                current = JsonSerializer.Deserialize<GameConfig>(row.Value, Json) ?? new();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A broken or unreadable value must not stop the site: the defaults play.
            log.LogError(ex, "Could not load the game settings; using the defaults.");
        }
    }

    /// <summary>Checks and saves new settings; new rooms and requests use them at once.</summary>
    public async Task SaveAsync(GameConfig config, CancellationToken ct = default)
    {
        var problems = config.Problems().ToList();
        if (problems.Count > 0) throw new GameConfigException(problems);
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MingleDbContext>();
        var row = await db.Settings.FindAsync([Key], ct);
        if (row is null) db.Settings.Add(row = new AppSetting { Key = Key });
        row.Value = JsonSerializer.Serialize(config, Json);
        row.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        Use(config);
    }
}
