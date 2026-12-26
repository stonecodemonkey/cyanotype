"""The vehicles check (docs/vehicles.md section 7): the designer's blueprint against what the game built from it.

    python compare.py DESIGNER.txt RESULTS.txt

Positions are compared relative to the iron chest (the game moves a blueprint on export); every other key must
match, in the same order. Prints each difference, then the GHOST, ITEM and CAN lines for reading.
"""
import json, sys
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
        out.append(((e['name'], round(p['x'] - chest['x'], 6), round(p['y'] - chest['y'], 6)), e))
    return sorted(out, key=lambda t: t[0])

designer = entities(open(sys.argv[1]).read())
lines = open(sys.argv[2]).read().splitlines()
built = next(l for l in lines if l.startswith('BUILT designer '))[len('BUILT designer '):]
game = entities(built)
diffs = 0
gd = dict(game)
for key, e in designer:
    g = gd.get(key)
    if g is None:
        print('MISSING in game:', key); diffs += 1; continue
    # orientations as the game stores them (fixed point): equal to 1e-6
    a, b = dict(e), dict(g)
    for d in (a, b):
        if 'orientation' in d: d['orientation'] = round(d['orientation'], 6)
    if json.dumps(a) != json.dumps(b):
        print('DIFF', key); print('  designer', json.dumps(e)); print('  game    ', json.dumps(g)); diffs += 1
for key, _ in game:
    if key not in dict(designer): print('EXTRA in game:', key); diffs += 1
print(f'{diffs} differences in {len(designer)} entities')
for l in lines:
    if l.split(' ')[0] in ('GHOST', 'ITEM', 'CAN', 'ERR'): print(l)
