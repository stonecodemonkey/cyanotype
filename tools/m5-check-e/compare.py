"""The M5 stage E check (docs/m5-schedules.md section 11, step 6): the game's exports against the designer's blueprints.

Each locomotive's (and the hub's) schedule is compared as JSON, pairing locomotives top to bottom, then left to right
(the game moves coordinates on export and merges identical schedules into one entry). Prints every difference.
Usage: python compare.py [train.txt hub.txt [results.txt]]
"""
import json
import os
import sys

sys.path.insert(0, r"C:/My/factorio/mods/_shared")
import blueprint  # noqa: E402

TESTS = r"C:/My/factorio/blueprints/TESTS"
args = sys.argv[1:]
train_file = args[0] if len(args) > 0 else os.path.join(TESTS, "Stage E check - train.txt")
hub_file = args[1] if len(args) > 1 else os.path.join(TESTS, "Stage E check - hub.txt")
results = args[2] if len(args) > 2 else os.path.join(os.environ["APPDATA"], "Factorio", "script-output", "bpd-m5-check-e", "results.txt")


def schedules_by_owner(bp, owner_names):
    """Each owner's schedule (None when it has none), owners sorted top to bottom, then left to right."""
    owners = sorted((e for e in bp.get("entities", []) if e["name"] in owner_names),
                    key=lambda e: (e["position"]["y"], e["position"]["x"]))
    by_number = {}
    for entry in bp.get("schedules", []):
        for n in entry.get("locomotives", []):
            by_number[n] = entry.get("schedule")
    return [(e["position"], by_number.get(e["entity_number"])) for e in owners]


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


game = {}
for line in open(results, encoding="utf-8"):
    parts = line.rstrip("\n").split(" ", 2)
    if parts[0] == "BP" and len(parts) == 3:
        game[parts[1]] = blueprint.decode(parts[2])["blueprint"]
    elif parts[0] in ("ERR", "BUILT", "NOTE"):
        print(line.rstrip())

total = 0
for label, file, names in (("train", train_file, {"locomotive"}), ("hub", hub_file, {"space-platform-hub"})):
    mine = schedules_by_owner(blueprint.decode(open(file).read().strip())["blueprint"], names)
    if label not in game:
        print(f"{label}: no export from the game")
        total += 1
        continue
    theirs = schedules_by_owner(game[label], names)
    if len(mine) != len(theirs):
        print(f"{label}: designer has {len(mine)} owners, game {len(theirs)}")
        total += 1
    for i, ((p, a), (q, b)) in enumerate(zip(mine, theirs)):
        found = diff(a, b) if a is not None and b is not None else ([] if a == b else [f"designer {a is not None}, game {b is not None} (has a schedule)"])
        print(f"{label} {i + 1} (designer at {p['x']},{p['y']}): " + ("same" if not found else f"{len(found)} differences"))
        for d in found:
            print("   ", d)
        total += len(found)
print("All the same." if total == 0 else f"{total} differences.")
