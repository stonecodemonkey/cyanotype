"""Dev tool: the M5 stage D check (docs/m5-plan.md section 7, "Stage D check").

Writes the bpd-m5-check-d scenario (control.lua, and check.lua with the blueprints) and views.json beside it:
  python make.py
Then run.ps1 builds each blueprint in Factorio and takes the game's screenshots, and shots.py takes the
designer's at the same views. The blueprints are the user's, read from the library; nothing here holds game data.

Each blueprint is built entity by entity at its own positions plus an even offset (the rail grid keeps), so a
view in the game is the same view in the designer, at 32 px a tile and the designer's canvas size.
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
SCENARIO = os.path.join(os.environ["APPDATA"], "Factorio", "scenarios", "bpd-m5-check-d")
NAMES = ["Ramp", "Raise Section", "Unnamed blueprint", "Raised 90", "Raised Round-about"]
VIEW_W, VIEW_H, PX = 1099, 789, 32  # the designer's canvas, 32 px a tile (game zoom 1)


def load(name):
    with open(os.path.join(TRAIN, name + ".txt"), encoding="utf-8") as f:
        data = blueprint.decode(f.read().strip())
    return data["blueprint"]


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
    jobs, view_list = [], []
    for k, name in enumerate(NAMES):
        bp = load(name)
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
