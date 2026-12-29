"""Judges the done check (see run.ps1): did everything join what the save had, and does the game's own export of the
built things match the designer's blueprint? Prints counts; names only for what is wrong."""
import base64, json, sys, zlib

work = sys.argv[1]
r = json.load(open(work + "/results.json", encoding="utf8"))
decode = lambda s: json.loads(zlib.decompress(base64.b64decode(s[1:])))["blueprint"]
mine, game = decode(open(work + "/blueprint.txt").read()), decode(r["exported"])
bad = []
def check(ok, what):
    if not ok: bad.append(what)

print("errors:", r["errors"] or "none", "| import:", r["import"], "| not built:", r["not_built"])
b, a = r["before"], r["after"]
D = lambda x: x if isinstance(x, dict) else {}  # Lua writes an empty table as {} or []

def count(bp, name): return [e for e in bp["entities"] if e["name"] == name]
stops = [e["station"] for e in count(mine, "train-stop")]
for s in stops: check(D(a["stops"]).get(s, 0) == D(b["stops"]).get(s, 0) + 1 and s in D(b["stops"]), "stop " + s)
print("stations that joined a name in the save:", len(stops))

groups = [s["schedule"]["group"] for s in mine["schedules"] if "group" in s["schedule"]]
for g in groups:
    was, now = D(b["groups"]).get(g), D(a["groups"]).get(g)
    check(was and now and now["trains"] == was["trains"] + 1, "train group count " + g)
    check(was and now and list(now["here"])[0] in list(was["there"]), "train group schedule " + g)
    check(was and now and sorted(was["there"]) == sorted(now["there"]), "the save's trains changed: " + g)
print("train groups joined:", len(groups))

ints = [s["schedule"]["interrupts"][0]["name"] for s in mine["schedules"] if "group" not in s["schedule"]]
for i in ints:
    was, now = D(b["interrupts"]).get(i), D(a["interrupts"]).get(i)
    check(was and now and all(x in list(was["there"]) for x in now["here"]), "interrupt " + i)
    check(was and now and sorted(was["there"]) == sorted(now["there"]), "the save's interrupt changed: " + i)
print("interrupts shared:", len(ints))

def sections(e): return (e.get("request_filters") or e.get("control_behavior", {}).get("sections") or {}).get("sections", [])
uses = {}
for e in mine["entities"]:
    for s in sections(e): uses[(e["name"] == "roboport", s["group"])] = uses.get((e["name"] == "roboport", s["group"]), 0) + 1
for (robo, g), n in uses.items():
    key = "roboport" if robo else "logistic"
    was, now = D(b[key]).get(g), D(a[key]).get(g)
    check(was and now and now["members"] == was["members"] + n, "logistic group members " + g)
    check(was and now and now["filters"] == was["filters"], "the save's logistic group changed: " + g)
print("logistic groups joined:", len(uses))

# ---- The designer's JSON against the game's own export ----
def by(bp, name): return {(sections(e) or [{}])[0].get("group"): sections(e) for e in count(bp, name)}
def numbered(secs):
    out = json.loads(json.dumps(secs))
    for s in out:
        for n, f in enumerate(sorted(s.get("filters", []), key=lambda f: f["index"]), 1): f["index"] = n
    return out
for name in ("requester-chest", "roboport", "constant-combinator"):
    m, g = by(mine, name), by(game, name)
    diff = [k for k in m if json.dumps(m[k]) != json.dumps(g.get(k))]
    # The export leaves empty slots out, so gaps close up (docs/world-export.md §5): with both numbered from 1 in slot
    # order nothing else may differ.
    closed = [k for k in diff if g.get(k) and json.dumps(m[k]) == json.dumps(numbered(g[k]))]
    diff = [k for k in diff if k not in closed]
    print(f"{name}: {len(m)} sections, {len(closed)} the same but for closed gaps, {len(diff)} differ from the game's export")
    for k in diff[:3]:
        for x, y in zip(m[k][0].get("filters", []), (g.get(k) or [{}])[0].get("filters", [])):
            if x != y: print("   designer", x, "\n   game    ", y); break
        else: print("   designer", len(m[k][0].get("filters", [])), "filters, game", len((g.get(k) or [{}])[0].get("filters", [])))
    bad += [f"{name} JSON {k}" for k in diff]
def plans(bp): return sorted(json.dumps(s["schedule"], ensure_ascii=False) for s in bp.get("schedules", []))
m, g = plans(mine), plans(game)
print("schedules:", len(m), "in the designer's,", len(g), "in the game's,", len(set(m) ^ set(g)), "unmatched")
for x in sorted(set(m) ^ set(g))[:4]: print("   ", "designer" if x in m else "game    ", x[:600])
bad += ["schedule JSON"] if m != g else []
print("RESULT:", "0 differences" if not bad and not r["errors"] and not r["not_built"] else f"{len(bad)} problems: {bad[:12]}")
