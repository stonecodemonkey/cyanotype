"""Dev tool: the designer's screenshots for the M5 stage D check, at the views make.py listed (views.json in the
scenario folder), into the same folder as the game's (default C:/My/factorio/game-reference/rails/elevated/check-d),
each as d-<file>. Build the app first. Usage: python shots.py [DEST]"""
import json
import os
import subprocess
import sys

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
VIEWS = os.path.join(os.environ["APPDATA"], "Factorio", "scenarios", "bpd-m5-check-d", "views.json")
dest = sys.argv[1] if len(sys.argv) > 1 else r"C:\My\factorio\game-reference\rails\elevated\check-d"
os.makedirs(dest, exist_ok=True)
for v in json.load(open(VIEWS, encoding="utf-8")):
    out = os.path.join(dest, "d-" + v["file"])
    subprocess.run(["dotnet", "run", "--project", os.path.join(REPO, "src", "Blueprint.App"), "--no-build", "--",
                    v["blueprint"], "--screenshot", out, "--zoom", "32", "--center", f'{v["x"]},{v["y"]}'],
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=180)
    print(out, os.path.exists(out))
