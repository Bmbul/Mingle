using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.Client.Services;

/// <summary>
/// The cards played on this phone's games, so the next game deals new ones: in the account when signed in, in the
/// browser's storage for a guest. A game is tracked when it starts; what it showed is saved when the next one starts
/// or the player leaves the game's page.
/// </summary>
public sealed class PlayedCards
{
    private const string Key = "mingle.playedCards";
    private const int KeepOnPhone = 5000;
    private static readonly AccountJsonContext Json = AccountJsonContext.Default;

    private readonly HttpClient http;
    private readonly IJSRuntime js;
    private readonly AccountService accounts;
    private Dictionary<string, DateTimeOffset>? seen;
    private string? seenFor;
    private Func<IEnumerable<string>>? tracked;
    private readonly HashSet<string> saved = [];

    public PlayedCards(HttpClient http, IJSRuntime js, AccountService accounts, NavigationManager nav)
    {
        (this.http, this.js, this.accounts) = (http, js, accounts);
        nav.LocationChanged += (_, _) => _ = SaveAsync();
        accounts.Changed += () => seen = null; // someone else's history now
    }

    /// <summary>What has been played, for the game about to start; call <see cref="LoadAsync"/> first.</summary>
    public CardFreshness? Freshness =>
        seen is { Count: > 0 } s ? new CardFreshness(s.ToDictionary(p => p.Key, p => new CardSeen(1, p.Value))) : null;

    public async Task<int> CountAsync() => (await LoadAsync()).Count;

    public async Task<IReadOnlyDictionary<string, DateTimeOffset>> LoadAsync()
    {
        var who = (await accounts.GetAsync())?.Id ?? "";
        if (seen is not null && seenFor == who) return seen;
        seenFor = who;
        seen = who.Length > 0 ? await FromAccountAsync() : await FromPhoneAsync();
        return seen;
    }

    /// <summary>A game started: saves the one before it and remembers this one's cards.</summary>
    public void Track(Func<IEnumerable<string>> played)
    {
        _ = SaveAsync();
        tracked = played;
        saved.Clear();
    }

    /// <summary>Saves the tracked game's cards that are not saved yet.</summary>
    public async Task SaveAsync()
    {
        if (tracked is null) return;
        var fresh = tracked().Where(saved.Add).ToList();
        if (fresh.Count == 0) return;
        var now = DateTimeOffset.UtcNow;
        if (seen is not null) foreach (var id in fresh) seen[id] = now;
        try
        {
            if (accounts.Me is not null)
            {
                using var _ = await http.PostAsync("api/account/cards", JsonContent.Create(fresh, Json.ListString));
            }
            else
            {
                var all = await FromPhoneAsync();
                foreach (var id in fresh) all[id] = now;
                var kept = all.OrderByDescending(p => p.Value).Take(KeepOnPhone).ToDictionary(p => p.Key, p => p.Value.ToUnixTimeSeconds());
                await js.InvokeVoidAsync("mingle.set", Key, JsonSerializer.Serialize(kept, PlayedJson.Default.DictionaryStringInt64));
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or JSException)
        {
            // History only steers which cards come first; losing a game's worth is harmless.
        }
    }

    /// <summary>Start over: every card is new again.</summary>
    public async Task ClearAsync()
    {
        try
        {
            if (accounts.Me is not null) { using var _ = await http.PostAsync("api/account/cards/clear", null); }
            else await js.InvokeVoidAsync("mingle.set", Key, "{}");
            seen = [];
        }
        catch (Exception ex) when (ex is HttpRequestException or JSException)
        {
            seen = null;
        }
    }

    private async Task<Dictionary<string, DateTimeOffset>> FromAccountAsync()
    {
        try
        {
            var list = await http.GetFromJsonAsync("api/account/cards", Json.ListPlayedCard) ?? [];
            return list.ToDictionary(c => c.Id, c => c.Last);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            return [];
        }
    }

    private async Task<Dictionary<string, DateTimeOffset>> FromPhoneAsync()
    {
        try
        {
            var json = await js.InvokeAsync<string?>("mingle.get", Key);
            var map = string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize(json, PlayedJson.Default.DictionaryStringInt64);
            return (map ?? []).ToDictionary(p => p.Key, p => DateTimeOffset.FromUnixTimeSeconds(p.Value));
        }
        catch (Exception ex) when (ex is JsonException or JSException or InvalidOperationException)
        {
            return [];
        }
    }
}

/// <summary>Compile-time JSON for the phone's history (card id → unix seconds); the published app is trimmed.</summary>
[System.Text.Json.Serialization.JsonSerializable(typeof(Dictionary<string, long>))]
internal sealed partial class PlayedJson : System.Text.Json.Serialization.JsonSerializerContext;
