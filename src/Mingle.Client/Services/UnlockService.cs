using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.JSInterop;
using Mingle.Contracts;

namespace Mingle.Client.Services;

/// <summary>What this player can play: the admin's settings with the account's unlocks.</summary>
public sealed record Playable(GameConfig Config, IReadOnlySet<string> Unlocked, int Cards = 0)
{
    public static readonly Playable Everything = new(new GameConfig(), new HashSet<string>());

    public bool Game(string id) => Config.CanPlay(id, Unlocked);
    public bool Deck(string id) => Config.CanPlayDeck(id, Unlocked);
    public bool Ready(string key) => Config.CanUnlock(key, Cards);
}

/// <summary>
/// The games and decks the signed-in account has unlocked. A copy stays on the phone, so they open offline too.
/// While nothing is locked the server is not asked.
/// </summary>
public sealed class UnlockService(HttpClient http, IJSRuntime js, ConfigService configs, AccountService accounts, PlayedCards played)
{
    private const string Key = "mingle.unlocks";
    private static readonly AccountJsonContext Json = AccountJsonContext.Default;

    /// <summary>What is known without asking the server; null on a device's first visit.</summary>
    public async Task<Playable?> SavedAsync() =>
        await configs.SavedAsync() is { } config ? new Playable(config, await SavedItemsAsync()) : null;

    public async Task<Playable> GetAsync()
    {
        var config = await configs.GetAsync();
        if (!config.AnyLocked()) return new Playable(config, new HashSet<string>());
        var signedIn = await accounts.GetAsync() is not null;
        if (!signedIn && accounts.Known)
        {
            await js.InvokeVoidAsync("mingle.remove", Key); // signed out: the next account has its own
            return new Playable(config, new HashSet<string>());
        }
        if (signedIn)
        {
            try
            {
                await played.SaveAsync(); // the game just played counts
                if (await http.GetFromJsonAsync("api/unlocks", Json.UnlockState) is { } state)
                {
                    await js.InvokeVoidAsync("mingle.set", Key, JsonSerializer.Serialize(state.Items, Json.ListString));
                    return new Playable(config, state.Items.ToHashSet(), state.Cards);
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or JSException) { }
        }
        return new Playable(config, await SavedItemsAsync());
    }

    /// <summary>Unlocks an item (<see cref="UnlockKeys"/>); false when the server refuses or cannot be reached.</summary>
    public async Task<bool> UnlockAsync(string key)
    {
        try
        {
            using var response = await http.PostAsync($"api/unlocks/{Uri.EscapeDataString(key)}", null);
            return response.StatusCode == HttpStatusCode.NoContent;
        }
        catch (HttpRequestException) { return false; }
    }

    private async Task<IReadOnlySet<string>> SavedItemsAsync()
    {
        try
        {
            var json = await js.InvokeAsync<string?>("mingle.get", Key);
            return (string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize(json, Json.ListString))?.ToHashSet() ?? [];
        }
        catch (Exception ex) when (ex is JsonException or JSException) { return new HashSet<string>(); }
    }
}
