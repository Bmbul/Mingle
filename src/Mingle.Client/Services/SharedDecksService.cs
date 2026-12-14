using System.Net;
using System.Net.Http.Json;
using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.Client.Services;

/// <summary>Decks players share with everyone: the list, one deck's state, and sharing, getting, liking and reporting.</summary>
public sealed class SharedDecksService(HttpClient http)
{
    private static readonly SharedDeckJsonContext Json = SharedDeckJsonContext.Default;

    /// <summary>The game picked on the list, kept while looking at a deck and coming back; null shows every game.</summary>
    public DeckStyle? Game { get; set; }

    /// <summary>The most liked decks first on the list, instead of the newest; kept the same way.</summary>
    public bool Best { get; set; }

    /// <summary>The decks the last game on this phone was started with, to like at its end.</summary>
    public IReadOnlyList<string> Played { get; set; } = [];

    /// <summary>Where the list was opened from, for its back arrow.</summary>
    public string Back { get; set; } = "";

    /// <summary>A page of the list; null when the server can't be reached.</summary>
    /// <param name="game">Only this game's decks; null for every game.</param>
    /// <param name="best">The most liked first, instead of the newest.</param>
    public async Task<SharedDeckPage?> ListAsync(Lang lang, DeckStyle? game = null, int skip = 0, bool best = false)
    {
        try { return await http.GetFromJsonAsync($"api/shared?lang={lang.Code()}&game={game}&skip={skip}&best={(best ? "true" : "false")}", Json.SharedDeckPage); }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException) { return null; }
    }

    /// <summary>Whether a deck is shared, mine, or already on my list; null when offline or it is gone.</summary>
    public async Task<SharedDeckState?> StateAsync(string id)
    {
        try { return await http.GetFromJsonAsync($"api/shared/{Uri.EscapeDataString(id)}", Json.SharedDeckState); }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException) { return null; }
    }

    /// <summary>The shared decks this account got, and whose they are; null when they can't be read.</summary>
    public async Task<List<GotDeck>?> GotAsync()
    {
        try { return await http.GetFromJsonAsync("api/shared/got", Json.ListGotDeck); }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException) { return null; }
    }

    /// <summary>Shares my deck with everyone, or stops; the answer is 400 for a deck with too few cards, null offline.</summary>
    public Task<HttpStatusCode?> ShareAsync(string id, bool share) => SendAsync(share ? HttpMethod.Put : HttpMethod.Delete, id);

    public async Task<bool> GetDeckAsync(string id) => await SendAsync(HttpMethod.Post, $"{id}/get") == HttpStatusCode.NoContent;
    public Task DropAsync(string id) => SendAsync(HttpMethod.Delete, $"{id}/get");
    public async Task<bool> LikeAsync(string id, bool like) =>
        await SendAsync(like ? HttpMethod.Put : HttpMethod.Delete, $"{id}/like") == HttpStatusCode.NoContent;
    public async Task<bool> ReportAsync(string id) => await SendAsync(HttpMethod.Post, $"{id}/report") == HttpStatusCode.NoContent;

    /// <summary>The deck's name in the app's language, or in whatever language it has one.</summary>
    public static string NameOf(SharedDeckInfo deck) =>
        deck.Names.GetValueOrDefault(Text.UiLang.Code()) ?? deck.Names.Values.FirstOrDefault() ?? "";

    private async Task<HttpStatusCode?> SendAsync(HttpMethod method, string path)
    {
        try { using var response = await http.SendAsync(new HttpRequestMessage(method, $"api/shared/{path}")); return response.StatusCode; }
        catch (HttpRequestException) { return null; }
    }
}
