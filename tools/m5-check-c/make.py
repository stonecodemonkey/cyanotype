"""Dev tool: the M5 stage C check (docs/m5-plan.md section 6, "Stage C check").

Writes the bpd-m5-check-c scenario (control.lua, and check.lua with the blueprints) and views.json beside it:
  python make.py
Then run.ps1 builds each blueprint in Factorio and takes the game's screenshots, and shots.py takes the
designer's at the same views. The blueprints are the user's, read from the library; nothing here holds game data.

Each blueprint is built entity by entity at its own positions plus an even offset (the rail grid keeps), so a
view in the game is the same view in the designer, at 32 px a tile and the designer's canvas size.
Safe Crossing gets the track the check asks for: east-west track under its gates and north-south track beside
its signal (at x -13, which gives the signal a spot); that blueprint is saved to the library's "Stage C tests".
"""
import json
import math
import os
import shutil
import sys

sys.path.insert(0, r"C:\My\factorio\mods\_shared")
import blueprint  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
LIBRARY = r"C:\My\factorio\blueprints"
TRAIN = os.path.join(LIBRARY, "Train Stuff")
TESTS = os.path.join(LIBRARY, "Stage C tests")
SCENARIO = os.path.join(os.environ["APPDATA"], "Factorio", "scenarios", "bpd-m5-check-c")
NAMES = ["Right Angle Junction", "Minimum Spur", "Block-Spur 1-1", "Round About Juntion", "Round-About 2",
         "Round-About3", "Self Errecting", "Safe Crossing"]
VIEW_W, VIEW_H, PX = 1099, 789, 32  # the designer's canvas, 32 px a tile (game zoom 1)


def load(name):
    with open(os.path.join(TRAIN, name + ".txt"), encoding="utf-8") as f:
        data = blueprint.decode(f.read().strip())
    return data["blueprint"]


def safe_crossing_with_track(bp):
    """East-west track under the gates (y 721: under the gates at 720.5 and 721.5), north-south track beside the signal."""
    bp = json.loads(json.dumps(bp))
    ents = bp["entities"]
    n = max(e["entity_number"] for e in ents)
    for x in range(-25, 2, 2):
        n += 1
        ents.append({"entity_number": n, "name": "straight-rail", "position": {"x": x, "y": 721}, "direction": 4})
    for y in range(725, 740, 2):
        n += 1
        ents.append({"entity_number": n, "name": "straight-rail", "position": {"x": -13, "y": y}})
    bp["label"] = "Safe Crossing with track"
    return bp


def views(bp):
    xs = [e["position"]["x"] for e in bp["entities"]]
    ys = [e["position"]["y"] for e in bp["entities"]]
    left, right, top, bottom = min(xs) - 4, max(xs) + 4, min(ys) - 4, max(ys) + 4
    w, h = VIEW_W / PX, VIEW_H / PX
    nx, ny = max(1, math.ceil((right - left) / w)), max(1, math.ceil((bottom - top) / h))
    out = []
    for j in range(ny):
        for i in range(nx):
            cx = left + (right - left) * (i + 0.5) / nx
            cy = top + (bottom - top) * (j + 0.5) / ny
            out.append((round(cx * 2) / 2, round(cy * 2) / 2))
    return out


def main():
    os.makedirs(TESTS, exist_ok=True)
    jobs, view_list = [], []
    for k, name in enumerate(NAMES):
        bp = load(name)
        if name == "Safe Crossing":
            bp = safe_crossing_with_track(bp)
            path = os.path.join(TESTS, "Safe Crossing with track.txt")
            with open(path, "w", encoding="utf-8") as f:
                f.write(blueprint.encode({"blueprint": bp}))
            source = path
        else:
            source = os.path.join(TRAIN, name + ".txt")
        xs = [e["position"]["x"] for e in bp["entities"]]
        ys = [e["position"]["y"] for e in bp["entities"]]
        # an even offset putting the blueprint's top left at (k * 220, 0)
        ox = 2 * round((k * 220 - min(xs)) / 2)
        oy = 2 * round((0 - min(ys)) / 2)
        vs = views(bp)
        jobs.append({"name": name, "dx": ox, "dy": oy, "entities": bp["entities"], "wires": bp.get("wires", []),
                     "tiles": bp.get("tiles", []),
                     "views": [{"x": x + ox, "y": y + oy, "file": f"{k}-{name}-{v}.png"} for v, (x, y) in enumerate(vs)]})
        for v, (x, y) in enumerate(vs):
            view_list.append({"blueprint": source, "x": x, "y": y, "file": f"{k}-{name}-{v}.png"})
    if os.path.isdir(SCENARIO):
        shutil.rmtree(SCENARIO)
    os.makedirs(SCENARIO)
    shutil.copy(os.path.join(HERE, "control.lua"), SCENARIO)
    with open(os.path.join(SCENARIO, "check.lua"), "w", encoding="utf-8") as f:
        f.write("return [==[" + json.dumps({"width": VIEW_W, "height": VIEW_H, "jobs": jobs}) + "]==]\n")
    with open(os.path.join(SCENARIO, "views.json"), "w", encoding="utf-8") as f:
        json.dump(view_list, f, indent=1)
    print(f"{len(jobs)} blueprints, {len(view_list)} views; scenario at {SCENARIO}")


if __name__ == "__main__":
    main()
