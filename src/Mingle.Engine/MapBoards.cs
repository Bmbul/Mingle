using System.Collections.Immutable;

namespace Mingle.Engine;

/// <summary>A district on a board: its value and where it is drawn (in the board's own box).</summary>
public sealed record MapSpot(string Id, int Value, int X, int Y);

/// <summary>A group of neighbouring districts: a team holding all of them gets <paramref name="Bonus"/> more points.</summary>
public sealed record MapRegion(string Id, string[] Districts, int Bonus);

/// <summary>
/// A map to fight over: its districts, which ones touch, where 2, 3 or 4 teams start (their capitals), spread apart,
/// and its regions. <paramref name="Width"/> and <paramref name="Height"/> are the drawing box.
/// </summary>
public sealed record MapBoard(string Id, int Width, int Height, ImmutableArray<MapSpot> Spots,
    ImmutableArray<(string A, string B)> Borders, ImmutableDictionary<int, string[]> Starts, ImmutableArray<MapRegion> Regions)
{
    public int Value(string district) => Spots.First(s => s.Id == district).Value;

    public IEnumerable<string> Neighbours(string district) =>
        Borders.Where(b => b.A == district || b.B == district).Select(b => b.A == district ? b.B : b.A);
}

/// <summary>The boards: Yerevan's districts, Armenia's provinces, Great Armenia's historical provinces, Western
/// Armenia and the world. Borders follow the real ones, a little simplified.</summary>
public static class MapBoards
{
    private static ImmutableDictionary<int, string[]> Starts(string[] two, string[] three, string[] four) =>
        new Dictionary<int, string[]> { [2] = two, [3] = three, [4] = four }.ToImmutableDictionary();

    public static readonly MapBoard Yerevan = new("yerevan", 400, 375,
    [
        new("davtashen", 1, 70, 50), new("arabkir", 2, 170, 60), new("kanaker", 2, 270, 50), new("avan", 1, 355, 95),
        new("ajapnyak", 2, 60, 150), new("kentron", 3, 175, 165), new("norkmarash", 2, 270, 150), new("nornork", 2, 355, 200),
        new("malatia", 1, 60, 255), new("shengavit", 2, 160, 275), new("erebuni", 2, 265, 255), new("nubarashen", 1, 300, 330),
    ],
    [
        ("kentron", "arabkir"), ("kentron", "ajapnyak"), ("kentron", "malatia"), ("kentron", "shengavit"),
        ("kentron", "erebuni"), ("kentron", "norkmarash"), ("kentron", "kanaker"),
        ("arabkir", "ajapnyak"), ("arabkir", "davtashen"), ("arabkir", "kanaker"),
        ("ajapnyak", "davtashen"), ("ajapnyak", "malatia"),
        ("kanaker", "norkmarash"), ("kanaker", "nornork"), ("kanaker", "avan"),
        ("avan", "nornork"), ("nornork", "norkmarash"), ("nornork", "erebuni"),
        ("norkmarash", "erebuni"), ("erebuni", "nubarashen"), ("erebuni", "shengavit"),
        ("shengavit", "nubarashen"), ("shengavit", "malatia"),
    ],
    Starts(["davtashen", "nubarashen"], ["malatia", "avan", "nubarashen"], ["davtashen", "avan", "nubarashen", "malatia"]),
    [
        new("yerevan-north", ["davtashen", "ajapnyak", "arabkir"], 2),
        new("yerevan-east", ["kanaker", "avan", "nornork"], 2),
        new("yerevan-south", ["erebuni", "nubarashen", "shengavit"], 2),
    ]);

    public static readonly MapBoard Armenia = new("armenia", 400, 490,
    [
        new("shirak", 2, 70, 60), new("lori", 2, 190, 55), new("tavush", 1, 320, 70),
        new("aragatsotn", 2, 110, 160), new("kotayk", 2, 240, 150), new("gegharkunik", 2, 330, 200),
        new("armavir", 2, 60, 250), new("yerevan", 3, 170, 240), new("ararat", 2, 200, 335),
        new("vayotsdzor", 1, 310, 340), new("syunik", 1, 330, 440),
    ],
    [
        ("shirak", "lori"), ("shirak", "aragatsotn"), ("lori", "aragatsotn"), ("lori", "kotayk"), ("lori", "tavush"),
        ("tavush", "kotayk"), ("tavush", "gegharkunik"), ("aragatsotn", "kotayk"), ("aragatsotn", "yerevan"),
        ("aragatsotn", "armavir"), ("kotayk", "gegharkunik"), ("kotayk", "yerevan"), ("kotayk", "ararat"),
        ("gegharkunik", "ararat"), ("gegharkunik", "vayotsdzor"), ("armavir", "yerevan"), ("armavir", "ararat"),
        ("yerevan", "ararat"), ("ararat", "vayotsdzor"), ("vayotsdzor", "syunik"),
    ],
    Starts(["shirak", "syunik"], ["shirak", "tavush", "syunik"], ["shirak", "tavush", "syunik", "armavir"]),
    [
        new("armenia-north", ["shirak", "lori", "tavush"], 2),
        new("armenia-valley", ["armavir", "yerevan", "ararat"], 2),
        new("armenia-sevan", ["kotayk", "gegharkunik"], 1),
        new("armenia-south", ["vayotsdzor", "syunik"], 1),
    ]);

    /// <summary>The fifteen provinces of Greater Armenia, as in the old «Աշխարհացույց».</summary>
    public static readonly MapBoard GreatArmenia = new("great-armenia", 450, 420,
    [
        new("bardzrhayk", 2, 70, 70), new("tayk", 2, 190, 50), new("gugark", 2, 305, 55), new("utik", 1, 400, 115),
        new("tsopk", 1, 50, 190), new("turuberan", 2, 150, 170), new("ayrarat", 3, 260, 150), new("artsakh", 2, 400, 220),
        new("aghdznik", 1, 60, 300), new("mokk", 1, 150, 290), new("vaspurakan", 2, 250, 260), new("syunik", 2, 335, 300),
        new("paytakaran", 1, 410, 340), new("korchayk", 1, 190, 375), new("parskahayk", 1, 290, 375),
    ],
    [
        ("bardzrhayk", "tayk"), ("bardzrhayk", "ayrarat"), ("bardzrhayk", "turuberan"), ("bardzrhayk", "tsopk"),
        ("tsopk", "turuberan"), ("tsopk", "aghdznik"), ("aghdznik", "turuberan"), ("aghdznik", "mokk"),
        ("turuberan", "mokk"), ("turuberan", "vaspurakan"), ("turuberan", "ayrarat"),
        ("mokk", "vaspurakan"), ("mokk", "korchayk"), ("korchayk", "vaspurakan"), ("korchayk", "parskahayk"),
        ("parskahayk", "vaspurakan"), ("parskahayk", "syunik"), ("vaspurakan", "ayrarat"), ("vaspurakan", "syunik"),
        ("ayrarat", "syunik"), ("ayrarat", "gugark"), ("ayrarat", "tayk"), ("tayk", "gugark"), ("gugark", "utik"),
        ("utik", "artsakh"), ("utik", "paytakaran"), ("artsakh", "syunik"), ("artsakh", "paytakaran"), ("syunik", "paytakaran"),
    ],
    Starts(["bardzrhayk", "paytakaran"], ["bardzrhayk", "utik", "korchayk"], ["tsopk", "gugark", "korchayk", "paytakaran"]),
    [
        new("great-west", ["bardzrhayk", "tsopk", "aghdznik"], 2),
        new("great-south", ["mokk", "korchayk", "parskahayk"], 2),
        new("great-east", ["utik", "artsakh", "paytakaran"], 2),
        new("great-north", ["tayk", "gugark"], 1),
    ]);

    /// <summary>Western Armenia: the six Armenian provinces of the Ottoman Empire, with Trebizond and Cilicia.</summary>
    public static readonly MapBoard WesternArmenia = new("western-armenia", 410, 380,
    [
        new("trapizon", 1, 210, 50), new("sebastia", 2, 90, 140), new("karin", 3, 290, 130),
        new("kharberd", 2, 180, 230), new("baghesh", 2, 300, 250), new("van", 2, 365, 325),
        new("tigranakert", 2, 200, 330), new("cilicia", 1, 60, 320),
    ],
    [
        ("trapizon", "karin"), ("trapizon", "sebastia"), ("sebastia", "karin"), ("sebastia", "kharberd"), ("sebastia", "cilicia"),
        ("karin", "kharberd"), ("karin", "baghesh"), ("karin", "van"), ("kharberd", "baghesh"), ("kharberd", "tigranakert"),
        ("kharberd", "cilicia"), ("baghesh", "tigranakert"), ("baghesh", "van"),
    ],
    Starts(["trapizon", "van"], ["trapizon", "van", "cilicia"], ["trapizon", "van", "cilicia", "tigranakert"]),
    [
        new("western-north", ["trapizon", "karin", "sebastia"], 2),
        new("western-south", ["tigranakert", "baghesh", "van"], 2),
        new("western-west", ["cilicia", "kharberd"], 1),
    ]);

    public static readonly MapBoard World = new("world", 460, 390,
    [
        new("northamerica", 2, 70, 70), new("centralamerica", 1, 85, 180), new("southamerica", 1, 120, 285),
        new("europe", 2, 220, 60), new("russia", 1, 340, 50), new("centralasia", 2, 320, 140),
        new("middleeast", 3, 225, 160), new("africa", 2, 215, 275), new("southasia", 2, 320, 235),
        new("eastasia", 2, 415, 130), new("southeastasia", 1, 405, 250), new("oceania", 1, 420, 345),
    ],
    [
        ("northamerica", "centralamerica"), ("northamerica", "europe"), ("centralamerica", "southamerica"),
        ("southamerica", "africa"), ("europe", "russia"), ("europe", "middleeast"), ("europe", "africa"),
        ("russia", "centralasia"), ("russia", "eastasia"), ("centralasia", "middleeast"), ("centralasia", "southasia"),
        ("centralasia", "eastasia"), ("middleeast", "africa"), ("middleeast", "southasia"), ("southasia", "eastasia"),
        ("southasia", "southeastasia"), ("eastasia", "southeastasia"), ("southeastasia", "oceania"),
    ],
    Starts(["northamerica", "oceania"], ["southamerica", "russia", "oceania"], ["northamerica", "africa", "russia", "oceania"]),
    [
        new("world-americas", ["northamerica", "centralamerica", "southamerica"], 2),
        new("world-far-east", ["eastasia", "southeastasia", "oceania"], 2),
        new("world-north", ["europe", "russia"], 1),
        new("world-south", ["middleeast", "africa"], 1),
    ]);

    public static readonly ImmutableArray<MapBoard> All = [Yerevan, Armenia, GreatArmenia, WesternArmenia, World];

    public static MapBoard Get(string? id) => All.FirstOrDefault(b => b.Id == id) ?? Yerevan;
}
