namespace Mingle.API.Ai;

/// <summary>Counts generations per UTC day in memory (the app runs as one copy).</summary>
public sealed class DailyLimit(TimeProvider clock)
{
    private readonly Lock gate = new();
    private readonly Dictionary<string, int> byVisitor = [];
    private DateOnly day;
    private int used;

    /// <summary>Takes one generation from today's allowance; false when it is used up.</summary>
    public bool TryTake(int perDay)
    {
        lock (gate)
        {
            NewDay();
            if (used >= perDay) return false;
            used++;
            return true;
        }
    }

    /// <summary>
    /// Takes one from a visitor's own share of today, so one person cannot use up the whole day for everyone;
    /// false when their share is used up. The server-wide cap (<see cref="TryTake"/>) still applies.
    /// </summary>
    public bool TryTakeFor(string visitor, int perVisitor)
    {
        lock (gate)
        {
            NewDay();
            var taken = byVisitor.GetValueOrDefault(visitor);
            if (taken >= perVisitor) return false;
            byVisitor[visitor] = taken + 1;
            return true;
        }
    }

    // Called under the lock: a new UTC day starts every count again.
    private void NewDay()
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (today == day) return;
        (day, used) = (today, 0);
        byVisitor.Clear();
    }
}
