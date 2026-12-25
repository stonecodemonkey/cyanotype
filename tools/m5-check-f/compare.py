"""The M5 done check (docs/m5-plan.md section 9, "Planner"): the game's export against the designer's blueprint.

The game moves coordinates when it pastes and exports, so the shift is found first: the one that lines up the most
pieces by name, position and direction. Then piece by piece: pieces only the designer has (the game refused or lost
them), pieces only the game has, and for each matched piece every other field that differs (entity numbers aside);
each locomotive's schedule is compared through the match. Prints every difference.
Usage: python compare.py [designer.txt [results.txt]]
"""
import json
import os
import sys
from collections import Counter

sys.path.insert(0, r"C:/My/factorio/mods/_shared")
import blueprint  # noqa: E402

args = sys.argv[1:]
mine_file = args[0] if len(args) > 0 else r"C:/My/factorio/blueprints/TESTS/Stage F check.txt"
results = args[1] if len(args) > 1 else os.path.join(os.environ["APPDATA"], "Factorio", "script-output", "bpd-m5-check-f", "results.txt")


def pos(e, dx=0.0, dy=0.0):
    return (round(e["position"]["x"] + dx, 3), round(e["position"]["y"] + dy, 3))


def key(e, dx=0.0, dy=0.0):
    return (e["name"], pos(e, dx, dy), e.get("direction", 0))


def diff(a, b, path=""):
    out = []
    if isinstance(a, dict) and isinstance(b, dict):
        for k in list(a) + [k for k in b if k not in a]:
            if k not in b:
                out.append(f"{path}/{k}: designer {json.dumps(a[k])}, game has none")
            elif k not in a:
                out.append(f"{path}/{k}: game {json.dumps(b[k])}, designer has none")
            else:
                out += diff(a[k], b[k], f"{path}/{k}")
    elif isinstance(a, list) and isinstance(b, list):
        if len(a) != len(b):
            out.append(f"{path}: designer has {len(a)} items, game {len(b)}")
        for i, (x, y) in enumerate(zip(a, b)):
            out += diff(x, y, f"{path}[{i}]")
    elif a != b:
        out.append(f"{path}: designer {json.dumps(a)}, game {json.dumps(b)}")
    return out


game = None
for line in open(results, encoding="utf-8"):
    parts = line.rstrip("\n").split(" ", 2)
    if parts[0] == "BP" and len(parts) == 3:
        game = blueprint.decode(parts[2])["blueprint"]
    elif parts[0] in ("ERR", "BUILT", "LEFT"):
        print(line.rstrip())
if game is None:
    sys.exit("No export from the game.")

mine = blueprint.decode(open(mine_file).read().strip())["blueprint"]
ours, theirs = mine.get("entities", []), game.get("entities", [])
print(f"designer {len(ours)} pieces, game {len(theirs)}: " + ", ".join(f"{n} {c}" for n, c in sorted(Counter(e["name"] for e in ours).items())))

# The shift: the one lining up the most pieces.
theirs_keys = Counter(key(e) for e in theirs)
best, shift = -1, (0.0, 0.0)
anchor = next((e for e in ours if "rail" in e["name"]), ours[0])
for t in theirs:
    if t["name"] != anchor["name"]:
        continue
    dx, dy = t["position"]["x"] - anchor["position"]["x"], t["position"]["y"] - anchor["position"]["y"]
    n = sum(1 for e in ours if theirs_keys[key(e, dx, dy)] > 0)
    if n > best:
        best, shift = n, (dx, dy)
dx, dy = shift
print(f"shift {dx:+g},{dy:+g}: {best} of {len(ours)} pieces line up")

by_key = {}
for t in theirs:
    by_key.setdefault(key(t), []).append(t)
pairs, only_mine = [], []
for e in ours:
    found = by_key.get(key(e, dx, dy))
    if found:
        pairs.append((e, found.pop(0)))
    else:
        only_mine.append(e)
only_game = [t for ts in by_key.values() for t in ts]

total = 0
for e in only_mine:
    print(f"  only in the designer: {e['name']} at {pos(e)} dir {e.get('direction', 0)}")
for t in only_game:
    print(f"  only in the game: {t['name']} at {pos(t, -dx, -dy)} dir {t.get('direction', 0)}")
total += len(only_mine) + len(only_game)

IGNORED = {"entity_number", "position"}
for e, t in pairs:
    found = diff({k: v for k, v in e.items() if k not in IGNORED}, {k: v for k, v in t.items() if k not in IGNORED})
    for d in found:
        print(f"  {e['name']} at {pos(e)}: {d}")
    total += len(found)


def schedules(bp):
    out = {}
    for entry in bp.get("schedules", []):
        for n in entry.get("locomotives", []):
            out[n] = entry.get("schedule")
    return out


ours_s, theirs_s = schedules(mine), schedules(game)
for e, t in pairs:
    if e["name"] != "locomotive":
        continue
    a, b = ours_s.get(e["entity_number"]), theirs_s.get(t["entity_number"])
    found = diff(a, b) if a is not None and b is not None else ([] if a == b else [f"designer {a is not None}, game {b is not None} (has a schedule)"])
    print(f"locomotive at {pos(e)}: schedule " + ("same" if not found else f"{len(found)} differences"))
    for d in found:
        print("   ", d)
    total += len(found)
print("All the same." if total == 0 else f"{total} differences.")
