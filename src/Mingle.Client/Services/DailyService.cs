using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.JSInterop;
using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.Client.Services;

/// <summary>The daily question with friends' answers, and my own streak and badges. The last state is kept, also on this phone, so the main page shows it at once.</summary>
public sealed class DailyService
{
    private static readonly DailyJsonContext Json = DailyJsonContext.Default;
    private const string Key = "mingle.daily";
    private readonly HttpClient http;
    private readonly IJSRuntime js;
    private DateTimeOffset asked;
    /// <summary>Counts answers and account changes: a reply asked for before one of them is too old to show.</summary>
    private int changes;

    public DailyService(HttpClient http, IJSRuntime js, AccountService accounts)
    {
        (this.http, this.js) = (http, js);
        // Another account, or none: it must not see these answers.
        accounts.Changed += () => { changes++; Set(null); };
    }

    public DailyState? State { get; private set; }

    /// <summary>The state changed: an answer, or a newer one from the server.</summary>
    public event Action? Changed;

    /// <summary>Shows what this phone saw last, if that was today, until the server answers.</summary>
    public async Task ShowSavedAsync()
    {
        if (State is not null) return;
        try
        {
            if (await js.InvokeAsync<string?>("mingle.get", Key) is not { Length: > 0 } json || JsonSerializer.Deserialize(json, Json.DailyState) is not { } saved) return;
            if (State is null && saved.Today?.Day == DailyRules.Today(DateTimeOffset.UtcNow)) Set(saved, save: false);
        }
        catch (Exception ex) when (ex is JsonException or JSException) { }
    }

    /// <summary>Asks the server; with no connection the last known state stays.</summary>
    public async Task<DailyState?> LoadAsync()
    {
        asked = DateTimeOffset.UtcNow;
        var before = changes;
        try
        {
            var state = await http.GetFromJsonAsync("api/daily", Json.DailyState);
            if (before == changes) Set(state);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException) { }
        return State;
    }

    /// <summary>For a signed-in account: asks again when the last time was a while ago: the app may stay open past midnight.</summary>
    public Task RefreshAsync() => State?.Streak is null || DateTimeOffset.UtcNow - asked > TimeSpan.FromMinutes(15) ? LoadAsync() : Task.CompletedTask;

    /// <summary>Answers today's question; the new state (with its XP), or null when it did not reach the server.</summary>
    public async Task<DailyState?> AnswerAsync(DateOnly day, int option)
    {
        try
        {
            using var response = await http.PostAsync("api/daily/answer", JsonContent.Create(new DailyAnswerBody(day, option), Json.DailyAnswerBody));
            if (!response.IsSuccessStatusCode || await response.Content.ReadFromJsonAsync(Json.DailyState) is not { } state) return null;
            changes++;
            Set(state);
            return state;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException) { return null; }
    }

    /// <summary>Leaves an emoji on a friend's answer, or takes it back with null.</summary>
    public async Task<bool> ReactAsync(DateOnly day, string friendId, string? emoji)
    {
        try
        {
            using var response = await http.PutAsync("api/daily/reaction", JsonContent.Create(new DailyReactionBody(day, friendId, emoji), Json.DailyReactionBody));
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException) { return false; }
    }

    public async Task<Progress?> ProgressAsync()
    {
        try { return await http.GetFromJsonAsync("api/xp/progress", Json.Progress); }
        catch (Exception ex) when (ex is HttpRequestException or JsonException) { return null; }
    }

    /// <summary>A question's text or answers in the player's language.</summary>
    public static TValue? In<TValue>(Dictionary<string, TValue> byLang) => byLang.GetValueOrDefault(Text.UiLang.Code()) ?? byLang.GetValueOrDefault("en");

    private void Set(DailyState? state, bool save = true)
    {
        State = state;
        if (save) _ = state is null ? js.InvokeVoidAsync("mingle.remove", Key) : js.InvokeVoidAsync("mingle.set", Key, JsonSerializer.Serialize(state with { Gain = null }, Json.DailyState));
        Changed?.Invoke();
    }
}
