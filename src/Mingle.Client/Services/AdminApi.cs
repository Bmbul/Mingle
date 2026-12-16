using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.JSInterop;
using Mingle.Contracts;

namespace Mingle.Client.Services;

/// <summary>An admin API call that failed, with the server's reason.</summary>
public sealed class AdminApiException(string message) : Exception(message);

/// <summary>
/// The admin panel's calls. The admin password is sent with each call and kept on this device after a
/// successful sign-in, until "Sign out".
/// </summary>
public sealed class AdminApi(HttpClient http, IJSRuntime js)
{
    private const string StoreKey = "mingle.adminKey";
    private static readonly AdminJsonContext Json = AdminJsonContext.Default;

    private string? key;

    public bool SignedIn => key is not null;

    /// <summary>Signs in with the password kept from last time, if it still works.</summary>
    public async Task<bool> TryRestoreAsync()
    {
        var saved = await js.InvokeAsync<string?>("mingle.getItem", StoreKey);
        return !string.IsNullOrEmpty(saved) && await SignInAsync(saved);
    }

    public async Task<bool> SignInAsync(string password)
    {
        key = password;
        var response = await SendAsync(new HttpRequestMessage(HttpMethod.Get, "api/admin/ping"), throwOnError: false);
        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            await js.InvokeVoidAsync("mingle.setItem", StoreKey, password);
            return true;
        }
        key = null;
        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new AdminApiException("The admin panel is off on this server (no admin password is set).");
        return false;
    }

    public async Task SignOutAsync()
    {
        key = null;
        await js.InvokeVoidAsync("mingle.setItem", StoreKey, null);
    }

    public async Task<List<AdminDeckSummary>> ListAsync() =>
        await ReadAsync(await SendAsync(new(HttpMethod.Get, "api/admin/decks")), Json.ListAdminDeckSummary);

    /// <summary>Downloads the template or an export and saves it as a file.</summary>
    public async Task DownloadAsync(string path, string fallbackName)
    {
        var response = await SendAsync(new(HttpMethod.Get, path));
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var disposition = response.Content.Headers.ContentDisposition;
        var name = (disposition?.FileNameStar ?? disposition?.FileName)?.Trim('"') ?? fallbackName;
        var type = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        await js.InvokeVoidAsync("mingle.download", name, type, bytes);
    }

    public async Task<AdminImport> ImportAsync(Stream file, string fileName)
    {
        using var form = new MultipartFormDataContent();
        var content = new StreamContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        form.Add(content, "file", fileName);
        return await ReadAsync(await SendAsync(new(HttpMethod.Post, "api/admin/import") { Content = form }), Json.AdminImport);
    }

    public async Task<AdminDeck> CheckAsync(AdminDeck deck) =>
        await ReadAsync(await SendAsync(new(HttpMethod.Post, "api/admin/check") { Content = JsonContent.Create(deck, Json.AdminDeck) }), Json.AdminDeck);

    public async Task<AdminReviewResult> ReviewAsync(AdminDeck deck) =>
        await ReadAsync(await SendAsync(new(HttpMethod.Post, "api/admin/review") { Content = JsonContent.Create(deck, Json.AdminDeck) }), Json.AdminReviewResult);

    /// <summary>Publishes a deck. When the server finds errors, the deck comes back with them and nothing is saved.</summary>
    public async Task<(AdminPublished? Published, AdminDeck? Rejected)> PublishAsync(AdminDeck deck)
    {
        var response = await SendAsync(new(HttpMethod.Post, "api/admin/publish") { Content = JsonContent.Create(deck, Json.AdminDeck) }, throwOnError: false);
        if (response.StatusCode == HttpStatusCode.UnprocessableEntity) return (null, await ReadAsync(response, Json.AdminDeck));
        await ThrowIfFailedAsync(response);
        return (await ReadAsync(response, Json.AdminPublished), null);
    }

    public async Task DeleteAsync(string id) => await SendAsync(new(HttpMethod.Delete, $"api/admin/decks/{id}"));

    /// <summary>A starter deck with every card, its tags and the checks' findings.</summary>
    public async Task<AdminDeck> GetDeckAsync(string id) =>
        await ReadAsync(await SendAsync(new(HttpMethod.Get, $"api/admin/decks/{id}")), Json.AdminDeck);

    /// <summary>Saves a card's tag and note at once; "remove" takes it out of every game.</summary>
    public async Task SetTagAsync(string cardId, AdminCardTag tag) =>
        await SendAsync(new(HttpMethod.Put, $"api/admin/cards/{cardId}/tag") { Content = JsonContent.Create(tag, Json.AdminCardTag) });

    public async Task<List<AdminSharedDeck>> SharedAsync() =>
        await ReadAsync(await SendAsync(new(HttpMethod.Get, "api/admin/shared")), Json.ListAdminSharedDeck);

    /// <summary>How often each game was finished in the last days; 0 for all time.</summary>
    public async Task<List<AdminGameCount>> GamesAsync(int days) =>
        await ReadAsync(await SendAsync(new(HttpMethod.Get, $"api/admin/games?days={days}")), Json.ListAdminGameCount);

    /// <summary>Hides a shared deck from everyone, or says it is fine; its reports are cleared either way.</summary>
    public async Task SetHiddenAsync(string id, bool hidden) =>
        await SendAsync(new(HttpMethod.Put, $"api/admin/shared/{id}/hidden?value={(hidden ? "true" : "false")}"));

    public async Task<List<AdminDailyQuestion>> DailyAsync() =>
        await ReadAsync(await SendAsync(new(HttpMethod.Get, "api/admin/daily")), Json.ListAdminDailyQuestion);

    /// <summary>Saves a daily question; without an id it is a new one.</summary>
    public async Task SaveDailyAsync(AdminDailyQuestion question) =>
        await SendAsync(new(HttpMethod.Put, "api/admin/daily") { Content = JsonContent.Create(question, Json.AdminDailyQuestion) });

    public async Task DeleteDailyAsync(string id) => await SendAsync(new(HttpMethod.Delete, $"api/admin/daily/{id}"));

    /// <summary>Has the AI write new questions; they come back unapproved.</summary>
    public async Task WriteDailyAsync() => await SendAsync(new(HttpMethod.Post, "api/admin/daily/write"));

    public async Task<List<AdminPrize>> PrizesAsync() =>
        await ReadAsync(await SendAsync(new(HttpMethod.Get, "api/admin/prizes")), Json.ListAdminPrize);

    public async Task AddPrizeAsync(AdminPrize prize) =>
        await SendAsync(new(HttpMethod.Post, "api/admin/prizes") { Content = JsonContent.Create(prize, Json.AdminPrize) });

    /// <summary>Only a pair that has not started.</summary>
    public async Task<List<AdminShopItem>> ShopAsync() =>
        await ReadAsync(await SendAsync(new(HttpMethod.Get, "api/admin/shop")), Json.ListAdminShopItem);

    /// <summary>Adds an item, or saves one that has an id.</summary>
    public async Task SaveShopItemAsync(AdminShopItem item) =>
        await SendAsync(new(HttpMethod.Post, "api/admin/shop") { Content = JsonContent.Create(item, Json.AdminShopItem) });

    public async Task DeleteShopItemAsync(string id) => await SendAsync(new(HttpMethod.Delete, $"api/admin/shop/{id}"));

    public async Task DeletePrizeAsync(string id) => await SendAsync(new(HttpMethod.Delete, $"api/admin/prizes/{id}"));

    /// <summary>Puts bots into a room that has not started yet.</summary>
    public async Task AddBotsAsync(string code, int count, string level) =>
        await SendAsync(new(HttpMethod.Post, $"api/admin/rooms/{Uri.EscapeDataString(code)}/bots?count={count}&level={level}"));

    public async Task<GameConfig> GetConfigAsync() =>
        await ReadAsync(await SendAsync(new(HttpMethod.Get, "api/admin/config")), Json.GameConfig);

    /// <summary>Saves the game settings; the server says what is wrong when it refuses them.</summary>
    public async Task<GameConfig> SaveConfigAsync(GameConfig config) =>
        await ReadAsync(await SendAsync(new(HttpMethod.Put, "api/admin/config") { Content = JsonContent.Create(config, Json.GameConfig) }), Json.GameConfig);

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, bool throwOnError = true)
    {
        request.Headers.Add("X-Admin-Key", key ?? "");
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request);
        }
        catch (HttpRequestException)
        {
            throw new AdminApiException("Cannot reach the server. Check the connection and try again.");
        }
        if (throwOnError) await ThrowIfFailedAsync(response);
        return response;
    }

    private static async Task ThrowIfFailedAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;
        string? reason = null;
        try
        {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("error", out var e)) reason = e.GetString();
        }
        catch (JsonException) { }
        throw new AdminApiException(reason ?? response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Wrong admin password. Sign in again.",
            HttpStatusCode.TooManyRequests => "Too many requests. Wait a few minutes.",
            HttpStatusCode.RequestEntityTooLarge => "The file is too big (5 MB at most).",
            _ => $"The server answered {(int)response.StatusCode}.",
        });
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type) =>
        await response.Content.ReadFromJsonAsync(type) ?? throw new AdminApiException("The server sent an empty answer.");
}
