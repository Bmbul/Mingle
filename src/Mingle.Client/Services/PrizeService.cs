using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Mingle.Contracts;

namespace Mingle.Client.Services;

/// <summary>The weekly prize. The last state is kept, so the main page shows it at once.</summary>
public sealed class PrizeService
{
    private static readonly PrizeJsonContext Json = PrizeJsonContext.Default;
    private readonly HttpClient http;
    private readonly ContentService content;

    public PrizeService(HttpClient http, AccountService accounts, ContentService content)
    {
        (this.http, this.content) = (http, content);
        accounts.Changed += () => State = null;
    }

    public PrizeState? State { get; private set; }

    /// <summary>The ready pair whose choice already opened by itself, so it does that once per app start.</summary>
    public string? Opened { get; set; }

    /// <summary>Asks the server; false when it cannot be reached (the last known state stays).</summary>
    public async Task<bool> LoadAsync()
    {
        try
        {
            using var response = await http.GetAsync("api/prize");
            if (!response.IsSuccessStatusCode) return false;
            State = response.StatusCode == HttpStatusCode.NoContent ? null : await response.Content.ReadFromJsonAsync(Json.PrizeState);
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException) { return false; }
    }

    /// <summary>The ids of every deck this account won; empty for a guest or when the server cannot be reached.</summary>
    public async Task<List<string>> WonAsync()
    {
        try { return await http.GetFromJsonAsync("api/prize/won", Json.ListString) ?? []; }
        catch (Exception ex) when (ex is HttpRequestException or JsonException) { return []; }
    }

    /// <summary>Takes a deck of the pair on the screen; false when it did not reach the server.</summary>
    public async Task<bool> ChooseAsync(string deckId)
    {
        if (State is not { } state) return false;
        try
        {
            using var response = await http.PostAsync("api/prize", JsonContent.Create(new PrizeChoiceBody(state.PairId, deckId), Json.PrizeChoiceBody));
            if (!response.IsSuccessStatusCode) return false;
            State = await response.Content.ReadFromJsonAsync(Json.PrizeState);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException) { return false; }
        await content.RefreshStarterAsync(); // the deck is among mine now
        return true;
    }
}
