using System.Collections.Immutable;

namespace Mingle.Contracts;

/// <summary>
/// Mingle's own icons for a player's circle: flat stickers in the game's colours with a dark outline, the same on every
/// phone. Each is the inside of a 48×48 SVG; the outline comes from the group around it. A shop item's value is the name.
/// </summary>
public static class ShopArt
{
    public const string Ink = "#14110F";

    private const string Dot = $"fill=\"{Ink}\" stroke=\"none\"";

    public static readonly ImmutableDictionary<string, string> Icons = new Dictionary<string, string>
    {
        ["fox"] = $"""
            <path d="M9 9 L19 19 H29 L39 9 L38 27 C35 36 29 41 24 41 C19 41 13 36 10 27 Z" fill="#FF8A3D"/>
            <path d="M12 29 C16 31 20 32 24 36 C28 32 32 31 36 29 C33 37 28 41 24 41 C20 41 15 37 12 29 Z" fill="#fff"/>
            <circle cx="18" cy="26" r="2" {Dot}/><circle cx="30" cy="26" r="2" {Dot}/><circle cx="24" cy="36" r="2.2" {Dot}/>
            """,
        ["cat"] = $"""
            <path d="M10 10 L18 17 C22 16 26 16 30 17 L38 10 L39 26 C39 35 32 41 24 41 C16 41 9 35 9 26 Z" fill="#fff"/>
            <ellipse cx="18" cy="27" rx="2" ry="3" {Dot}/><ellipse cx="30" cy="27" rx="2" ry="3" {Dot}/>
            <path d="M22 32 H26 L24 34.5 Z" fill="#FF6FB5" stroke-width="2"/>
            <path d="M4 30 H13 M35 30 H44" stroke-width="2"/>
            """,
        ["bear"] = $"""
            <circle cx="12" cy="13" r="6" fill="#B97A4A"/><circle cx="36" cy="13" r="6" fill="#B97A4A"/>
            <circle cx="24" cy="27" r="15" fill="#B97A4A"/>
            <ellipse cx="24" cy="32" rx="7" ry="5.5" fill="#F2D2B0"/>
            <circle cx="18" cy="23" r="2" {Dot}/><circle cx="30" cy="23" r="2" {Dot}/><ellipse cx="24" cy="30" rx="2.5" ry="2" {Dot}/>
            """,
        ["frog"] = $"""
            <ellipse cx="24" cy="29" rx="18" ry="13" fill="#3DDC97"/>
            <circle cx="15" cy="14" r="7" fill="#3DDC97"/><circle cx="33" cy="14" r="7" fill="#3DDC97"/>
            <circle cx="15" cy="14" r="3.5" fill="#fff" stroke-width="2"/><circle cx="33" cy="14" r="3.5" fill="#fff" stroke-width="2"/>
            <circle cx="15" cy="14" r="1.6" {Dot}/><circle cx="33" cy="14" r="1.6" {Dot}/>
            <path d="M14 31 Q24 39 34 31" fill="none"/>
            """,
        ["ghost"] = $"""
            <path d="M10 22 C10 13 16 7 24 7 C32 7 38 13 38 22 V40 L33 36 L28.5 40 L24 36 L19.5 40 L15 36 L10 40 Z" fill="#fff"/>
            <ellipse cx="19" cy="21" rx="2.5" ry="3.5" {Dot}/><ellipse cx="29" cy="21" rx="2.5" ry="3.5" {Dot}/>
            <ellipse cx="24" cy="29" rx="2.5" ry="3" {Dot}/>
            <circle cx="15" cy="27" r="2" fill="#FF6FB5" stroke="none"/><circle cx="33" cy="27" r="2" fill="#FF6FB5" stroke="none"/>
            """,
        ["alien"] = $"""
            <path d="M24 6 C35 6 41 14 41 22 C41 32 31 42 24 42 C17 42 7 32 7 22 C7 14 13 6 24 6 Z" fill="#9BE564"/>
            <path d="M12 21 C17 20 21 23 21 28 C16 29 12 26 12 21 Z" fill="{Ink}"/>
            <path d="M36 21 C31 20 27 23 27 28 C32 29 36 26 36 21 Z" fill="{Ink}"/>
            <circle cx="15.5" cy="23.5" r="1.3" fill="#fff" stroke="none"/><circle cx="32.5" cy="23.5" r="1.3" fill="#fff" stroke="none"/>
            <path d="M21 35 H27"/>
            """,
        ["robot"] = $"""
            <path d="M24 7 V12"/><circle cx="24" cy="6" r="3" fill="#FFD23F"/>
            <rect x="4" y="21" width="6" height="9" rx="2" fill="#4CC9F0"/><rect x="38" y="21" width="6" height="9" rx="2" fill="#4CC9F0"/>
            <rect x="9" y="12" width="30" height="26" rx="6" fill="#4CC9F0"/>
            <circle cx="18" cy="23" r="4" fill="#fff"/><circle cx="30" cy="23" r="4" fill="#fff"/>
            <circle cx="18" cy="23" r="1.6" {Dot}/><circle cx="30" cy="23" r="1.6" {Dot}/>
            <rect x="17" y="30" width="14" height="3.5" rx="1.5" fill="#fff" stroke-width="2"/>
            """,
        ["cool"] = $"""
            <circle cx="24" cy="24" r="17" fill="#FFD23F"/>
            <path d="M8 19 H40"/>
            <path d="M10 19 H22 V22 C22 26 19 28 16 28 C12 28 10 25 10 22 Z" fill="{Ink}"/>
            <path d="M26 19 H38 V22 C38 26 36 28 32 28 C29 28 26 26 26 22 Z" fill="{Ink}"/>
            <path d="M18 33 Q24 37 30 33" fill="none"/>
            """,
        ["star"] = $"""
            <path d="M24 7 L28.7 18.5 L41.1 19.4 L31.6 27.5 L34.6 39.6 L24 33 L13.4 39.6 L16.4 27.5 L6.9 19.4 L19.3 18.5 Z" fill="#FFD23F"/>
            <circle cx="21" cy="24" r="1.6" {Dot}/><circle cx="27" cy="24" r="1.6" {Dot}/>
            """,
        ["heart"] = """
            <path d="M24 40 C10 31 6 23 6 17 C6 11 11 7 16 7 C20 7 23 10 24 13 C25 10 28 7 32 7 C37 7 42 11 42 17 C42 23 38 31 24 40 Z" fill="#FF6FB5"/>
            <path d="M12 16 C12 13 14 11.5 16 11.5" stroke="#fff" fill="none"/>
            """,
        ["bolt"] = """<path d="M27 5 L11 27 H22 L19 43 L37 19 H26 Z" fill="#FFD23F"/>""",
        ["flame"] = """
            <path d="M24 5 C28 13 37 17 37 29 C37 37 31 43 24 43 C17 43 11 37 11 29 C11 22 15 18 18 14 C19 19 21 21 23 21 C22 15 22 10 24 5 Z" fill="#FF5A5F"/>
            <path d="M24 26 C27 30 31 32 31 36 C31 40 28 43 24 43 C20 43 17 40 17 36 C17 32 21 30 24 26 Z" fill="#FFD23F"/>
            """,
        ["moon"] = """
            <path d="M30 6 C19 7 11 15 11 25 C11 35 19 43 30 42 C34 42 38 40 41 37 C31 36 25 30 25 22 C25 15 27 10 30 6 Z" fill="#FFD23F"/>
            <circle cx="37" cy="13" r="2.2" fill="#fff" stroke-width="2"/>
            """,
        ["rocket"] = """
            <path d="M19 33 C19 39 22 42 24 45 C26 42 29 39 29 33 Z" fill="#FFD23F"/>
            <path d="M16 23 L9 31 L10 38 L17 33 Z" fill="#FF5A5F"/><path d="M32 23 L39 31 L38 38 L31 33 Z" fill="#FF5A5F"/>
            <path d="M24 4 C32 10 34 20 32 33 H16 C14 20 16 10 24 4 Z" fill="#fff"/>
            <circle cx="24" cy="18" r="4.5" fill="#4CC9F0"/>
            """,
        ["dice"] = $"""
            <rect x="8" y="8" width="32" height="32" rx="8" fill="#fff"/>
            <circle cx="17" cy="17" r="3" {Dot}/><circle cx="31" cy="17" r="3" {Dot}/><circle cx="24" cy="24" r="3" {Dot}/>
            <circle cx="17" cy="31" r="3" {Dot}/><circle cx="31" cy="31" r="3" {Dot}/>
            """,
        ["pizza"] = """
            <path d="M8 10 C18 6 30 6 40 10 L24 43 Z" fill="#FFD23F"/>
            <path d="M8 10 C18 6 30 6 40 10 L38.3 14 C29 10.5 19 10.5 9.7 14 Z" fill="#D9853B"/>
            <circle cx="19" cy="19" r="3.5" fill="#FF5A5F" stroke-width="2"/><circle cx="29" cy="21" r="3" fill="#FF5A5F" stroke-width="2"/>
            <circle cx="23.5" cy="30" r="3" fill="#FF5A5F" stroke-width="2"/>
            """,
        ["cactus"] = """
            <path d="M19 27 H14 C11 27 10 25 10 22 V17 C10 14 14 14 14 17 V22 H19" fill="#3DDC97"/>
            <path d="M29 23 H34 V15 C34 12 38 12 38 15 V19 C38 24 36 27 33 27 H29" fill="#3DDC97"/>
            <path d="M19 35 V13 C19 7 29 7 29 13 V35 Z" fill="#3DDC97"/>
            <circle cx="24" cy="7.5" r="2.5" fill="#FF6FB5" stroke-width="2"/>
            <rect x="13" y="34" width="22" height="9" rx="2" fill="#FF8A3D"/>
            """,
        ["mic"] = """
            <path d="M19 26 L22 43 H26 L29 26 Z" fill="#14110F"/>
            <circle cx="24" cy="17" r="11" fill="#E6E2F0"/>
            <path d="M15.5 13 H32.5 M13.5 19 H34.5" stroke-width="2"/>
            <rect x="17" y="25" width="14" height="4" rx="2" fill="#FF6FB5"/>
            """,
        ["diamond"] = """
            <path d="M14 9 H34 L42 19 L24 41 L6 19 Z" fill="#4CC9F0"/>
            <path d="M6 19 H42 M14 9 L19 19 L24 41 L29 19 L34 9 M19 19 L24 9 L29 19" fill="none" stroke-width="2"/>
            """,
        ["planet"] = """
            <ellipse cx="24" cy="24" rx="21" ry="7" transform="rotate(-20 24 24)" fill="none" stroke-width="7"/>
            <ellipse cx="24" cy="24" rx="21" ry="7" transform="rotate(-20 24 24)" fill="none" stroke="#FFD23F" stroke-width="3"/>
            <circle cx="24" cy="24" r="12" fill="#A78BFA"/>
            <path d="M3 24 A21 7 0 0 0 45 24" transform="rotate(-20 24 24)" fill="none" stroke-width="7"/>
            <path d="M3 24 A21 7 0 0 0 45 24" transform="rotate(-20 24 24)" fill="none" stroke="#FFD23F" stroke-width="3"/>
            """,
    }.ToImmutableDictionary();

    /// <summary>The whole picture for an icon name, or null when it is not one of ours (then it is an emoji).</summary>
    public static string? Svg(string? name) => name is not null && Icons.TryGetValue(name, out var inside)
        ? $"""<svg class="look-art" viewBox="0 0 48 48" aria-hidden="true"><g stroke="{Ink}" stroke-width="3" stroke-linejoin="round" stroke-linecap="round">{inside}</g></svg>"""
        : null;
}
