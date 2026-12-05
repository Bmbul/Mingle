using System.Collections.Immutable;

namespace Mingle.Engine;

public enum PickStage { Choosing, Bracket, Ended }

/// <param name="Deal">How many cards are dealt.</param>
/// <param name="Picks">How many of them each player keeps.</param>
public sealed record PickSettings(int Deal = 20, int Picks = 10);

public sealed record PickItem(string Id, string Text);

/// <summary>One match of the bracket: two (or three) cards; <paramref name="WinnerId"/> once both chose the same.</summary>
public sealed record PickMatch(ImmutableArray<PickItem> Items, string? WinnerId);

public sealed record PickRound(ImmutableArray<PickMatch> Matches);

/// <summary>What a player chose in a match the two split on.</summary>
public sealed record PickVote(string PlayerId, string ItemId);

/// <param name="Dealt">While choosing: every dealt card.</param>
/// <param name="MyChoices">The cards I kept, once sent.</param>
/// <param name="ChosenIds">The players who have sent their choices.</param>
/// <param name="Both">The cards both kept; the bracket starts from them.</param>
/// <param name="Rounds">The bracket so far: finished rounds and the one being played.</param>
/// <param name="Match">The match being played, as (round, match) in <paramref name="Rounds"/>.</param>
/// <param name="Split">The last vote on this match when the two chose differently: talk, then vote again.</param>
public sealed record PickView(
    PickStage Stage,
    int Picks,
    ImmutableArray<PickItem> Dealt,
    ImmutableArray<string> MyChoices,
    ImmutableArray<string> ChosenIds,
    ImmutableArray<PickItem> Both,
    ImmutableArray<PickRound> Rounds,
    int RoundIndex,
    int MatchIndex,
    string? MyVote,
    ImmutableArray<string> VotedIds,
    ImmutableArray<PickVote> Split,
    PickItem? Winner);

public sealed class PickRuleException(string message) : Exception(message);

/// <summary>
/// «Մեր ընտրությունը» (Our pick), a game for two: 20 cards are dealt (date ideas, things to do together); each partner
/// secretly keeps 10. The cards both kept go into a bracket (if fewer than two, the ones either kept): matches of two,
/// or one of three when the count is odd. In each match both pick a card; when they pick the same it goes through,
/// otherwise they see each other's pick, talk, and vote again. Round by round until one card is left. Not thread-safe:
/// a room calls it under its lock.
/// </summary>
public sealed class PickGame : IPlaysCards
{
    public const int Players = 2;

    private readonly ImmutableArray<Player> players;
    private readonly ImmutableArray<Card> dealt;
    private readonly int keep;
    private readonly Random random;
    private readonly Dictionary<string, ImmutableArray<string>> choices = [];
    private readonly Dictionary<string, string> votes = [];
    private readonly List<List<(ImmutableArray<Card> Cards, Card? Winner)>> rounds = [];
    private ImmutableArray<Card> both = [];
    private ImmutableArray<PickVote> split = [];
    private Card? winner;

    public PickStage Stage { get; private set; } = PickStage.Choosing;

    /// <summary>Every dealt card was seen while choosing.</summary>
    public IEnumerable<string> PlayedCardIds => dealt.Select(c => c.Id);
    public int RoundIndex { get; private set; }
    public int MatchIndex { get; private set; }

    public PickGame(IEnumerable<Player> players, IEnumerable<Card> pool, PickSettings settings, int seed, CardFreshness? fresh = null)
    {
        this.players = [.. players];
        if (this.players.Length != Players) throw new PickRuleException("This game is for two players.");
        random = new Random(seed);
        var cards = pool.Where(c => c.KindId == CardKinds.PickIdea.Id).DistinctBy(c => c.Id).ToList();
        var deal = Math.Min(Math.Clamp(settings.Deal, 4, 40), cards.Count);
        if (deal < 4) throw new PickRuleException("The chosen decks have too few cards for this game.");
        dealt = [.. cards.Freshest(fresh, random).Take(deal)];
        keep = Math.Clamp(settings.Picks, 2, deal - 1);
    }

    /// <summary>The cards a player keeps, exactly as many as the game asks; both in, the bracket starts.</summary>
    public void Choose(string playerId, IReadOnlyCollection<string> cardIds)
    {
        if (Stage != PickStage.Choosing) throw new PickRuleException("Both have chosen already.");
        RequirePlayer(playerId);
        var ids = cardIds.Distinct().ToImmutableArray();
        if (ids.Length != keep) throw new PickRuleException($"Keep exactly {keep} cards.");
        if (ids.Any(id => dealt.All(c => c.Id != id))) throw new PickRuleException("That card was not dealt.");
        choices[playerId] = ids;
        if (choices.Count < Players) return;

        both = [.. dealt.Where(c => players.All(p => choices[p.Id].Contains(c.Id)))];
        var entrants = both.Length >= 2 ? both : [.. dealt.Where(c => players.Any(p => choices[p.Id].Contains(c.Id)))];
        Stage = PickStage.Bracket;
        StartRound([.. entrants.OrderBy(_ => random.Next())]);
    }

    /// <summary>Pairs, with one match of three when the count is odd; a single card wins outright.</summary>
    private void StartRound(ImmutableArray<Card> entrants)
    {
        if (entrants.Length == 1) { winner = entrants[0]; Stage = PickStage.Ended; return; }
        var round = new List<(ImmutableArray<Card>, Card?)>();
        var i = 0;
        while (i < entrants.Length)
        {
            var size = entrants.Length - i == 3 ? 3 : 2;
            round.Add(([.. entrants.Skip(i).Take(size)], null));
            i += size;
        }
        rounds.Add(round);
        RoundIndex = rounds.Count - 1;
        MatchIndex = 0;
    }

    private ImmutableArray<Card> Current => rounds[RoundIndex][MatchIndex].Cards;

    /// <summary>Votes for a card in the current match. Both the same: it goes through; different: vote again.</summary>
    public void Vote(string playerId, string cardId)
    {
        if (Stage != PickStage.Bracket) throw new PickRuleException("Not the time to vote.");
        RequirePlayer(playerId);
        if (Current.All(c => c.Id != cardId)) throw new PickRuleException("That card is not in this match.");
        votes[playerId] = cardId;
        if (votes.Count < Players) return;

        if (votes.Values.Distinct().Count() > 1)
        {
            split = [.. players.Select(p => new PickVote(p.Id, votes[p.Id]))];
            votes.Clear();
            return;
        }
        var round = rounds[RoundIndex];
        round[MatchIndex] = (Current, Current.First(c => c.Id == cardId));
        votes.Clear();
        split = [];
        if (MatchIndex + 1 < round.Count) { MatchIndex++; return; }
        StartRound([.. round.Select(m => m.Winner!)]);
    }

    public void End() => Stage = PickStage.Ended;

    public PickView ForPlayer(string playerId, Lang lang)
    {
        PickItem Item(Card c) => new(c.Id, c.TextFor(lang).Text);
        return new(
            Stage,
            keep,
            Stage == PickStage.Choosing ? [.. dealt.Select(Item)] : [],
            choices.TryGetValue(playerId, out var mine) ? mine : [],
            [.. choices.Keys],
            [.. both.Select(Item)],
            [.. rounds.Select(r => new PickRound([.. r.Select(m => new PickMatch([.. m.Cards.Select(Item)], m.Winner?.Id))]))],
            RoundIndex,
            MatchIndex,
            votes.GetValueOrDefault(playerId),
            [.. votes.Keys],
            split,
            winner is null ? null : Item(winner));
    }

    private void RequirePlayer(string playerId)
    {
        if (players.All(p => p.Id != playerId)) throw new PickRuleException("Not a player in this game.");
    }
}
