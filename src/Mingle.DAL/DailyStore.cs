using Microsoft.EntityFrameworkCore;
using Mingle.DAL.Entities;

namespace Mingle.DAL;

/// <summary>What an account sees of a day after answering it: everyone's counts by option, its friends' answers and their reactions to its own.</summary>
public sealed record DailyResults(int Mine, Dictionary<int, int> Counts, List<FriendAnswerRow> Friends, List<(string Name, string Emoji)> Reactions);

public sealed record FriendAnswerRow(Guid Id, string Username, string Name, int Option, string? Reaction, LookRow? Look = null);

/// <summary>A question for the admin, with the last day it came up and how many answered it.</summary>
public sealed record DailyQuestionRow(DailyQuestion Question, DateOnly? Used, int Answers);

/// <summary>The daily question: which one a day has, the answers, and friends' reactions to them.</summary>
public sealed class DailyStore(MingleDbContext db)
{
    /// <summary>The question of a day; null when there is none.</summary>
    /// <param name="choose">For today: picks one when the day has none yet, the longest unused first.</param>
    public async Task<DailyQuestion?> QuestionAsync(DateOnly day, bool choose, CancellationToken ct = default)
    {
        var found = await Find();
        if (found is not null || !choose) return found;
        // Two players asking first at once both end up with the same one.
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO daily_days (day, question_id)
            SELECT {day}, q.id FROM daily_questions q LEFT JOIN daily_days d ON d.question_id = q.id
            WHERE q.approved GROUP BY q.id ORDER BY max(d.day) NULLS FIRST, q.created_at, q.id LIMIT 1
            ON CONFLICT DO NOTHING
            """, ct);
        return await Find();

        Task<DailyQuestion?> Find() => db.DailyDays.AsNoTracking().Where(d => d.Day == day)
            .Join(db.DailyQuestions.AsNoTracking(), d => d.QuestionId, q => q.Id, (_, q) => q).FirstOrDefaultAsync(ct);
    }

    /// <summary>Saves an answer; false when this account has already answered that day (the first answer stays).</summary>
    public async Task<bool> AnswerAsync(DateOnly day, Guid me, int option, int xp, int coins, DateTimeOffset now, CancellationToken ct = default) =>
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO daily_answers (day, account_id, option, xp, coins, at) VALUES ({day}, {me}, {option}, {xp}, {coins}, {now}) ON CONFLICT DO NOTHING
            """, ct) == 1;

    /// <summary>The days an account answered on.</summary>
    public Task<List<DateOnly>> DaysAsync(Guid me, CancellationToken ct = default) =>
        db.DailyAnswers.Where(a => a.AccountId == me).Select(a => a.Day).ToListAsync(ct);

    /// <summary>Null until this account has answered that day.</summary>
    public async Task<DailyResults?> ResultsAsync(DateOnly day, Guid me, CancellationToken ct = default)
    {
        var mine = await db.DailyAnswers.Where(a => a.Day == day && a.AccountId == me).Select(a => (int?)a.Option).FirstOrDefaultAsync(ct);
        if (mine is null) return null;
        var counts = await db.DailyAnswers.Where(a => a.Day == day).GroupBy(a => a.Option)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        var friends = Friends(me);
        var answers = await db.DailyAnswers.AsNoTracking().Where(a => a.Day == day && friends.Contains(a.AccountId))
            .OrderByDescending(a => a.At)
            .Join(db.Users, a => a.AccountId, u => u.Id, (a, u) => new FriendAnswerRow(u.Id, u.UserName ?? "", u.DisplayName != "" ? u.DisplayName : u.UserName ?? "",
                a.Option, db.DailyReactions.Where(r => r.Day == day && r.ToId == u.Id && r.FromId == me).Select(r => r.Emoji).FirstOrDefault(),
                u.LookIcon == null && u.LookColor == null && u.LookFrame == null && u.LookBackground == null ? null
                    : new LookRow(u.Id, u.LookIcon, u.LookColor, u.LookFrame, u.LookBackground)))
            .ToListAsync(ct);
        var reactions = await db.DailyReactions.Where(r => r.Day == day && r.ToId == me && friends.Contains(r.FromId))
            .Join(db.Users, r => r.FromId, u => u.Id, (r, u) => new { Name = u.DisplayName != "" ? u.DisplayName : u.UserName ?? "", r.Emoji })
            .OrderBy(r => r.Name).ToListAsync(ct);
        return new(mine.Value, counts, answers, [.. reactions.Select(r => (r.Name, r.Emoji))]);
    }

    /// <summary>Leaves an emoji on a friend's answer, or takes it back with null; false unless we are friends and both answered that day.</summary>
    public async Task<bool> ReactAsync(DateOnly day, Guid me, Guid friend, string? emoji, CancellationToken ct = default)
    {
        if (!await Friends(me).ContainsAsync(friend, ct)
            || await db.DailyAnswers.CountAsync(a => a.Day == day && (a.AccountId == me || a.AccountId == friend), ct) != 2) return false;
        if (emoji is null)
            await db.DailyReactions.Where(r => r.Day == day && r.ToId == friend && r.FromId == me).ExecuteDeleteAsync(ct);
        else
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO daily_reactions (day, to_id, from_id, emoji) VALUES ({day}, {friend}, {me}, {emoji})
                ON CONFLICT (day, to_id, from_id) DO UPDATE SET emoji = excluded.emoji
                """, ct);
        return true;
    }

    private IQueryable<Guid> Friends(Guid me) =>
        db.Friendships.Where(f => f.Accepted && (f.RequesterId == me || f.AddresseeId == me)).Select(f => f.RequesterId == me ? f.AddresseeId : f.RequesterId);

    // ── Admin ──

    /// <summary>Every question: the ones waiting for approval first, then in the order they will come up.</summary>
    public async Task<List<DailyQuestionRow>> AllAsync(CancellationToken ct = default)
    {
        var rows = await db.DailyQuestions.AsNoTracking().Select(q => new
        {
            Question = q,
            Used = db.DailyDays.Where(d => d.QuestionId == q.Id).Max(d => (DateOnly?)d.Day),
            Answers = db.DailyAnswers.Count(a => db.DailyDays.Any(d => d.Day == a.Day && d.QuestionId == q.Id)),
        }).ToListAsync(ct);
        return [.. rows.OrderBy(r => r.Question.Approved).ThenBy(r => r.Used ?? DateOnly.MinValue).ThenBy(r => r.Question.CreatedAt).ThenBy(r => r.Question.Id)
            .Select(r => new DailyQuestionRow(r.Question, r.Used, r.Answers))];
    }

    public Task AddAsync(IEnumerable<DailyQuestion> questions, CancellationToken ct = default)
    {
        db.DailyQuestions.AddRange(questions);
        return db.SaveChangesAsync(ct);
    }

    /// <summary>Saves a question's texts and approval; false when it is gone, or when one that was already asked would get another number of answers.</summary>
    public async Task<bool> SaveAsync(DailyQuestion changed, CancellationToken ct = default)
    {
        if (await db.DailyQuestions.FindAsync([changed.Id], ct) is not { } row) return false;
        if (row.OptionsEn.Length != changed.OptionsEn.Length && await db.DailyDays.AnyAsync(d => d.QuestionId == row.Id, ct)) return false;
        (row.Text.Hy, row.Text.Ru, row.Text.En) = (changed.Text.Hy, changed.Text.Ru, changed.Text.En);
        (row.OptionsHy, row.OptionsRu, row.OptionsEn, row.Approved) = (changed.OptionsHy, changed.OptionsRu, changed.OptionsEn, changed.Approved);
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Deletes a question that has never been asked; false for the others.</summary>
    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default) =>
        await db.DailyQuestions.Where(q => q.Id == id && !db.DailyDays.Any(d => d.QuestionId == id)).ExecuteDeleteAsync(ct) == 1;
}
