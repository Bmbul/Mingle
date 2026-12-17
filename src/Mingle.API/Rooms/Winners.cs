using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.API.Rooms;

/// <summary>Who won a game that has ended. Games played together (Me or you, Our pick, the auction, questions) have no winner.</summary>
public static class Winners
{
    /// <param name="view">The ended game as this player sees it.</param>
    public static bool Won(RoomView view)
    {
        var me = view.YouId;
        bool Top(IEnumerable<(string Id, int Points)> scores)
        {
            var all = scores.ToList();
            // Everyone level: nobody beat anybody.
            return all.Count > 0 && all.Max(s => s.Points) is > 0 and var best && all.Any(s => s.Points < best) && all.Any(s => s.Id == me && s.Points == best);
        }
        static bool Team(int? mine, int teams, IEnumerable<int> winners) => teams > 1 && mine is { } team && winners.Contains(team);

        return view switch
        {
            { Facts: { } g } => Top(g.Scores.Select(s => (s.PlayerId, s.Points))),
            { Guess: { } g } => Top(g.Scores.Select(s => (s.PlayerId, s.Points))),
            { Odd: { } g } => Top(g.Scores.Select(s => (s.PlayerId, s.Points))),
            { Match: { } g } => Top(g.Scores.Select(s => (s.PlayerId, s.Points))),
            { Never: { } g } => Top(g.Scores.Select(s => (s.PlayerId, s.Points))),
            { Mirror: { } g } => Top(g.Scores.Select(s => (s.PlayerId, s.Points))),
            { Closest: { } g } => Top(g.Scores.Select(s => (s.PlayerId, s.Points))),
            { Higher: { } g } => Top(g.Scores.Select(s => (s.PlayerId, s.Points))),
            { Have: { } g } => Top(g.Scores.Select(s => (s.PlayerId, s.Points))),
            { CodeGame: { } g } => g.WinnerIds.Contains(me),
            { Map: { } g } => Team(g.MyTeam, g.Teams.Length, g.WinnerTeams),
            { Sabotage: { } g } => Team(g.MyTeam, g.Teams.Length, g.WinnerTeams),
            { Top: { } g } => Team(g.MyTeam, g.Teams.Length, g.WinnerTeams),
            { Pieces: { } g } => Team(g.MyTeam, g.Teams.Length, g.WinnerTeams),
            { Defuse: { Teams.Length: > 1 } g } => Team(g.MyTeam, g.Teams.Length, g.WinnerTeams),
            // One team wins together: every bomb defused, and none left over because someone went home.
            { Defuse: { } g } => g.Played.Length == g.Bombs && g.Played.All(b => b.Defused),
            { Tunnels: { TraitorsWon: { } won } g } => won == g.Traitors.Contains(me),
            { Conquest: { } g } => g.Winners.Contains(me),
            { Floor: { } g } => g.Winners.Contains(me),
            { Bridge: { } g } => g.Winners.Contains(me),
            { Light: { } g } => g.Winners.Contains(me),
            { Doors: { } g } => g.Winners.Contains(me),
            { Five: { } g } => g.Winners.Contains(me),
            { Spy: { Outcome: { } outcome } g } => (outcome != SpyOutcome.Found) == g.Spies.Contains(me),
            { Mafia: { TownWon: { } won } g } => g.Seats.FirstOrDefault(s => s.Id == me)?.Role is { } role && won == (role is MafiaRole.Citizen or MafiaRole.Sheriff),
            _ => false,
        };
    }
}
