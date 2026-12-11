using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.AspNetCore.RateLimiting;
using Mingle.API.Rooms;
using Mingle.Contracts;
using Mingle.DAL;
using QRCoder;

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

    [HttpGet]
    public async Task<FriendsOverview> List(CancellationToken ct)
    {
        var lists = await friends.ListAsync(Me, ct);
        static FriendInfo Info(FriendRow r) => new(r.Id.ToString(), r.Username, r.Name);
        return new([.. lists.Friends.Select(Info)], [.. lists.Incoming.Select(Info)], [.. lists.Outgoing.Select(Info)]);
    }

    /// <summary>Asks someone to be friends, by exact username or by id; when they had asked first, you are friends.</summary>
    [HttpPost("requests")]
    [EnableRateLimiting(AccountController.Policy)]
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
        using var qr = QRCodeGenerator.GenerateQrCode(url, QRCodeGenerator.ECCLevel.L);
        var svg = new SvgQRCode(qr).GetGraphic(8, "#06212C", "#FFFFFF", drawQuietZones: true, sizingMode: SvgQRCode.SizingMode.ViewBoxAttribute);
        return new FriendLink(url, svg);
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
