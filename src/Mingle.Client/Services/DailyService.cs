using System.Net.Http.Json;
using System.Text.Json;
using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.Client.Services;

/// <summary>The daily question with friends' answers, and my own streak and badges. The last state is kept, so the main page shows it at once.</summary>
public sealed class DailyService
{
    private static readonly DailyJsonContext Json = DailyJsonContext.Default;
    private readonly HttpClient http;
    private DateTimeOffset asked;

    public DailyService(HttpClient http, AccountService accounts)
    {
        this.http = http;
        // Another account, or none: it must not see these answers.
        accounts.Changed += () => Set(null);
    }

    public DailyState? State { get; private set; }

    /// <summary>The state changed: an answer, or a newer one from the server.</summary>
    public event Action? Changed;

    /// <summary>Signed in, and today's question has no answer yet.</summary>
    public bool Waiting => State is { Streak: not null, Today.Mine: null };

    /// <summary>Asks the server; with no connection the last known state stays.</summary>
    public async Task<DailyState?> LoadAsync()
    {
        asked = DateTimeOffset.UtcNow;
        try { Set(await http.GetFromJsonAsync("api/daily", Json.DailyState)); }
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

    private void Set(DailyState? state)
    {
        State = state;
        Changed?.Invoke();
    }
}
