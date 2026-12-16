using Mingle.Engine;

namespace Mingle.API.Rooms;

/// <summary>A player's seat in a room. A seat survives disconnects; the token reclaims it.</summary>
public sealed class RoomMember(string id, string name, Lang lang, string token)
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    public Lang Lang { get; } = lang;
    public string Token { get; } = token;

    /// <summary>Open connections (a player may have the room open in more than one tab).</summary>
    public HashSet<string> Connections { get; } = [];

    /// <summary>Plays by itself.</summary>
    public bool Bot { get; init; }
    public Mingle.Contracts.BotLevel BotLevel { get; init; } = Mingle.Contracts.BotLevel.Medium;
    /// <summary>Added by the host, so it leaves when the game changes to one bots cannot play; the admin's test bots stay.</summary>
    public bool ByHost { get; init; }

    public bool Connected => Bot || Connections.Count > 0;

    /// <summary>The signed-in account in this seat (from the sign-in cookie, never from the client); null for a guest.</summary>
    public Guid? AccountId { get; init; }

    /// <summary>The account's XP; null for a guest or when it could not be read.</summary>
    public int? Xp { get; set; }

    /// <summary>The account's looks from the shop; null for a guest or the plain look.</summary>
    public Mingle.Contracts.Look? Look { get; set; }

    /// <summary>What the game that ended gave this player, while its end screen is up.</summary>
    public Mingle.Contracts.XpGain? Gain { get; set; }

    /// <summary>The player pressed Leave (not just lost the connection); a new game in the room goes on without them.</summary>
    public bool Left { get; set; }

    /// <summary>Lobby: the last emoji sent, and how many so far (each new one shows again).</summary>
    public string? Emoji { get; set; }
    public int EmojiCount { get; set; }

    /// <summary>Lobby: the game this player suggests next.</summary>
    public string? Suggestion { get; set; }

    /// <summary>The deck this player brings when everyone brings a deck.</summary>
    public string? DeckId { get; set; }

    /// <summary>The topics this player is offered in an "Our topics" game, and the ones picked.</summary>
    public System.Collections.Immutable.ImmutableArray<string> TopicOffer { get; set; } = [];
    public System.Collections.Immutable.ImmutableArray<string> TopicPicks { get; set; } = [];

    public Player ToPlayer() => new(Id, Name, Lang, Bot);
}
