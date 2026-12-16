using System.Net;
using System.Net.Http.Json;
using Mingle.Contracts;

namespace Mingle.Client.Services;

/// <summary>
/// The account signed in on this phone. The server keeps the sign-in in a secure cookie the app cannot read, so this
/// asks the server who is signed in once per visit. Signing in brings the account's decks to this phone and moves the
/// decks this phone made into the account.
/// </summary>
public sealed class AccountService(HttpClient http, DeviceDeckStore deviceDecks, SharedDecksService shared)
{
    private static readonly AccountJsonContext Json = AccountJsonContext.Default;
    private AccountInfo? me;
    private bool known;

    /// <summary>Raised when someone signs in or out, or the account changes.</summary>
    public event Action? Changed;

    public AccountInfo? Me => me;

    /// <summary>The server has said who is signed in; until then (offline) null means "don't know".</summary>
    public bool Known => known;

    /// <summary>Who is signed in on this phone; null for a guest or when the server cannot be reached.</summary>
    public async Task<AccountInfo?> GetAsync()
    {
        if (known) return me;
        // A page's parts that ask at the same moment share one request.
        var mine = asking ??= AskAsync();
        try { return await mine; }
        finally { if (asking == mine) asking = null; }
    }

    private Task<AccountInfo?>? asking;

    private async Task<AccountInfo?> AskAsync()
    {
        try
        {
            using var response = await http.GetAsync("api/account/me");
            if (known) return me; // signed in or out while this was on its way: that is newer
            me = response.StatusCode == HttpStatusCode.OK ? await response.Content.ReadFromJsonAsync(Json.AccountInfo) : null;
            known = true;
        }
        catch (HttpRequestException)
        {
            // Offline: play as a guest for now, ask again next time.
        }
        return me;
    }

    /// <summary>Creates the account and signs in; returns one of <see cref="AccountErrors"/> when refused.</summary>
    public Task<string?> RegisterAsync(string email, string username, string password) =>
        SignInAsync("api/account/register", JsonContent.Create(new RegisterRequest(email, username, password), Json.RegisterRequest));

    /// <param name="login">The email or the username.</param>
    public Task<string?> LoginAsync(string login, string password) =>
        SignInAsync("api/account/login", JsonContent.Create(new LoginRequest(login, password), Json.LoginRequest));

    /// <summary>Asks for an email with a link to choose a new password; returns an error code when it could not be sent.</summary>
    public async Task<string?> ForgotAsync(string login, string lang)
    {
        using var response = await http.PostAsync("api/account/forgot", JsonContent.Create(new ForgotRequest(login, lang), Json.ForgotRequest));
        return response.IsSuccessStatusCode ? null : await ErrorAsync(response);
    }

    /// <summary>The new password, with the account and token from the emailed link; also signs in.</summary>
    public Task<string?> ResetAsync(string id, string token, string password) =>
        SignInAsync("api/account/reset", JsonContent.Create(new ResetRequest(id, token, password), Json.ResetRequest));

    /// <summary>Whether Google can be used here, and who came back from its page without an account yet.</summary>
    public async Task<GoogleState> GoogleAsync()
    {
        try { return await http.GetFromJsonAsync("api/account/google/state", Json.GoogleState) ?? new(false); }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException) { return new(false); }
    }

    /// <summary>The last step the first time: a username for a new account, or the password of the one with this email.</summary>
    public Task<string?> FinishGoogleAsync(string username, string password) =>
        SignInAsync("api/account/google/finish", JsonContent.Create(new GoogleFinish(username, password), Json.GoogleFinish));

    public async Task LogoutAsync(bool everywhere = false)
    {
        try { using var _ = await http.PostAsync(everywhere ? "api/account/logout-all" : "api/account/logout", null); }
        catch (HttpRequestException) { }
        await deviceDecks.ForgetOwnedAsync();
        Set(null);
    }

    /// <summary>Changes the name others see; the username stays.</summary>
    public async Task<string?> ChangeNameAsync(string name)
    {
        using var response = await http.PutAsync("api/account/name", JsonContent.Create(new NameRequest(name), Json.NameRequest));
        if (!response.IsSuccessStatusCode) return await ErrorAsync(response);
        Set(await response.Content.ReadFromJsonAsync(Json.AccountInfo));
        return null;
    }

    /// <summary>Deletes the account and its decks.</summary>
    public async Task<string?> DeleteAsync(string password)
    {
        using var response = await http.PostAsync("api/account/delete", JsonContent.Create(new DeleteAccountRequest(password), Json.DeleteAccountRequest));
        if (!response.IsSuccessStatusCode) return await ErrorAsync(response);
        await deviceDecks.ForgetOwnedAsync(deleted: true);
        Set(null);
        return null;
    }

    /// <summary>The "about you" answers; empty when they can't be read.</summary>
    /// <summary>What the profile page shows, in one call; null when the server cannot be reached.</summary>
    public async Task<ProfileOverview?> OverviewAsync()
    {
        try { return await http.GetFromJsonAsync("api/account/overview", ProfileJsonContext.Default.ProfileOverview); }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException) { return null; }
    }

    public async Task<Dictionary<string, List<string>>> GetProfileAsync()
    {
        try { return (await http.GetFromJsonAsync("api/account/profile", ProfileJsonContext.Default.ProfileAnswers))?.Answers ?? []; }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException) { return []; }
    }

    /// <summary>Saves the answers; false when the server can't be reached.</summary>
    public async Task<bool> SaveProfileAsync(Dictionary<string, List<string>> answers)
    {
        try
        {
            using var response = await http.PutAsync("api/account/profile", JsonContent.Create(new ProfileAnswers(answers), ProfileJsonContext.Default.ProfileAnswers));
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException) { return false; }
    }

    private async Task<string?> SignInAsync(string path, HttpContent body)
    {
        HttpResponseMessage response;
        try { response = await http.PostAsync(path, body); }
        catch (HttpRequestException) { return "offline"; }
        using (response)
        {
            if (!response.IsSuccessStatusCode) return await ErrorAsync(response);
            Set(await response.Content.ReadFromJsonAsync(Json.AccountInfo));
        }
        await SyncDecksAsync();
        return null;
    }

    /// <summary>The decks this phone made move into the account; the account's decks come to this phone.</summary>
    public async Task SyncDecksAsync()
    {
        try
        {
            var claims = (await deviceDecks.ListAsync()).Where(d => d.EditKey is not null).Select(d => new DeckClaim(d.Id, d.EditKey!)).ToList();
            using var response = await http.PostAsync("api/account/decks/claim", JsonContent.Create(claims, Json.ListDeckClaim));
            if (response.IsSuccessStatusCode && await response.Content.ReadFromJsonAsync(Json.ListString) is { } owned)
                await deviceDecks.SetOwnedAsync(owned);
            if (await shared.GotAsync() is { } got) await deviceDecks.SetGotAsync(got);
        }
        catch (HttpRequestException)
        {
            // Next sign-in tries again; nothing is lost.
        }
    }

    /// <summary>The looks just put on in the shop.</summary>
    public void SetLook(Look look)
    {
        if (me is not null) Set(me with { Look = look });
    }

    private void Set(AccountInfo? account)
    {
        (me, known) = (account, true);
        Changed?.Invoke();
    }

    private static async Task<string> ErrorAsync(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.TooManyRequests) return "too-many";
        try { return (await response.Content.ReadFromJsonAsync(Json.AccountError))?.Error ?? "failed"; }
        catch (System.Text.Json.JsonException) { return "failed"; }
    }
}
