import json, sys
m = json.load(open(f"out/{sys.argv[1]}.json"))
L = m["lands"]; n = len(L)
print("land", "region", "stars", "neighbours")
for i, l in enumerate(L): print(f"  {l['name']:<14} r{l['region']} ★{l['stars']} deg{len(l['borders'])} -> {', '.join(L[b]['name'] for b in l['borders'])}")
for r, reg in enumerate(m["regions"]):
    mem = [i for i in range(n) if L[i]["region"] == r]
    entries = sorted({(i, b) for i in mem for b in L[i]["borders"] if L[b]["region"] != r})
    fronts = {i for i, _ in entries}
    stars = sum(L[i]["stars"] for i in mem)
    print(f"{reg['name']:<10} +{reg['bonus']} lands {len(mem)} entries {len(entries)} front-lands {len(fronts)} stars {stars}")
print("total stars", sum(l["stars"] for l in L))
