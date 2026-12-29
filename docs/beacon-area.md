# A beacon's area of effect

Draft 3, 2026-12-29 (reviewed two rounds, no issues left). **Approved by the user, 2026-12-29.** Nothing is built yet.

The wish (the user, 2026-12-29): with a beacon in hand, or the cursor over a placed one, show the area it reaches and
highlight the buildings it affects.

## 1. What it does

| The cursor | What shows |
|---|---|
| A beacon in hand | Its area where it would stand; the areas of the beacons already placed, fainter; a box round each building it would affect |
| Over a placed beacon, empty hand | Its area; a box round each building it affects, besides the yellow box it has now |
| Over a building that takes beacon effects, empty hand | A box round each beacon that reaches it, besides its own yellow box; no area |
| Anything else in hand or on the cursor (a wire, a module or other item, copied settings), a planner or a copy tool, mining, "Set up new blueprint" open | As now |

It only shows. Nothing is written to the blueprint, there is no setting, and nothing stays once the cursor moves off.
The area shows whether or not the beacon can stand there, as a pole's does.

"Empty hand" means nothing at all on the cursor. An inserter's marks show with a wire or a module on it too; these don't.

The first two rows are the wish, and the game's changelog supports it (0.16.5: "Fixed beacon would not highlight labs
that are in range of its effects"). The third is proposed and less certain: 0.17.0 says buildings "affected by beacons
now only show effect sources/receivers that have an effect", and 2.1.13 speaks of machines that "show potential
beacons", but the locale has tooltip lines by that name, so this may be tooltip text and no boxes. §4 settles it.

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

## 3. How it looks: proposed

- **The area** covers the beacon's own tiles and its reach, 9 by 9 for the game's beacon: the tiles that count, so the
  picture and the boxes agree. It is drawn as a pole's area is, a see-through fill with a thin edge, in the yellow of
  the game's own picture for it (`radius_visualisation_picture`, a plain 217, 192, 55; a pole's is blue).
- **Placed beacons' areas**, with one in hand, are one shape in a fainter fill, so overlaps don't darken, as poles' are.
- **The boxes** are the game's blue "electricity" cursor boxes, which a pole in hand already uses. The dump names no
  box for beacons, so this is a guess until §4.
- **Zoomed out**, areas and boxes show at every zoom, as poles' do.
- **Depth:** over the buildings and under the cursor boxes, where a pole's area is drawn now. The game may differ: its
  changelog for 0.9.0 says areas are "displayed under the entities". If it still does so, the user chooses: beacons
  under the buildings with poles moved to match, or both left over them.

## 4. What only the game can show

The API doesn't say what the game draws. One prepared session (`tools/beacon-area-session`, about five minutes, a panel
with one question at a time, answers recorded by the script) asks:

1. The cursor over a beacon with modules: is its area shown, how large, with an edge or not, over or under the buildings?
   Which buildings get a box, in what colour?
2. The same for an empty beacon. The changelog's "that have an effect" may leave boxes out here.
3. The cursor over an assembling machine 2 in reach of two beacons, one of them empty: do the beacons get
   boxes on the map? Separately, does the tooltip list them?
4. A beacon in hand near machines and other beacons: the boxes, and the other beacons' areas.
5. An assembling machine 2 in hand near a beacon: does anything show on the map, or in the tooltip?

It comes before any drawing code. Where the game differs from §1 or §3, the game wins and this page is corrected
(except the depth, which the user chooses, §3). Any
change to what §1 shows goes back to the user first.

## 5. How it is built

**Data** (`Blueprint.GameData`)

- `EntityInfo.Reach`: a new `BeaconReach(double Distance, bool GrowsWithQuality)`, read for beacons; null for the rest.
- `EntityInfo.TakesBeacons`: §2's "which buildings". It is read on its own, since `MachineRules.AllowedEffects` counts a
  missing list as every effect for crafting machines. That is a separate question (which modules fit) and stays.
- `QualityInfo.BeaconReachBonus`, and `MachineSettings.BeaconReachAt(reach, quality)`, beside `PoleAt`.
- `BeaconAreas`: two pure functions, so the rule is tested without a window: whether a beacon's box at a reach affects a
  building's box, by their collision boxes as they are; and the area to draw, which first rounds the beacon's box out to
  whole tiles. The rounding goes in GameData, since `Scene.Footprint` is in Render, which GameData can't use.

**App** (`Blueprint.App`, a new `MainWindow.Beacons.cs`)

- `UpdateCursorBoxes` adds the boxes: a branch for a beacon in hand beside the pole's, and the hover rows of §1 beside
  the inserter's marks. That place also runs with a wire tool, an item or copied settings on the cursor, so the hover rows
  ask for none of the three (`_tool`, `_cursorItem`, `_copied`). `CopySettingsAt`, `DropCopied` and
  `SetCursorItem` must then call `UpdateCursorBoxes` after the change, or the area stays until the mouse moves. A building that isn't in the game data, or has none of §2's kinds, is passed over.
- With a beacon in hand, a building it would replace or clear away gets no box, and a beacon it would replace shows no
  area.

**Drawing** (`Blueprint.Render`)

- `Ghost` draws areas only for the hand, and only in blue. The canvas gets `Areas`, a list of rectangles with a kind
  (this beacon's, or placed ones'), drawn at the same depth and set with the cursor boxes, and cleared wherever
  they are: `UpdateCursorBoxes` returns early while "Set up new blueprint" is open, and must clear the areas there too.
  Poles stay as they are, unless §3's depth changes.

**Speed.** Each move of the mouse goes once through the buildings, as it does now with a pole in hand. No scene is laid
out again. Measured on the 4,695-entity platform before it is called done: no more than a pole in hand costs there.

## 6. Steps

1. The game session (§4), and this page corrected from it.
2. The data and the rule, with tests.
3. The drawing: a beacon in hand, then the hover rows.
4. The check: a designer screenshot beside the game's for each case of the session, and the user's own try. It includes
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
- A placed pole under the cursor still shows no area. The game may show one; that would be its own small change.
- How strong the effect is: speed bonuses, and what each further beacon adds.
- The module icons the game shows over a beacon under the cursor in alt mode.
