using Mingle.Engine;

namespace Mingle.Client.Services;

/// <summary>
/// The players of the last game on this phone, so the next game, whatever it is, starts with the same names.
/// Kept in memory only: reopening the page starts with an empty list again.
/// </summary>
public sealed class RecentPlayers
{
    /// <summary>A player row as it was typed: an empty name is a placeholder ("Player 2").</summary>
    public sealed record Row(string Name, Lang Lang);

    public IReadOnlyList<Row> Rows { get; private set; } = [];

    public void Remember(IEnumerable<Row> rows) => Rows = [.. rows];
}
