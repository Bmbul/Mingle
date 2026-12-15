using System.Security.Cryptography;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.AspNetCore.RateLimiting;
using Mingle.API.Rooms;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.Engine;

namespace Mingle.API.Controllers;

/// <summary>
/// Friends: requests (accepted ones become friendships), suggestions from who played together, and invitations to
/// online rooms, which friends see on their home screen. Every call is for the signed-in account.
/// </summary>
[ApiController]
[Authorize]
[Route("api/friends")]
public sealed class FriendsController(FriendStore friends, RoomRegistry rooms, TimeProvider clock, IDataProtectionProvider protection) : ControllerBase
{
    private Guid Me => AccountController.AccountId(User) ?? throw new UnauthorizedAccessException();

    public const string Policy = "friends";

    /// <summary>Requests per account, not per address: a whole party adds each other from one Wi-Fi.</summary>
    public static void AddLimit(RateLimiterOptions options) =>
        options.AddPolicy(Policy, http => RateLimitPartition.GetFixedWindowLimiter(
            AccountController.AccountId(http.User)?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(10) }));

    [HttpGet]
    public async Task<FriendsOverview> List(CancellationToken ct) => Overview(await friends.ListAsync(Me, ct));

    public static FriendsOverview Overview(FriendLists lists)
    {
        static FriendInfo Info(FriendRow r) => new(r.Id.ToString(), r.Username, r.Name, ShopController.ToLook(r.Look));
        return new([.. lists.Friends.Select(Info)], [.. lists.Incoming.Select(Info)], [.. lists.Outgoing.Select(Info)]);
    }

    /// <summary>My friends to invite to a room: whoever I played with most recently first, then the others by name.</summary>
    [HttpGet("invite")]
    public async Task<List<FriendInfo>> ToInvite([FromServices] ProgressStore games, CancellationToken ct)
    {
        var recent = (await games.PlayedWithAsync(Me, ct)).Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);
        return [.. (await friends.ListAsync(Me, ct)).Friends.OrderBy(f => recent.GetValueOrDefault(f.Id, int.MaxValue))
            .Select(r => new FriendInfo(r.Id.ToString(), r.Username, r.Name, ShopController.ToLook(r.Look)))];
    }

    /// <summary>A friend's profile; 404 for anyone else, so only friends see each other's.</summary>
    /// <param name="lang">Their shared decks with cards in this language.</param>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Profile(Guid id, [FromQuery] string? lang, [FromServices] PlayerProgress progress, [FromServices] ProgressStore counts,
        [FromServices] XpAwards xp, [FromServices] SharedDeckStore shared, CancellationToken ct)
    {
        if (!await friends.AreFriendsAsync(Me, id, ct) || await friends.AccountAsync(id, ct) is not { } who) return NotFound();
        var theirs = await progress.GetAsync(id, ct);
        var decks = Langs.TryParse(lang, out var l) ? (await shared.ListAsync(Me, l, null, 0, owner: id, ct: ct)).Decks : [];
        return Ok(new FriendProfile(id.ToString(), who.Username, who.Name, (await xp.TotalsAsync([id], ct)).GetValueOrDefault(id), theirs.Badges.First(b => b.Id == "first").Have, theirs.Streak,
            [.. theirs.Badges.Select(b => b with { Have = b.Reached })], await counts.TogetherAsync(Me, id, ct), [.. decks.Select(SharedDecksController.Info)], ShopController.ToLook(who.Look)));
    }

    /// <summary>Asks someone to be friends, by exact username or by id; when they had asked first, you are friends.</summary>
    [HttpPost("requests")]
    [EnableRateLimiting(Policy)]
    public async Task<IActionResult> AskToBeFriends(FriendRequestBody body, CancellationToken ct)
    {
        var result = Guid.TryParse(body.Id, out var id) ? await friends.RequestAsync(Me, id, ct)
            : !string.IsNullOrWhiteSpace(body.Username) ? await friends.RequestAsync(Me, body.Username, ct)
            : FriendRequestResult.NotFound;
        return result switch
        {
            FriendRequestResult.Sent => Ok(new FriendRequestOutcome("sent")),
            FriendRequestResult.BecameFriends => Ok(new FriendRequestOutcome("friends")),
            FriendRequestResult.Already => Ok(new FriendRequestOutcome("already")),
            FriendRequestResult.Self => BadRequest(new FriendRequestOutcome("self")),
            _ => NotFound(new FriendRequestOutcome("not-found")),
        };
    }

    /// <summary>How long a friend link (and its QR code) works.</summary>
    public static readonly TimeSpan LinkLifetime = TimeSpan.FromDays(7);

    // Signed, so a link can't be made up from a username; time-limited, so an old screenshot stops working.
    private ITimeLimitedDataProtector Links => protection.CreateProtector("Mingle.FriendLink").ToTimeLimitedDataProtector();

    /// <summary>My friend link and its QR code: whoever opens it and taps "Add" becomes my friend at once.</summary>
    [HttpGet("link")]
    public FriendLink Link()
    {
        // The id's 16 raw bytes keep the link short, so the QR code has big squares any camera reads.
        var token = WebEncoders.Base64UrlEncode(Links.Protect(Me.ToByteArray(), LinkLifetime));
        var url = $"{Request.Scheme}://{Request.Host}/add/{token}";
        return new FriendLink(url, QrCodes.Svg(url));
    }

    /// <summary>Whose link this is, for "add X as a friend?"; 404 when it is made up or has run out.</summary>
    [HttpGet("link/{token}")]
    public async Task<IActionResult> LinkOwner(string token, CancellationToken ct) =>
        Owner(token) is { } id && await friends.AccountAsync(id, ct) is { } who
            ? Ok(new FriendLinkOwner(who.Name, who.Username))
            : NotFound();

    /// <summary>Opens a friend link: we are friends now, no request to answer.</summary>
    [HttpPost("link/{token}")]
    [EnableRateLimiting(AccountController.Policy)]
    public async Task<IActionResult> UseLink(string token, CancellationToken ct)
    {
        if (Owner(token) is not { } id) return NotFound(new FriendRequestOutcome("not-found"));
        return await friends.BefriendAsync(Me, id, ct) switch
        {
            FriendRequestResult.BecameFriends => Ok(new FriendRequestOutcome("friends")),
            FriendRequestResult.Already => Ok(new FriendRequestOutcome("already")),
            FriendRequestResult.Self => BadRequest(new FriendRequestOutcome("self")),
            _ => NotFound(new FriendRequestOutcome("not-found")),
        };
    }

    private Guid? Owner(string token)
    {
        try { return Links.Unprotect(WebEncoders.Base64UrlDecode(token)) is { Length: 16 } bytes ? new Guid(bytes) : null; }
        catch (Exception ex) when (ex is CryptographicException or FormatException) { return null; }
    }

    [HttpPost("{id:guid}/accept")]
    public async Task<IActionResult> Accept(Guid id, CancellationToken ct) =>
        await friends.AcceptAsync(Me, id, ct) ? NoContent() : NotFound();

    /// <summary>Declines a request, takes yours back, or ends the friendship.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Remove(Guid id, CancellationToken ct)
    {
        await friends.RemoveAsync(Me, id, ct);
        return NoContent();
    }

    /// <summary>Invites friends to an online room you are in; answers how many were invited.</summary>
    [HttpPost("invites")]
    [EnableRateLimiting(AccountController.Policy)]
    public async Task<IActionResult> Invite(InviteBody body, CancellationToken ct)
    {
        // Only from inside the room: nobody can send friends to a room they are not in.
        if (rooms.Find(body.RoomCode) is not { } room || !room.AccountIds().Contains(Me)) return NotFound();
        var ids = (body.FriendIds ?? []).Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty);
        return Ok(await friends.InviteAsync(Me, room.Code, ids, clock.GetUtcNow(), ct));
    }

    /// <summary>Invitations to me from the last couple of hours, for rooms that are still open.</summary>
    [HttpGet("invites")]
    public async Task<List<InviteInfo>> Invites(CancellationToken ct) =>
        [.. (await friends.InvitesAsync(Me, clock.GetUtcNow(), ct))
            .Where(i => rooms.Find(i.RoomCode) is not null)
            .Select(i => new InviteInfo(i.Id.ToString(), i.From, i.RoomCode, i.CreatedAt))];

    [HttpDelete("invites/{id:guid}")]
    public async Task<IActionResult> Dismiss(Guid id, CancellationToken ct)
    {
        await friends.DismissAsync(Me, id, ct);
        return NoContent();
    }
}
