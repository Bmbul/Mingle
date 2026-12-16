namespace Mingle.DAL.Entities;

/// <summary>A game an account finished and the XP it gave. Table <c>game_finishes</c>; the sum is the account's XP.</summary>
public sealed class GameFinish
{
    public long Id { get; set; }
    public Guid AccountId { get; set; }
    /// <summary>The id the games screen knows the game by ("mafia").</summary>
    public string Game { get; set; } = "";
    /// <summary>In an online room; otherwise on one phone, as that phone said.</summary>
    public bool Online { get; set; }
    /// <summary>One person with bots: only the XP and coins it gave count; it is in no number of games, board, streak, prize or badge.</summary>
    public bool Bots { get; set; }
    public int Xp { get; set; }
    public int Coins { get; set; }
    public DateTimeOffset At { get; set; }
}
