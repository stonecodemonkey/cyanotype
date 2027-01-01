# A turret's range

Draft 3, 2027-01-01, corrected from the game's own pictures (section 4) and by the user, who pointed out that the game
shows artillery's range on the map. **Not approved, nothing built.**

The wish (the user, 2026-12-31): hovering over a turret in the game shows its range as a translucent circle, for every
turret and the railgun; the designer shows nothing. Artillery's range grows with research: use the chosen save's.

## 1. What it does

| The cursor | What shows |
|---|---|
| Over a placed turret, nothing on the cursor | Its range, green |
| A turret in hand | Its range where it would stand, green; every placed turret's range but artillery's, red |
| Over a placed artillery turret or wagon, nothing on the cursor | Its range at the save's research (section 3), red |
| An artillery turret or wagon in hand | Its own range only, red |
| Anything else | As now |

It only shows: nothing is written to the blueprint and there is no setting. "Nothing on the cursor" is as for beacons
([beacon-area.md](beacon-area.md) section 1). A turret that the one in hand would replace shows no range.

## 2. Which buildings, and how far

Read from the user's game data, mods' turrets too: the types `ammo-turret`, `electric-turret`, `fluid-turret`, `turret`,
`artillery-turret` and `artillery-wagon`. From `attack_parameters`, or for artillery from its `gun`'s:

| | Range | Not nearer than | Arc (`turn_range`) |
|---|---|---|---|
| Gun turret | 18 | | |
| Laser turret | 24 | | |
| Tesla turret | 30 | | |
| Rocket turret | 36 | 15 | |
| Flamethrower turret | 30 | 6 | a third of a circle |
| Railgun turret | 40 | 3.5 | a fifth of a circle |
| Artillery turret, artillery wagon | 224 | 32 | |

- **Quality** multiplies the range by `range_multiplier`; when missing, 1 + 0.1 a level, at most 3 (the API's default).
  Pictured at legendary: gun turret 27, rocket turret 54, artillery 336. The minimum doesn't change (rocket 15,
  artillery 32).
- **The arc** is centred on the way the turret faces. Zero or less means the whole circle, and more than half but less
  than the whole is half (the API's rule).
- **Ammo:** with an atomic bomb loaded, the game draws a rocket turret at 54 (1.5 times), the minimum still 15. In a
  blueprint the ammo is a request, not loaded, so the designer draws the turret's own range.

## 3. Artillery and research

Research changes only artillery's range: `artillery-shell-range-1`, without end, +30% a level (224, then 291 tiles). The
minimum stays 32. No other technology in the game data changes a range.

- **With a save in use in Your world whose file has the research** (the user's decision, 2026-12-31): the range at that
  save's research.
- **Otherwise:** the unresearched range.
- **The status bar says which,** while the range shows: "Artillery range 426 tiles, as researched in Main base" or
  "Artillery range 224 tiles, without research".
- **Research and quality together:** the game adds the research to the base range (its tooltip: "224.0 + 67.2"). How the two
  combine wasn't measured; the designer multiplies both, and step 4's run checks it.
- **Where it differs from the game:** there the ring shows on the map, with its Turret coverage setting on, and not in the
  world or under the cursor. The designer has no map view, so it shows on hover. Zoom out to see its edge.
- The manual range, 2.5 times as far, shows in the game only with the artillery targeting remote in hand. Left out.

The World export mod writes only the names of finished technologies, not levels. World export 1.1.0 adds one field,
`artillery_range_modifier` (`LuaForce.artillery_range_modifier`, a number: 0.9 after three levels). `format_version` stays
1: Cyanotype 1.1.0 and 1.2.0 pass over a field they don't know, and the new Cyanotype takes a file without it as not
having the research. The mod is its own repository, and its release is the user's to approve.

## 4. What the game draws: seen

`tools/turret-range-look` pictured the game's window unattended on 2027-01-01: 21 cases in the world (`control.lua`) and 15
mostly on the map (`map.lua`, `run.ps1 -Map`), the fog lifted. The pictures are in `game-reference\turret-range`.

- **Green**, under the cursor and for the hand's own: `turret_range_visualization_color`, which is (85, 170, 85) at 15%.
- **Red**, the placed turrets' with a turret in hand, of any kind of turret: the chart's `turret_range_color`
  (204, 64, 64) at 50%. Where two red ranges overlap the red stays even, as one shape.
- **No edge line.** The minimum range and what lies outside the arc are left clear.
- **Depth:** on the ground, under buildings and shadows.
- **Only the turret under the cursor** shows, not its neighbour.
- **An artillery turret or an inserter in hand** shows no ranges at all in the world, the placed turrets' included.
- **Artillery on the map** with Turret coverage on: a ring from 32 to 224 tiles, 291 with one level of research, 336 at
  legendary; the wagon the same. Red (204, 64, 64), fainter than the other turrets': 10% as measured there. The designer
  draws it at 15%, the game's `artillery_range_visualization_color`.

Not pictured: the hand's green over the red (the designer draws green over red).

## 5. How it is built

- **Data:** `EntityInfo.Range`, a new `TurretRange(double Max, double Min, double Arc, bool Artillery)`, null for the rest;
  `QualityInfo.RangeMultiplier`; the sums in pure functions, `TurretRanges`, so they are tested without a window.
  `WorldSave.ArtilleryRange`, null when the file hasn't it.
- **App:** `MainWindow.TurretRange.cs`, called where `AddBeaconHover` and `AddBeaconHand` are.
- **Drawing:** the canvas gets ranges beside its `Areas` (centre, radius, minimum, facing, arc, green or red), drawn at the
  same place, on the ground under the buildings; the red ones as one shape. Set and cleared with the areas.

## 6. Steps

1. The pictures: done. A review, and the user's approval.
2. The data and the sums, with tests: every turret of section 2 from the real game data, quality, the arc's limits, a
   save's file with and without the field.
3. The drawing: hover, then in hand, then the status bar. Designer screenshots beside the game's.
4. World export 1.1.0, and a run that checks its field, and artillery's range with both quality and research, in the game.
5. The user's own try.

## 7. Left out

A blueprint in hand shows no ranges, as it shows no beacon areas. Worms and other enemies aren't in blueprints. Ranges
for all turrets at once (the map's Turret coverage) would be its own wish.
