using System.Collections.Immutable;
using System.Globalization;
using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.API.Rooms;

/// <summary>
/// What a bot does next, decided from its own view only, like a player looking at their phone. Bots are for testing:
/// they pick at random (only in Conquest and Falling Floor do they think, see <see cref="ConquestBot"/>, and on the Glass Bridge they
/// remember, and in Red Light they react as well as their level) and never press "Next", so a
/// person has time to look at every screen. A wrong random pick is refused by the game's rules, and the bot tries
/// again at its next turn.
/// </summary>
public static class BotMoves
{
    /// <summary>Makes one move for the player this view belongs to; false when there is nothing to do.</summary>
    /// <param name="bots">The bots' ids: a team's decision is left to the people on it.</param>
    public static bool Move(Room room, RoomView view, IReadOnlySet<string> bots, Random random, BotLevel level = BotLevel.Medium)
    {
        var me = view.YouId;
        string Other() => Pick(view.Players.Where(p => p.Id != me).Select(p => p.Id));
        T Pick<T>(IEnumerable<T> from) => from.ToArray() is { Length: > 0 } all ? all[random.Next(all.Length)] : throw new RoomException("Nothing to pick.");
        // Few different answers, so "Same wavelength" has matches; a number reads the same in every language.
        string Text() => $"🤖 {random.Next(1, 4)}";
        bool Slowly() => random.Next(4) == 0;
        bool BotTeam(ImmutableArray<MapTeam> teams, int? mine) => teams.First(t => t.Index == mine).PlayerIds.All(bots.Contains);

        // A teammate's pick if a person on the team has made one, a random one on a team of bots, else wait.
        int? TeamPick(ImmutableArray<MapQuestion> questions, ImmutableArray<MapTeam> teams, int? mine)
        {
            if (questions.FirstOrDefault(q => q.Team == mine) is not { } q || q.AnsweredIds.Contains(me)) return null;
            return q.Votes.FirstOrDefault(v => !bots.Contains(v.PlayerId))?.Option ?? (BotTeam(teams, mine) ? random.Next(4) : null);
        }

        Action? move = view switch
        {
            { Stage: RoomStage.Lobby, Topics: { Picked.IsEmpty: true, Offer.IsEmpty: false } t } => () => room.PickTopics(me, [Pick(t.Offer).Code]),
            { Stage: not RoomStage.Playing } => null,

            { Game: { MustAnswer: true, MyAnswer: null } g } => () => room.Act(me, new SubmitAnswer(me, g.Input switch
            {
                InputMode.Choice => Answer.FromChoice(random.Next(g.Options.Length)),
                InputMode.PlayerVote => Answer.ForPlayer(Other()),
                InputMode.Scale => Answer.FromScale(random.Next(1, 11)),
                _ => Answer.FromText(Text()),
            })),

            { Facts: { Stage: FactStage.Writing, YouWrote: false } f } => () => room.ActOnFacts(me, g => g.Write(me,
                [.. Enumerable.Range(0, f.Settings.Kind == FactGameKind.OneTruth ? FactGame.FactsInOneTruth : f.Settings.FactsEach).Select(_ => $"🤖 {random.Next(100)}")],
                random.Next(f.Settings.Kind == FactGameKind.OneTruth ? FactGame.FactsInOneTruth : 1 << f.Settings.FactsEach))),
            { Facts: { Stage: FactStage.Showing, Item: { MyVote: null } item } f } when item.VoterIds.Contains(me) => () => room.ActOnFacts(me, g => g.Vote(me, f.Settings.Kind switch
            {
                FactGameKind.OneTruth => random.Next(FactGame.FactsInOneTruth).ToString(CultureInfo.InvariantCulture),
                FactGameKind.TrueOrFalse => random.Next(2) == 0 ? FactItem.True : FactItem.False,
                _ => Other(),
            })),

            { Guess: { Stage: GuessStage.Asking, YouWrote: false } v } => () => room.ActOnGuess(me, g => g.Write(me,
                g.IsRank ? string.Join(',', Order(v.Items.Length, random)) : Text())),

            { Odd: { Stage: OddStage.Answering, YouAnswered: false } } => () => room.ActOnOdd(me, g => g.Answer(me, Text())),
            { Odd: { Stage: OddStage.Voting, MyVote: null } } => () => room.ActOnOdd(me, g => g.Vote(me, Other())),

            { Match: { Stage: MatchStage.Answering, YouAnswered: false } } => () => room.ActOnMatch(me, g => g.Answer(me, Text())),

            { Never: { Stage: NeverStage.Answering, MyAnswer: null } } => () => room.ActOnNever(me, g => g.Answer(me, random.Next(2) == 0)),
            { Never: { Stage: NeverStage.Answering, Pair: true } v } when !v.GuessedIds.Contains(me) =>
                () => room.ActOnNever(me, g => g.Guess(me, random.Next(2) == 0 ? [Other()] : [])),
            { Never: { Stage: NeverStage.Guessing } v } when v.GuesserIds.Contains(me) && !v.GuessedIds.Contains(me) =>
                () => room.ActOnNever(me, g => g.Guess(me, [.. view.Players.Where(p => p.Id != me).Select(p => p.Id).OrderBy(_ => random.Next()).Take(v.PicksNeeded)])),

            { Mirror: { Stage: MirrorStage.Placing, MyValue: null } } => () => room.ActOnMirror(me, g => g.Place(me, random.Next(MirrorGame.Low, MirrorGame.High + 1))),

            { Auction: { Stage: AuctionStage.Bidding, MyBid: null } v } => () => room.ActOnAuction(me, g => g.Bid(me, random.Next(v.MyCoins / 3 + 1))),

            { Closest: { Stage: ClosestStage.Guessing } v } when v.SubjectId == me => v.AnswerGiven ? null : () => room.ActOnClosest(me, g => g.Answer(me, random.Next(1, 101))),
            { Closest: { Stage: ClosestStage.Guessing, MyGuess: null } } => () => room.ActOnClosest(me, g => g.Guess(me, random.Next(1, 101))),

            { Higher: { Stage: HigherStage.Rating } v } when !v.RatedIds.Contains(me) =>
                () => room.ActOnHigher(me, g => g.Rate(me, [.. v.Traits.Select(_ => random.Next(HigherGame.Low, HigherGame.High + 1))])),
            { Higher: { Stage: HigherStage.Guessing } v } when !v.GuessedIds.Contains(me) && !(v.FirstOpen && v.SecondId == me) => () => room.ActOnHigher(me, g =>
            {
                if (v.Difference) g.GuessDifference(me, random.Next(-HigherGame.MaxDifference, HigherGame.MaxDifference + 1));
                else g.Guess(me, (HigherGuess)random.Next(3));
            }),

            { MeYou: { Stage: MeYouStage.Picking, MyPick: null } } => () => room.ActOnMeYou(me, g => g.Pick(me, Pick(view.Players).Id)),

            { Pick: { Stage: PickStage.Choosing } v } when !v.ChosenIds.Contains(me) =>
                () => room.ActOnPick(me, g => g.Choose(me, [.. v.Dealt.OrderBy(_ => random.Next()).Take(v.Picks).Select(c => c.Id)])),
            { Pick: { Stage: PickStage.Bracket, MyVote: null } v } =>
                () => room.ActOnPick(me, g => g.Vote(me, Pick(v.Rounds[v.RoundIndex].Matches[v.MatchIndex].Items).Id)),

            { CodeGame: { } v } when v.DoneIds.Contains(me) => null,
            { CodeGame: { } v } => () => room.ActOnCode(me, g =>
            {
                string Code() => string.Concat(Enumerable.Range(0, v.Digits).Select(_ => random.Next(10)));
                int[] Reply() => v.Question!.Rank ? Order(4, random) : [random.Next(4)];
                switch (v.Stage)
                {
                    case CodeStage.Setting: g.SetCode(me, Code()); break;
                    case CodeStage.Answering: g.Answer(me, Reply(), Reply()); break;
                    case CodeStage.Moving: g.Move(me, new CodeMove(string.Concat(Code().Zip(v.Theirs, (any, known) => known == '•' ? any : known)), null, [])); break;
                    case CodeStage.Results: g.Next(me); break; // the round waits for both
                }
            }),

            { Map: { Stage: MapStage.Choosing } v } when v.MyTeam == v.TurnTeam && BotTeam(v.Teams, v.MyTeam) =>
                () => room.ActOnMap(me, g => g.Choose(me, Pick(v.Choosable), room.Now)),
            { Map: { Stage: MapStage.Answering } v } when TeamPick(v.Questions, v.Teams, v.MyTeam) is { } option => () => room.ActOnMap(me, g => g.Answer(me, option, room.Now)),

            { Sabotage: { Stage: SabotageStage.Answering } v } when TeamPick(v.Questions, v.Teams, v.MyTeam) is { } option =>
                () => room.ActOnSabotage(me, g => g.Answer(me, option, room.Now)),
            { Sabotage: { Stage: SabotageStage.Shop, MyTeam: { } team } v } when !v.DecidedTeams.Contains(team) && BotTeam(v.Teams, team) =>
                () => room.ActOnSabotage(me, g => g.Buy(me, random.Next(2) == 0 ? null : Pick(Enum.GetValues<Sabotage>()), Pick(v.Teams.Where(t => t.Index != team)).Index, room.Now)),

            // With a person on the team the captain bot stays out of it: anyone may answer in the last seconds.
            { Pieces: { Stage: PieceStage.Talking, MyTeam: { } team } v } when !v.AnsweredTeams.Contains(team) && BotTeam(v.Teams, team)
                && v.Boards.Any(b => b.Team == team && b.CaptainId == me) && Slowly() => () => room.ActOnPieces(me, g => g.Answer(me, random.Next(4), room.Now)),

            { Tunnels: { Stage: TunnelStage.Roles } v } when !v.ReadyIds.Contains(me) => () => room.ActOnTunnels(me, g => g.Ready(me, room.Now)),
            { Tunnels: { Stage: TunnelStage.Talk, Kind: RoomKind.Mirror, MirrorTarget: null } v } when v.LeaderId == me => () => room.ActOnTunnels(me, g => g.Check(me, Other())),
            { Tunnels: { Stage: TunnelStage.Talk } v } when v.LeaderId == me && Slowly() => () => room.ActOnTunnels(me, g => g.Choose(me, random.Next(TunnelGame.DoorCount))),
            { Tunnels: { Stage: TunnelStage.Vote, MyVote: null } } => () => room.ActOnTunnels(me, g => g.Vote(me, Other())),

            { Conquest: { Stage: ConquestStage.Orders } v } when !v.ReadyIds.Contains(me) && !v.Out.Contains(me) =>
                () => room.ActOnConquest(me, g => g.Send(me, ConquestBot.Orders(v, view.Settings.Conquest ?? new(), me, random, level), room.Now)),

            // Out, they leave the breaking to people: a random tile would decide the game by luck.
            { Floor: { Stage: StandingStage.Playing, MyPick: null, Options.IsEmpty: false } v } when !v.OutIds.Contains(me) =>
                () => room.ActOnStanding(me, g => g.Pick(me, v.Turn, FloorBot.Pick(v, me, random, level), room.Now)),

            { Bridge: { Stage: StandingStage.Playing, MyPick: null, Options.IsEmpty: false } v } =>
                () => room.ActOnStanding(me, g => g.Pick(me, v.Turn, Remembers(level, random) ? ((BridgeGame)g).SafeTile : Pick(v.Options), room.Now)),

            // They say a door now and then, so a person can speak first, and walk only once told which door is safe.
            { Doors: { Stage: StandingStage.Playing, MyPick: null, Options.IsEmpty: false } v } when v.Phase is DoorsPhase.Choosing or DoorsPhase.Trapping
                || Slowly() && (v.WalkerId != me || v.SecondsLeft <= 5 || v.Pieces.Any(p => p.Said is not null)) =>
                () => room.ActOnStanding(me, g => g.Pick(me, v.Turn, Door(v, me, level, random), room.Now)),

            // A moment after yours, as if it were thinking.
            { Five: { Stage: StandingStage.Playing } v } when v.TurnId == me && random.Next(2) == 0 =>
                () => room.ActOnStanding(me, g => g.Pick(me, v.Turn, FiveBot.Pick(v, me, random, level), room.Now)),

            { Light: { Stage: StandingStage.Playing } v } when v.Runs.Any(r => r.PlayerId == me && r.Log.IsEmpty) =>
                () => room.ActOnStanding(me, g => ((LightGame)g).Run(me, v.Turn, LightBot.Presses(v, random, level), room.Now)),
            { Light: { Stage: StandingStage.Result, Choosing: true } v } when v.ChooserId == me && Slowly() => () =>
            {
                var others = v.PlayerIds.Where(p => p != me && p != v.AheadId).OrderBy(_ => random.Next()).ToList();
                var twist = Pick(v.Twists.Where(t => !v.Has(t) && LightGame.Targets(t) <= others.Count));
                room.ActOnStanding(me, g => ((LightGame)g).Choose(me, twist, [.. others.Take(LightGame.Targets(twist))]));
            },

            { Spy: { Stage: SpyStage.Roles } v } when !v.ReadyIds.Contains(me) => () => room.ActOnSpy(me, g => g.Ready(me, room.Now)),
            { Spy: { Stage: SpyStage.Asking } v } when v.AskerId == me && Slowly() => () => room.ActOnSpy(me, g => g.Asked(me, room.Now)),
            { Spy: { Stage: SpyStage.Voting, MyVote: null } } => () => room.ActOnSpy(me, g => g.Vote(me, Other(), room.Now)),
            // People judge the word first; the bots only when nobody has and time is running out.
            { Spy: { Stage: SpyStage.LastGuess, IsSpy: false, SecondsLeft: <= 5 } } => () => room.ActOnSpy(me, g => g.Judge(me, random.Next(2) == 0)),

            { Mafia: { } v } => MafiaMove(room, v, me, random, Slowly, Pick),

            { Have: { Stage: HaveStage.Choosing, MyWord: null } v } => () => room.ActOnHave(me, g => g.Choose(me, Pick(v.Offer), room.Now)),
            { Have: { Stage: HaveStage.Asking } v } when v.TargetId == me && Slowly() => () => room.ActOnHave(me, g => g.Answer(me, Pick(Enum.GetValues<HaveAnswer>()), room.Now)),
            { Have: { Stage: HaveStage.Asking } v } when v.AskerId == me && Slowly() => random.Next(3) == 0
                ? () => room.ActOnHave(me, g => g.Guess(me, Pick(v.Hidden.Where(id => id != me)), random.Next(v.Words.Length), room.Now))
                : v.TargetId is null ? () => room.ActOnHave(me, g => g.Ask(me, Pick(v.Hidden.Where(id => id != me)))) : null,

            { Top: { Stage: TopStage.Race, OpensIn: 0, MayPress: true } } when Slowly() => () => room.ActOnTop(me, g => g.Press(me, room.Now)),
            { Top: { Stage: TopStage.Answering or TopStage.Steal } v } when v.CheckerId == me && Slowly() => () => room.ActOnTop(me, g => g.Check(me,
                random.Next(3) == 0 ? null : Pick(Enumerable.Range(0, v.Answers.Length).Where(i => !v.Answers[i].Found)), room.Now)),

            { Defuse: { Stage: DefuseStage.Ready } v } when !v.ReadyIds.Contains(me) => () => room.ActOnDefuse(me, g => g.Ready(me, room.Now)),
            { Defuse: { Stage: DefuseStage.Defusing } v } when v.Puzzles.Any(p => p is { Side: DefuseSide.Bomb, Solved: false }) && Slowly() =>
                () => room.ActOnDefuse(me, g => g.Press(me, Pick(Enumerable.Range(0, v.Puzzles.Length).Where(i => v.Puzzles[i] is { Side: DefuseSide.Bomb, Solved: false })), random.Next(4), room.Now)),

            _ => null,
        };
        if (move is null) return false;
        move();
        return true;
    }

    private static Action? MafiaMove(Room room, MafiaView v, string me, Random random, Func<bool> slowly, Func<IEnumerable<string>, string> pick)
    {
        string[] alive = [.. v.Seats.Where(s => !s.Out).Select(s => s.Id)];
        if (v.SpeakerId == me)
        {
            if (v is { Stage: MafiaStage.Speeches, MyNominee: null } && random.Next(2) == 0 && alive.Except(v.Nominees).Where(id => id != me).ToArray() is { Length: > 0 } free)
                return () => room.ActOnMafia(me, g => g.Nominate(me, pick(free)));
            return slowly() ? () => room.ActOnMafia(me, g => g.Spoken(room.Now), speakerOrHost: true) : null;
        }
        if (!alive.Contains(me)) return null;

        // All the mafia must shoot the same one: the don's order, or the first seat that is not theirs.
        string Victim()
        {
            if (v.Role is not (MafiaRole.Mafia or MafiaRole.Don)) return pick(alive);
            return v.KillOrder.FirstOrDefault(alive.Contains)
                ?? v.Seats.First(s => !s.Out && s.Role is not (MafiaRole.Mafia or MafiaRole.Don)).Id;
        }
        return v switch
        {
            { Stage: MafiaStage.Roles } when !v.ReadyIds.Contains(me) => () => room.ActOnMafia(me, g => g.Ready(me, room.Now)),
            { Stage: MafiaStage.Voting, MyVote: null } => () => room.ActOnMafia(me, g => g.Vote(me, pick(v.Nominees), room.Now)),
            { Stage: MafiaStage.Lift, MyLift: null } => () => room.ActOnMafia(me, g => g.VoteLift(me, random.Next(2) == 0, room.Now)),
            { Stage: MafiaStage.Night, MyShot: null } => () => room.ActOnMafia(me, g => g.Shoot(me, Victim(), room.Now)),
            { Stage: MafiaStage.Night, MyCheck: null } => () => room.ActOnMafia(me, g => g.Look(me, pick(alive), room.Now)),
            _ => null,
        };
    }

    private static int[] Order(int count, Random random) => [.. Enumerable.Range(0, count).OrderBy(_ => random.Next())];

    /// <summary>
    /// In Three Doors: an easy bot mostly keeps its word and believes yours, so it can be read; a hard one takes any door
    /// and says any door, which gives nothing away.
    /// </summary>
    private static int Door(DoorsView v, string me, BotLevel level, Random random)
    {
        // The star pulls bots too, the easy ones most; pulled harder, they would all meet there.
        var any = v.Star is { } star && random.NextDouble() < (level == BotLevel.Easy ? .35 : .15) ? star : random.Next(v.Doors);
        if (random.NextDouble() >= level switch { BotLevel.Easy => .8, BotLevel.Hard => 0, _ => .4 }) return any;
        return v.Phase switch
        {
            DoorsPhase.Choosing => v.Pieces.First(p => p.PlayerId == me).Said ?? any,
            DoorsPhase.Walking when v.TrapperId == me => Enumerable.Range(0, v.Doors).First(d => !v.Broken.Contains(d)),
            DoorsPhase.Walking => v.Pieces.First(p => p.PlayerId == v.TrapperId).Said ?? any,
            _ => any,
        };
    }

    /// <summary>On the Glass Bridge: whether a bot still knows this row, out of 10 or more.</summary>
    private static bool Remembers(BotLevel level, Random random) => random.NextDouble() < level switch { BotLevel.Easy => .85, BotLevel.Hard => .97, _ => .93 };
}
