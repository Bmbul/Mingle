namespace Mingle.Contracts;

/// <summary>What finished games and daily questions give and how levels grow; the admin can change every number.</summary>
/// <param name="Finish">For finishing a game. This and the two below are averages: each game gives a little more or less.</param>
/// <param name="Win">On top, for winning it (online only: on one phone the app does not know who won).</param>
/// <param name="FirstToday">On top, for the first game of the day.</param>
/// <param name="Vary">How far each part may be from its average, in percent.</param>
/// <param name="PhonePerDay">One-phone games a day that give XP: the server cannot see that they were really played.</param>
/// <param name="LevelTwo">XP from level 1 to level 2.</param>
/// <param name="LevelStep">How much more each next level takes than the one before.</param>
/// <param name="Daily">For answering the daily question, an average too: the first of seven days in a row.</param>
/// <param name="DailyStep">How much more each next of those days gives.</param>
/// <param name="DailyLast">For the seventh day; then they start again.</param>
public sealed record XpSettings(int Finish = 50, int Win = 10, int FirstToday = 50, int Vary = 25, int PhonePerDay = 5, int LevelTwo = 100, int LevelStep = 50, int Daily = 20, int DailyStep = 10, int DailyLast = 150)
{
    /// <summary>The XP a level starts at; level 1 starts at 0.</summary>
    public int LevelStart(int level) => LevelTwo * (level - 1) + LevelStep * (level - 1) * (level - 2) / 2;

    public int LevelAt(int xp)
    {
        var level = 1;
        while (LevelStart(level + 1) <= xp) level++;
        return level;
    }

    /// <summary>The average for answering the daily question on a day, 1 to <see cref="DailyRules.RewardDays"/>.</summary>
    public int DailyOn(int day) => day == DailyRules.RewardDays ? DailyLast : Daily + DailyStep * (day - 1);

    /// <summary>A part of the XP, a little more or less than its average, so games do not all give the same.</summary>
    public int Roll(int average, Random random)
    {
        var spread = average * Vary / 100;
        return average + random.Next(-spread, spread + 1);
    }
}

/// <summary>What one finished game gave an account.</summary>
/// <param name="Xp">All of it; 0 when today's one-phone games have given all they can.</param>
/// <param name="Total">The account's XP with it.</param>
/// <param name="Won">The part of <paramref name="Xp"/> for winning.</param>
/// <param name="FirstToday">The part for the first game of the day.</param>
/// <param name="Coins">Coins it gave; 0 while coins are off.</param>
/// <param name="Badges">Badge levels it reached, with their coins; null when none.</param>
public sealed record XpGain(int Xp, int Total, int Won = 0, int FirstToday = 0, int Coins = 0, List<BadgeUp>? Badges = null);

/// <summary>A badge that reached a new level just now.</summary>
/// <param name="Level">The level it is at now.</param>
/// <param name="Reached">The count its new level asked for.</param>
/// <param name="Coins">For all its levels reached just now.</param>
public sealed record BadgeUp(string Id, int Level, int Steps, int Reached, int Coins);

/// <summary>An account's XP so far.</summary>
public sealed record XpState(int Total);

/// <summary>A one-phone game was finished, by the id the games screen knows it by.</summary>
public sealed record FinishedGame(string Game);
