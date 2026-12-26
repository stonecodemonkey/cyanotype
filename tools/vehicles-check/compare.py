"""The vehicles check (docs/vehicles.md section 7): the designer's blueprint against what the game built from it.

    python compare.py DESIGNER.txt RESULTS.txt [CASE]

CASE (default designer) picks the BUILT line; for V3 (vehicles.md §9.5) also misordered, against the
generator's .misordered.txt, and designer-ghosts or misordered-ghosts, compared on grid and grid_count only.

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
case = sys.argv[3] if len(sys.argv) > 3 else 'designer'
built = next(l for l in lines if l.startswith('BUILT ' + case + ' '))[len('BUILT ' + case + ' '):]
game = entities(built)
if case.endswith('-ghosts'):
    # The vehicles' pieces only: their fuel still came from the request proxy, in the blueprint's order.
    def pieces(e):
        counts = [i for i in e.get('items', []) if 'grid_count' in i.get('items', {})]
        return {'grid': e.get('grid'), 'counts': [(i['id'], i['items']['grid_count']) for i in counts]}
    designer = [(k, pieces(e)) for k, e in designer]
    game = [(k, pieces(e)) for k, e in game]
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
