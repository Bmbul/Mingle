using Microsoft.EntityFrameworkCore;
using Mingle.DAL.Entities;

namespace Mingle.DAL;

/// <summary>What an account sees of a day after answering it: everyone's counts by option and its friends' answers.</summary>
public sealed record DailyResults(int Mine, Dictionary<int, int> Counts, List<FriendAnswerRow> Friends);

public sealed record FriendAnswerRow(Guid Id, string Username, string Name, int Option, LookRow? Look = null);

/// <summary>A question for the admin, with the last day it came up and how many answered it.</summary>
public sealed record DailyQuestionRow(DailyQuestion Question, DateOnly? Used, int Answers);

/// <summary>The daily question: which one a day has, and the answers.</summary>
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

    /// <summary>The questions these days had.</summary>
    public Task<Dictionary<DateOnly, DailyQuestion>> QuestionsAsync(IReadOnlyCollection<DateOnly> days, CancellationToken ct = default) =>
        db.DailyDays.AsNoTracking().Where(d => days.Contains(d.Day))
            .Join(db.DailyQuestions.AsNoTracking(), d => d.QuestionId, q => q.Id, (d, q) => new { d.Day, Question = q })
            .ToDictionaryAsync(d => d.Day, d => d.Question, ct);

    /// <summary>The results of these days, read together; a day this account has not answered is left out.</summary>
    public async Task<Dictionary<DateOnly, DailyResults>> ResultsAsync(IReadOnlyCollection<DateOnly> days, Guid me, CancellationToken ct = default)
    {
        var mine = await db.DailyAnswers.Where(a => days.Contains(a.Day) && a.AccountId == me).ToDictionaryAsync(a => a.Day, a => a.Option, ct);
        if (mine.Count == 0) return [];
        var answered = mine.Keys.ToList();
        var counts = (await db.DailyAnswers.Where(a => answered.Contains(a.Day)).GroupBy(a => new { a.Day, a.Option })
            .Select(g => new { g.Key.Day, g.Key.Option, Count = g.Count() }).ToListAsync(ct)).ToLookup(c => c.Day);
        var friends = Friends(me);
        var answers = (await db.DailyAnswers.AsNoTracking().Where(a => answered.Contains(a.Day) && friends.Contains(a.AccountId))
            .OrderByDescending(a => a.At)
            .Join(db.Users, a => a.AccountId, u => u.Id, (a, u) => new { a.Day, Answer = new FriendAnswerRow(u.Id, u.UserName ?? "", u.DisplayName != "" ? u.DisplayName : u.UserName ?? "",
                a.Option,
                u.LookIcon == null && u.LookColor == null && u.LookFrame == null && u.LookBackground == null ? null
                    : new LookRow(u.Id, u.LookIcon, u.LookColor, u.LookFrame, u.LookBackground)) })
            .ToListAsync(ct)).ToLookup(a => a.Day, a => a.Answer);
        return mine.ToDictionary(m => m.Key, m => new DailyResults(m.Value, counts[m.Key].ToDictionary(c => c.Option, c => c.Count), [.. answers[m.Key]]));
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
