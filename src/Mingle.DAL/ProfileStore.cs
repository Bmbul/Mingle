using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Mingle.Engine;

namespace Mingle.DAL;

/// <summary>The "about you" answers kept on each account.</summary>
public sealed class ProfileStore(MingleDbContext db)
{
    public async Task<Dictionary<string, List<string>>> GetAsync(Guid account, CancellationToken ct = default) =>
        Parse(await db.Users.AsNoTracking().Where(u => u.Id == account).Select(u => u.Profile).FirstOrDefaultAsync(ct));

    /// <summary>Keeps only known answers; returns what was kept.</summary>
    public async Task<Dictionary<string, List<string>>> SaveAsync(Guid account, IReadOnlyDictionary<string, List<string>>? answers, CancellationToken ct = default)
    {
        var clean = ProfileQuestions.Clean(answers);
        var json = JsonSerializer.Serialize(clean);
        await db.Users.Where(u => u.Id == account).ExecuteUpdateAsync(s => s.SetProperty(u => u.Profile, json), ct);
        return clean;
    }

    /// <summary>What the AI may read about these players: one line each, no names; players with no answers are left out.</summary>
    public async Task<List<string>> DescribeAsync(IReadOnlyCollection<Guid> accounts, CancellationToken ct = default)
    {
        var ids = accounts.Distinct().ToList();
        var profiles = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).Select(u => u.Profile).ToListAsync(ct);
        return [.. profiles.Select(p => ProfileQuestions.Describe(Parse(p))).Where(d => d.Length > 0)];
    }

    private static Dictionary<string, List<string>> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return ProfileQuestions.Clean(JsonSerializer.Deserialize<Dictionary<string, List<string>>>(json)); }
        catch (JsonException) { return []; }
    }
}
