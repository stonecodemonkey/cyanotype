"""The filters and quality check (docs/quality-filters.md section 7 step 4): the game's results against the designer's.

Blueprint: the game moves coordinates when it pastes and exports, so the shift that lines up the most pieces is found
first; then, for each matched piece, its filter fields (filters, use_filters, filter_mode, filter, inventory) are
compared value for value and key order for key order. Planners: each planner as the game exports it after importing
the designer's string, compared whole, key order included (this settles section 4's deconstruction key order).
Prints every difference, then the READ lines (the filters as the API reads them on the built entities).
Usage: python compare.py [designer.txt [results.txt [planner.txt ...]]]
"""
import json
import os
import sys

sys.path.insert(0, r"C:/My/factorio/mods/_shared")
import blueprint  # noqa: E402

args = sys.argv[1:]
mine_file = args[0] if len(args) > 0 else r"C:/My/factorio/blueprints/TESTS/Filters check.txt"
results = args[1] if len(args) > 1 else os.path.join(os.environ["APPDATA"], "Factorio", "script-output", "bpd-quality-filters-check", "results.txt")
planner_files = args[2:] or [r"C:/My/factorio/blueprints/Planners/Filters check deconstruction.txt",
                             r"C:/My/factorio/blueprints/Planners/Filters check upgrade.txt"]

FIELDS = ["filters", "use_filters", "filter_mode", "filter", "inventory"]


def pos(e, dx=0.0, dy=0.0):
    return (round(e["position"]["x"] + dx, 3), round(e["position"]["y"] + dy, 3))


def key(e, dx=0.0, dy=0.0):
    return (e["name"], pos(e, dx, dy), e.get("direction", 0))


def diff(a, b, path=""):
    """Value differences and key-order differences, both ways."""
    out = []
    if isinstance(a, dict) and isinstance(b, dict):
        shared_a = [k for k in a if k in b]
        shared_b = [k for k in b if k in a]
        if shared_a != shared_b:
            out.append(f"{path}: key order designer {shared_a}, game {shared_b}")
        for k in list(a) + [k for k in b if k not in a]:
            if k not in b:
                out.append(f"{path}/{k}: designer {json.dumps(a[k], ensure_ascii=False)}, game has none")
            elif k not in a:
                out.append(f"{path}/{k}: game {json.dumps(b[k], ensure_ascii=False)}, designer has none")
            else:
                out += diff(a[k], b[k], f"{path}/{k}")
    elif isinstance(a, list) and isinstance(b, list):
        if len(a) != len(b):
            out.append(f"{path}: designer has {len(a)} items, game {len(b)}")
        for i, (x, y) in enumerate(zip(a, b)):
            out += diff(x, y, f"{path}[{i}]")
    elif a != b:
        out.append(f"{path}: designer {json.dumps(a, ensure_ascii=False)}, game {json.dumps(b, ensure_ascii=False)}")
    return out


game, reads, planners = None, [], {}
for line in open(results, encoding="utf-8"):
    parts = line.rstrip("\n").split(" ", 2)
    if parts[0] == "BP" and len(parts) == 3:
        game = blueprint.decode(parts[2])["blueprint"]
    elif parts[0] == "PLANNER" and len(parts) == 3:
        planners[parts[1].replace("_", " ")] = blueprint.decode(parts[2])
    elif parts[0] == "READ":
        reads.append(line.rstrip())
    elif parts[0] in ("ERR", "BUILT", "LEFT"):
        print(line.rstrip())
if game is None:
    sys.exit("No export from the game.")

total = 0
mine = blueprint.decode(open(mine_file, encoding="utf-8").read().strip())["blueprint"]
ours, theirs = mine.get("entities", []), game.get("entities", [])
theirs_keys = {key(t) for t in theirs}
best, shift = -1, (0.0, 0.0)
for anchor in ours[:1]:
    for t in theirs:
        if t["name"] != anchor["name"]:
            continue
        dx, dy = t["position"]["x"] - anchor["position"]["x"], t["position"]["y"] - anchor["position"]["y"]
        n = sum(1 for e in ours if key(e, dx, dy) in theirs_keys)
        if n > best:
            best, shift = n, (dx, dy)
dx, dy = shift
print(f"blueprint: designer {len(ours)} pieces, game {len(theirs)}; shift {dx:+g},{dy:+g}: {best} line up")
by_key = {key(t): t for t in theirs}
for e in ours:
    t = by_key.get(key(e, dx, dy))
    if t is None:
        print(f"  only in the designer: {e['name']} at {pos(e)}")
        total += 1
        continue
    a = {k: e[k] for k in FIELDS if k in e}
    b = {k: t[k] for k in FIELDS if k in t}
    if not a and not b:
        continue
    found = diff(a, b)
    print(f"  {e['name']} at {pos(e)}: " + ("filters the same" if not found else f"{len(found)} differences"))
    for d in found:
        print(f"    {d}")
    total += len(found)

for f in planner_files:
    ours_p = blueprint.decode(open(f, encoding="utf-8").read().strip())
    kind = next(iter(ours_p))
    label = ours_p[kind].get("label", "(no label)")
    theirs_p = planners.get(label)
    if theirs_p is None:
        print(f"planner {label}: no export from the game")
        total += 1
        continue
    # The game writes its own version number; everything else should come back as the designer wrote it.
    found = diff({k: v for k, v in ours_p[kind].items() if k != "version"},
                 {k: v for k, v in theirs_p.get(kind, {}).items() if k != "version"}, f"/{kind}")
    print(f"planner {label}: " + ("the same, key for key" if not found else f"{len(found)} differences"))
    for d in found:
        print(f"    {d}")
    total += len(found)

print("\nThe filters as the API reads them on the built entities:")
for r in reads:
    print("  " + r)
print(f"\n{total} differences in all.")
