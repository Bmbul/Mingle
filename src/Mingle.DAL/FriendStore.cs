using Microsoft.EntityFrameworkCore;
using Mingle.DAL.Entities;

namespace Mingle.DAL;

/// <param name="Name">The name they chose to show; <paramref name="Username"/> is their fixed handle.</param>
public sealed record FriendRow(Guid Id, string Username, string Name);

public sealed record PartnerRow(Guid Id, string Username, string Name, int Games);

/// <param name="Friends">Accepted, both ways.</param>
/// <param name="Incoming">Requests to me, waiting for my answer.</param>
/// <param name="Outgoing">My requests, waiting for theirs.</param>
/// <param name="PlayedWith">People I played online with lately who are not friends yet (nor asked): suggestions.</param>
public sealed record FriendLists(List<FriendRow> Friends, List<FriendRow> Incoming, List<FriendRow> Outgoing, List<PartnerRow> PlayedWith);

public sealed record InviteRow(Guid Id, string From, string RoomCode, DateTimeOffset CreatedAt);

public enum FriendRequestResult { Sent, BecameFriends, Already, NotFound, Self }

/// <summary>
/// Friends: requests that become friendships when accepted, who played together (suggestions), and invitations to
/// online rooms, which only friends can send each other.
/// </summary>
public sealed class FriendStore(MingleDbContext db)
{
    /// <summary>How long an invitation shows: a room is rarely open longer.</summary>
    public static readonly TimeSpan InviteLife = TimeSpan.FromHours(2);
    public const int MaxPlayedWith = 20;

    /// <summary>Everyone in <paramref name="accounts"/> played a game with everyone else in it.</summary>
    public async Task RecordPlayedAsync(IReadOnlyCollection<Guid> accounts, DateTimeOffset now, CancellationToken ct = default)
    {
        var ids = accounts.Distinct().ToList();
        if (ids.Count < 2) return;
        var existing = await db.PlayPartners.Where(p => ids.Contains(p.AccountId) && ids.Contains(p.PartnerId)).ToListAsync(ct);
        foreach (var a in ids)
            foreach (var b in ids.Where(b => b != a))
            {
                var row = existing.FirstOrDefault(p => p.AccountId == a && p.PartnerId == b);
                if (row is null) db.PlayPartners.Add(row = new PlayPartner { AccountId = a, PartnerId = b });
                row.Games++;
                row.LastPlayedAt = now;
            }
        await db.SaveChangesAsync(ct);
    }

    public async Task<FriendLists> ListAsync(Guid me, CancellationToken ct = default)
    {
        var rows = await db.Friendships.AsNoTracking().Where(f => f.RequesterId == me || f.AddresseeId == me).ToListAsync(ct);
        var partners = await db.PlayPartners.AsNoTracking().Where(p => p.AccountId == me)
            .OrderByDescending(p => p.LastPlayedAt).Take(MaxPlayedWith + rows.Count).ToListAsync(ct);
        var linked = rows.Select(f => Other(f, me)).ToHashSet();
        partners = [.. partners.Where(p => !linked.Contains(p.PartnerId)).Take(MaxPlayedWith)];

        var ids = linked.Concat(partners.Select(p => p.PartnerId)).Distinct().ToList();
        var names = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => (User: u.UserName ?? "", Shown: u.DisplayName), ct);
        string UserOf(Guid id) => names.TryGetValue(id, out var n) ? n.User : "";
        string NameOf(Guid id) => names.TryGetValue(id, out var n) && n.Shown.Length > 0 ? n.Shown : UserOf(id);
        FriendRow Row(Guid id) => new(id, UserOf(id), NameOf(id));
        return new(
            [.. rows.Where(f => f.Accepted).Select(f => Row(Other(f, me))).OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase)],
            [.. rows.Where(f => !f.Accepted && f.AddresseeId == me).OrderByDescending(f => f.CreatedAt).Select(f => Row(f.RequesterId))],
            [.. rows.Where(f => !f.Accepted && f.RequesterId == me).OrderByDescending(f => f.CreatedAt).Select(f => Row(f.AddresseeId))],
            [.. partners.Select(p => new PartnerRow(p.PartnerId, UserOf(p.PartnerId), NameOf(p.PartnerId), p.Games))]);
    }

    /// <summary>Asks the account with this exact username (any letter case) to be friends.</summary>
    public async Task<FriendRequestResult> RequestAsync(Guid me, string username, CancellationToken ct = default)
    {
        var normalized = username.Trim().ToUpperInvariant();
        var other = await db.Users.AsNoTracking().Where(u => u.NormalizedUserName == normalized).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(ct);
        return other is { } id ? await RequestAsync(me, id, ct) : FriendRequestResult.NotFound;
    }

    /// <summary>Asks someone to be friends; when they had already asked me, we simply become friends.</summary>
    public async Task<FriendRequestResult> RequestAsync(Guid me, Guid other, CancellationToken ct = default)
    {
        if (other == me) return FriendRequestResult.Self;
        if (!await db.Users.AnyAsync(u => u.Id == other, ct)) return FriendRequestResult.NotFound;
        var row = await Between(me, other).FirstOrDefaultAsync(ct);
        if (row is not null)
        {
            if (row.Accepted || row.RequesterId == me) return FriendRequestResult.Already;
            row.Accepted = true; // they asked first: this is the answer
            await db.SaveChangesAsync(ct);
            return FriendRequestResult.BecameFriends;
        }
        db.Friendships.Add(new Friendship { RequesterId = me, AddresseeId = other });
        await db.SaveChangesAsync(ct);
        return FriendRequestResult.Sent;
    }

    /// <summary>Accepts a request someone sent me; false when there is none.</summary>
    public async Task<bool> AcceptAsync(Guid me, Guid requester, CancellationToken ct = default)
    {
        var row = await db.Friendships.FirstOrDefaultAsync(f => f.RequesterId == requester && f.AddresseeId == me && !f.Accepted, ct);
        if (row is null) return false;
        row.Accepted = true;
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Declines a request, takes mine back, or ends a friendship: whatever links the two.</summary>
    public async Task RemoveAsync(Guid me, Guid other, CancellationToken ct = default)
    {
        db.Friendships.RemoveRange(await Between(me, other).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
    }

    public Task<bool> AreFriendsAsync(Guid a, Guid b, CancellationToken ct = default) =>
        Between(a, b).AnyAsync(f => f.Accepted, ct);

    /// <summary>Invites friends to a room; others in the list are skipped. Returns how many were invited.</summary>
    public async Task<int> InviteAsync(Guid me, string roomCode, IEnumerable<Guid> friends, DateTimeOffset now, CancellationToken ct = default)
    {
        var wanted = friends.Distinct().Where(id => id != me).Take(50).ToList();
        var mine = await db.Friendships.AsNoTracking()
            .Where(f => f.Accepted && ((f.RequesterId == me && wanted.Contains(f.AddresseeId)) || (f.AddresseeId == me && wanted.Contains(f.RequesterId))))
            .Select(f => f.RequesterId == me ? f.AddresseeId : f.RequesterId).ToListAsync(ct);
        // The same friend invited to the same room again moves to the top instead of showing twice.
        var since = now - InviteLife;
        db.RoomInvites.RemoveRange(await db.RoomInvites.Where(i => i.FromId == me && i.RoomCode == roomCode && mine.Contains(i.ToId)).ToListAsync(ct));
        db.RoomInvites.RemoveRange(await db.RoomInvites.Where(i => i.CreatedAt < since).ToListAsync(ct)); // old ones go
        foreach (var friend in mine) db.RoomInvites.Add(new RoomInvite { FromId = me, ToId = friend, RoomCode = roomCode, CreatedAt = now });
        await db.SaveChangesAsync(ct);
        return mine.Count;
    }

    /// <summary>My invitations from the last <see cref="InviteLife"/>, newest first.</summary>
    public async Task<List<InviteRow>> InvitesAsync(Guid me, DateTimeOffset now, CancellationToken ct = default)
    {
        var since = now - InviteLife;
        return await db.RoomInvites.AsNoTracking().Where(i => i.ToId == me && i.CreatedAt >= since)
            .OrderByDescending(i => i.CreatedAt)
            .Join(db.Users, i => i.FromId, u => u.Id, (i, u) => new InviteRow(i.Id, u.DisplayName != "" ? u.DisplayName : u.UserName ?? "", i.RoomCode, i.CreatedAt))
            .Take(10).ToListAsync(ct);
    }

    public async Task DismissAsync(Guid me, Guid inviteId, CancellationToken ct = default)
    {
        db.RoomInvites.RemoveRange(await db.RoomInvites.Where(i => i.Id == inviteId && i.ToId == me).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
    }

    private IQueryable<Friendship> Between(Guid a, Guid b) =>
        db.Friendships.Where(f => (f.RequesterId == a && f.AddresseeId == b) || (f.RequesterId == b && f.AddresseeId == a));

    private static Guid Other(Friendship f, Guid me) => f.RequesterId == me ? f.AddresseeId : f.RequesterId;
}
