using Mingle.Engine;

namespace Mingle.API.Admin;

/// <summary>
/// What each card kind is, in plain English: shown in the Excel template and given to the AI reviewer, so both
/// the person writing cards and the reviewer judge a card by what its game needs.
/// </summary>
public static class KindGuide
{
    public sealed record Entry(string Kind, string Game, string What, string Options, string Example);

    public static readonly IReadOnlyList<Entry> All =
    [
        new("open", "Questions", "An open question everyone or the turn player answers out loud.", "none", "What small thing always makes your day better?"),
        new("finish", "Questions", "The start of a sentence the player finishes.", "none", "The best advice I ever ignored was…"),
        new("wyr", "Questions", "Would you rather: a real dilemma between two things. The text is always \"Would you rather…\" / «Ո՞րն ես նախընտրում» / «Что ты выберешь?»; the options are the card.", "exactly 2: the two choices", "Live by the sea | Live in the mountains"),
        new("likely", "Questions", "Who is most likely to…: everyone votes for a player at the table.", "none", "Who is most likely to cook a huge dinner for no reason?"),
        new("rate", "Questions", "Something to rate from 1 to 10.", "none", "How good are you at keeping secrets?"),
        new("cringe", "Questions", "A situation everyone judges: cringe, or totally fine? The two answers come with the kind.", "none", "Texting your ex happy birthday"),
        new("guess", "Guess the answer", "A question about the turn player, who is named with {@} (Armenian: {@ը} subject, {@ի} of, {@ին} to, {@ից}, {@ով}). The others guess the answer.", "none", "What would {@} order at a café?"),
        new("rank", "Guess the answer", "The turn player puts four things in order; the others guess the order. Names the player with {@}.", "exactly 4: the things to rank", "Which would {@} give up first? | Coffee | Phone | Sweets | Sleep"),
        new("word", "Blitz", "A word or short phrase; the player says the first word it brings to mind.", "none", "Summer"),
        new("name3", "Blitz", "A challenge to name three things fast.", "none", "Name 3 Armenian dishes"),
        new("letter", "Blitz", "A category; the app draws a letter each time (\"Fruit: K\").", "none", "Fruit"),
        new("meyou", "Me or you?", "A \"who of us\" question for a couple; each partner taps Me or You. Depth is how tricky it is to agree on: 1 plain facts, 2 habits and opinions, 3 things both would argue about.", "none", "Who apologizes first?"),
        new("idea", "Our pick", "Something a couple could do together, as a short noun phrase.", "none", "A picnic at sunrise"),
        new("codepick", "The code", "A question about the other partner, named with {@}, with four short answers; they pick theirs, the other guesses it.", "exactly 4: the answers", "What would {@} order first at a café? | Coffee | Tea | Juice | Dessert"),
        new("coderank", "The code", "Four things the other partner, named with {@}, puts in their order; the other guesses the order.", "exactly 4: the things to order", "What does {@} do first in the morning? | Coffee | Phone | Shower | Breakfast"),
        new("quiz", "Capture the map", "A quiz question with one right answer: general trivia or an odd, fun fact. The right answer goes first; the game shuffles them.", "exactly 4: the right answer first, then three wrong ones", "Which planet is the largest? | Jupiter | Saturn | Neptune | Earth"),
        new("alias", "Alias", "A word or a short phrase one player explains without saying it, while their team guesses. A common noun works best; a card may be in one language only. Depth is how hard it is to explain.", "none", "Airport"),
        new("spy", "Spy", "The secret word everyone but the spy knows. A deck keeps to one theme (places, food, animals). Short, with one clear name, because the spy says it out loud, and something people can ask questions about.", "none", "Airport"),
        new("torn", "Pieces", "A message torn into parts that players read to each other. The text is the question; nobody can answer it without all four parts, and a wrong answer is what you get with one part missing.", "exactly 9: the right answer, three wrong ones, the message in four parts in order, then a part of some other message that does not matter", "Which box to bring? | The red one | The blue one | Both | Neither | The photos were in the red box, the letters | in the blue one. But yesterday | I swapped them. Bring me the box | where the letters are now. | …the ladder is on the balcony."),
        new("clue", "Pieces", "Who did it: a clue about whoever did it, with a fact that rules people out. The clue alone and the fact alone must say nothing about who it is. A game needs at least 5 clues.", "exactly 2: the fact about one person, named with {@} (Armenian {@ը}), then the same fact about two people", "Whoever did it wears glasses. | {@} has never worn glasses. | {@} have never worn glasses."),
        new("case", "Pieces", "Who did it: the question the team answers, about something small and funny that happened.", "none", "Who broke the vase?"),
        new("top", "Name something…", "Something to name, with the six answers most people would give. Start with \"Name…\" («Ասա…», «Назови…»). Answers are one to three words, clearly different from each other, because players say them out loud and somebody decides whether it is the same thing.", "exactly 6: the answers, the most popular first", "Name something people always lose | Keys | Phone | Umbrella | Socks | Money | Patience"),
        new("trait", "Higher or lower", "A trait everyone rates themselves on from 1 to 10, as a noun so it reads the same for everyone (\"Patience\", not \"How patient are you?\").", "none", "Patience"),
        new("chain", "Blitz (bomb only)", "A word chain: the category, and the first word as the one option. Each answer starts with the last letter of the one before.", "exactly 1: the first word", "Countries and cities | Paris"),
        new("handoff", "Give it to…", "Who to give the phone to, written to follow \"Give the phone to…\".", "none", "the best cook here"),
        new("fact", "Facts", "A prompt for a fact about yourself, for One truth and Whose fact?", "none", "Something about your childhood"),
        new("odd", "Who got a different question?", "The question most players get. Its option is the different question one player gets, close enough that the answers could fit both.", "exactly 1: the different question", "Your favourite fruit? | Your favourite vegetable?"),
        new("match", "Same wavelength", "A prompt everyone answers, hoping to write what the others write.", "none", "A red fruit"),
        new("never", "Ես երբեք… (Never have I ever)", "A statement starting \"I have never…\" that people who have done it own up to.", "none", "I have never fallen asleep in a cinema"),
        new("mirror", "How you see me", "A scale about the turn player: the text is the left end, the option the right end.", "exactly 1: the right end", "Morning person | Night owl"),
        new("lot", "Life auction", "A good thing in life players bid on.", "none", "💍 A proposal everyone talks about for years"),
        new("live", "Closest wins", "A number about the player it names with {@} that they can check on their phone right now; the others guess it.", "none", "How many photos are in {@}'s gallery?"),
        new("number", "Closest wins", "A fun fact with a number answer people can guess. The answer must be true.", "exactly 2: the answer as a plain number, then a short \"did you know\" line", "How many hours a day does a cat sleep? | 15 | Cats sleep about two thirds of their lives."),
    ];

    /// <summary>
    /// Every "would you rather" card opens with the same words; its two options are the card. The game's decks all
    /// use these, and the AI review keeps them as they are.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> WouldYouRatherOpening = new Dictionary<string, string>
    {
        ["en"] = "Would you rather…",
        ["hy"] = "Ո՞րն ես նախընտրում",
        ["ru"] = "Что ты выберешь?",
    };

    public static Entry For(string kind) => All.FirstOrDefault(e => e.Kind == kind) ?? new(kind, "?", "?", "?", "");

    /// <summary>Every kind the engine knows is described here.</summary>
    public static bool CoversAllKinds => CardKinds.All.All(k => All.Any(e => e.Kind == k.Id));
}
