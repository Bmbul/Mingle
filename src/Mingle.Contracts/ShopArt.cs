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
        ["panda"] = $"""
            <circle cx="12" cy="13" r="6.5" fill="{Ink}"/><circle cx="36" cy="13" r="6.5" fill="{Ink}"/>
            <circle cx="24" cy="26" r="16" fill="#fff"/>
            <ellipse cx="17" cy="25" rx="4" ry="5" transform="rotate(25 17 25)" {Dot}/><ellipse cx="31" cy="25" rx="4" ry="5" transform="rotate(-25 31 25)" {Dot}/>
            <circle cx="17.8" cy="24" r="1.5" fill="#fff" stroke="none"/><circle cx="30.2" cy="24" r="1.5" fill="#fff" stroke="none"/>
            <ellipse cx="24" cy="31.5" rx="2.6" ry="1.9" {Dot}/><path d="M20.5 35.5 Q24 38 27.5 35.5" fill="none" stroke-width="2"/>
            """,
        ["penguin"] = $"""
            <path d="M16 41 H22 M26 41 H32" stroke="#FF8A3D" stroke-width="5"/>
            <path d="M24 5 C33 5 37 12 37 22 C41 26 42 30 41 33 L36.5 31 C35 38 30 41 24 41 C18 41 13 38 11.5 31 L7 33 C6 30 7 26 11 22 C11 12 15 5 24 5 Z" fill="#3F5C8C"/>
            <path d="M24 17 C21 11 14.5 13 15 20 C15.3 24 14.5 26 14.5 29 C14.5 35 19 38.5 24 38.5 C29 38.5 33.5 35 33.5 29 C33.5 26 32.7 24 33 20 C33.5 13 27 11 24 17 Z" fill="#fff" stroke="none"/>
            <circle cx="19.5" cy="19" r="2" {Dot}/><circle cx="28.5" cy="19" r="2" {Dot}/>
            <path d="M20.5 23 H27.5 L24 27.5 Z" fill="#FF8A3D" stroke-width="2"/>
            """,
        ["owl"] = $"""
            <path d="M9 7 L18 12 C22 11 26 11 30 12 L39 7 L40 27 C40 36 33 42 24 42 C15 42 8 36 8 27 Z" fill="#A9713F"/>
            <path d="M15 32 C18 30 30 30 33 32 C32 37.5 28.5 40 24 40 C19.5 40 16 37.5 15 32 Z" fill="#F2D2B0" stroke="none"/>
            <circle cx="16.5" cy="22" r="7" fill="#fff" stroke-width="2.5"/><circle cx="31.5" cy="22" r="7" fill="#fff" stroke-width="2.5"/>
            <circle cx="17.5" cy="22" r="3.2" {Dot}/><circle cx="30.5" cy="22" r="3.2" {Dot}/>
            <path d="M21 26 H27 L24 31.5 Z" fill="#FFD23F" stroke-width="2"/>
            """,
        ["octopus"] = $"""
            <path d="M11 27 C11 33 5 33 5 38 M18 30 C18 36 14 37 14 42 M30 30 C30 36 34 37 34 42 M37 27 C37 33 43 33 43 38" fill="none" stroke-width="9"/>
            <path d="M11 27 C11 33 5 33 5 38 M18 30 C18 36 14 37 14 42 M30 30 C30 36 34 37 34 42 M37 27 C37 33 43 33 43 38" fill="none" stroke="#A78BFA" stroke-width="4"/>
            <path d="M24 5 C34 5 39 12 39 20 C39 28 34 33 24 33 C14 33 9 28 9 20 C9 12 14 5 24 5 Z" fill="#A78BFA"/>
            <circle cx="18" cy="20" r="3.8" fill="#fff" stroke-width="2"/><circle cx="30" cy="20" r="3.8" fill="#fff" stroke-width="2"/>
            <circle cx="18.5" cy="20.5" r="1.7" {Dot}/><circle cx="29.5" cy="20.5" r="1.7" {Dot}/>
            <path d="M20.5 27 Q24 29.5 27.5 27" fill="none" stroke-width="2"/>
            """,
        ["unicorn"] = $"""
            <path d="M13 17 L11 7 L20 12 Z" fill="#fff"/><path d="M35 17 L37 7 L30 12 Z" fill="#fff"/>
            <path d="M24 11 C33 11 38 17 37 25 C36.5 31 34 35 33 38 C31.5 42 28 43.5 24 43.5 C20 43.5 16.5 42 15 38 C14 35 11.5 31 11 25 C10 17 15 11 24 11 Z" fill="#fff"/>
            <path d="M24 10 C15 9 8 15 7 24 C6.5 30 8 34 11 37 C11 33 14 31 14 26 C18 25 22 20 24 10 Z" fill="#FF6FB5"/>
            <path d="M20.5 16 L26 1.5 L30 15.5 Q25 13 20.5 16 Z" fill="#FFD23F" stroke-width="2.5"/><path d="M23.5 9.5 L28 11" stroke-width="2"/>
            <path d="M14.5 35 C20 32.5 28 32.5 33.5 35 C33 41 28.5 43.5 24 43.5 C19.5 43.5 15 41 14.5 35 Z" fill="#FFC2E2" stroke-width="2"/>
            <circle cx="19" cy="27" r="2" {Dot}/><circle cx="31" cy="27" r="2" {Dot}/><circle cx="21" cy="38.5" r="1.2" {Dot}/><circle cx="27" cy="38.5" r="1.2" {Dot}/>
            """,
        ["dragon"] = $"""
            <path d="M12 20 L2 14 L5 22 L1 28 L7 29 L8 35 L17 30 Z" fill="#FF8A3D"/><path d="M36 20 L46 14 L43 22 L47 28 L41 29 L40 35 L31 30 Z" fill="#FF8A3D"/>
            <path d="M13 17 C9 13 8 8 9 2 C13 7 18 9 20 13 Z" fill="#FFF1A8"/><path d="M35 17 C39 13 40 8 39 2 C35 7 30 9 28 13 Z" fill="#FFF1A8"/>
            <path d="M19.5 14 L24 4 L28.5 14 Z" fill="#FF8A3D"/>
            <path d="M24 12 C31 12 37 15 38 21 C38 26 34 27 33 32 C32.5 39 29 44 24 44 C19 44 15.5 39 15 32 C14 27 10 26 10 21 C11 15 17 12 24 12 Z" fill="#1FB58F"/>
            <path d="M12.5 20 L21.5 24.5 C20 29 13.5 27.5 12.5 20 Z" fill="#FFD23F" stroke-width="2"/><path d="M35.5 20 L26.5 24.5 C28 29 34.5 27.5 35.5 20 Z" fill="#FFD23F" stroke-width="2"/>
            <path d="M17.5 22.8 V26.5 M30.5 22.8 V26.5" stroke-width="1.8"/>
            <circle cx="21.5" cy="32" r="1.3" {Dot}/><circle cx="26.5" cy="32" r="1.3" {Dot}/>
            <path d="M17.5 36.5 Q24 39 30.5 36.5" fill="none" stroke-width="2"/><path d="M19 37 L20 41 L22 37.8 Z M26 37.8 L28 41 L29 37 Z" fill="#fff" stroke-width="1.2"/>
            """,
        ["pomegranate"] = """
            <path d="M17 14 L15 4 L21 8 L24 3 L27 8 L33 4 L31 14 Z" fill="#C1121F"/>
            <path d="M24 11 C35 11 42 18 42 27 C42 37 34 44 24 44 C14 44 6 37 6 27 C6 18 13 11 24 11 Z" fill="#E5383B"/>
            <path d="M26 18 C33 19 36 24 35 30 C34 36 29 39 23 38 C17 37 16 31 19 27 C21 24 22 18 26 18 Z" fill="#FFE5D0" stroke-width="2"/>
            <g fill="#C1121F" stroke="none"><circle cx="27.5" cy="23" r="2.3"/><circle cx="31.5" cy="27" r="2.3"/><circle cx="25.5" cy="28.5" r="2.3"/><circle cx="30.5" cy="32.5" r="2.3"/><circle cx="21.5" cy="32" r="2.3"/><circle cx="26" cy="34.5" r="2.3"/></g>
            """,
        // New Year
        ["gift"] = """
            <path d="M24 14 C18 4 9 4 10 10 C10.5 14 17 15 24 14 Z" fill="#FFD23F"/><path d="M24 14 C30 4 39 4 38 10 C37.5 14 31 15 24 14 Z" fill="#FFD23F"/>
            <rect x="9" y="22" width="30" height="20" rx="2" fill="#E5383B"/><rect x="6" y="14" width="36" height="9" rx="2" fill="#FF5A5F"/>
            <path d="M20.5 14 H27.5 V42 H20.5 Z" fill="#FFD23F" stroke-width="2"/>
            """,
        ["tree"] = """
            <rect x="20" y="36" width="8" height="8" fill="#A9713F"/>
            <path d="M24 7 L33 18 H29 L37 28 H32 L41 38 H7 L16 28 H11 L19 18 H15 Z" fill="#1FA06A"/>
            <path d="M24 2 L25.8 5.8 L30 6.3 L27 9.2 L27.8 13.3 L24 11.3 L20.2 13.3 L21 9.2 L18 6.3 L22.2 5.8 Z" fill="#FFD23F" stroke-width="1.8"/>
            <g stroke="none"><circle cx="24" cy="19" r="2.2" fill="#FF5A5F"/><circle cx="19" cy="26" r="2.2" fill="#FFD23F"/><circle cx="28.5" cy="27" r="2.2" fill="#4CC9F0"/><circle cx="15" cy="34" r="2.2" fill="#FF6FB5"/><circle cx="24" cy="33.5" r="2.2" fill="#FF5A5F"/><circle cx="33" cy="34" r="2.2" fill="#FFD23F"/></g>
            """,
        ["snowman"] = $"""
            <path d="M11 33 L3 27 M37 33 L45 27" stroke="#A9713F"/>
            <circle cx="24" cy="35" r="11" fill="#fff"/><circle cx="24" cy="20" r="9.5" fill="#fff"/>
            <path d="M15 27 C20 30 28 30 33 27 L33.5 31 C28 34 20 34 14.5 31 Z" fill="#FF5A5F" stroke-width="2"/><path d="M28 31 L34 40 L29 41 L25 32 Z" fill="#FF5A5F" stroke-width="2"/>
            <path d="M16 3 H32 V11 H36 V14 H12 V11 H16 Z" fill="#3F5C8C" stroke-width="2.5"/>
            <circle cx="20.5" cy="19" r="1.6" {Dot}/><circle cx="27.5" cy="19" r="1.6" {Dot}/><path d="M23 21.5 L32 24 L23 25 Z" fill="#FF8A3D" stroke-width="1.8"/>
            <circle cx="21" cy="38" r="1.5" {Dot}/><circle cx="21" cy="42.5" r="1.5" {Dot}/>
            """,
        ["gingerbread"] = $"""
            <path d="M24 4 C30 4 34 8.5 34 14 C34 17 33 19 31.5 20.5 L39 19 C44 18.5 45 25 40.5 26.5 L32 29 L36 38 C37.5 43 31 46 28.5 41.5 L24 34 L19.5 41.5 C17 46 10.5 43 12 38 L16 29 L7.5 26.5 C3 25 4 18.5 9 19 L16.5 20.5 C15 19 14 17 14 14 C14 8.5 18 4 24 4 Z" fill="#C98445"/>
            <circle cx="20" cy="12.5" r="1.7" {Dot}/><circle cx="28" cy="12.5" r="1.7" {Dot}/><path d="M19.5 16.5 Q24 20 28.5 16.5" fill="none" stroke-width="2"/>
            <circle cx="24" cy="24.5" r="1.8" fill="#FF5A5F" stroke="none"/><circle cx="24" cy="30" r="1.8" fill="#3DDC97" stroke="none"/>
            <path d="M8.5 20.8 L7.5 24.6 M39.5 20.8 L40.5 24.6 M14.5 37 L18.5 39 M33.5 37 L29.5 39" stroke="#fff" stroke-width="2"/>
            """,
        ["deer"] = $"""
            <path d="M18 15 C13 12 10 8 10 3 M12 10 L5 8 M30 15 C35 12 38 8 38 3 M36 10 L43 8" stroke-width="6.5" fill="none"/>
            <path d="M18 15 C13 12 10 8 10 3 M12 10 L5 8 M30 15 C35 12 38 8 38 3 M36 10 L43 8" stroke="#E0B97D" stroke-width="2.5" fill="none"/>
            <path d="M14 20 L4 17 C4 23 8 26 14 25 Z" fill="#A9713F"/><path d="M34 20 L44 17 C44 23 40 26 34 25 Z" fill="#A9713F"/>
            <path d="M24 12 C31 12 36 16 36 23 C36 29 34 31 33 36 C32 41 28 44 24 44 C20 44 16 41 15 36 C14 31 12 29 12 23 C12 16 17 12 24 12 Z" fill="#B97A4A"/>
            <path d="M16 35 C19 30 29 30 32 35 C32 40 28 43.5 24 43.5 C20 43.5 16 40 16 35 Z" fill="#F2D2B0" stroke="none"/>
            <circle cx="18.5" cy="24" r="2.1" {Dot}/><circle cx="29.5" cy="24" r="2.1" {Dot}/>
            <circle cx="24" cy="32.5" r="4.2" fill="#FF3B3F" stroke-width="2"/><circle cx="22.7" cy="31.2" r="1.1" fill="#fff" stroke="none"/>
            <path d="M20.5 39.5 Q24 41.5 27.5 39.5" fill="none" stroke-width="2"/>
            """,
        ["santa"] = $"""
            <path d="M10 21 C9 31 12 44 24 44 C36 44 39 31 38 21 Z" fill="#fff"/>
            <path d="M14 20 H34 V26 C34 31 30 33 24 33 C18 33 14 31 14 26 Z" fill="#FFD2B0" stroke="none"/>
            <path d="M10 18 C11 8 19 3 28 4 C36 5 41 10 42 18 C39 15 37 14 35.5 14 L38 18 Z" fill="#E5383B"/>
            <rect x="7" y="15" width="32" height="7" rx="3.5" fill="#fff"/><circle cx="42" cy="20" r="3.8" fill="#fff" stroke-width="2.5"/>
            <circle cx="19" cy="26" r="1.8" {Dot}/><circle cx="29" cy="26" r="1.8" {Dot}/>
            <path d="M24 31 C20 28.5 14.5 30 13.5 34.5 C18 36 22 35 24 33 C26 35 30 36 34.5 34.5 C33.5 30 28 28.5 24 31 Z" fill="#fff" stroke-width="2"/>
            <circle cx="24" cy="29.5" r="2.3" fill="#FF8F7A" stroke-width="1.8"/>
            <path d="M22 38 Q24 39.5 26 38" fill="none" stroke-width="2"/>
            """,
        ["mushroom"] = $"""
            <path d="M17 26 C17 33 14 37 16 41 C18 44 30 44 32 41 C34 37 31 33 31 26 Z" fill="#FFF1DC"/>
            <path d="M24 5 C36 5 43 14 43 22 C43 27 38 29 24 29 C10 29 5 27 5 22 C5 14 12 5 24 5 Z" fill="#FF5A5F"/>
            <g fill="#fff" stroke="none"><circle cx="24" cy="13" r="4.2"/><circle cx="13.5" cy="20" r="3.2"/><circle cx="34.5" cy="20" r="3.2"/><circle cx="24" cy="23.5" r="2.2"/></g>
            <circle cx="21" cy="34" r="1.6" {Dot}/><circle cx="27" cy="34" r="1.6" {Dot}/>
            """,
        ["donut"] = """
            <path d="M24 6 A18 18 0 1 0 24 42 A18 18 0 1 0 24 6 Z M24 17.5 A5.5 5.5 0 1 1 24 28.5 A5.5 5.5 0 1 1 24 17.5 Z" fill="#E0A458" fill-rule="evenodd"/>
            <path d="M24 8 C34 8 40 15 40 23 C40 28 37 27 36 31 C35 35 31 34 28 37 C25 40 22 36 18 37 C14 37 14 33 11 31 C8 29 8 26 8 23 C8 15 14 8 24 8 Z M24 17.5 A5.5 5.5 0 1 0 24 28.5 A5.5 5.5 0 1 0 24 17.5 Z" fill="#FF6FB5" fill-rule="evenodd" stroke-width="2"/>
            <path d="M15 17 L17.5 15 M31 14 L33 16.5 M34 25 L32.5 28 M14 27 L16.5 29 M23 32.5 H26" stroke="#FFF1A8" stroke-width="2.5"/>
            """,
        ["gamepad"] = $"""
            <path d="M15 13 H33 C41 13 45 22 45 31 C45 38 39 39 36 34 L33 30 H15 L12 34 C9 39 3 38 3 31 C3 22 7 13 15 13 Z" fill="#7C6CF2"/>
            <path d="M15 17.5 V25.5 M11 21.5 H19" stroke="#fff" stroke-width="3.5"/>
            <circle cx="31" cy="24" r="2.4" fill="#FFD23F" stroke="none"/><circle cx="36" cy="19" r="2.4" fill="#3DDC97" stroke="none"/>
            """,
        ["crown"] = """
            <path d="M8 36 L5 14 L15 22 L24 8 L33 22 L43 14 L40 36 Z" fill="#FFD23F"/>
            <rect x="8" y="33" width="32" height="8" rx="2" fill="#F5A623"/>
            <circle cx="5" cy="13" r="3" fill="#4CC9F0" stroke-width="2"/><circle cx="24" cy="7" r="3" fill="#FF6FB5" stroke-width="2"/><circle cx="43" cy="13" r="3" fill="#4CC9F0" stroke-width="2"/>
            <path d="M24 22 L27.5 26.5 L24 31 L20.5 26.5 Z" fill="#E5383B" stroke-width="2"/>
            """,
    }.ToImmutableDictionary();

    /// <summary>The whole picture for an icon name, or null when it is not one of ours (then it is an emoji).</summary>
    public static string? Svg(string? name) => name is not null && Icons.TryGetValue(name, out var inside)
        ? $"""<svg class="look-art" viewBox="0 0 48 48" aria-hidden="true"><g stroke="{Ink}" stroke-width="3" stroke-linejoin="round" stroke-linecap="round">{inside}</g></svg>"""
        : null;
}
