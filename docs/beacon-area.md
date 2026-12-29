# A beacon's area of effect

Draft 4, 2026-12-29. **Approved by the user, 2026-12-29**, corrected from the game's own pictures (§4), with poles' areas
moved under the buildings. **Done: built and tested by the user, 2026-12-29.**

The wish (the user, 2026-12-29): with a beacon in hand, or the cursor over a placed one, show the area it reaches and
highlight the buildings it affects.

## 1. What it does

| The cursor | What shows |
|---|---|
| A beacon in hand | Its area where it would stand; the areas of the beacons already placed; a white box round each building it would affect |
| A building that takes beacon effects in hand | The areas of the beacons already placed; no boxes for them |
| Over a placed beacon, empty hand | Its area; a white box round each building it affects, besides the yellow box it has now |
| Over anything else, anything else in hand or on the cursor (a wire, a module or other item, copied settings), a planner or a copy tool, mining, "Set up new blueprint" open | As now |

It only shows. Nothing is written to the blueprint, there is no setting, and nothing stays once the cursor moves off.
The areas show whether or not what is in hand can stand there. "Empty hand" means nothing at all on the cursor. An
inserter's marks show with a wire or a module on it too; these don't.

The first and third rows are the wish. The second is the game's own and was not in draft 3. Draft 3 also had boxes round
the beacons when the cursor is over a machine: the game draws none (its tooltip counts the beacons), so that is gone.

## 2. Which buildings, and how far: measured

`tools/beacon-area-probe` asked the game itself (`get_beacon_effect_receivers`), unattended, on 2026-12-29: 24 building
types that craft, drill or research, and 17 others, at half-tile steps from a beacon along both axes and the diagonals,
facing north and east; then made-up prototypes for what the base game can't show. The rules below agree with every one of
about 11,900 placements. What was not measured is listed at the end of this section.

**Reach.** A beacon affects a building when the building's collision box overlaps the beacon's own collision box grown
by its `supply_area_distance` (3) on every side. This differs from a pole, whose distance
is measured from its centre.

- For the game's beacon this is every building with at least one tile in the 9 by 9 tiles round it.
- The selection box plays no part (checked with prototypes whose two boxes differ).

**Which buildings.** A crafting machine, furnace, rocket silo, mining drill, lab or agricultural tower, when both hold:

- its `effect_receiver.uses_beacon_effects` isn't false (true when missing);
- its `allowed_effects` isn't empty. When missing, it means none for crafting machines and agricultural towers, all but
  quality for labs, and all for drills (the API's defaults).

| Affected | Not affected |
|---|---|
| assembling machines 2 and 3, electric furnace, foundry, electromagnetic plant, biochamber, cryogenic plant, chemical plant, oil refinery, centrifuge, crusher, recycler, rocket silo, lab, biolab, electric and big mining drills, pumpjack | assembling machine 1, stone and steel furnaces, burner mining drill, agricultural tower, captive biter spawner, and everything that isn't one of the kinds above (inserters, roboports, power, other beacons) |

- Which effects are allowed doesn't matter: a machine allowing only productivity, which no beacon sends, still counts.
- Module slots don't matter: a machine with none still counts.
- The beacon's modules don't matter: every placement was measured with an empty beacon, and a module put in changed nothing
  in the one case tried.

**Quality.** The game's beacon reaches 3 tiles at every quality. A mod's beacon with
`quality_affects_supply_area_distance` adds the quality's `beacon_supply_area_distance_bonus` (the quality's level when
missing, from 0 to 64), and the total is kept between 0 and 64. Checked at uncommon (4) and legendary (8).

**Not measured.** None of these can change what shows for the game's own buildings:

- Edges that exactly touch: no placement came closer than 0.4 tiles to that. The designer takes them as not overlapping.
- The defaults for a missing `allowed_effects`, and an agricultural tower that takes effects: from the API's pages only.
- The limit of 64: from the API's pages only.
- A mod's machine that refuses the module's category or its effects, beside a beacon that holds one. The rule means "in
  reach, and takes beacon effects", so the designer shows it whatever the beacon holds.

## 3. How it looks: the game's

- **The area** is the beacon's collision box grown by its reach: 8.4 by 8.4 tiles for the game's beacon, a little inside
  the 9 by 9 whole tiles. It is the same rectangle the rule in §2 uses.
- **Its colour** is the game's yellow (217, 192, 55) at 27% opacity, with no edge. Areas that overlap get stronger where
  they do. With a beacon in hand, its own area is drawn at twice that strength (two layers of it).
- **Depth:** on the ground, under every building and its shadow.
- **The boxes** are the game's white cursor boxes, which an inserter in hand already uses here.
- **Zoomed out**, areas and boxes show at every zoom.
- **Poles** (approved by the user): the game draws a pole's area on the ground too, while the designer draws it over the
  buildings. Poles' areas move under the buildings with these; their colour and edge stay as they are.

## 4. What the game draws: seen

`tools/beacon-area-look` ran the game unattended (2026-12-29) and pictured its window, with the building under the cursor
chosen by script and the hand where the mouse was. The pictures are in `game-reference\beacon`. They took the place of
the session with the user that draft 3 planned.

| Case | The game shows |
|---|---|
| Over a beacon with modules | Its area; white boxes on the electric furnace, the lab and the assembling machine 2 in reach; none on the assembling machine 1, stone furnace, inserter and beacon in reach, or on the assembling machine 2 just outside |
| Over an empty beacon | The same |
| Over an assembling machine 2 between two beacons | Its yellow box only; the tooltip says "Beacons: ×2", the empty one counted |
| Beacon in hand | Its area, every placed beacon's area, a white box on the machine in reach, also while it can't stand there |
| Assembling machine 2, lab, electric mining drill or pumpjack in hand | Every placed beacon's area |
| Assembling machine 1, stone furnace, inserter, medium electric pole or speed module in hand | No beacon's area |

## 5. How it is built

**Data** (`Blueprint.GameData`)

- `EntityInfo.Reach`: a new `BeaconReach(double Distance, bool GrowsWithQuality)`, read for beacons; null for the rest.
- `EntityInfo.TakesBeacons`: §2's "which buildings". It is read on its own, since `MachineRules.AllowedEffects` counts a
  missing list as every effect for crafting machines. That is a separate question (which modules fit) and stays.
- `QualityInfo.BeaconReachBonus`, and `MachineSettings.BeaconReachAt(reach, quality)`, beside `PoleAt`.
- `BeaconAreas`: two pure functions, so the rule is tested without a window: a beacon's area (its collision box grown by
  its reach), and whether an area affects a building's collision box. What is drawn is that same area.

**App** (`Blueprint.App`, a new `MainWindow.Beacons.cs`)

- `UpdateCursorBoxes` adds the areas and boxes: branches for a beacon and for a building that takes beacon effects in
  hand beside the pole's, and the hover row of §1 beside
  the inserter's marks. That place also runs with a wire tool, an item or copied settings on the cursor, so the hover row
  asks for none of the three (`_tool`, `_cursorItem`, `_copied`). `CopySettingsAt`, `DropCopied` and
  `SetCursorItem` must then call `UpdateCursorBoxes` after the change, or the area stays until the mouse moves. A building that isn't in the game data, or has none of §2's kinds, is passed over.
- With a beacon in hand, a building it would replace or clear away gets no box, and a beacon it would replace shows no
  area.

**Drawing** (`Blueprint.Render`)

- The canvas gets `Areas`, a list of rectangles, each with its number of layers, drawn after the ground's tiles and before
  tracks, footprints, shadows and buildings, at every zoom. They are set with the cursor boxes and cleared wherever those
  are: `UpdateCursorBoxes` returns early while "Set up new blueprint" is open, and must clear the areas there too.
- `Ghost`'s `Supply` and `PlacedSupply` are drawn at that same place instead of with the hand.

**Speed.** Each move of the mouse goes once through the buildings, as it does now with a pole in hand. No scene is laid
out again. Measured on the 4,695-entity platform before it is called done: no more than a pole in hand costs there.
Measured (`--ghost-bench`, medians, a move of the mouse and its drawing): a pole 4.0 and 6.4 ms, a beacon 2.9 and 6.0; with
200 beacons added, a pole 3.7 and 5.8, a beacon 2.9 and 9.3.

## 6. Steps

1. What the game draws (§4), and this page corrected from it: done.
2. The data and the rule, with tests.
3. The drawing: the areas on the ground, a beacon in hand, a machine in hand, then the hover row.
4. The check: a designer screenshot beside the game's for each case of §4, and the user's own try. It includes
   Shift+right-click on a beacon without moving the mouse: its area goes.

**Tests**

- Every building of §2's table on its right side, from the real game data; made-up prototypes for the missing-field
  defaults, `uses_beacon_effects` false and an empty list.
- The reach: one tile in, edges touching (the convention), diagonal corners, a recycler lying and standing.
- The reach by quality: the game's beacon the same at all, one that grows, and the limit of 64.
- The probe's own answers: a check like the other game checks, skipped unless it is given the results file
  (`game-reference\beacon\area-probe.json`, outside the repo), that compares the rule with every placement of the game's
  own buildings. The made-up ones aren't in the game data, so the check gives their few fields itself, and reads
  their reach from the file's `furthest` block.

## 7. Left out

- A blueprint in hand shows no beacon areas, as it shows no pole areas now.
- A placed pole under the cursor still shows no area. Whether the game shows one wasn't
  looked at; that would be its own small change.
- The tooltip's count of beacons over a machine.
- How strong the effect is: speed bonuses, and what each further beacon adds.
- The module icons the game shows over a beacon under the cursor in alt mode.
