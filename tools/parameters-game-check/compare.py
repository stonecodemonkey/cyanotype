"""Compares the game's builds of the parameters check with the designer's predictions (docs/blueprint-parameters.md 8.6).

Reads script-output/bpd-parameters-game-check/results.txt (GROUND lines) and the scenario's predicted.json, matches
buildings by name and position relative to the blueprint's corner, and lists every setting that differs.
Usage: python compare.py
"""
import base64, json, os, sys, zlib

APPDATA = os.environ["APPDATA"]
RESULTS = os.path.join(APPDATA, "Factorio", "script-output", "bpd-parameters-game-check", "results.txt")
PREDICTED = os.path.join(APPDATA, "Factorio", "scenarios", "bpd-parameters-game-check", "predicted.json")


def decode(text):
    return json.loads(zlib.decompress(base64.b64decode(text[1:])))


def settings(e):
    """The settings parameters can reach, as plain tuples."""
    out = {}
    if "recipe" in e:
        out["recipe"] = (e["recipe"], e.get("recipe_quality", "normal"))
    if e.get("filters"):
        out["filters"] = [(f.get("name"), f.get("quality", "normal")) for f in e["filters"]]
    for s in e.get("request_filters", {}).get("sections", []):
        out.setdefault("requests", []).extend(
            (f.get("name"), f.get("type", "item"), f.get("quality", "normal"), f.get("count")) for f in s.get("filters", []))
    for s in e.get("control_behavior", {}).get("sections", {}).get("sections", []):
        out.setdefault("signals", []).extend(
            (f.get("name"), f.get("type", "item"), f.get("quality", "normal"), f.get("count")) for f in s.get("filters", []))
    return out


def by_place(entities):
    xs = min(e["position"]["x"] for e in entities)
    ys = min(e["position"]["y"] for e in entities)
    return {(e["name"], e["position"]["x"] - xs, e["position"]["y"] - ys): settings(e) for e in entities}


def main():
    predicted = json.load(open(PREDICTED, encoding="utf-8"))
    ground = {}
    for line in open(RESULTS, encoding="utf-8"):
        if line.startswith("GROUND "):
            _, spot, text = line.rstrip("\n").split(" ", 2)
            ground[spot] = None if text == "(nothing)" else decode(text)["blueprint"]
        elif line.startswith(("NOTE", "ERR", "IMPORT")):
            print(line.rstrip()[:300])
    differences = 0
    for spot, piece in (("1", "a"), ("2", "b")):
        game = ground.get(spot)
        if not game:
            print(f"Spot {spot}: nothing built")
            differences += 1
            continue
        want, got = by_place(predicted[piece]["entities"]), by_place(game.get("entities", []))
        for key in sorted(set(want) | set(got), key=str):
            if want.get(key) != got.get(key):
                differences += 1
                print(f"Spot {spot} {key}:\n  designer {want.get(key)}\n  game     {got.get(key)}")
        if "parameters" in game:
            print(f"Spot {spot}: the game's ghosts hold parameters: {json.dumps(game['parameters'])}")
        print(f"Spot {spot} (check {piece.upper()}): {len(got)} buildings compared")
    print(f"{differences} differences")
    sys.exit(1 if differences else 0)


if __name__ == "__main__":
    main()
