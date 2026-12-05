namespace Mingle.DAL.Entities;

/// <summary>A setting the admin can change without a release, stored as JSON under its key ("game-config").</summary>
public sealed class AppSetting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
    public DateTimeOffset UpdatedAt { get; set; }
}
