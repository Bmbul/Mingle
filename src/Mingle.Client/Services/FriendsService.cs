using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.Client.Services;

/// <summary>The friends API, for the signed-in account: friends, requests, suggestions and room invitations.</summary>
public sealed class FriendsService(HttpClient http)
{
    private static readonly FriendJsonContext Json = FriendJsonContext.Default;

    public async Task<FriendsOverview?> ListAsync()
    {
        try { return await http.GetFromJsonAsync("api/friends", Json.FriendsOverview); }
        catch (HttpRequestException) { return null; }
    }

    /// <summary>My friends for the invite row: whoever I played with most recently first. Null when offline.</summary>
    /// <summary>A leaderboard (see the server's LeadersController); null when the server cannot be reached.</summary>
    public async Task<List<LeaderRow>?> LeadersAsync(bool week, bool mine)
    {
        try { return await http.GetFromJsonAsync($"api/leaders?week={week}&mine={mine}", Json.ListLeaderRow); }
        catch (Exception ex) when (ex is HttpRequestException or JsonException) { return null; }
    }

    public async Task<List<FriendInfo>?> ToInviteAsync()
    {
        try { return await http.GetFromJsonAsync("api/friends/invite", Json.ListFriendInfo); }
        catch (HttpRequestException) { return null; }
    }

    /// <summary>For the "add friend" buttons in a room: my friends, and whoever I have asked. Null until loaded, and for a guest.</summary>
    public (HashSet<string> Friends, HashSet<string> Asked)? Known { get; private set; }

    public async Task LoadKnownAsync()
    {
        if (await ListAsync() is { } mine) Known = ([.. mine.Friends.Select(f => f.Id)], [.. mine.Outgoing.Select(f => f.Id)]);
    }

    /// <summary>The friend to invite to the next room I open (from "Play" on their profile); the room's lobby sends it.</summary>
    public FriendProfile? InviteNext { get; set; }

    /// <summary>A friend's profile; null when we are not friends or offline.</summary>
    public async Task<FriendProfile?> ProfileAsync(string id)
    {
        try
        {
            using var response = await http.GetAsync($"api/friends/{Uri.EscapeDataString(id)}?lang={Text.UiLang.Code()}");
            return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync(DailyJsonContext.Default.FriendProfile) : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException) { return null; }
    }

    /// <summary>Asks someone to be friends; answers <c>sent</c>, <c>friends</c>, <c>already</c>, <c>self</c>, <c>not-found</c> or <c>offline</c>.</summary>
    public async Task<string> RequestAsync(string? username = null, string? id = null)
    {
        try
        {
            using var response = await http.PostAsync("api/friends/requests", JsonContent.Create(new FriendRequestBody(username, id), Json.FriendRequestBody));
            if (response.StatusCode == HttpStatusCode.TooManyRequests) return "too-many";
            return (await response.Content.ReadFromJsonAsync(Json.FriendRequestOutcome))?.Result ?? "failed";
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException) { return "offline"; }
    }

    /// <summary>My friend link and its QR code; null when offline.</summary>
    public async Task<FriendLink?> LinkAsync()
    {
        try { return await http.GetFromJsonAsync("api/friends/link", Json.FriendLink); }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException) { return null; }
    }

    /// <summary>Whose friend link this is; null when it is made up, has run out, or we are offline.</summary>
    public async Task<FriendLinkOwner?> LinkOwnerAsync(string token)
    {
        try
        {
            using var response = await http.GetAsync($"api/friends/link/{Uri.EscapeDataString(token)}");
            return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync(Json.FriendLinkOwner) : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException) { return null; }
    }

    /// <summary>Uses a friend link; answers <c>friends</c>, <c>already</c>, <c>self</c>, <c>not-found</c>, <c>too-many</c> or <c>offline</c>.</summary>
    public async Task<string> UseLinkAsync(string token)
    {
        try
        {
            using var response = await http.PostAsync($"api/friends/link/{Uri.EscapeDataString(token)}", null);
            if (response.StatusCode == HttpStatusCode.TooManyRequests) return "too-many";
            return (await response.Content.ReadFromJsonAsync(Json.FriendRequestOutcome))?.Result ?? "failed";
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException) { return "offline"; }
    }

    public Task<bool> AcceptAsync(string id) => SendAsync(HttpMethod.Post, $"api/friends/{id}/accept");

    /// <summary>Declines, takes back a request, or ends a friendship.</summary>
    public Task<bool> RemoveAsync(string id) => SendAsync(HttpMethod.Delete, $"api/friends/{id}");

    /// <summary>Invites friends to the room you are in; how many were invited, or null when it failed.</summary>
    public async Task<int?> InviteAsync(string roomCode, IReadOnlyCollection<string> friendIds)
    {
        try
        {
            using var response = await http.PostAsync("api/friends/invites", JsonContent.Create(new InviteBody(roomCode, [.. friendIds]), Json.InviteBody));
            return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync(Json.Int32) : null;
        }
        catch (HttpRequestException) { return null; }
    }

    public async Task<List<InviteInfo>> InvitesAsync()
    {
        try
        {
            using var response = await http.GetAsync("api/friends/invites");
            return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync(Json.ListInviteInfo) ?? [] : [];
        }
        catch (HttpRequestException) { return []; }
    }

    public Task<bool> DismissAsync(string inviteId) => SendAsync(HttpMethod.Delete, $"api/friends/invites/{inviteId}");

    private async Task<bool> SendAsync(HttpMethod method, string path)
    {
        try { using var response = await http.SendAsync(new HttpRequestMessage(method, path)); return response.IsSuccessStatusCode; }
        catch (HttpRequestException) { return false; }
    }
}
