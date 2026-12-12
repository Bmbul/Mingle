using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.JSInterop;
using Mingle.Contracts;

namespace Mingle.Client.Services;

/// <summary>What this player can play: the admin's settings with the player's XP.</summary>
public sealed record Playable(GameConfig Config, int Xp = 0)
{
    public static readonly Playable Everything = new(new GameConfig());

    public int Level => Config.Xp.LevelAt(Xp);
    public bool Game(string id) => Config.CanPlay(id, Level);
    public bool Deck(string id) => Config.CanPlayDeck(id, Level);
}

/// <summary>
/// The XP of the signed-in account, and more of it for one-phone games (online games give it on the server). A copy of
/// the total stays on the phone, so what a level opened opens offline too.
/// </summary>
public sealed class XpService(HttpClient http, IJSRuntime js, ConfigService configs, AccountService accounts)
{
    private const string Key = "mingle.xp";
    private static readonly AccountJsonContext Json = AccountJsonContext.Default;
    /// <summary>What each one-phone game gave, so coming back to its end screen does not count it again.</summary>
    private readonly ConditionalWeakTable<object, Task<XpGain?>> games = [];

    /// <summary>What is known without asking the server; null on a device's first visit.</summary>
    public async Task<Playable?> SavedAsync() =>
        await configs.SavedAsync() is { } config ? new Playable(config, await SavedTotalAsync()) : null;

    /// <summary>While nothing is locked the level opens nothing, so the server is not asked for it.</summary>
    public async Task<Playable> GetAsync()
    {
        var config = await configs.GetAsync();
        return new Playable(config, config.AnyLocked() ? await TotalAsync() : 0);
    }

    /// <summary>The account's XP; 0 for a guest, the last known when the server cannot be reached.</summary>
    public async Task<int> TotalAsync()
    {
        if (await accounts.GetAsync() is null && accounts.Known)
        {
            await js.InvokeVoidAsync("mingle.remove", Key); // signed out: the next account has its own
            return 0;
        }
        try
        {
            if (accounts.Me is not null && await http.GetFromJsonAsync("api/xp", Json.XpState) is { } state)
            {
                await SaveAsync(state.Total);
                return state.Total;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException) { }
        return await SavedTotalAsync();
    }

    /// <summary>A one-phone game was stopped early: it gives nothing.</summary>
    /// <param name="game">What is this one game only: its engine object.</param>
    public void Stopped(object game) => games.AddOrUpdate(game, Task.FromResult<XpGain?>(null));

    /// <summary>A one-phone game's end screen is up: what it gave; null when nothing (stopped early, a guest, offline).</summary>
    public Task<XpGain?> FinishedAsync(object game, string id) => games.GetValue(game, _ => SendAsync(id));

    private async Task<XpGain?> SendAsync(string id)
    {
        if (await accounts.GetAsync() is null) return null;
        try
        {
            using var response = await http.PostAsync("api/xp", JsonContent.Create(new FinishedGame(id), Json.FinishedGame));
            if (!response.IsSuccessStatusCode || await response.Content.ReadFromJsonAsync(Json.XpGain) is not { } gain) return null;
            await SaveAsync(gain.Total);
            return gain;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException) { return null; }
    }

    private async Task SaveAsync(int total) => await js.InvokeVoidAsync("mingle.set", Key, total.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private async Task<int> SavedTotalAsync() => int.TryParse(await js.InvokeAsync<string?>("mingle.get", Key), out var total) ? total : 0;
}
