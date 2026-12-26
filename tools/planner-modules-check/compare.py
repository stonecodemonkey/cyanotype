"""The upgrade planner module check (docs/upgrade-modules.md section 8 step 4): the designer's result against the game's.

    python compare.py DATA.lua RESULTS.txt

DATA.lua is what UpgradeModulesGameCheck wrote (its .txt and .original.txt beside it). Compares the game's BUILT
original with the designer's original, the game's PLANNER with the designer's planner, and the game's BUILT upgraded
with the designer's result. Positions are relative to the iron chest (the game moves a blueprint on export); every
other key must match, in the same order. Prints each difference, then the MARKED, PLAN and ERR lines for reading.
"""
import json, os, re, sys
sys.path.insert(0, 'C:/My/factorio/mods/_shared')
import blueprint

def entities(text):
    es = blueprint.decode(text.strip())['blueprint']['entities']
    chest = next(e for e in es if e['name'] == 'iron-chest')['position']
    out = []
    for e in es:
        e = dict(e)
        e.pop('entity_number')
        p = e.pop('position')
        out.append(((round(p['x'] - chest['x'], 6), round(p['y'] - chest['y'], 6)), e))
    return sorted(out, key=lambda t: t[0])

def compare(label, designer_text, game_text):
    designer, game = entities(designer_text), entities(game_text)
    diffs = 0
    gd = dict(game)
    for key, e in designer:
        g = gd.get(key)
        if g is None:
            print(label, 'MISSING in game:', key, e['name']); diffs += 1; continue
        if json.dumps(e) != json.dumps(g):
            print(label, 'DIFF', key); print('  designer', json.dumps(e)); print('  game    ', json.dumps(g)); diffs += 1
    dd = dict(designer)
    for key, g in game:
        if key not in dd: print(label, 'EXTRA in game:', key, g['name']); diffs += 1
    print(f'{label}: {diffs} differences in {len(designer)} entities')
    return diffs

base = os.path.splitext(sys.argv[1])[0]
data = open(sys.argv[1], encoding='utf-8').read()
lines = open(sys.argv[2], encoding='utf-8').read().splitlines()
def line(prefix):
    return next((l[len(prefix):] for l in lines if l.startswith(prefix)), None)

total = 0
total += compare('original', open(base + '.original.txt').read(), line('BUILT original ') or '')
planner = re.search(r'planner = \[==\[(.*?)\]==\]', data).group(1)
mine = blueprint.decode(planner)['upgrade_planner']['settings']
theirs = blueprint.decode(line('PLANNER ') or '')['upgrade_planner'].get('settings')
if json.dumps(mine) != json.dumps(theirs):
    print('planner DIFF'); print('  designer', json.dumps(mine)); print('  game    ', json.dumps(theirs)); total += 1
else:
    print('planner: the same')
total += compare('upgraded', open(base + '.txt').read(), line('BUILT upgraded ') or '')
print(f'{total} differences in all')
for l in lines:
    if l.split(' ')[0] in ('MARKED', 'PLAN', 'ERR'): print(l)
