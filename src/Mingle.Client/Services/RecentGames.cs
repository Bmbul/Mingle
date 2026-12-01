using System.Text.Json;
using Microsoft.JSInterop;

namespace Mingle.Client.Services;

/// <summary>The games last started on this phone, newest first, for the home screen. Kept in the browser's storage.</summary>
public sealed class RecentGames(IJSRuntime js)
{
    private const string Key = "mingle.recentGames";
    private const int Keep = 6;

    /// <summary>A game started on one phone or online, by a couple or a group (<see cref="Who"/> is the games screen's
    /// <c>who</c>; older entries have none).</summary>
    public sealed record Entry(string Game, bool Online, string? Who = null);

    public async Task<IReadOnlyList<Entry>> GetAsync()
    {
        try
        {
            var json = await js.InvokeAsync<string?>("mingle.get", Key);
            var list = string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize(json, RecentJson.Default.ListEntry);
            return [.. (list ?? []).Where(e => GameCatalog.Find(e.Game) is { } g && g.Plays(e.Online))];
        }
        catch (Exception ex) when (ex is JsonException or JSException or InvalidOperationException)
        {
            return [];
        }
    }

    /// <summary>Puts a game first (or moves it there); the same game played another way, or by a couple instead of a group, is its own entry.</summary>
    public async Task AddAsync(string game, bool online, string? who)
    {
        var entry = new Entry(game, online, who);
        var list = (await GetAsync()).Where(e => e != entry).Prepend(entry).Take(Keep).ToList();
        try
        {
            await js.InvokeVoidAsync("mingle.set", Key, JsonSerializer.Serialize(list, RecentJson.Default.ListEntry));
        }
        catch (JSException)
        {
            // Storage can be full or blocked; the list is only a convenience.
        }
    }
}

/// <summary>Compile-time JSON for the recent games list; the published app is trimmed.</summary>
[System.Text.Json.Serialization.JsonSerializable(typeof(List<RecentGames.Entry>))]
internal sealed partial class RecentJson : System.Text.Json.Serialization.JsonSerializerContext;
