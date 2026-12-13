namespace Mingle.DAL;

/// <summary>Days start at midnight in Armenia, where the players are.</summary>
public static class MingleDay
{
    public static readonly TimeSpan Armenia = TimeSpan.FromHours(4);

    public static DateOnly Of(DateTimeOffset moment) => DateOnly.FromDateTime(moment.ToOffset(Armenia).Date);

    public static DateTimeOffset Start(DateOnly day) => new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Armenia).ToUniversalTime();
}
