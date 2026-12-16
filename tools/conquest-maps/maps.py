"""Conquest maps: Voronoi lands inside hand-drawn coasts, with lakes, sea routes, rivers and ridges.
python3 maps.py -> out/<id>.json and out/preview.html"""
import json, math, random, os

def chaikin(poly, n=2):
    for _ in range(n):
        out = []
        for i in range(len(poly)):
            a, b = poly[i], poly[(i + 1) % len(poly)]
            out += [(a[0] * .75 + b[0] * .25, a[1] * .75 + b[1] * .25), (a[0] * .25 + b[0] * .75, a[1] * .25 + b[1] * .75)]
        poly = out
    return poly

def roughen(poly, seed, amp):
    rnd = random.Random(seed)
    out = []
    for i, p in enumerate(poly):
        a, b = poly[i - 1], poly[(i + 1) % len(poly)]
        dx, dy = b[0] - a[0], b[1] - a[1]; L = math.hypot(dx, dy) or 1
        o = rnd.uniform(-amp, amp)
        out.append((p[0] - dy / L * o, p[1] + dx / L * o))
    return out

def clip(poly, px, py, nx, ny):
    out = []
    side = lambda p: (p[0] - px) * nx + (p[1] - py) * ny
    for i in range(len(poly)):
        a, b = poly[i], poly[(i + 1) % len(poly)]
        sa, sb = side(a), side(b)
        if sa <= 0: out.append(a)
        if (sa < 0) != (sb < 0) and sa != sb:
            t = sa / (sa - sb); out.append((a[0] + t * (b[0] - a[0]), a[1] + t * (b[1] - a[1])))
    return out

key = lambda p: (round(p[0], 2), round(p[1], 2))

def wig(a, b):
    ka, kb = sorted([a, b]); rnd = random.Random(str((ka, kb)))
    L = math.dist(ka, kb); n = max(1, int(L / 4))
    if L < .01: return []
    nx, ny = -(kb[1] - ka[1]) / L, (kb[0] - ka[0]) / L
    pts = []
    for s in range(1, n + 1):
        t = s / (n + 1); off = rnd.uniform(-1, 1) * min(1.4, L / 7)
        pts.append((ka[0] + (kb[0] - ka[0]) * t + nx * off, ka[1] + (kb[1] - ka[1]) * t + ny * off))
    return pts if (a, b) == (ka, kb) else pts[::-1]

def path(pts, close=True):
    return "M" + "L".join(f"{p[0]:.1f} {p[1]:.1f}" for p in pts) + ("Z" if close else "")

def build(spec):
    if "proj" in spec: PROJ[:] = spec["proj"]
    masses = [roughen(chaikin(m, 3), spec["id"] + str(i), .5) for i, m in enumerate(spec["masses"])]
    sites = spec["lands"] + [dict(name=w[3], x=w[0], y=w[1], mass=w[2], water=True, kind=(w[4] if len(w) > 4 else "lake")) for w in spec.get("lakes", [])]
    own = list(range(len(sites)))  # which land a cell is part of: a land with "also" points has several, for a truer shape
    for i, l in enumerate(spec["lands"]):
        for x, y in l.get("also", []): sites.append(dict(x=x, y=y, mass=l["mass"])); own.append(i)
    cells = []
    for i, s in enumerate(sites):
        poly = masses[s["mass"]][:]
        for j, t in enumerate(sites):
            if i != j and t["mass"] == s["mass"]:
                poly = clip(poly, (s["x"] + t["x"]) / 2, (s["y"] + t["y"]) / 2, t["x"] - s["x"], t["y"] - s["y"])
        cells.append(poly)
    corners = []  # the same corner reached from two cells can round apart: both take the first one
    for c in cells:
        for k, p in enumerate(c):
            p = key(p); near = next((q for q in corners if math.dist(p, q) < .04), None)
            if near is None: corners.append(p)
            c[k] = near or p
    edges = {}
    for i, c in enumerate(cells):
        for k in range(len(c)):
            a, b = key(c[k]), key(c[(k + 1) % len(c)])
            if math.dist(a, b) < .05: continue
            edges.setdefault(frozenset([a, b]), []).append(own[i])
    edges = {e: o for e, o in edges.items() if len(o) < 2 or o[0] != o[1]}
    n = len(spec["lands"])
    shared = {}
    for e, o in edges.items():
        if len(o) == 2 and o[0] < n and o[1] < n:
            a, b = tuple(e); shared.setdefault(tuple(sorted(o)), 0)
            shared[tuple(sorted(o))] += math.dist(a, b)
    adj = {i: set() for i in range(n)}
    for (i, j), L in shared.items():
        if L > 2.0: adj[i].add(j); adj[j].add(i)
    idx = {l["name"]: i for i, l in enumerate(spec["lands"])}
    def border(i, j):
        segs = [tuple(sorted(tuple(e))) for e, o in edges.items() if len(o) == 2 and set(o) == {i, j}]
        return [[a] + wig(a, b) + [b] for a, b in segs]
    rivers_l = list(spec.get("rivers", [])); ridges_l = list(spec.get("ridges", [])); bridges = []
    for ga, gb, kind, opens, *nomark in spec.get("walls", []):
        opens = {frozenset(p) for p in opens}
        for i in range(n):
            for j in adj[i]:
                li, lj = spec["lands"][i], spec["lands"][j]
                if i < j and {li.get("g"), lj.get("g")} == {ga, gb}:
                    pair = (li["name"], lj["name"])
                    if frozenset(pair) in opens:
                        if not nomark: bridges.append((i, j, kind))
                    else: (rivers_l if kind == "river" else ridges_l).append(pair)
    river = ""; peaks = ""
    def in_pond(x, y):  # no peaks out in a lake
        for p in spec.get("ponds", []):
            cx, cy = geo(p[0], p[1])
            if len(p) > 5: p = (p[0], p[1], 11, 7)
            if ((x - cx) / (p[2] + 3)) ** 2 + ((y - cy) / (p[3] + 3)) ** 2 < 1: return True
        return False
    wall_pairs = {frozenset(p) for p in rivers_l + ridges_l}
    for ga, gb, kind, opens, *nm in spec.get("walls", []):
        opens = {frozenset(p) for p in opens}
        for e, o in edges.items():
            if len(o) == 2 and o[0] < n and o[1] < n:
                li, lj = spec["lands"][o[0]], spec["lands"][o[1]]
                if {li.get("g"), lj.get("g")} == {ga, gb} and frozenset((li["name"], lj["name"])) not in wall_pairs:
                    p, q = sorted(tuple(e))
                    if kind == "river": river += path([p] + wig(p, q) + [q], False)
    for a, b in rivers_l:
        i, j = idx[a], idx[b]; assert j in adj[i], (spec["id"], a, b)
        for pts in border(i, j): river += path(pts, False)
        adj[i].discard(j); adj[j].discard(i)
    for a, b in ridges_l:
        i, j = idx[a], idx[b]; assert j in adj[i], (spec["id"], a, b)
        for pts in border(i, j):
            acc = 2.1
            for p, q in zip(pts, pts[1:]):
                L = math.dist(p, q); t = acc
                while t < L:
                    x = p[0] + (q[0] - p[0]) * t / L; y = p[1] + (q[1] - p[1]) * t / L
                    if in_pond(x, y): t += 4.2; continue
                    peaks += f"M{x-2.6:.1f} {y+1.5:.1f}L{x-.4:.1f} {y-2.9:.1f}L{x+.5:.1f} {y-1.6:.1f}L{x+1.1:.1f} {y-2.3:.1f}L{x+2.6:.1f} {y+1.5:.1f}Z"
                    t += 4.2
                acc = t - L
        adj[i].discard(j); adj[j].discard(i)
    marks = []
    for i, j, kind in bridges:
        segs = border(i, j)
        pts = [p for sg in segs for p in sg]
        mx = sum(p[0] for p in pts) / len(pts); my = sum(p[1] for p in pts) / len(pts)
        a, b = spec["lands"][i], spec["lands"][j]
        marks.append(dict(x=round(mx, 1), y=round(my, 1), kind=kind, angle=round(math.degrees(math.atan2(b["y"] - a["y"], b["x"] - a["x"])), 1)))
    sea = []
    for a, b in spec.get("sea", []):
        i, j = idx[a], idx[b]; adj[i].add(j); adj[j].add(i); sea.append((i, j))
    # everyone must be reachable
    seen, todo = {0}, [0]
    while todo:
        for r in adj[todo.pop()]:
            if r not in seen: seen.add(r); todo.append(r)
    if len(seen) != n: print("UNREACHABLE", spec["id"], [spec["lands"][i]["name"] for i in range(n) if i not in seen])
    for r, reg in enumerate(spec.get("regions", [])):
        mem = [i for i in range(n) if spec["lands"][i]["region"] == r]
        entries = sum(1 for i in mem for b in adj[i] if spec["lands"][b]["region"] != r)
        reg["bonus"] = max(1, int((len(mem) + entries) / 4 + .5))  # bigger and more open regions pay more; spec["regionBonus"][r] = reg["bonus"]
    for r in range(len(spec.get("regions", []))):
        members = [i for i in range(n) if spec["lands"][i]["region"] == r]
        seen, todo = {members[0]}, [members[0]]
        while todo:
            for q in adj[todo.pop()]:
                if q in members and q not in seen: seen.add(q); todo.append(q)
        if len(seen) != len(members): print("REGION IN PIECES", spec["id"], spec["regions"][r]["name"])
    def cellpath(i):  # the outline of all cells of one land
        todo = []
        for c, o in zip(cells, own):
            for k in range(len(c) if o == i else 0):
                a, b = key(c[k]), key(c[(k + 1) % len(c)])
                if math.dist(a, b) >= .05 and frozenset([a, b]) in edges: todo.append((a, b))
        loops = ""
        while todo:
            pts = []; a, b = todo.pop(0); start = a
            while True:
                pts.append(a); pts.extend(wig(a, b))
                if not todo or math.dist(b, start) < .06: break
                k = min(range(len(todo)), key=lambda t: math.dist(todo[t][0], b))
                if math.dist(todo[k][0], b) > .2: break
                a, b = todo.pop(k)
            if len(pts) > 2: loops += path(pts)
        return loops
    rb = ""
    for e, o in edges.items():
        if len(o) == 2 and o[0] < n and o[1] < n and spec["lands"][o[0]]["region"] != spec["lands"][o[1]]["region"]:
            a, b = sorted(tuple(e)); rb += path([a] + wig(a, b) + [b], False)
    return dict(id=spec["id"], view=spec["view"], regionBonus=[r["bonus"] for r in spec.get("regions", [])],
                lands=[dict({k: v for k, v in l.items() if k != 'also'}, borders=sorted(adj[i]), shape=cellpath(i)) for i, l in enumerate(spec["lands"])],
                lakes=[dict(name=sites[i]["name"], kind=sites[i]["kind"], x=sites[i]["x"], y=sites[i]["y"], shape=cellpath(i)) for i in range(n, n + len(spec.get("lakes", [])))],
                coasts=[path(m) for m in masses], regionBorders=rb, rivers=river, ridges=peaks,
                sea=[[i, j] for i, j in sea], marks=marks,
                ponds=[pond(p) for p in spec.get("ponds", [])], seas=[path(chaikin([geo(*q) for q in c], 3)) for c in spec.get("seas", [])], regions=spec.get("regions", []))

def pond(p):  # an oval (lon, lat, rx, ry, name), or with a sixth item its real shore, drawn bigger by rx and ry
    x, y = geo(p[0], p[1])
    if len(p) > 5: shore = [(x + (q[0] - x) * p[2], y + (q[1] - y) * p[3]) for q in (geo(*c) for c in p[5])]
    else: shore = [(x + p[2] * math.cos(a / 8 * math.pi), y + p[3] * math.sin(a / 8 * math.pi)) for a in range(16)]
    return dict(name=p[4], x=x, y=y, shape=path(roughen(chaikin(shore, 2), p[4], .35 if len(p) < 6 else .15)))

def L(name, x, y, region, stars, mass=0, en="", ru=""):
    return dict(name=name, en=en, ru=ru, x=x, y=y, region=region, stars=stars, mass=mass)

PROJ = [38, 41.7, 11, 14.3]
def proj(*p): PROJ[:] = p; return list(p)
def geo(lon, lat): return (round((lon - PROJ[0]) * PROJ[2], 1), round((PROJ[1] - lat) * PROJ[3], 1))
def isle(lon, lat, rx, ry):
    x, y = geo(lon, lat); return [(round(x + rx * math.cos(a / 6 * math.pi), 1), round(y + ry * math.sin(a / 6 * math.pi), 1)) for a in range(12)]
def G(name, lon, lat, region, stars, g, en="", ru="", mass=0, also=()):
    x, y = geo(lon, lat); return dict(L(name, x, y, region, stars, mass, en=en, ru=ru), g=g, also=[geo(*p) for p in also])
def R(name, bonus, lon, lat):
    x, y = geo(lon, lat); return dict(name=name, bonus=bonus, x=x, y=y)

# Greater Armenia as the atlases draw it (lon, lat): the long arm down the Kura to the Caspian, the notch where Atropatene
# comes up to the Araks, the Euphrates in the west. Araks fords and Taurus passes are the only ways between the three belts.
ARMENIA = dict(proj=proj(38, 41.9, 14, 18.4), id="armenia", view=[-5, -8, 172, 108], regionBonus=[0] * 5,
    masses=[[geo(*p) for p in [
        (38.35,38.75),(38.5,39.3),(38.85,39.75),(39.3,40.2),(39.95,40.3),(40.5,40.6),(40.95,40.95),(41.35,41.05),(41.8,41.4),(42.4,41.4),(42.9,41.65),(43.6,41.75),
        (44.2,41.85),(44.8,41.7),(45.2,41.4),(45.8,41.2),(46.4,41.1),(46.9,40.8),(47.4,40.6),(47.9,40.3),(48.5,40.15),(49.0,40.0),(49.35,39.6),(49.25,39.2),(49.0,38.85),
        (48.8,38.45),(48.45,38.5),(48.1,38.9),(47.6,39.15),(47.1,38.95),(46.6,38.8),(46.1,38.75),(45.7,38.5),(45.5,38.1),(45.5,37.6),(45.35,37.1),(44.9,36.85),(44.4,36.95),(43.8,36.9),
        (43.2,37.1),(42.6,37.2),(42.1,37.45),(41.4,37.5),(40.7,37.6),(40.1,37.85),(39.5,38.0),(38.9,38.1),(38.45,38.3)]]],
    lands=[G("Տայք",41.75,40.75,0,1,"N",en="Tayk",ru="Тайк",also=[(41.2,40.75),(42.1,41.1)]),
           G("Գուգարք",43.9,41.25,0,1,"N",en="Gugark",ru="Гугарк",also=[(43.1,41.25),(44.6,41.3)]),
           G("Ուտիք",46.35,40.65,0,1,"N",en="Utik",ru="Утик",also=[(45.4,41.05),(46.8,40.5),(47.3,40.25)]),
           G("Այրարատ",43.6,40.15,1,3,"N",en="Ayrarat",ru="Айрарат",also=[(42.7,40.2),(43.0,40.55),(44.4,40.45),(44.5,39.95)]),
           G("Տուրուբերան",41.75,39.1,1,1,"M",en="Turuberan",ru="Туруберан",also=[(42.4,39.3),(41.1,39.1),(43.0,39.35)]),
           G("Վասպուրական",44.35,38.95,1,1,"M",en="Vaspurakan",ru="Васпуракан",also=[(43.9,38.5),(45.1,38.75),(43.6,39.1)]),
           G("Արցախ",47.0,39.85,2,1,"N",en="Artsakh",ru="Арцах",also=[(46.3,40.05),(47.2,39.55)]),
           G("Սյունիք",45.95,39.5,2,2,"N",en="Syunik",ru="Сюник",also=[(45.3,40.1),(46.2,39.15)]),
           G("Փայտակարան",48.35,39.45,2,1,"N",en="Paytakaran",ru="Пайтакаран",also=[(48.7,38.9)]),
           G("Բարձր Հայք",40.45,40.05,3,1,"N",en="High Armenia",ru="Высокая Армения",also=[(39.5,39.8),(41.1,40.0)]),
           G("Ծոփք",39.35,38.75,3,1,"M",en="Tsopk",ru="Цопк",also=[(40.1,39.0),(39.0,39.2)]),
           G("Աղձնիք",41.1,38.1,4,1,"S",en="Aghdznik",ru="Агдзник",also=[(40.5,38.1),(41.6,38.1)]),
           G("Մոկք",42.45,37.85,4,1,"S",en="Mokk",ru="Мокк"),
           G("Կորճայք",43.4,37.45,4,1,"S",en="Korchayk",ru="Корчайк",also=[(43.0,37.3)]),
           G("Պարսկահայք",44.6,37.8,4,1,"S",en="Persarmenia",ru="Персармения",also=[(44.9,37.8),(44.8,37.2)])],
    ponds=[(42.95,38.62,1.3,1.3,"Վան",[(42.3,38.5),(42.42,38.72),(42.65,38.7),(42.85,38.82),(43.1,38.92),(43.4,39.02),(43.55,38.98),(43.35,38.82),(43.38,38.6),(43.28,38.4),(43.0,38.32),(42.7,38.36),(42.45,38.4)]),
           (45.25,40.38,1.9,1.6,"Սևան",[(44.95,40.58),(45.08,40.62),(45.25,40.45),(45.45,40.33),(45.65,40.15),(45.5,40.08),(45.25,40.2),(45.1,40.38)]),
           (45.55,37.65,1.6,1.15,"Ուրմիա",[(45.1,38.2),(45.35,38.25),(45.5,37.95),(45.75,37.75),(45.85,37.35),(45.7,37.1),(45.4,37.2),(45.3,37.5),(45.15,37.8)])],
    seas=[[(10,60),(43,60),(43,43),(41.7,42.0),(41.5,41.55),(40.9,41.2),(40.2,41.0),(39.6,41.1),(38.8,41.0),(38.2,41.1),(36,41.3),(10,41.3)],
          [(47.5,60),(48.5,43),(49.5,41.0),(49.9,40.5),(49.5,40.2),(49.0,39.9),(48.9,39.2),(48.7,38.7),(48.75,38.2),(49.0,37.6),(49.6,37.3),(52,36.8),(80,36.8),(80,60)]],
    walls=[("N","M","river",[("Այրարատ","Տուրուբերան"),("Սյունիք","Վասպուրական"),("Բարձր Հայք","Ծոփք")]),
           ("M","S","ridge",[("Ծոփք","Աղձնիք"),("Վասպուրական","Պարսկահայք")])],
    regions=[dict(name=n, bonus=0) for n in ("Հյուսիս", "Կենտրոն", "Արևելք", "Արևմուտք", "Հարավ")])


def T(name, x, y, region, stars, g, mass=0):  # g = group for walls
    return dict(L(name, x, y, region, stars, mass), g=g)

# Tigran the Great, about 70 BC: from the Caspian to the Mediterranean. Drawn loosely, north at the top.
TIGRAN = dict(proj=[0, 0, 1, -1], id="tigran", view=[-20, -8, 148, 152], regionBonus=[0] * 6,
    masses=[[(-8,20),(10,8),(30,2),(60,-2),(90,2),(112,10),(120,24),(118,40),(122,60),(116,84),(104,100),(92,116),(70,124),(46,124),(30,130),(12,138),(-2,138),(-6,124),(-10,108),(-6,96),(-14,84),(-12,70),(-16,58),(-12,40)]],
    lands=[T("Արտաշատ",62,26,0,2,"N"), T("Տայք",30,14,0,1,"N"), T("Գուգարք",60,8,0,1,"N"), T("Ուտիք",90,14,0,1,"N"), T("Վասպուրական",82,42,0,1,"N"),
           T("Տիգրանակերտ",42,58,1,3,"S"), T("Ծոփք",28,38,1,1,"S"), T("Կորդուք",68,68,1,1,"S"),
           T("Ատրպատական",104,52,2,1,"E"), T("Կասպք",108,28,2,1,"E"), T("Ադիաբենե",94,82,2,1,"E"),
           T("Ուռհա",38,86,3,1,"M"), T("Մծբին",64,90,3,2,"M"), T("Դուրա",78,110,3,1,"M"),
           T("Անտիոք",4,96,4,2,"W"), T("Հալեպ",22,104,4,1,"W"), T("Պալմիրա",50,114,4,1,"W"), T("Դամասկոս",24,126,4,1,"W"), T("Տյուրոս",4,128,4,1,"W"),
           T("Մաժակ",4,30,5,1,"W"), T("Տարսոն",-6,72,5,1,"W"), T("Մելիտենե",10,52,5,1,"W"), T("Կոմմագենե",18,78,5,1,"W")],
    ponds=[(58,44,8,4.5,"Վան"),(78,22,3.5,3,"Սևան"),(88,64,3.5,6,"Ուրմիա")],
    walls=[("N","S","ridge",[("Տայք","Ծոփք"),("Վասպուրական","Կորդուք")]), ("W","M","river",[("Կոմմագենե","Ուռհա"),("Պալմիրա","Դուրա")]), ("W","S","river",[("Մելիտենե","Ծոփք")])], sea=[],
    regions=[dict(name=n, bonus=0) for n in ("Հայաստան", "Աղձնիք", "Ատրպատական", "Միջագետք", "Ասորիք", "Կիլիկիա")])

# Greece, 431 BC: Athens rules the sea, Sparta the land. Drawn loosely so every castle has room.
def _el(x, y, rx, ry): return [(round(x + rx * math.cos(a / 6 * math.pi), 1), round(y + ry * math.sin(a / 6 * math.pi), 1)) for a in range(12)]
GREECE = dict(id="greece", view=[-16, -4, 142, 146], regionBonus=[0] * 5,
    masses=[[(10,30),(18,12),(30,4),(48,2),(66,4),(68,10),(62,18),(60,30),(52,36),(44,32),(40,36),(42,40),(52,42),(58,48),(68,56),(70,62),(64,68),(56,66),(48,62),(40,60),(30,62),(22,62),(12,62),(6,54),(8,44)],
            [(14,72),(26,66),(40,66),(54,68),(58,74),(52,84),(56,94),(50,108),(44,114),(38,106),(32,116),(26,108),(20,106),(12,96),(12,84)],
            [(56,34),(64,36),(76,46),(80,54),(76,57),(66,50),(58,42)],
            [(48,122),(70,118),(96,120),(98,126),(72,131),(50,128)],
            [(106,30),(124,28),(126,90),(108,92),(104,76),(108,62),(104,48)],
            _el(-2,28,4.5,7), _el(62,104,5.5,4.5), _el(82,92,5.5,5.5), _el(90,20,6.5,5), _el(92,46,5,6), _el(97,72,5.5,4)],
    lands=[T("Սպարտա",36,102,0,2,"P",1), T("Արգոս",44,86,0,1,"P",1), T("Կորնթոս",44,72,0,1,"P",1), T("Էլիդա",22,78,0,1,"P",1), T("Մեսենիա",19,93,0,1,"P",1),
           T("Աթենք",61,61,1,2,"H"), T("Թեբե",46,50,1,1,"H"), T("Դելփի",31,54,1,1,"H"), T("Ակառնանիա",10,47,1,1,"H"), T("Եվբեա",68,47,1,1,"I",2), T("Կորկյուրա",-2,28,1,1,"I",5),
           T("Թեսալիա",28,34,2,1,"T"), T("Պելլա",30,14,2,1,"T"), T("Ամփիպոլիս",54,10,2,1,"T"), T("Պոտիդեա",52,26,2,1,"T"),
           T("Մելոս",62,104,3,1,"I",6), T("Նաքսոս",82,92,3,1,"I",7), T("Կրետե",72,124,3,1,"I",3),
           T("Լեսբոս",90,20,4,1,"I",8), T("Քիոս",92,46,4,1,"I",9), T("Սամոս",97,72,4,1,"I",10), T("Եփեսոս",116,52,4,1,"I",4), T("Միլետ",116,78,4,1,"I",4)],
    walls=[("T","H","ridge",[("Թեսալիա","Դելփի")])],
    sea=[("Կորնթոս","Աթենք"),("Էլիդա","Ակառնանիա"),("Կորկյուրա","Ակառնանիա"),("Եվբեա","Աթենք"),("Եվբեա","Թեբե"),("Եվբեա","Թեսալիա"),
         ("Աթենք","Նաքսոս"),("Սպարտա","Մելոս"),("Մելոս","Նաքսոս"),("Մելոս","Կրետե"),("Նաքսոս","Կրետե"),("Նաքսոս","Սամոս"),
         ("Եվբեա","Քիոս"),("Քիոս","Լեսբոս"),("Քիոս","Եփեսոս"),("Սամոս","Եփեսոս"),("Սամոս","Միլետ"),("Լեսբոս","Եփեսոս"),("Լեսբոս","Ամփիպոլիս")],
    regions=[dict(name=n, bonus=0) for n in ("Պելոպոննես", "Հելլադա", "Մակեդոնիա", "Կղզիներ", "Իոնիա")])


# A great river splits the valley: two bridges, the long way round through the highlands, or the islands of the mouth.
VALLEY = dict(id="valley", view=[-2, -2, 104, 154], regionBonus=[2, 3, 3, 2],
    masses=[[(6,8),(30,3),(70,3),(94,8),(97,40),(95,80),(97,118),(90,128),(60,125),(40,127),(10,128),(3,110),(5,70),(3,30)],
            [(8,135),(30,132),(34,143),(14,147)], [(40,134),(62,134),(63,146),(41,147)], [(68,134),(91,133),(93,145),(70,147)]],
    lands=[T("Ձյունասար",18,15,0,1,"N"), T("Ակունք",50,13,0,3,"N"), T("Արծվաքար",82,16,0,1,"N"),
           T("Ծիրանավան",24,35,1,1,"W"), T("Կաղնուտ",12,55,1,1,"W"), T("Վերին կամուրջ",37,58,1,2,"W"), T("Ցորենաշեն",16,79,1,1,"W"), T("Ստորին կամուրջ",36,93,1,2,"W"), T("Եղեգնուտ",14,107,1,1,"W"), T("Ձկնորս",34,117,1,1,"W"),
           T("Խաղողուտ",76,35,2,1,"E"), T("Արևաշեն",88,55,2,1,"E"), T("Կամրջագլուխ",63,62,2,1,"E"), T("Քարավան",86,79,2,1,"E"), T("Գետաբերդ",64,97,2,2,"E"), T("Աղբյուր",86,105,2,1,"E"), T("Ջրաշեն",66,117,2,1,"E"),
           T("Ծովափ",21,140,3,1,"D",1), T("Գետաբերան",51,140,3,2,"D",2), T("Ճահճուտ",80,140,3,1,"D",3)],
    walls=[("W","E","river",[("Վերին կամուրջ","Կամրջագլուխ"),("Ստորին կամուրջ","Գետաբերդ")])],
    sea=[("Ձկնորս","Ծովափ"),("Ծովափ","Գետաբերան"),("Գետաբերան","Ճահճուտ"),("Ճահճուտ","Ջրաշեն")],
    regions=[dict(name="Լեռնաշխարհ",bonus=2),dict(name="Արևմտյան ափ",bonus=3),dict(name="Արևելյան ափ",bonus=3),dict(name="Գետաբերան",bonus=2)])

# A ring of mountains around one fortress; four gates are the only ways in, each opening to one province.
def _ring(i, r=.8):
    a = math.radians(i); return (round(50 + r * 46 * math.cos(a), 1), round(76 + r * 70 * math.sin(a), 1))
_prov = [("Սառնադուռ", -90, ["Մշուշավան", "Սառնաշեն", "Ձյունավան"]), ("Արևադուռ", 0, ["Արշալույս", "Արևաշեն", "Լուսավան"]),
         ("Այգեդուռ", 90, ["Նռնաշեն", "Այգեվան", "Խաղողուտ"]), ("Ծովադուռ", 180, ["Մարջան", "Ծովաշեն", "Ալեվան"])]
CROWN = dict(id="crown", view=[-2, -2, 104, 156], regionBonus=[2, 2, 2, 2, 3, 2],
    masses=[[_ring(a, 1.0) for a in range(0, 360, 20)]],
    lands=[T(n, *_ring(d + o, .82), p, 1 if o == 0 else 0, "O") for p, (_, d, ns) in enumerate(_prov) for n, o in zip(ns, (-34, 0, 34))]
         + [T(g, *_ring(d, .52), 5, 2, "G") for g, d, _ in _prov] + [T("Թագաբերդ", 50, 76, 4, 3, "C")],
    lakes=[(*_ring(a, .56), 0, "", "mount") for a in (-45, 45, 135, 225)],
    walls=[("O","C","ridge",[]), ("O","G","ridge",[(g, n) for g, _, ns in _prov for n in ns], "nomark")],
    regions=[dict(name="Հյուսիս",bonus=2),dict(name="Արևելք",bonus=2),dict(name="Հարավ",bonus=2),dict(name="Արևմուտք",bonus=2),dict(name="Թագ",bonus=3),dict(name="Դարպասներ",bonus=2)])

TITLES = [("Մեծ Հայք", "15 նահանգ · 2–4 խաղացող. Արաքսն անցնում ես միայն երկու գետանցով, Տավրոսը՝ երկու լեռնանցքով։"),
          ("Տիգրան Մեծ", "23 երկիր · 3–6 խաղացող. Հայոց տերությունը Կասպից ծովից մինչև Միջերկրական։ Տավրոսը փակում է Հայաստանը, Եփրատն անցնում ես միայն կամուրջներով։"),
          ("Պելոպոննեսյան պատերազմ", "23 երկիր · 3–6 խաղացող. Աթենքը ծովում է ուժեղ, Սպարտան՝ ցամաքում։ Պելոպոննես մտնում ես Կորնթոսով կամ ծովով։")]

PAL = ["#E9A23B", "#4CC9F0", "#FF6FB5", "#3DDC97", "#A78BFA", "#FF7A59", "#9AD1D4"]

def svg(m):
    v = m["view"]; out = [f'<svg viewBox="{v[0]} {v[1]} {v[2]} {v[3]}" xmlns="http://www.w3.org/2000/svg">']
    if m["seas"]: out.append(f'<rect x="{v[0]}" y="{v[1]}" width="{v[2]}" height="{v[3]}" fill="#23262f"/><path fill="#1d3f63" d="{"".join(m["seas"])}"/>')
    for c in m["coasts"]: out.append(f'<path class="coast" d="{c}"/>')
    for i, j in m["sea"]:
        a, b = m["lands"][i], m["lands"][j]
        out.append(f'<line class="sea" x1="{a["x"]}" y1="{a["y"]}" x2="{b["x"]}" y2="{b["y"]}"/>')
    for l in m["lands"]: out.append(f'<path class="land" d="{l["shape"]}" fill="{PAL[l["region"]]}"/>')
    for k in m["lakes"]:
        if k.get("kind") == "mount":
            x, y = k["x"], k["y"]
            out.append(f'<path class="rock" d="{k["shape"]}"/>' + "".join(f'<path class="ridge" d="M{x+dx-3.4:.1f} {y+dy+2:.1f}L{x+dx-.5:.1f} {y+dy-3.8:.1f}L{x+dx+.7:.1f} {y+dy-2.1:.1f}L{x+dx+1.5:.1f} {y+dy-3:.1f}L{x+dx+3.4:.1f} {y+dy+2:.1f}Z"/>' for dx, dy in ((-4, 1), (3, -2), (2, 5))))
        else: out.append(f'<path class="lake" d="{k["shape"]}"/><text x="{k["x"]}" y="{k["y"]+1}" class="lakename">{k["name"]}</text>')
    out.append(f'<path class="regions" d="{m["regionBorders"]}"/><path class="river" d="{m["rivers"]}"/><path class="ridge" d="{m["ridges"]}"/>')
    for k in m["ponds"]: out.append(f'<path class="lake" d="{k["shape"]}"/><text x="{k["x"]}" y="{k["y"]+1.4}" class="lakename">{k["name"]}</text>')  # lakes above borders
    for k in m["marks"]:
        if k["kind"] == "river": out.append(f'<g transform="translate({k["x"]} {k["y"]}) rotate({k["angle"]})"><rect x="-3.2" y="-1.6" width="6.4" height="3.2" rx=".6" class="bridge"/><line x1="-3" y1="-1.6" x2="3" y2="-1.6" class="rail"/><line x1="-3" y1="1.6" x2="3" y2="1.6" class="rail"/></g>')
        else: out.append(f'<g transform="translate({k["x"]} {k["y"]}) rotate({k["angle"]})"><rect x="-3.2" y="-1.6" width="6.4" height="3.2" rx=".6" class="stonepass"/><line x1="-3" y1="-1.6" x2="3" y2="-1.6" class="rail"/><line x1="-3" y1="1.6" x2="3" y2="1.6" class="rail"/></g>')
    for l in m["lands"]:
        out.append(f'<g transform="translate({l["x"]} {l["y"]})"><circle r="4.6"/><text y="1.4" class="n">3</text><text y="8.6" class="name">{l["name"]}</text>' + (f'<text y="-6" class="stars">{"★"*l["stars"]}</text>' if l["stars"] else "") + '</g>')
    return "".join(out) + "</svg>"

def legend(m):
    rows = []
    for i, r in enumerate(m["regions"]):
        names = "، ".join(l["name"] for l in m["lands"] if l["region"] == i).replace("،", ",")
        rows.append(f'<li><span class="dot" style="background:{PAL[i]}"></span><b>{r["name"]} +{r["bonus"]}</b> · {names}</li>')
    return f'<ul class="legend">{"".join(rows)}</ul>'

def preview(maps, titles):
    css = """body{margin:0;background:#15161b;color:#eee;font-family:system-ui,sans-serif}h1{font-size:20px;margin:16px}
    .maps{display:flex;flex-wrap:wrap;gap:16px;padding:0 16px 24px}.legend{list-style:none;padding:0;margin:8px 4px;font-size:13px;color:#cfd3da;display:grid;gap:5px}.dot{display:inline-block;width:10px;height:10px;border-radius:50%;margin-right:6px}
    .card{min-width:0;flex:1 1 320px;max-width:420px;background:#1d1f26;border-radius:18px;padding:12px}
    .card h2{font-size:17px;margin:4px 4px 8px}.card p{color:#9aa;font-size:13px;margin:6px 4px}
    .wide{overflow-x:auto;border-radius:14px}.wide svg{width:auto;height:420px;max-width:none}svg{width:100%;display:block;background:radial-gradient(ellipse at 50% 45%,#1d3550,#121f33 70%);border-radius:14px}
    .coast{fill:none;stroke:#7FB3D9;stroke-opacity:.35;stroke-width:3;stroke-linejoin:round}
    .land{fill-opacity:.5;stroke:#0e1626;stroke-width:.5}.rock{fill:#5a4a3a;stroke:#1c1610;stroke-width:.6}.lake{fill:#5FB4F0;stroke:#1c3550;stroke-width:.6}.lakename{font-size:4px;font-weight:700;font-style:italic;text-anchor:middle;fill:#0f2a44}
    .regions{fill:none;stroke:#0b111d;stroke-width:1.2}.river{fill:none;stroke:#5FB4F0;stroke-width:2.2;stroke-linecap:round}
    .ridge{fill:#B39C80;stroke:#1c1610;stroke-width:.5}.sea{stroke:#cfe6ff;stroke-opacity:.6;stroke-width:.7;stroke-dasharray:2 1.6}
    circle{fill:#5B5D66;stroke:#0e1626;stroke-width:.8}.n{font-size:4.6px;font-weight:800;text-anchor:middle;fill:#fff}
    .name{font-size:3.2px;font-weight:700;text-anchor:middle;fill:#fff;paint-order:stroke;stroke:#0e1626;stroke-width:.9px}
    .stars{font-size:3.4px;text-anchor:middle;fill:#FFD23F}
    .bridge{fill:#B8895A;stroke:#2a1b0e;stroke-width:.4}.rail{stroke:#2a1b0e;stroke-width:.5}.stonepass{fill:#C9C2B6;stroke:#2a1b0e;stroke-width:.4}
    .region{font-size:3.6px;font-weight:800;font-style:italic;text-anchor:middle;fill:#FFE9A8;fill-opacity:.85;paint-order:stroke;stroke:#0e1626;stroke-width:1px;letter-spacing:.1px}"""
    cards = "".join(f'<div class="card"><h2>{t}</h2><div class="{"wide" if m["view"][2] > m["view"][3] else ""}">{svg(m)}</div><p>{d}</p>{legend(m)}</div>' for m, (t, d) in zip(maps, titles))
    return f'<!doctype html><html lang="hy"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Նվաճում · նոր քարտեզներ</title><style>{css}</style><body><h1>Նվաճում · նոր քարտեզներ</h1><div class="maps">{cards}</div></body></html>'

if __name__ == "__main__":
    os.makedirs("out", exist_ok=True)
    maps = [build(s) for s in (ARMENIA, TIGRAN, GREECE)]
    for m in maps:
        json.dump(m, open(f"out/{m['id']}.json", "w"), ensure_ascii=False)
        print(m["id"], len(m["lands"]), len(m["marks"]), {l["name"]: [m["lands"][b]["name"] for b in l["borders"]] for l in m["lands"]})
    open("out/preview.html", "w").write(preview(maps, [(t, d) for t, d in TITLES]))
