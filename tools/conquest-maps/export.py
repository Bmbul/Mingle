# Run from this folder: python3 maps.py (previews in out/), then python3 export.py ../.. (writes the maps into the app).
# Writes the drawn Conquest maps into the app: the engine's castles and roads, the client's art, and castle names in resx.
import re, sys
import maps as M

REPO = sys.argv[1]
NAMES = {  # hy: (en, ru) for lands the spec gives no en/ru
    "Արտաշատ": ("Artashat", "Арташат"), "Տայք": ("Tayk", "Тайк"), "Գուգարք": ("Gugark", "Гугарк"), "Ուտիք": ("Utik", "Утик"),
    "Վասպուրական": ("Vaspurakan", "Васпуракан"), "Տիգրանակերտ": ("Tigranakert", "Тигранакерт"), "Ծոփք": ("Tsopk", "Цопк"),
    "Կորդուք": ("Korduk", "Кордук"), "Ատրպատական": ("Atropatene", "Атропатена"), "Կասպք": ("Kaspk", "Каспк"),
    "Ադիաբենե": ("Adiabene", "Адиабена"), "Ուռհա": ("Edessa", "Эдесса"), "Մծբին": ("Nisibis", "Нисибин"), "Դուրա": ("Dura", "Дура"),
    "Անտիոք": ("Antioch", "Антиохия"), "Հալեպ": ("Aleppo", "Алеппо"), "Պալմիրա": ("Palmyra", "Пальмира"), "Դամասկոս": ("Damascus", "Дамаск"),
    "Տյուրոս": ("Tyre", "Тир"), "Մաժակ": ("Mazaca", "Мажак"), "Տարսոն": ("Tarsus", "Тарс"), "Մելիտենե": ("Melitene", "Мелитена"),
    "Կոմմագենե": ("Commagene", "Коммагена"),
    "Սպարտա": ("Sparta", "Спарта"), "Արգոս": ("Argos", "Аргос"), "Կորնթոս": ("Corinth", "Коринф"), "Էլիդա": ("Elis", "Элида"),
    "Մեսենիա": ("Messenia", "Мессения"), "Աթենք": ("Athens", "Афины"), "Թեբե": ("Thebes", "Фивы"), "Դելփի": ("Delphi", "Дельфы"),
    "Ակառնանիա": ("Acarnania", "Акарнания"), "Եվբեա": ("Euboea", "Эвбея"), "Կորկյուրա": ("Corcyra", "Керкира"),
    "Թեսալիա": ("Thessaly", "Фессалия"), "Պելլա": ("Pella", "Пелла"), "Ամփիպոլիս": ("Amphipolis", "Амфиполь"),
    "Պոտիդեա": ("Potidaea", "Потидея"), "Մելոս": ("Melos", "Мелос"), "Նաքսոս": ("Naxos", "Наксос"), "Կրետե": ("Crete", "Крит"),
    "Լեսբոս": ("Lesbos", "Лесбос"), "Քիոս": ("Chios", "Хиос"), "Սամոս": ("Samos", "Самос"), "Եփեսոս": ("Ephesus", "Эфес"),
    "Միլետ": ("Miletus", "Милет"),
}
REGIONS = {  # hy: (en, ru)
    "Հյուսիս": ("North", "Север"), "Կենտրոն": ("Centre", "Центр"), "Արևելք": ("East", "Восток"), "Արևմուտք": ("West", "Запад"), "Հարավ": ("South", "Юг"),
    "Հայաստան": ("Armenia", "Армения"), "Աղձնիք": ("Aghdznik", "Агдзник"), "Ատրպատական": ("Atropatene", "Атропатена"),
    "Միջագետք": ("Mesopotamia", "Месопотамия"), "Ասորիք": ("Syria", "Сирия"), "Կիլիկիա": ("Cilicia", "Киликия"),
    "Պելոպոննես": ("Peloponnese", "Пелопоннес"), "Հելլադա": ("Hellas", "Эллада"), "Մակեդոնիա": ("Macedonia", "Македония"),
    "Կղզիներ": ("Islands", "Острова"), "Իոնիա": ("Ionia", "Иония"),
}
LAKES = {"Վան": ("Van", "Van", "Ван"), "Սևան": ("Sevan", "Sevan", "Севан"), "Ուրմիա": ("Urmia", "Urmia", "Урмия")}

def num(v): return f"{v:g}"
def cs(s): return '"' + s.replace('"', '\\"') + '"'

maps = [M.build(s) for s in (M.ARMENIA, M.TIGRAN, M.GREECE)]
for m in maps:
    for i, l in enumerate(m["lands"]):
        assert all(i in m["lands"][b]["borders"] for b in l["borders"]), (m["id"], l["name"])

# Engine
rows = []
for m in maps:
    lands = ",\n            ".join(f'({l["region"]}, {num(l["x"])}, {num(l["y"])}, {l["stars"]}, [{", ".join(map(str, l["borders"]))}])' for l in m["lands"])
    rows.append(f'        Map("{m["id"]}", [{", ".join(map(str, m["regionBonus"]))}],\n            {lands}),')
open(f"{REPO}/src/Mingle.Engine/ConquestMaps.cs", "w").write(f'''// Made by a script from the map drawings: a cell for every castle inside the coast, neighbours share a border, rivers
// and mountain ridges close some borders and sea routes join some coasts. Change tools/conquest-maps/maps.py and run export.py, not this file.
namespace Mingle.Engine;

public static partial class ConquestBoard
{{
    // A property, not a field: partial classes give no order to field initializers across files.
    private static ConquestMap[] Drawn =>
    [
{chr(10).join(rows)}
    ];

    private static ConquestMap Map(string id, int[] bonus, params (int Region, double X, double Y, int Stars, int[] Roads)[] lands) =>
        new(id, [.. bonus], [.. lands.Select((l, i) => new ConquestLandInfo(i, l.Region, l.X, l.Y, l.Stars, [.. l.Roads]))]);
}}
''')

# Client art
arts = []
for m in maps:
    v = m["view"]
    ponds = ", ".join(f'new({cs(p["shape"])}, {num(p["x"])}, {num(p["y"])}, "{LAKES[p["name"]][0]}")' for p in m["ponds"])
    marks = ", ".join(f'new({num(k["x"])}, {num(k["y"])}, {num(k["angle"])}, {"true" if k["kind"] == "river" else "false"})' for k in m["marks"])
    sea = ", ".join(f"({a}, {b})" for a, b in m["sea"])
    arts.append(f'''    public static readonly ConquestArt {m["id"].capitalize()} = new(
        "{" ".join(num(x) for x in v)}", {"true" if v[2] > v[3] else "false"}, .85,
        [{", ".join(cs(l["shape"]) for l in m["lands"])}],
        [{", ".join(cs(c) for c in m["coasts"])}],
        {cs(m["rivers"])},
        {cs(m["ridges"])},
        {cs(m["regionBorders"])},
        [{ponds}],
        [{marks}],
        [{sea}],
        {cs("".join(m["seas"]))});''')
open(f"{REPO}/src/Mingle.Client/Services/ConquestArt.cs", "w").write(f'''namespace Mingle.Client.Services;

/// <summary>A lake drawn over the map; <paramref name="Name"/> is its key in the strings (Conquest_Lake_…).</summary>
public sealed record ConquestPond(string Shape, double X, double Y, string Name);

/// <summary>Where a road crosses a river (a bridge) or a mountain ridge (a pass).</summary>
public sealed record ConquestMark(double X, double Y, double Angle, bool Bridge);

/// <summary>
/// How a Conquest map is drawn. <paramref name="Wide"/> maps scroll sideways on a phone; <paramref name="Scale"/> sizes
/// the castles; <paramref name="Sea"/> are the sea routes between castles; with
/// <paramref name="Seas"/> the map lies in the middle of land, with these seas, not in the open sea. All but the world are made by a script from
/// the map drawings, with ConquestMaps.cs in the engine: change tools/conquest-maps/maps.py and run export.py, not this file.
/// </summary>
public sealed record ConquestArt(string ViewBox, bool Wide, double Scale, string[] Lands, string[] Coasts, string Rivers, string Ridges,
    string RegionBorders, ConquestPond[] Ponds, ConquestMark[] Marks, (int A, int B)[] Sea, string Seas = "")
{{
    public static ConquestArt Get(string id) => id switch
    {{
{chr(10).join(f'        "{m["id"]}" => {m["id"].capitalize()},' for m in maps)}
        _ => World,
    }};

    public static readonly ConquestArt World = new("-10 -5 121 162", false, 1, ConquestShapes.Lands, ConquestShapes.Lands,
        ConquestShapes.Rivers, ConquestShapes.Ridges, ConquestShapes.RegionBorders, [], [], []);

{chr(10).join(arts)}
}}
''')

# Names
def esc(t): return t.replace("&", "&amp;").replace("<", "&lt;")
for lang, col in (("", 1), (".hy", 0), (".ru", 2)):
    p = f"{REPO}/src/Mingle.Client/Resources/Strings{lang}.resx"
    s = open(p, encoding="utf-8").read()
    s = re.sub(r'  <data name="(Castle_(armenia|tigran|greece)_\d+|Conquest_Region_(armenia|tigran|greece)_\d+|Conquest_Lake_\w+)" xml:space="preserve"><value>[^<]*</value></data>\n', "", s)
    add = []
    for m in maps:
        for i, l in enumerate(m["lands"]):
            names = (l["name"], *(NAMES.get(l["name"]) or (l["en"], l["ru"])))
            assert all(names), l["name"]
            add.append(f'  <data name="Castle_{m["id"]}_{i}" xml:space="preserve"><value>{esc(names[col])}</value></data>')
        for i, g in enumerate(m["regions"]):
            names = (g["name"], *REGIONS[g["name"]])
            add.append(f'  <data name="Conquest_Region_{m["id"]}_{i}" xml:space="preserve"><value>{esc(names[col])}</value></data>')
    for hy, (key, en, ru) in LAKES.items():
        add.append(f'  <data name="Conquest_Lake_{key}" xml:space="preserve"><value>{esc((hy, en, ru)[col])}</value></data>')
    s = s.replace("</root>", "\n".join(add) + "\n</root>")
    open(p, "w", encoding="utf-8").write(s)
print("exported", [m["id"] for m in maps])
