"""The blueprint tool check (docs/blueprint-tool.md section 8 step 5): the designer's new blueprints against the game's.

    python compare.py PAIRS.txt

PAIRS.txt is what BlueprintToolGameCheck wrote: "GAME name string" and "DESIGNER name string" lines. The game moves a
blueprint on export, so positions are compared from the top left of everything in it, and entity numbers are compared
through the positions they name (wires, schedules, stock connections). Every other key must match, in the same order.
"""
import json, sys
sys.path.insert(0, 'C:/My/factorio/mods/_shared')
import blueprint

def load(text):
    text = text.strip()
    if text == '(empty)':
        return None
    return blueprint.decode(text)['blueprint']

def normal(bp):
    es, ts = bp.get('entities', []), bp.get('tiles', [])
    xs = [e['position']['x'] for e in es] + [t['position']['x'] + 0.5 for t in ts]
    ys = [e['position']['y'] for e in es] + [t['position']['y'] + 0.5 for t in ts]
    ox, oy = min(xs), min(ys)
    def at(p, half=0.0):
        return (round(p['x'] + half - ox, 6), round(p['y'] + half - oy, 6))
    where = {}
    entities = {}
    for e in es:
        e = dict(e)
        n = e.pop('entity_number')
        key = (at(e.pop('position')), e['name'])
        where[n] = key
        entities[key] = e
    tiles = sorted((at(t['position'], 0.5), t['name']) for t in ts)
    wires = sorted(tuple(sorted([(where[w[0]], w[1]), (where[w[2]], w[3])])) for w in bp.get('wires', []))
    schedules = sorted(json.dumps({**s, 'locomotives': sorted(where[n] for n in s.get('locomotives', []))}, sort_keys=True)
                       for s in bp.get('schedules', []))
    stock = sorted(json.dumps({k: (where[v] if k in ('stock', 'front', 'back') else v) for k, v in c.items()}, sort_keys=True)
                   for c in bp.get('stock_connections', []))
    rest = {k: v for k, v in bp.items() if k not in ('entities', 'tiles', 'wires', 'schedules', 'stock_connections')}
    return entities, tiles, wires, schedules, stock, rest, list(bp.keys())

def compare(name, designer, game):
    d, g = load(designer), load(game)
    if d is None or g is None:
        same = d is None and g is None
        print(f'{name}: {"both empty" if same else "EMPTY on one side: designer " + str(d is None) + ", game " + str(g is None)}')
        return 0 if same else 1
    de, dt, dw, ds, dc, dr, dk = normal(d)
    ge, gt, gw, gs, gc, gr, gk = normal(g)
    diffs = 0
    for key in sorted(set(de) | set(ge)):
        if key not in ge: print(name, 'MISSING in game:', key); diffs += 1
        elif key not in de: print(name, 'EXTRA in game:', key); diffs += 1
        elif json.dumps(de[key]) != json.dumps(ge[key]):
            print(name, 'DIFF', key); print('  designer', json.dumps(de[key])); print('  game    ', json.dumps(ge[key])); diffs += 1
    for label, a, b in (('tiles', dt, gt), ('wires', dw, gw), ('schedules', ds, gs), ('stock_connections', dc, gc),
                        ('other keys', dr, gr), ('key order', dk, gk)):
        if json.dumps(a) != json.dumps(b):
            print(name, 'DIFF', label); print('  designer', json.dumps(a)[:600]); print('  game    ', json.dumps(b)[:600]); diffs += 1
    print(f'{name}: {diffs} differences in {len(ge)} entities, {len(gt)} tiles')
    return diffs

pairs = {}
for line in open(sys.argv[1], encoding='utf-8').read().splitlines():
    side, name, text = line.split(' ', 2)
    pairs.setdefault(name, {})[side] = text
total = sum(compare(name, p['DESIGNER'], p['GAME']) for name, p in pairs.items())
print(f'{total} differences in all')
