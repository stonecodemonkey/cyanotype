# A turret's range

Draft 4, 2027-01-01. **Approved by the user, 2027-01-01**, after two rounds of review; corrected from the game's own
pictures (section 4) and by the user, who pointed out that the game shows artillery's range on the map.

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
The range in hand shows whether or not the turret can stand there. Keeping artillery out of the placed turrets' ranges is
the designer's choice: at 224 tiles one would cover everything else.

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

- **The centre** is the building's `position`, not its gun or its collision box (measured in the pictures: railgun and
  flamethrower turrets). An artillery wagon's is its position too, on elevated track as well (not pictured).
- **Missing data:** no `min_range` is 0 and no `turn_range` is the whole circle. A turret without a range above 0, or an
  artillery turret whose `gun` isn't in the game data, has none and shows nothing.
- **Quality** multiplies the range by `range_multiplier`; when missing, 1 + 0.1 a level, at most 3 (the API's default).
  Pictured at legendary: gun turret 27, rocket turret 54, artillery 336. The minimum doesn't change (rocket 15,
  artillery 32).
- **The arc** is centred on the way the turret faces, `direction` × 22.5° from north (a turret facing northeast: 45°). Zero or less means the whole circle, and more than half but less
  than the whole is half (the API's rule).
- **Ammo:** with an atomic bomb loaded, the game draws a rocket turret at 54 (1.5 times), the minimum still 15. In a
  blueprint the ammo is a request, not loaded, so the designer draws the turret's own range.

## 3. Artillery and research

Research changes only artillery's range: `artillery-shell-range-1`, without end, +30% a level (224, then 291 tiles). The
minimum stays 32. No other technology in the game data changes a range.

- **With a save in use in Your world whose file has the research** (the user's decision, 2026-12-31): the range at that
  save's research. The save in use is the one the lists use (`CurrentWorld`): the chosen one, or the last exported when
  none was chosen or its file is gone. "None" there means no research.
- **Otherwise:** the unresearched range.
- **The status bar says which,** while the range shows: "Artillery range 426 tiles, as researched in Main base" or
  "Artillery range 224 tiles, without research".
- **Research and quality together** multiply: a legendary turret with one level reaches 437 tiles on the game's map
  (224 × 1.5 × 1.3 = 436.8; `map.lua`'s `combined` cases, measured 2027-01-01).
- **Where it differs from the game:** there the ring shows on the map, with its Turret coverage setting on, and not in the
  world or under the cursor. The designer has no map view, so it shows on hover, and for the one in
  hand, where the game shows nothing. Zoom out to see its edge.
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

Not pictured: the hand's green over the red (the designer draws green over red); placed artillery with another turret in
hand; one turret's red over the clear middle of another's (the designer fills it, since that ground is covered); artillery
in hand on the map. Two cases of `map.lua` meant for these had nothing in the hand, and show nothing.

## 5. How it is built

- **Data:** `EntityInfo.Range`, a new `TurretRange(double Max, double Min, double Arc, bool Artillery)`, null for the rest;
  `QualityInfo.RangeMultiplier`; the sums in pure functions, `TurretRanges`, so they are tested without a window.
  `WorldSave.ArtilleryRange` is read as a decimal (the class's readers take whole numbers only, and would lose 0.3); null
  when the file hasn't it, or it isn't a number, or is below 0.
- **App:** `MainWindow.TurretRange.cs`, called where `AddBeaconHover` and `AddBeaconHand` are.
- **Drawing:** the canvas gets ranges beside its `Areas` (centre, radius, minimum, facing, arc, green or red), drawn at the
  same place, on the ground under the buildings; the red ones as one shape: each
  ring's inner edge wound against its outer, filled by Nonzero, so a minimum stays clear unless another turret covers it.
  Set and cleared with the areas.
- **The save** is looked up when an artillery range starts to show, not on each move of the mouse: `CurrentWorld` lists the
  folder each time.
- **The status bar** gets its own item, as the pipeline notices have, set with the range and cleared wherever the areas are,
  the early return while "Set up new blueprint" is open included.

## 6. Steps

1. The pictures: done. A review, and the user's approval.
2. The data and the sums, with tests: every turret of section 2 from the real game data, quality, the arc's limits
   and facings (east, northeast, flipped); made-up prototypes for the missing fields; the research at 0.9, 0, missing, of
   the wrong type and below 0. The drawn shape: a ring alone, two that overlap, one over another's middle.
3. The drawing: hover, then in hand, then the status bar. Designer screenshots beside the game's. The speed on the
   4,695-entity platform with 200 turrets added (`--ghost-bench`): a move of the mouse with a turret in hand costs no more
   than with a beacon and 200 beacons added (2.9 and 9.3 ms, beacon-area.md section 5).
4. World export 1.1.0: `control.lua` reads the field, `export.document` passes it on, a unit test, `docs/export-format.md`,
   and the lines that say research without an end isn't in the file (README, docs/portal.md, docs/spec.md). Then a run that checks its field, and artillery's range with both quality and research, in the game.
5. The user's own try.

**Progress, 2027-01-01:** steps 2 to 4 are built, not yet tried by the user; World export 1.1.0 isn't released. The placed
turrets' shape is kept while it stays the same. On the 4,695-entity platform with 200 added (medians, two runs, ms): a move
with a gun or rocket turret in hand 1.9 to 2.5 and the draw 5.7 to 9.1; a beacon 2.9 and 5.7 to 9.4.

## 7. Left out

A blueprint in hand shows no ranges, as it shows no beacon areas. Worms and other enemies aren't in blueprints. Ranges
for all turrets at once (the map's Turret coverage) would be its own wish.
