using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Mingle.Contracts;

namespace Mingle.Client.Services;

/// <summary>Coins and the shop. The last state is kept, so the coin count shows at once.</summary>
public sealed class ShopService
{
    private static readonly ShopJsonContext Json = ShopJsonContext.Default;
    private readonly HttpClient http;
    private readonly AccountService accounts;
    private readonly ContentService content;

    public ShopService(HttpClient http, AccountService accounts, ContentService content)
    {
        (this.http, this.accounts, this.content) = (http, accounts, content);
        accounts.Changed += () => { if (accounts.Me is null) State = null; };
    }

    public ShopState? State { get; private set; }

    /// <summary>Raised when the coin count or what is owned changes.</summary>
    public event Action? Changed;

    /// <summary>Asks the server; false when it cannot be reached or coins are off (the last known state stays).</summary>
    public async Task<bool> LoadAsync()
    {
        try
        {
            using var response = await http.GetAsync("api/shop");
            if (response.StatusCode == HttpStatusCode.NotFound) State = null;
            if (!response.IsSuccessStatusCode) return false;
            Set(await response.Content.ReadFromJsonAsync(Json.ShopState));
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException) { return false; }
    }

    /// <summary>The coins just earned somewhere else (a game, the daily question), so the count is right before the next load.</summary>
    public void Earned(int coins)
    {
        if (coins > 0 && State is { } state) Set(state with { Coins = state.Coins + coins });
    }

    /// <summary>Buys an item or a deck: "ok", "coins" (not enough) or "failed".</summary>
    public async Task<string> BuyAsync(string id)
    {
        try
        {
            using var response = await http.PostAsync("api/shop/buy", JsonContent.Create(new BuyBody(id), Json.BuyBody));
            if (response.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict) Set(await response.Content.ReadFromJsonAsync(Json.ShopState));
            if (response.StatusCode == HttpStatusCode.Conflict) return "coins";
            if (!response.IsSuccessStatusCode) return "failed";
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException) { return "failed"; }
        if (State?.Decks.Any(d => d.Deck.Id == id) == true) await content.RefreshStarterAsync(); // the deck is among mine now
        return "ok";
    }

    /// <summary>Puts on an owned item of a kind, or takes the kind off with null; false when it did not reach the server.</summary>
    public async Task<bool> WearAsync(string kind, string? id)
    {
        try
        {
            using var response = await http.PutAsJsonAsync("api/shop/wear", new WearBody(kind, id), Json.WearBody);
            if (!response.IsSuccessStatusCode || await response.Content.ReadFromJsonAsync(Json.Look) is not { } look) return false;
            if (State is { } state) Set(state with { Look = look });
            accounts.SetLook(look);
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException) { return false; }
    }

    private void Set(ShopState? state)
    {
        State = state;
        Changed?.Invoke();
    }
}
