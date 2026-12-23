# M5 research: rails, signals, stops, rolling stock, the rail planner

Research only (2026-12-23), documentation first. Sources: the game's API docs (`doc-html/prototype-api.json`, `runtime-api.json`, game 2.1.28), the prototype dump (`mods/_shared/data-raw-dump.json`), the game's lua under `data/` (read to learn, nothing copied), the app's code (read only), and the user's library. Facts are in our own words with field names. "Probe" marks what needs the one batched game run in §6.

## 0. Corrections to research.md

- **Rail entities use 8 directions, not 16.** Every rail in the user's library has an even direction. Straight and half-diagonal rails use only 0, 2, 4 and 6, because a piece looks the same from either end. Curved A and B use all eight even values. Rail *ends* have 16 directions. So do signals (and rail supports, by their `building-direction-16-way` flag).
- The 11 rail types: `straight-rail`, `half-diagonal-rail`, `curved-rail-a`, `curved-rail-b`, their four `elevated-*` versions, `rail-ramp`, `rail-support`, and the hidden `legacy-straight-rail` and `legacy-curved-rail` (1.1 rails, `hidden`, `fast_replaceable_group ""`). The dump also holds `dummy-*` prototypes for the ramp, the elevated rails and the support. They are used for drawing only and never appear in a blueprint.

## 1. Geometry

**The grid.** `RailPrototype.build_grid_size` is fixed at 2. A blueprint holding rails moves by 2 (`PrototypeInfo.PasteGrid` already does this). Signals are not on that grid. Here is where pieces sit, by `x mod 2, y mod 2` in blueprint coordinates, counted over the library (~1,300 pieces, no exceptions apart from the absolute-snapping block below):

| Piece | Directions | Centre parity |
|---|---|---|
| straight, orthogonal | 0, 4 | (1, 1) |
| straight, diagonal | 2, 6 | (0, 0) |
| half-diagonal | 0, 2, 4, 6 | (1, 1) |
| curved-a | 0, 2, 8, 10 | (1, 0) |
| curved-a | 4, 6, 12, 14 | (0, 1) |
| curved-b | all 8 | (1, 1) |
| elevated-* | as the ground piece | same |
| rail-ramp | 4 (east) | (0, 1) |
| rail-support | 0 / 4 / 2, 6 | (1, 0) / (0, 1) / (1, 1) |
| train-stop | 0, 4, 8, 12 | (1, 1) |
| signals | 16 | (.5, .5), off by 1 or 2 tiles |

With `absolute-snapping`, parity counts from `position-relative-to-grid`. `City Blocks\Basic Block.txt` has a north straight rail at (2, 4) with an offset of (17, 69).

**Collision and selection.** These are hard-coded in the engine (prototype docs, each rail prototype's `collision_box`). Boxes are given in the piece's own frame, then turned by its direction:
- straight `{{-0.7,-0.99},{0.7,0.99}}`
- half-diagonal `{{-0.75,-1.9},{0.75,1.9}}`
- curved-a `{{-0.7,-2.516},{0.7,2.516}}`
- curved-b `{{-0.7,-2.441},{0.7,2.441}}`
- ramp `{{-1.6,-7.6},{1.6,7.6}}`

The dump's own values differ slightly (straight ±1, half-diagonal ±2.236, ramp ±1.8×7.8). Those are ignored. Selection boxes are derived from the collision boxes (RailPrototype `selection_box` doc). The half-diagonal's half-length √5 = 2.236 means it spans (2, 4): a 1:2 slope.

**How the pieces fit together.** The library's junctions are consistent with the following:
- A curved-a turns 22.5° between an orthogonal end and a half-diagonal end.
- A curved-b turns 22.5° between a half-diagonal end and a diagonal end.
- A 45° bend is A+B, and 90° is A+B+B+A: `MIN-RADIUS.txt` holds one 90° turn (2 A, 2 B), and `Right Angle Junction.txt` holds 8 A and 8 B.
- A lane change is A, half-diagonals, A (`Off-Ramp.txt`).

That gives 8 curved-a pieces (4 orthogonals × 2 turn sides) and 8 curved-b pieces (4 diagonals × 2 sides). Each curve's direction names one of its ends (the comment in `Flipping.cs`, checked in game). The exact end each direction names, and the point positions of every end, are not in any doc or lua file. They are engine data.

**The API's terms.** These come from `runtime-api.json`:
- `LuaEntity.get_rail_end(defines.rail_direction.front|back)` returns a `LuaRailEnd`. Its `location` is a `RailLocation`: `{position, direction (16-way), rail_layer}`.
- `LuaRailEnd` also has `in_signal_location`, `out_signal_location`, `alternative_in_signal_location` and `alternative_out_signal_location` (the signal spots at that end), plus `move_forward(defines.rail_connection_direction.left|straight|right)`, `move_natural` and `flip_direction`.
- **`LuaRailEnd.get_rail_extensions(planner_item)`** returns every piece that can extend from that end, as `RailExtensionData {name, position, direction, goal: RailLocation}`. That is the whole connection table the planner chains on.
- `LuaEntity.get_connected_rail{rail_direction, rail_connection_direction}` and `rail_length` give the piece's length.

→ **Probe 1** reads all of these for every piece in every direction (ground and elevated). It is the only exact source.

## 2. Drawing

**Pictures.** `RailPrototype.pictures` is a `RailPictureSet`, keyed `north … northwest`. Those eight keys are the eight even directions 0, 2, …, 14. Straight and half-diagonal rails fill only north, northeast, east and southeast; the rest are empty (`new_rail_pictures` in `data/base/prototypes/entity/rail-pictures.lua`). Each key is a `RailPieceLayers`, drawn in this order, from bottom to top, on its `render_layers` (`RailRenderLayers`):

| Picture | Render layer, ground | Render layer, elevated |
|---|---|---|
| `stone_path_background` | `rail-stone-path-lower` | `elevated-rail-stone-path-lower` |
| `stone_path` | `rail-stone-path` | `elevated-rail-stone-path` |
| `ties` | `rail-tie` | `elevated-rail-tie` |
| `backplates` | `rail-screw` | `elevated-rail-screw` |
| `metals` | `rail-metal` | `elevated-rail-metal` |
| rail endings | `front_end`/`back_end` (default `screw`) | `elevated-rail-above-metal` |

Notes on the pictures:
- `segment_visualisation_middle` and `segment_visualisation_endings` (16 directions × 6 frames) draw the rail block overlay. The game shows it with a signal in hand, coloured from `utility-constants.rail_segment_colors`.
- `shadow_mask`, `water_reflection` and `underwater_structure` are not needed for the designer.
- All sheets are in `__base__/graphics/entity/rails/rail/` (`rail-metals.png`, `-backplates`, `-ties`, `-stone-path-inside`, `-stone-path`, `-endings-background/foreground`, `-segment-visualisations-*`). Tiles are 256 px for straight, 384 px for diagonal and half-diagonal, and 512 px for curves, all at scale 0.5.
- Each picture has `variation_count`: 8 for orthogonal straight, 3 for diagonal and half-diagonal, 4 for curves. Which variation a piece gets is the engine's choice (probe 3; walls are a precedent).

**Rail endings.** `rail_endings` (or `front_rail_endings`/`back_rail_endings`) is a `Sprite16Way` drawn at an end that has no connected rail. It is a background sheet (low-object) plus a foreground sheet, indexed by the end's 16-way direction.

**Render layers the app lacks.** `RenderLayers.Order` in `Blueprint.GameData/Sprites.cs` starts at `floor`. The game's full order (`RenderLayer` in the prototype docs) puts these below `floor`:

`rail-stone-path-lower, rail-stone-path, rail-tie, decorative, ground-patch…, rail-chain-signal-metal, rail-screw, rail-metal, remnants`

These all come after `wires`:

`under-elevated, elevated-rail-stone-path-lower, -stone-path, -tie, -screw, -metal, elevated-rail-above-metal, elevated-lower-object, elevated-object, elevated-higher-object, fluid-visualization, wires-above`

So elevated track draws over every ground building and over ground wires. Step 1 of §7 must extend the list.

**Elevated rails** (`data/elevated-rails/prototypes/entity/elevated-rail-pictures.lua`, `elevated-rails.lua`):
- They use the same layer set from `__elevated-rails__/graphics/entity/elevated-rail/`, in 768 px tiles with `shift` `[0,-3]`, so they draw 3 tiles up.
- `stone_path_background` has layers: the deck and its shadow.
- `fence_pictures` (`RailFenceGraphicsSet`: `side_A`/`side_B`, `segment_count` 2 or 4) are drawn on `elevated-lower-object` (back) and `elevated-higher-object` (front).

**Rail ramp:**
- 4 directions only: north, east, south and west are filled; the diagonal keys are empty.
- It is 4×16 and drawn in two halves. `slice_origin` cuts the picture. `render_layers` covers the low half (deck `ties` on `object`, track `stone_path` on `rail-screw`). `secondary_render_layers` covers the high half (`elevated-rail-stone-path`, `elevated-higher-object`).
- It also has `fog_mask` and `fence_pictures`. Its sloped trains use `RollingStockRotatedSlopedGraphics.sloped`.

**Rail support:** `graphics_set.structure`, a `RotatedSprite` of 8 directions with `back_equals_front` (16-way placement folds onto 8 pictures), plus a shadow layer. It is drawn on `object`, from `__elevated-rails__/graphics/entity/elevated-rail-pylon/`.

**Signals** (`RailSignalPictureSet`; lua in `data/base/graphics/entity/rail-signal/rail-signal-ground.lua` and `rail-chain-signal/…`, elevated ones in `data/elevated-rails/graphics/entity/elevated-rail-*signal/`):
- `ground_picture_set` and `elevated_picture_set` (the latter chosen by the blueprint's `rail_layer: "elevated"`).
- `structure`: a 16-direction `RotatedAnimation` with 3 frames for the rail signal, chosen by `signal_color_to_structure_frame_index` (green 0, yellow 1, red 2). The chain signal has 4 frames (none/red 0, yellow 1, green 2, blue 3). Lights are a separate additive layer. It draws on `structure_render_layer`, which is `floor-mechanics` (elevated: `elevated-rail-stone-path`).
- `rail_piece`: the metal plate under the signal, on `rail-chain-signal-metal`, with 50 frames for the rail signal and 55 for the chain signal. `hide_if_not_connected_to_rails` defaults to true.
- `structure_align_to_animation_index`, `rail_piece.align_to_frame_index` and `selection_box_shift` each have 192 entries: 16 directions × 12. The lua's own comment gives the 12: {left turn, straight/multi, right turn} × {X0Y0, X1Y0, X0Y1, X1Y1}.
- The elevated set has 25 structure directions, so its mapping differs (probe 6).

**Where signals sit** (from the library, all 165 signals beside orthogonal straight track):
- 1.5 tiles from the rail's centre line.
- On the right-hand side of the travel direction they govern.
- Facing the oncoming train. For example, a direction 0 signal lies 1.5 west of a north–south rail and governs southbound trains.
- Exact spots come from `LuaRailEnd.*_signal_location` (probe 1). Odd directions (3, 7, 9, 11, 13) occur beside diagonal and curved track (`1-1 x 6 Station.txt`, `Minimum Spur.txt`, `Block-Spur 1-1.txt`).

**Train stops** (`TrainStopPrototype`):
- 2×2 (`tile_width/height` 2, collision ±0.5).
- Direction = the travel direction. Placed 2 tiles to the right of the rail's centre: a north stop at `rail.x + 2`, an east stop at `rail.y + 2` (all 21 stops in the library).
- Pictures: `rail_overlay_animations` (`train-stop-ground.png`, drawn across the track), `animations` (bottom), `top_animations` (on `train-stop-top`, already in the app's list), `light1`/`light2` (glow). All are `Animation4Way`.
- `color` tints the runtime-tint layers. `drawing_boxes` per direction.
- The render layer of the overlay and of the bottom is not documented (probe 5).

**Rolling stock** (`RollingStockPrototype`):
- `pictures.rotated`: 256 directions for the locomotive and the artillery wagon; 128 with `back_equals_front` for cargo and fluid wagons. Layers: body, a mask with `apply_runtime_tint` (cargo and locomotive), and shadow.
- `sloped` is used on ramps. `wheels` has 256 directions, drawn at the two joints, `joint_distance` 4 apart.
- Frame = orientation × count. The artillery wagon adds `cannon_base_pictures` and `cannon_barrel_pictures`.
- Spacing is `joint_distance` 4 + `connection_distance` 3 = 7 tiles per vehicle.
- `vertical_selection_shift` and the elevated shadow (`utility-constants.train_on_elevated_rail_shadow_shift_multiplier`) also matter.

**What the app does now.** `EntityGraphics.SpecialTypes` lists every rail type, signal and vehicle, and draws them as icons until their renderers exist. `Flipping.cs` already flips rails: straight rails and supports keep their axis, and curves and half-diagonals reflect plus two steps (checked in game). `PlacedTurn` (`Prototypes.FixedOncePlaced`) keeps placed rails, signals, stops, ramps and supports from turning. `NeverFlips` covers stops and signals. `Styles.cs` gives rails a colour family.

## 3. Rolling stock and schedules in blueprints

**Rolling stock** (`BlueprintEntity`, variant groups `locomotive`, `cargo-wagon`, `fluid-wagon`, `artillery-wagon`, `infinity-cargo-wagon`):
- No `direction`. Instead `orientation` (`RealOrientation`: a float in [0, 1), 0 = north, clockwise, 0.25 = east). `position` is the vehicle's centre on the track and can be fractional.
- Other fields:
  - `color` and `copy_color_from_train_stop` (the locomotive's prototype `default_copy_color_from_train_stop` is true)
  - `enable_logistics_while_moving`
  - `grid` (`BlueprintEquipment[]`)
  - `items` (`BlueprintInsertPlan[]`: fuel, ammo)
  - cargo `inventory` (`BlueprintInventoryWithFilters`: `bar`, `filters`)
  - artillery `artillery_auto_targeting`
- `stock_connections` (`BlueprintRollingStockConnection {stock, front, back}`, entity numbers). The API lists it per entity, but its own field `stock` suggests a top-level array in the exported string. Confirm by export (probe 7).
- **Relation to rails:** a vehicle can only be built on a rail under its position, with its orientation along the track there. Pasting snaps it onto the rail. A locomotive placed within `max_snap_to_train_stop_distance` (3) of a stop snaps to the stop. Collision layer `train`, or `elevated_train` on elevated track (`/transition` on ramps).
- None of the user's ~230 blueprints holds rolling stock or a train schedule. Test cases must be made (probe 7).

**Schedules.** These use the same top-level `schedules` as hubs, already handled by `Schedules` in `Blueprint.Format/Edits.cs` (m4-design-space §4, confirmed for hubs in game): `schedules: [{ locomotives: [entity numbers], schedule: { records, interrupts, group? } }]`.
- `BlueprintScheduleRecord`: `station`, `wait_conditions`, `temporary`, `created_by_interrupt`, `allows_unloading`.
- `BlueprintScheduleInterrupt`: `name`, `conditions`, `targets` (records), `inside_interrupt`.
- `WaitCondition`:
  - `type` (`WaitConditionType`: time, inactivity, full, empty, not_empty, item_count, fluid_count, circuit, robots_inactive, passenger_present/not_present, fuel_item_count_all/any, fuel_full, destination_full_or_no_path, specific_destination_full/not_full, at_station, not_at_station, damage_taken, plus the platform ones)
  - `compare_type` (and/or, default and)
  - `condition` (a `CircuitCondition`, or an item pair for fuel types)
  - `ticks`, `station`, `planet`, `damage`
- Defaults: `utility-constants.train_time_wait_condition_default` 1800 ticks and `train_inactivity_wait_condition_default` 300.
- `schedule.group` is the train group (2.1).
- **Train stop fields:** `station`, `color`, `manual_trains_limit`, `priority` (all in the library), plus `TrainStopBlueprintControlBehavior`. The window already exists (M4 step 4a).

## 4. Placement rules

- **Collision masks** (`utility-constants.default_collision_masks`):
  - Ground rails: `floor, item, object, rail, water_tile, is_lower_object`.
  - Elevated rails: only `elevated_rail`, so they pass over ground buildings. `Placement` already compares masks.
  - Ramp: `elevated_rail, object, rail, rail_support`.
  - Support: `object, rail, rail_support`.
  - Signals: `floor, item, rail, water_tile` (elevated: `elevated_rail`).
  - Stop: `item, object, player, water_tile`.
- Rails share the `rail` layer yet cross each other. The engine special-cases rail-on-rail overlap (crossings allowed, an identical piece refused, near-misses unclear). Probe 9.
- **Grid:** every piece at its parity (§1). The hand should snap to it and offer only valid directions on R.
- **Signals:** only at a signal spot of a rail end (`*_signal_location`), with `rail_layer` from the rail there. The 0.4 × 0.4 collision is hard-coded.
- **Train stops:** beside a straight orthogonal ground rail, 2 tiles to its right. Stops on elevated track are believed not allowed (probe 10).
- **Ramps:**
  - `tile_buildability_rules`: the low end (`area {{-1.8,4.2},{1.8,7.8}}` for north) needs ground, not water. Already checked by M2 step 4.
  - `support_range` 9; supports `support_range` 11 and `snap_to_spots_distance` 3 (flag `snap-to-rail-support-spot`).
  - Elevated rail must be held up within range of a support or ramp. How the range is measured is probe 8.
- **Surface:** all rail prototypes need `gravity ≥ 1` (none on platforms). This is already enforced by `surface_conditions`.
- **The planner item `rail`** (`rail-planner`):
  - `rails` lists all eight ground and elevated pieces plus `rail-ramp`. One item lays both layers.
  - `support: rail-support` (the planner places supports itself).
  - `manual_length_limit` 22.5 (the default is 8·2+1.41+0.5).
  - `utility-constants.manual_rail_building_reach_modifier` 3.
  - A second planner item, `rail-ramp`, places ramps.
  - Costs: `extra_planner_penalty` is 0.5 on curves and ramp and 0 on half-diagonal. `extra_planner_goal_penalty` is −4 on straight (ending on a straight is favoured). That points to a cheapest-path search over `get_rail_extensions`, with cost ≈ `rail_length` + penalties. The algorithm itself is not documented.
- **No script API runs the planner in a normal save.** Only `LuaSimulation` (tips-and-tricks and Factoriopedia simulations) drives it: `activate_rail_planner`, `move_cursor`, and `raw_build_from_cursor`, which appears in `data/base/prototypes/tips-and-tricks-simulations.lua` `rail_building`.

## 5. Test blueprints in the user's library (`C:\My\factorio\blueprints`)

| Path | Exercises |
|---|---|
| `Train Stuff\MIN-RADIUS.txt` | the smallest case: one 90° turn (2 straight, 2 A, 2 B) |
| `Train Stuff\MIN-RADIUS-PAIR.txt` | two parallel minimum turns |
| `Train Stuff\Off-Ramp.txt`, `On-Ramp.txt` | S-bend: curved-a + half-diagonal |
| `Train Stuff\Right Angle Junction.txt` | every curve direction; 6 signals |
| `Train Stuff\Round About Juntion.txt`, `Round-About 2.txt`, `Round-About3.txt` | full circles of A/B; chain signals |
| `Train Stuff\1-1 x 6 Station.txt`, `Block-Spur 1-1.txt` | half-diagonals, odd-direction signals, 6 stops |
| `Train Stuff\Minimum Spur.txt`, `1-4 Spur Left.txt` | stop + rail and chain signal on a spur |
| `Train Stuff\1-1 Station.txt` … `1-4 Station.txt`, `1-1 Tank Station Loader/Unloader.txt` | stops with names, limits, colour |
| `Train Stuff\Safe Crossing.txt` | a lone signal with circuit settings |
| `Train Stuff\Ramp.txt` | 2 rail ramps + elevated straight |
| `Train Stuff\Raise Section.txt`, `Unnamed blueprint.txt` | elevated straight + supports |
| `Train Stuff\Raised 90.txt` | elevated curves, 14 supports |
| `Train Stuff\Raised Round-about.txt` | elevated loop with elevated signals (`rail_layer: "elevated"`) |
| `City Blocks\Round-About-Block.txt`, `Basic Block.txt` | rails under snap-to-grid / absolute snapping |
| `Science\Science Lab.txt` | rails and a stop inside a factory build |

None holds locomotives, wagons, schedules, legacy rails or diagonal train stops.

## 6. For one batched unattended probe run (tools/m5-probe)

1. **Geometry table.** On a fresh surface, build each of the 8 ground and 8 elevated pieces in each valid direction, and the ramp ×4. Write out:
   - for each piece: `rail_length` and `bounding_box`;
   - for each end (front and back): `location` (position, direction), the four signal locations, and `get_rail_extensions(rail)`;
   - `get_connected_rail` for each connection direction.

   This is the planner's and the signals' data. It goes in code as a table, checked by tests.
2. **The planner's choice of curves.** Script cannot drive the planner in a save. Options:
   - (a) A dev-only mod whose tips-and-tricks simulation drives `activate_rail_planner`, `move_cursor` and `raw_build_from_cursor` for a list of start and goal pairs, then writes the rails it built (whether `helpers.write_file` works in a simulation is untested).
   - (b) The user drags a fixed list of 10–15 start-to-cursor cases in a fresh save, then the run exports them.

   Either way, the result gives cases the designer's search (extensions + `rail_length` + `extra_planner_penalty` / `extra_planner_goal_penalty`) must reproduce. Also record how the drag's end is chosen: the goal's direction from the cursor, and when it prefers diagonals.
3. **Variations.** Game screenshots (`tools/game-capture`) of a long straight, a diagonal and a curve run, to see whether the metals/ties variation follows position (and how).
4. **Endings.** Whether rail endings draw on every unconnected end, including ghosts and pasted blueprints.
5. **Train stop layers.** The render layers of `rail_overlay_animations` and `animations`, compared with a screenshot.
6. **Signal pictures.** Which of the 12 alignment slots a signal takes (turn kind; is X0Y0 `floor(x) mod 2`?), and the elevated set's 25-direction mapping. Screenshots of signals on straight, diagonal, curve and elevated track.
7. **Trains in blueprints.** Export a blueprint holding: a 2-1-1 train (fuel, a coloured locomotive, a cargo wagon with filters and a bar, a fluid wagon, an artillery wagon, an equipment grid if any), on straight, diagonal and curve track and on a ramp. Give it a schedule with interrupts, a group and several wait-condition types. This confirms `orientation`, the shape of `stock_connections` and `schedules`, and that it pastes back as written.
8. **Supports.** How far elevated track may run from a support or ramp (`support_range`: along the track, or straight-line), and where the planner puts supports.
9. **Overlaps.** Which rail pieces may overlap: crossings, a duplicate, a near-parallel piece, a ground piece under elevated, a signal on a crossing.
10. **Stops.** Can a train stop go beside elevated or diagonal track? (Believed not.)
11. **Legacy rails.** Import a 1.1 rail blueprint string: what the game makes of it and what it exports.

Items 1, 4–7 and 9–11 can run unattended in one scenario. Items 3, 5 and 6 need screenshots. Item 2 needs either the simulation mod or the user's hands.

## 7. Proposed order of work

Each step is testable on its own, against the game's screenshots or the probe's tables:

1. **Rail data.** Run probe 1. Build `Rails` in GameData: pieces, ends, signal spots and extensions; parity and valid directions; hard-coded collision boxes. Extend `RenderLayers` to the game's full order. Tests: every library rail blueprint's pieces join where the table says, with no unexplained open ends.
2. **Ground rails drawn.** Stone path, ties, backplates and metals on their layers, plus endings at open ends and variations. Check against game captures of `MIN-RADIUS`, `Right Angle Junction` and `1-1 x 6 Station`.
3. **Signals and stops drawn.** Structure frame, alignment slot, rail piece; the stop's overlay, body, top and colour. Uses the same blueprints and `Safe Crossing`.
4. **Elevated rails, ramps and supports drawn,** with fences and elevated signals: `Ramp`, `Raised 90`, `Raised Round-about`.
5. **Placing piece by piece.** Snap to parity; R cycles valid directions; overlap and crossing rules. Signals only at spots (`rail_layer` set), stops only beside straight track. Ramp tile rule and support range. Copy, paste, flip and undo already carry rails; recheck them.
6. **Rolling stock and schedules.** Draw stock from `orientation` (frames, tint, wheels). Round-trip its fields. Snap to rails and stops when placed. Show the train schedule still, reusing the hub's route-plan panel. Uses the blueprints made in probe 7.
7. **Planner I: straight drags** from a rail end or a fresh start, orthogonal and diagonal, within `manual_length_limit`, redrawn as the cursor moves.
8. **Planner II: curves.** A cheapest-path search over the extensions with the game's penalties, matched case by case against probe 2.
9. **Planner III: elevated.** Ramps (the `rail-ramp` planner) and elevated track, with supports placed as the game places them.
10. **Gate.** A rail blueprint from the library looks right next to the game's screenshot and pastes. Track laid with the planner, curves and elevated included, builds in game exactly as drawn (the same blueprint, compared piece for piece).

## Risks

- The geometry and the planner algorithm are engine-only. Everything hangs on probe 1 (exact) and probe 2 (behaviour; no script API in a normal save).
- Rail-on-rail collision is special-cased by the engine. Plain mask comparison would wrongly refuse crossings.
- The app's render-layer list must grow on both sides (below `floor`, above `wires`), and that touches every existing drawing.
- No rolling-stock or schedule test data exists yet.
