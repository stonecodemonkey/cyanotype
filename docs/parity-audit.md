# Parity audit: entities and editors in a blueprint

Asked by the user (2026-12-25), after M5: has the designer reached parity with the game for the entities and editors used in a blueprint? Three read-only audits ran in parallel, each against the game's own data (the prototype dump, `runtime-api.json`, the locale), the user's library (268 strings, about 180,000 entities) and the code; nothing was built, run or checked in the game. Their tables are the appendices. Claude checked the sharpest claims against the code and the API docs before writing this summary (marked *verified*).

## Answer

**Not yet.** The designer is at parity for what a blueprint *contains*: entities drawn, placed, turned and flipped as the game does them (64 of 80 placeable types done), every entity's fields kept on a round trip, and the game's windows for 44 of 62 entity types; rails, trains, schedules, wires, tiles and the tools that act on them (copy, cut, paste, turn and flip in hand, forced and super-forced build, settings paste) match. The gaps are at the edges: **the blueprint item itself** (icons, description, grid, parameters: no editor at all), **quality comparators and parameter signals in filters**, **cars, tanks and spidertrons**, and a handful of looks. One gap writes wrong data today (gap 1).

## Gaps, ranked

### A. Wrong or lost data (fix first)

1. **A normal-quality filter is written as "any quality"** (*verified*). The inserter's `SetFilter` (`MainWindow.BuildingTypes.cs`) writes a normal pick as a bare `{index, name}`. The API's `ItemFilter`: a table filter's quality "defaults to empty, so any quality items will match the filter". The game writes `quality: "normal", comparator: "="` (1,469 filters in the library). So a designer-made normal filter lets every quality through. Check the splitter's and other filter writers the same way. With it: the item picker has no comparator and no "any quality" (the library has 74 bulk-inserter filters at ≥ rare/epic/legendary and about 30 splitter filters with ≥ or >), and picking again turns a `≥` filter into `=`. Set request's comparator dropdown can be reused.
2. **The deconstruction planner drops a filter's quality and comparator on edit**: `SetFilter` (`Planners.cs`) rewrites a slot as `{name, index}`.
3. **A copy drops the blueprint's `parameters`** (*verified*: `HeldBlueprint` never reads them), so pasted buildings keep unresolved `parameter-N` recipes and filters with no parameter list in the target.

### B. The blueprint item has no editor (the user's library uses it)

4. **Icons, description, label colour.** No blueprint setup window: the header shows the name and Surface only. New blueprints and copies get no icons, and nothing fills them from the contents as the game does (the game's setup window refuses a blueprint with no icon). 218 of the library's blueprints have icons, 42 descriptions. Books' and planners' icons and descriptions likewise. Descriptions are searched but never shown.
5. **Parameters** (8 blueprints: the crushers, Item Filter, Line Filter, Diverter, Recycle Branch, one unnamed). No Parameters tab (`[gui-blueprint-parametrisation]`: variables, formulas, ingredient/product-of), no parametrised-build prompt on paste, and no picker offers `parameter-N` signals (`Signals.cs` drops `parameter` prototypes).
6. **Snap to grid and absolute snapping** (*verified*: nothing in `src` reads `snap-to-grid`, `absolute-snapping` or `position-relative-to-grid`). The two City Blocks (100×100), the two Extensions (16×24) and Basic Block (absolute) paste by 1 or 2 tiles instead of on their grid; no grid is drawn, no settings.

### C. Blueprintable in the game, not in the designer

7. **Car, tank, spidertron** (*verified*: `NotInBlueprints` in `Prototypes.cs` keeps them out of the palette). Icon and box, not placeable, no window (equipment grid, ammo and trunk with filters, spidertron requests, auto-targeting, colour). m4-design §5.12 deferred them to M5; M5 closed without them. None in the library.
8. **The landing pad's unloading bay (new in 2.1) can't turn** (*verified*: the dump gives it `has_direction: true`; `NeverTurn` holds the whole `cargo-bay` type). **Fixed 2026-12-25** ([vehicles.md](vehicles.md) §6).
9. **Planner details**: the upgrade planner's From offers any quality only; no module settings (`module_filter`, `module_limit`, `module_slots`, kept but not shown).
10. **The blueprint tool** (built 2026-12-26, [blueprint-tool.md](blueprint-tool.md)): no include toggles (tiles, modules, fuel, station names, trains); a selection becomes a library blueprint only through the clipboard; no components list.

### D. Looks

11. **Next release (the user, 2026-12-26: cosmetics; [backlog.md](backlog.md)).** Agricultural tower without its crane; asteroid collector without its arms; display panel blank (the game draws its icon and text); ~~fusion reactor's links to neighbours~~ (done 2026-12-29); roboport `base_patch`; pump `glass_pictures`/`fluid_animation`; loaders' and linked belts' structure (hidden types).
12. **Next release (the user, 2026-12-26: cosmetics; [backlog.md](backlog.md)).** Alt mode leftovers (m4-plan): pump and fluid arrows, the blacklist mark, alt mode on a blueprint in hand, multi-layer icons, train stop names, loader, wagon and lane-splitter filters.

### E. Low impact

13. **A future release (the user, 2026-12-26).** Hidden and editor-only types (loaders, valves, lane splitter, infinity chest/pipe/wagon, linked chest/belt, heat and energy interfaces) open Fields, where only `tags` can be edited: every game field is read-only.
14. The hub's `control_behavior.request_from` not shown (not in any spec; whether the game's panel shows it is unchecked); a designer-placed asteroid collector gets no `result-inventory` (the game writes it; probably not required); new blueprints stamped version 2.0.0.0, not the install's; a planner string pasted on the canvas is refused; a book in hand can't cycle; the upgrade planner can't be applied to a stored blueprint or book.
    - **The user's calls (2026-12-26):** the version stamp and a planner string pasted on the canvas, **yes**; a book in hand cycling, **no**; the upgrade planner on a stored blueprint or book, **no** (users upgrade each blueprint in the designer; a later release if it is asked for); the hub's `request_from` and the asteroid collector's `result-inventory`, **test in the game first**.
    - **Done (2026-12-26, docs/small-functions.md):** the version stamp, the pasted planner, the hub's Planet / Platforms / All with Controlled by circuit network; the collector needs nothing (the game writes no `result-inventory` for an empty one). Tested by the user.
15. Housekeeping: `docs/settings-checklist.md` still says "To do" on rows M4 built. **Done 2026-12-26**: every row checked by its field name in the code and marked done.

### Still to check

**Settled 2026-12-26 (the user):** plants (`tree-plant`, `yumako-tree`, `jellystem`, the agricultural tower's farmed plants) don't go in blueprints: the tower plants them, and the palette already leaves them out (seeds not offered); nothing to build. The rest are cosmetic and move to the next release ([backlog.md](backlog.md)): the combinator operator symbols and the silo's arms at rest on an idle or ghost building; when the big drill uses `wet_mining_graphics_set`; the lane splitter's look against the game's; whether the library tree draws rich text in labels.

## Proposed order (each with its own spec, per the project's rules)

1. **Filters and quality** (gaps 1 and 2; spec [quality-filters.md](quality-filters.md); **done 2026-12-25**, checked in the game): comparator and any-quality in the item picker, normal written as the game writes it, planner filters kept whole. Small, and gap 1 writes wrong data today.
2. **Blueprint setup window** (gaps 4 to 6, and gap 3, moved here from item 1: what a copy and a paste do with `parameters` belongs with the Parameters tab): name, icons (filled from contents as the game does), description, grid settings, the Parameters tab, with the parametrised paste and grid snapping on the canvas.
3. **Vehicles** (gap 7), with the unloading bay's turning (gap 8).
4. **Planner and blueprint-tool details** (gaps 9, 10; **done 2026-12-26**), then looks and alt mode (11, 12: cosmetics, moved to the next release by the user, 2026-12-26), then the rest: the functional items of gaps 13 and 14.


## Appendix 1: entities (drawing, placing, turning, flipping, alt mode)
Read-only audit, 2026-12-25, branch `m0-speed-spike` at `8e01b52`. Sources: the dump at `%APPDATA%\Factorio\script-output\data-raw-dump.json` (base, space-age, quality, elevated-rails, recycler, and the user's enabled mods), and the code under `src/`. Nothing was built or run. Nothing was checked in the game.

### How the designer handles entities (the generic path)

- **Drawing**: `EntityGraphics.Read` (src/Blueprint.GameData/EntityGraphics.cs) has a per-type slot table. It draws frame 0 at rest, plus `always_draw` working visualisations (status lamps left out), `integration_patch`, cargo hatches, `graphics_set_flipped` (mirrored), and the circuit connector once wired. Types in `SpecialTypes` get their own renderers: belts, undergrounds and splitters (`Belts.cs`, `BeltShapes`), pipes and heat pipes (`Pipes.cs`), walls and gates (`Walls.cs`), inserters (`Inserters.cs`), rails (`RailArt`, `RailSupportArt`), signals (`SignalArt`) and rolling stock (`RollingStock.cs`). A special type with no renderer draws as **icon + box**: loader, loader-1x1, linked-belt, car, spider-vehicle, plant (Scene.cs `Layout`, sprites null → icon).
- **Placing**: Placement.cs `Placement.Check` applies surface conditions, the collision mask against tiles and `tile_buildability_rules` (foundation, the thruster's and the collector's clear cells, the offshore pump's water). Entity-against-entity collision uses masks, with rail exceptions (gate across track, signals, ramps; MainWindow.Surface.cs `CheckPlacement`). Fast replace uses `fast_replaceable_group` (`ReplaceTarget`). Ctrl+Shift+click is super-forced build. `build_grid_size` is read, forced to 2 for the train stop and cargo bay. Rails, signals and stops have their own hand logic (MainWindow.Rails.cs, Signals.cs, Trains.cs).
- **Turn/flip**: `Prototypes.DirectionsOf` (flags, `two_direction_only`, turret base direction, sprites that differ by direction, fluid boxes) and `PlacedTurnOf`; `Flipping.Flip` and `TurnInBlueprint`. Per their doc comments, these were checked in the game (2026-12-19) for every placeable building.
- **Alt mode**: AltMarks.cs and AltMode.cs show recipe plus recipe quality, fluids at connections, modules (`icons_positioning`), inserter filters, splitter priorities and filter, the drill output arrow, and quality badges. m4-plan step 1 lists what is "not yet": alt mode in hand, pump and fluid arrows, the blacklist mark, multi-layer icons.

### Summary (by prototype type, vanilla SA + quality + elevated rails, 80 types)

| status | types |
|---|---|
| done (sprites as the game's, game's place rules, turn/flip checked in game) | 64 |
| partial (drawn, but a visible part of the game's look is missing, or one rule is off) | 8 (7 since 2026-12-29: fusion-reactor done): agricultural-tower, asteroid-collector, fusion-reactor, display-panel, cargo-bay (unloading bay), roboport, lane-splitter (unknown look), arithmetic/decider symbols (unknown) |
| generic (icon + box only) | 5: car, spider-vehicle, loader (incl. loader-1x1), linked-belt, plant |
| out of scope / correct to exclude | robots (construction, logistic, combat): never in blueprints, excluded (`NotInBlueprints`, `SpecialTypes`); the crash-site wrecks are `not-blueprintable` |
| unknown | plant (whether blueprints can hold planted trees; m4-design §4 says it is still to check); combinator operator symbols at rest |

Hidden (editor-only) prototypes: bottomless-chest, infinity-chest, infinity-pipe, infinity-cargo-wagon, linked-chest, linked-belt, proxy-container, heat-interface, electric-energy-interface, burner-generator, simple-entity-with-force/-owner, lane-splitter, the loaders, the 2.1 valves. Most are drawn by the generic picture path. The loaders and linked-belt are not.

Mods' prototypes in the dump (generic support, mod-support.md; noted only): ratio-combinator (arithmetic-combinator), ratio-wagon-reader (constant-combinator, drawn by its `integration_patch`), ratio-billboard-large/medium/xl (lamp). billboard-lab, platform-lab and creative-mod are disabled in mod-list.json.

### Table

Draw / place / turn+flip / alt: D = done, P = partial, G = generic icon+box, M = missing, U = unknown, — = not applicable.

| type | prototypes | draw | place | turn/flip | alt | notes / evidence |
|---|---|---|---|---|---|---|
| transport-belt | transport-belt, fast-, express-, turbo- | D | D | D | — | `BeltArt`, `BeltShapes`; bends; drag stays in line (m2 step 3); reader rails drawn (`BeltReaders`) |
| underground-belt | 4 tiers | D | D | D | — | `UndergroundArt`; pairs in hand; PlacedTurn.Flip swaps entrance and exit |
| splitter | 4 tiers | D | D | D | D | `SplitterArt`; alt shows priorities and filter. m4-plan: a lone splitter's chevrons are yellow where the game's are dark |
| lane-splitter (hidden, 2.1) | lane-splitter | U | D | D | M | uses `SplitterArt` (Prototypes.cs:611) and is in Scene's conveyor switch; nothing compares it with the game; alt runs only for `"splitter"` (AltMarks.cs:58) |
| loader / loader-1x1 (hidden) | loader, fast-, express-, turbo-loader | **G** | D (generic) | D (4 ways, TurningSpecialTypes) | M | in `SpecialTypes` with no renderer: icon + facing arrow. `structure` and `belt_animation_set` are never read; input/output (`type`) not shown; no filters in alt |
| linked-belt (hidden) | linked-belt | **G** | D (generic) | D | — | as loaders; `structure` not read |
| pipe, infinity-pipe | pipe, infinity-pipe | D | D | — | D | `PipeArt`; joins and windows checked against the game's shots (m3 step 1) |
| pipe-to-ground | pipe-to-ground | D | D | D | D | pairs in hand, reach `UndergroundReach` |
| pump | pump | D | D | D | P | `animations`; `glass_pictures` and `fluid_animation` not read (minor); m4-plan: pump arrows not in alt |
| valve (2.1, hidden) | one-way-, overflow-, top-up-valve | D | D | D | — | `animations` |
| storage-tank | storage-tank | D | D | D (two_direction_only; the flip is a quarter turn) | D | |
| offshore-pump | offshore-pump | D | D | D (fixed once placed) | — | `tile_buildability_rules` need water; a planet's ground beyond the blueprint's own tiles is unknown, so it isn't checked there (Placement.cs doc) |
| heat-pipe | heat-pipe | D | D | — | — | `PipeArt.ReadHeat`; patches checked against a shot (m3 step 2) |
| reactor | nuclear-reactor, heating-tower | D | D | D | — | `lower_layer_picture` + `picture`; heat connection patches (FluidPorts.cs:161) |
| boiler | boiler, heat-exchanger | D | D | D | D | `pictures.{dir}.structure` |
| generator | steam-engine, steam-turbine | D | D | D (2-way, fixed once placed) | D | `pictures.{dir}` with north/east fallback |
| burner-generator (hidden) | burner-generator | D | D | D | — | `animation` |
| fusion-reactor | fusion-reactor | **P** | D | D | D | `graphics_set.structure` only; `connections_graphics` / `direction_to_connections_graphics` (the plasma links to neighbours) never read (no grep hit) |
| fusion-generator | fusion-generator | D | D | D | D | `{dir}_graphics_set.animation` |
| solar-panel | solar-panel | D | D | — | — | |
| accumulator | accumulator | D | D | — | — | `chargable_graphics.picture` |
| lightning-attractor | lightning-rod, lightning-collector | D | D | — | — | `chargable_graphics.picture` |
| electric-pole | small, medium, big, substation | D | D | — (facing from wires, `PoleFacing`) | — | copper auto-wiring, reach, supply areas (m2 5b); wire sag (`WireSag`) |
| power-switch | power-switch | D | D | — | — | two copper sides |
| electric-energy-interface, heat-interface (hidden) | 1 each | D (generic slots) | D | D | — | |
| assembling-machine | assembler 1-3, chemical plant, refinery, centrifuge, foundry, EM plant, cryo plant, biochamber, crusher, captive biter spawner | D | D | D (NeedsRecipe where `fluid_boxes_off_when_no_fluid_recipe`; mirroring) | D | `graphics_set.animation|idle_animation` + always_draw visualisations; crusher `integration_patch`; `graphics_set_flipped` for the recycler and drills |
| furnace | stone, steel, electric furnace, recycler | D | D | D | D | |
| rocket-silo | rocket-silo | D | D | — | D | shadow, doors and base sprites; arms (`arm_0x_*`) not drawn; whether the game shows them at rest is unknown |
| mining-drill | burner, electric, big drill, pumpjack | D | D | D (mirror) | D | output arrow; `integration_patch` (big drill); `wet_mining_graphics_set` not read (U: when the game uses it) |
| agricultural-tower | agricultural-tower | **P** | D | — | D | `graphics_set.animation` only; the `crane` (its `parts`) is never read (no grep hit), so the crane on top is missing |
| asteroid-collector | asteroid-collector | **P** | D (clear-cell rule) | D (fixed once placed) | — | only `graphics_set.animation`; `below_arm_pictures`, `below_ground_pictures`, `arm_head_animation`, `arm_head_top_animation`, `arm_link` never read: no arms |
| thruster | thruster | D | D (flame path rule) | D (no flip in a blueprint, `NeverFlips`) | — | |
| lab | lab, biolab | D | D | — | D | `off_animation` |
| beacon | beacon | D | D | — | D | `animation_list` with always_draw=false parts skipped |
| radar | radar | D | D | — (NeverTurn) | — | `integration_patch` |
| roboport | roboport | **P** (minor) | D | — | — | `base`, door up/down; `base_patch` never read (no grep hit) |
| container, logistic-container | wooden, iron, steel chest; 5 logistic chests | D | D | — | U | the game's alt mode on requester and buffer requests: not shown by the designer; whether the game shows them on ghosts is unknown |
| infinity-container, linked-container, proxy-container (hidden) | infinity-chest, linked-chest, proxy-container, bottomless-chest | D (generic) | D | — | — | |
| inserter | burner, inserter, long, fast, bulk, stack | D | D | D (mirror) | D (filters) | `InserterArt`: arm at rest, pickup and drop marks (m3 step 4) |
| wall, gate | stone-wall, gate | D | D (gate across straight track) | D (gate 2-way) | — | `WallArt`, `GateArt`, red lights, fast replace of wall by gate |
| ammo-turret | gun, rocket, railgun turret | D | D | D (railgun has `turret_base_has_direction`; others none) | — | `base_visualisation` + `folded_animation` |
| electric-turret | laser, tesla turret | D | D | — | — | |
| fluid-turret | flamethrower-turret | D | D | D (`turret_base_has_direction`) | — | |
| artillery-turret | artillery-turret | D | D | — | — | base, cannon base, barrel |
| land-mine | land-mine | D | D | — | — | `picture_set` |
| constant-, arithmetic-, decider-, selector-combinator | 1 each | D (U: operator symbols) | D | D (AlwaysTurn) | — | `sprites`; `*_symbol_sprites` never read; whether the game shows the operator on an unpowered or ghost combinator is unknown |
| display-panel | display-panel | **P** | D | — | — | `sprites` only; the panel's chosen icon (`icon_draw_specification`) and text are not drawn on it in the world (the game shows them) |
| programmable-speaker | programmable-speaker | D | D | — | — | |
| lamp | small-lamp | D | D | — | — | `picture_off` (unlit, as a ghost) |
| train-stop | train-stop | D | D (beside straight track, grid 2) | D (fixed once placed, no blueprint flip) | M | rail overlay, top tinted by `color`; the game's alt/station name label is not drawn (not found in code) |
| rail-signal, rail-chain-signal | 1 each | D | D (spot rules, ground and elevated) | D | — | `SignalArt` |
| straight-, curved-a/b, half-diagonal rail (+ elevated) | via rail planner | D | D (planner, joins, arrows) | D (fixed once placed; flip by `CurvedRails`) | — | stage A and D done; zoomed out, a centre line |
| rail-ramp, rail-support | 1 each | D | D (ramp box from the API; support snap) | D | — | stage D check matched the game's shots, except the straights' random fence arches |
| legacy-straight-rail, legacy-curved-rail | (1.1 imports) | G | — | — | — | out of scope by m5-plan: round trip only |
| locomotive, cargo/fluid/artillery wagon, infinity-cargo-wagon | 5 | D | D (snap to track, join, fast replace in type) | D (R) | U | `RollingStockArt`, stage B; wagon filters in alt not found |
| car | car, tank | **G** | **M** | **M** | — | `SpecialTypes` with no renderer; `NotInBlueprints` keeps them out of the palette; `RollingStockArt.Read` covers only train types (RollingStock.cs:100). m4-design §5.12 says "M5 adds them to the palette"; m5-plan never mentions them |
| spider-vehicle | spidertron | **G** | **M** | **M** | — | as car (legs, `graphics_set` body, color) |
| plant | tree-plant, yumako-tree, jellystem | G | M (seeds not offered) | — | — | U whether blueprints hold plants (m4-design §4, still to check) |
| cargo-landing-pad, space-platform-hub, cargo-bay | landing pad, hub, cargo-bay | D | D (grid 2 for bays) | — | — | connection tilesets, bridges, platform look of the bay, hatches |
| cargo-bay | landing-pad-unloading-bay (2.1) | **P** | D | **M** | — | the dump has `has_direction: true` and a north/east/south/west `picture`, but `cargo-bay` is in `NeverTurn` (Prototypes.cs:856) and `has_direction` is never read, so it draws one way and R does nothing. Flipping.cs's doc names it as the one mismatch of the in-game turn check |
| simple-entity-with-force/-owner (hidden) | 2 | D (generic) | D | U | — | |
| robots | construction-, logistic-robot | — | — | — | — | correctly excluded |

### Gaps, ranked by how likely a user meets them

1. **Car, tank, spidertron: icon + box, not in the palette, not placeable, can't turn.** These are vanilla and reachable in normal play, and blueprints hold them (m4-design §5.12, B7). m4-design §5.12 promised them for M5 with rolling stock. m5-plan and the code never picked them up: `NotInBlueprints` and `SpecialTypes` in Prototypes.cs and EntityGraphics.cs, and RollingStock.cs:100 lists train types only. They need: drawing at `orientation` (car `animation` and `turret_animation`; spidertron `graphics_set` body plus legs), placing off-grid, R by orientation, flip, and a window (the fallback for now). **Stage V1 built 2026-12-25** ([vehicles.md](vehicles.md)): drawing, palette, placing, turning; windows and grid to come.
2. **landing-pad-unloading-bay (2.1) doesn't turn and always draws its north picture.** `has_direction` isn't read and `cargo-bay` is in `NeverTurn`. Anyone building a landing pad in 2.1 meets it.
3. **Agricultural tower without its crane.** `crane.parts` is not drawn. Common on Gleba.
4. **Asteroid collector without its arms.** `below_arm_pictures`, `below_ground_pictures`, `arm_head_*` and `arm_link` are not drawn. Common on every platform.
5. **Display panel doesn't show its chosen icon or text in the world.** The game draws them; in the designer the panel looks blank.
6. **Fusion reactor's connection graphics (plasma links to generators and reactors) not drawn.** `connections_graphics` and `direction_to_connections_graphics` are never read. Late game. **Fixed 2026-12-29** (`ReactorLinks`): the links are part of the body, so the reactor had holes; a generator's arms (`fluid_input_graphics`) too, drawn where an input is joined.
7. **Train stop names**: the game's station name label isn't drawn (alt). Unknown whether it's wanted in the designer.
8. **Alt-mode leftovers** (m4-plan step 1 "not yet", still open): pump and fluid arrows, the filter blacklist mark, alt on a blueprint in hand, multi-layer icons. Not found: loader and wagon filters in alt, lane-splitter alt, requester requests (unknown whether the game shows these on ghosts).
9. **Roboport `base_patch`, pump `glass_pictures`/`fluid_animation`**: minor missing layers.
10. **Loaders and linked belts (hidden, editor only)**: icon + arrow; `structure` is not drawn and input/output is not shown. Meets only editor and cheat users, and blueprints from them.
11. **Unknown, to check against the game's shots**: combinator operator symbols at rest; rocket silo arms at rest; the big drill's `wet_mining_graphics_set`; lane splitter's look; whether blueprints hold plants.
12. **Legacy 1.1 rails**: drawn generic. m5-plan keeps them round-trip only, by design.

Not found to be gaps: placement (generic collision masks, surface conditions, tile rules, fast replace, super-forced build) and turn/flip (checked in game for every placeable building, Flipping.cs) cover every other type above. The one in-game turn mismatch on record is the unloading bay (gap 2).

## Appendix 2: entity fields and their editors
Read-only audit, 2026-12-25, branch `m0-speed-spike` at `8e01b52`. Scope: each entity's blueprint fields and the windows, circuit and logistic panels and pickers that set them. Not covered here: drawing and placement, wires, and blueprint-level fields (label, icons, parameters, books).

### Sources used

- API: `doc-html/runtime-api.json`, the `BlueprintEntity` concept. It has 62 type-variant groups and every `*BlueprintControlBehavior` concept, and the field list was dumped from it with Python. `create_blueprint` documents `include_modules` and `include_fuel` ("train fuel"), so the game's own blueprints carry insert plans only for modules and train fuel.
- Library: 268 decoded strings (`C:\My\factorio\blueprints` and `samples/`), about 180k entities. Every key path was collected per prototype type (scratch scripts `lib.py` and `vals.py`, with their output in `libpaths.json`).
- Code: every literal blueprint key from the API was grepped through `src/` (output in `grep.txt`). The windows read were `MainWindow.BuildingWindow.cs`, `.BuildingTypes.cs`, `.OtherTypes.cs`, `.MoreTypes.cs`, `.Combinators.cs`, `.Logistics.cs`, `.Platform.cs`, `.TrainWindows.cs` and `.Fields.cs`, plus `Format/Model.cs`, `Format/FieldEdits.cs`, `GameData/WindowCoverage.cs`, `PlacedDefaults.cs`, `SettingsPaste.cs` and `Signals.cs`.
- Docs: `settings-checklist.md`, `m4-design.md` (§5.12 and §9), `m4-design-space.md` and `m5-plan.md` (§5 B1 and B6).

### Ground rules confirmed

- **Kept (round trip): done for every field of every type.** `Format/Model.cs` is a thin view over `JsonObject`, and its setters write only on change. Tests: `RoundTripTests.TheWholeLibraryComesBackUnchanged`, `SampleComesBackUnchanged` and `UnknownFieldsSurviveAnEdit`. The "kept" column below is therefore yes everywhere and is left out of the table.
- **The `{ }` Fields view is read-only for game fields.** `FieldEdits.Editable(path)` is `path.Count >= 2 && path[0] is "tags"`. Fields edits **only `tags`** and shows every other field read-only. The library's JSON view is read-only too (m2-plan). So "generic-only" below means **shown, not editable**: the designer has no way at all to edit those fields.
- **Fallback window** (`WindowCoverage.FallbackTypes`, and the `default:` branch of `ShowSettings`): picture, module slots, and "Its settings are kept as they are; this designer doesn't edit them yet."
- **Defaults and constraints:** `WiredDefaults` (fields the game writes on the first wire), `PlacedDefaults` (combinators, speaker, rolling stock) and the "written only when not default" rules are applied in the M4 and M5 windows, and checked by the probe runs (`tools/m4-probe*`, `m5-*`).
- **Insert plans:** the designer edits modules (crafters 4, drills 2, labs 3, beacon 1, silo 4) and locomotive fuel (inventory 1, with counts). That is exactly what the game itself blueprints (`include_modules` and `include_fuel` = train fuel). Fuel and ammo slots on buildings and turrets are drawn still, which matches the game. Library evidence: every insert plan is modules, plus 2 locomotives with nuclear fuel.
- **`settings-checklist.md` is stale.** Nearly every row still reads "To do", though almost all of it was built in M4 step 2 to step 6. It is not a reliable status source any more.

### Summary (62 API type groups)

| Status | Types |
|---|---|
| **Done**: every game-settable field has a game-shaped editor | 44 |
| **Partial** | 4: inserter, splitter (filter quality comparator), space-platform-hub (`control_behavior.request_from`), asteroid-collector (`result-inventory` not written on placing) |
| **Generic-only** (fallback window and read-only Fields; nothing editable) | 14: car, spider-vehicle, loader, loader-1x1, lane-splitter, valve, infinity-container, infinity-pipe, infinity-cargo-wagon, linked-container, linked-belt, proxy-container, heat-interface, electric-energy-interface |
| Missing (not kept) | 0 |

Another 20 or so types have nothing to set (`WindowKind.Nothing`, correct): poles, generators, solar, fusion, lightning, thruster, cargo bay, gate, plants, rails, ramps and supports.

Cross-cutting:

- **Done:** `quality`, `direction` and `mirror`, modules and train fuel in `items`, `tags` (Fields), `player_description`.
- **Partial:** parameter signals (`parameter-0` to `parameter-9`). They are shown and kept, but **no picker offers them**: `Signals.cs` skips prototypes with `Flag(p, "parameter")` at lines 92 and 106.

### Table

`Lib` = seen in the user's library (entity count of that type). "Shown" and "Edited" refer to the type's own window or panel unless noted.

| Type | Field(s) | Lib | Shown | Edited | Notes / evidence |
|---|---|---|---|---|---|
| all | quality | yes | yes | yes | settings window and palette quality row; alt-mode badge |
| all | direction, mirror | yes | canvas | R, H, V | `Model.cs` Direction and Mirror |
| all | items (modules) | yes (2,661 crafters and more) | yes | yes | `ModuleRow`, `PutModule`, `SetSlot` (`BuildingWindow.cs:478-526`) |
| all | items (fuel and ammo on buildings) | no | still slots | no (matches game) | game blueprints only train fuel (`create_blueprint.include_fuel`); `FuelRows`, turret `StillRow` |
| all | tags | yes (Ratio) | Fields | Fields | `FieldEdits.Editable` |
| all | burner_fuel_inventory | no | Fields (read-only) | no | not seen anywhere; unknown whether the game writes it |
| assembling-machine | recipe, recipe_quality | 2,661 | yes | yes | recipe window by groups, quality row |
| assembling-machine, furnace | control_behavior (enable if, set_recipe, read_contents and include_in_crafting, read_fuel on burners, read_ingredients, read_recipe_finished and signal, read_working and signal, networks), logistic condition | yes | yes | yes | `BuildingTypes.cs:417-427`, `OtherTypes.cs:227-235`, `LogisticPanelFor` |
| rocket-silo | recipe (fixed), modules, use_transitional_requests | 3 | yes | yes | `SiloColumns`; `launch_to_orbit_automatically` kept, no control in the game's window either |
| rocket-silo | cb: read_items_mode, read_launched and launched_signal | no | yes | yes | `MoreTypes.cs:382` |
| lab | modules; cb set_research and conditions (2.1), read_contents, read_research_cost, read_technology_level and signal | 35 | yes | yes | `LabSections`, technology picker; `read_fuel` left out, as the game's panel does |
| mining-drill | modules; cb enable if, circuit_read_resources, circuit_resource_read_mode; logistic | 29 | yes | yes | `filter` (BlueprintMiningDrillFilter): no vanilla drill has `filter_count`, so mods only (read-only Fields) |
| beacon | modules | 97 | yes | yes | |
| agricultural-tower | cb enable if, harvesting and planting conditions, read_contents; logistic | 2 | yes | yes | `MoreTypes.cs:352` |
| asteroid-collector | chunk-filter; cb enable if, circuit_set_filters, circuit_read_contents and include_hands | 925 | yes | yes | picker of chunks |
| asteroid-collector | result-inventory | 925 of 925 | Fields | no | game writes it on every collector (API: non-optional); `PlacedDefaults` doesn't write it on a designer-placed one. Effect unknown |
| transport-belt | cb enable if, circuit_read_hand_contents, circuit_contents_read_mode; logistic | yes | yes | yes | |
| underground-belt | type | yes | canvas | by placement | |
| splitter | input_priority, output_priority | 1,238 | yes | yes | `PriorityRow` |
| splitter | filter (name, quality) | yes | yes | yes | `SplitterSections` |
| splitter | filter.comparator | yes: ≥ ×15, > ×15 of ~214 | quality icon only, no comparator mark | **no** | always writes `"="`; no ≥, >, ≤ or "any quality" in `OpenItemPicker` (`Picker.cs:150`) |
| splitter | cb set_input_side and set_output_side with four side conditions, set_filter | no | yes | yes | `SideConditions` shows the panel defaults unwritten (correct per checklist) |
| inserter | use_filters, filter_mode, filters (name, quality), override_stack_size, spoil_priority | 9,092 | yes | yes | `InserterSections` |
| inserter | filters[].comparator | yes: bulk-inserter ≥ rare, epic, legendary ×74 | quality only | **no** | `SetFilter` (`BuildingTypes.cs:217`) writes `"="` only for a non-normal pick |
| inserter | filters[] at normal quality | game writes `quality:"normal", comparator:"="` (1,469 filters; 1 bare) | yes | written **bare** `{index,name}` | the designer differs from the game and from itself: recipe paste (`SettingsPaste.cs:71`) and wagon filters (`Trains.cs:258`) write `"normal"`, `"="`. A bare filter likely means "any quality" in the game (that is how `request_filters` reads it, m4-design §4.7). **To confirm in game** |
| inserter | pickup_position, drop_position | no | Fields | no | written only by mods and scripts (checklist); correct |
| inserter | cb enable if, circuit_set_filters, circuit_set_stack_size and signal, circuit_read_hand_contents and mode; logistic | yes | yes | yes | |
| container | bar | 176 | yes | yes | `InventoryWithLimit` |
| container | filters | no | Fields | no | script-only in the game (checklist); correct |
| container | cb read_contents, read_empty_slots and signal | yes | yes | yes | |
| logistic-container | bar; request_filters (sections, group, multiplier, active, filters with quality, comparator, max and import_from; trash_not_requested, request_from_buffers); storage filter | 1,076 | yes | yes | `Logistics.cs` Set request, Change logistic group |
| logistic-container | cb circuit_condition_enabled, set_requests, read_contents, read_empty_slots | yes | yes | yes | |
| roboport | request_filters; cb read_items_mode, read_robot_stats and 5 signals | 140 | yes | yes | |
| train-stop | station, color, manual_trains_limit, priority | 59 | yes | yes | `TrainStopHeader`, `TrainStopSections` |
| train-stop | cb enable if, send_to_train, set_trains_limit, set_priority, read_from_train, read_stopped_train, read_trains_count and signals; logistic | no | yes | yes | |
| rail-signal, rail-chain-signal | cb circuit_close_signal and condition, circuit_read_signal and 3 or 4 output signals; rail_layer | 167 | yes | yes (rail_layer by placement) | |
| cargo-landing-pad | bar, request_filters, trash_not_requested; cb set_requests, read_contents, read_empty_slots | 4 | yes | yes | `LandingPadColumns`, `LandingPadCircuit` |
| space-platform-hub | bar, request_filters (orbital: minimum_delivery_count, import_from, request_from), providing_to_other_platforms, request_missing_construction_materials; cb set_requests, send_to_platform, read_* with signals | 42 | yes | yes | `HubColumns`, `HubCircuit`; route plan (schedules) is stage E |
| space-platform-hub | control_behavior.request_from (API: "Defaults to all") | no | Fields | **no** | not in `HubCircuit` or the specs (m4-design-space mentions only the filter-level `request_from`). Unverified whether the game's panel shows it |
| locomotive | color, copy_color_from_train_stop, fuel (items inventory 1), schedule (in `schedules`) | 48 | yes | yes | `TrainWindows.cs`, stage E editor; orientation, stock_connections and enable_logistics_while_moving kept, set by placing |
| locomotive and wagons | grid (equipment) | no | Fields | no | vanilla rolling stock has no grid; mods only |
| cargo-wagon | inventory.filters, inventory.bar | 41 | yes | yes | `CargoWagonColumn`; filters write quality and `"="` (no comparator choice) |
| cargo-wagon, fluid-wagon | color, copy_color_from_train_stop | 41 | drawn | paste only | no swatch in the game's wagon window (m5-plan B6); paste from a stop or locomotive |
| artillery-wagon | artillery_auto_targeting | 2 | yes | yes | shells not settable; the game doesn't blueprint them |
| fluid-wagon | (none) | 1 | message | n/a | the game opens no window |
| power-switch | switch_state; cb enable if; logistic | 7 | yes | yes | |
| accumulator | cb read_charge and output_signal | 6,299 | yes | yes | |
| boiler (and heat exchanger) | cb enable if, read_fuel (boiler); logistic | 166 | yes | yes | |
| reactor (and heating tower) | cb read_fuel, read_temperature and signal | 65 | yes | yes | |
| heat-pipe | cb read_temperature and signal | yes | yes | yes | |
| pipe, pipe-to-ground, storage-tank | cb circuit_mode_of_operation, read_temperature and signal | yes | yes | yes | |
| pump | fluid_filter; cb enable if, set_filter; logistic | 88 | yes | yes | |
| offshore-pump, land-mine | cb enable if; logistic | yes | yes | yes | |
| constant-combinator | cb is_on, sections (any signal, quality, groups, multiplier), player_description | 107 | yes | yes | `ConstantSections`, `SectionsBlock(signals:true)` |
| arithmetic-combinator | cb arithmetic_conditions (signals or constants, operation, networks per operand, output), player_description | 17 | yes | yes | `Format/Combinators.cs`; Ratio's arithmetic opens Fields (a mod's) |
| decider-combinator | cb conditions[] (and/or, networks), outputs[], else_outputs[] (copy_count or constant, networks), player_description | 156 | yes | yes | `DeciderSections`, `OutputRows` |
| selector-combinator | cb operation and every mode's keys (select, count, random, stack size, rocket capacity, quality filter and transfer, select quality, 2.1 time) | 10 | yes | yes | `SelectorSections`; the API concept lists only `operation`, the library holds the rest |
| programmable-speaker | parameters, alert_parameters, cb circuit_condition and circuit_parameters | 4 | yes | yes | `SpeakerSections`, notes play |
| display-panel | text, icon, always_show, show_in_chart; cb parameters[] (messages with conditions) | 5 | yes | yes | `DisplaySections` |
| lamp | color, always_on; cb enable if, use_colors, color_mode, red, green, blue and rgb signals; logistic | 100 | yes | yes | Ratio billboards open Fields (a mod's) |
| ammo-, electric-, fluid-turret, turret | priority-list, ignore-unprioritised; cb enable if, set_priority_list, set_ignore_unlisted_targets and condition, read_ammo (where the panel has it); logistic | 1,158 | yes | yes | `TurretSections`, `MoreTypes.cs:363` |
| artillery-turret | artillery_auto_targeting; cb enable if, read_ammo; logistic | 3 | yes | yes | |
| wall | cb circuit_open_gate and condition, circuit_read_sensor and output_signal | 777 | yes (beside a gate) | yes | |
| radar | cb mode, universe_channel | 4 | yes | yes | `RadarCircuit` |
| **car** (car, tank) | orientation, grid, ammo_inventory, trunk_inventory (filters, bar), request_filters, enable_logistics_while_moving, driver_is_main_gunner, selected_gun_index | no | fallback and Fields | **no** | not in palette (`Prototypes.cs:1013 NotInBlueprints`); m4-design §5.12 deferred it "to M5 with rolling stock", but M5 (stages A to F, done) never took it up |
| **spider-vehicle** | as car, plus color, label, automatic_targeting_parameters (with and without gunner), request_filters (the spidertron's logistic requests) | no | fallback and Fields | **no** | same as car; the item is visible and craftable in vanilla |
| loader, loader-1x1 | type, filters, filter_mode, belt_stack_size_override; cb (enable if, set filters, read transfers) | no | fallback and Fields | no | hidden items in vanilla (dump) |
| lane-splitter | filter, input_priority, output_priority | no | fallback and Fields | no | hidden item |
| valve | valve_threshold_override | no | fallback and Fields | no | hidden items (one-way, overflow, top-up) |
| infinity-container, infinity-cargo-wagon | infinity_settings (filters, remove_unfiltered_items), override_logistic_mode, saved_* , request_filters | no | fallback and Fields | no | editor-only |
| infinity-pipe | infinity_settings (name, mode, percentage, temperature) | no | fallback and Fields | no | editor-only |
| heat-interface | mode, temperature | no | fallback and Fields | no | editor-only |
| electric-energy-interface | buffer_size, power_production, power_usage | no | fallback and Fields | no | editor-only |
| linked-container, linked-belt | link_id; belt_link, type | no | fallback and Fields | no | editor-only |
| proxy-container | cb read_contents, read_empty_slots | no | fallback and Fields | no | hidden |
| any entity | parameter-0 to parameter-9 as a signal, item, recipe or fluid | yes: 8 blueprints (turbo and express splitter filters ×14, requester requests ×10, bulk inserter filters ×8, crusher recipe ×3) | yes (icons load from every prototype) | **no** | `Signals.cs:92,106` skip `parameter` prototypes, so no picker offers them. Editing such a slot can only swap it for a real item |

### Gaps, ranked (most likely to matter first)

1. **Inserter and splitter filter quality comparators can't be set, and a normal inserter filter is written differently from the game.**
   - The library uses `≥ rare`, `≥ epic` and `≥ legendary` on 74 bulk-inserter filters, and `≥` or `>` on about 30 splitter filters.
   - The item picker (`OpenItemPicker`) gives a quality but no comparator, and no "any quality". The slot shows only the quality icon, so `≥ rare` looks the same as `= rare`.
   - Re-picking such a filter silently turns it into `=`.
   - The inserter `SetFilter` (`MainWindow.BuildingTypes.cs:217`) writes a normal pick as a bare `{index, name}`. The game writes `quality:"normal", comparator:"="` (1,469 cases in the library), and so do the designer's own recipe paste (`SettingsPaste.cs:71`) and wagon filters (`Format/Trains.cs:258`). In 2.0 a bare filter probably means "any quality", so a designer-made normal inserter filter may let every quality through. **Check in the game.**
   - Fix: give the item filter picker the logistic request picker's comparator dropdown (m4-design §4.7 already specifies one for Set request), and write normal as the game does.
2. **Parameter signals can't be picked.**
   - 8 of the user's blueprints put `parameter-N` in splitter filters, requester requests, inserter filters and crusher recipes.
   - The designer shows and keeps them, but every picker drops `parameter` prototypes (`GameData/Signals.cs:92,106`). Such a blueprint can't be authored or changed in the designer.
   - The game's pickers have a Parameters group. That should be checked against the agent covering blueprint-level `parameters`.
3. **Cars, tanks and spidertrons have no editor and can't be placed.**
   - The items are visible and craftable, and the API gives them a rich field set: equipment `grid`, ammo and trunk inventories with filters and bar, spidertron logistic `request_filters`, `automatic_targeting_parameters`, `label`, `color`, `driver_is_main_gunner`, `selected_gun_index`.
   - The designer leaves them out of the palette (`NotInBlueprints`) and opens the fallback, where nothing is editable.
   - m4-design §5.12 promised them "to M5 with rolling stock", and M5 closed without them. None are in the user's library, so the user's own impact is low today, but it is a parity gap and a dropped commitment.
4. **There is no way to edit any game field on fallback types.** Fields is tags-only (`FieldEdits.Editable`), so loaders, lane splitters, valves and the editor's infinity, linked, proxy, heat-interface and EEI types are entirely read-only. All are hidden items in vanilla, so the impact is low, but modded loaders and Editor Extensions-style blueprints would hit this. A cheap middle ground would be value-only editing of known game fields in Fields, with a type-correct control.
5. **The hub's `control_behavior.request_from`** (API, defaults to "all") is not in `HubCircuit` or any spec. Low impact; confirm first whether the game's hub panel shows it.
6. **Asteroid collectors placed in the designer get no `result-inventory`.** The game writes it on all 925 in the library, and the API marks it non-optional. The game probably tolerates its absence. Low; a one-line `PlacedDefaults` addition if confirmed.
7. **Smaller fields, kept and read-only:**
   - Equipment `grid` on modded locomotives and wagons.
   - `burner_fuel_inventory` (fuel-slot filters; never seen).
   - Container `filters` (script-only).
   - Inserter pickup and drop vectors (mod-only).
   - Mining drill `filter` (mod-only in vanilla data).
   - Wagon `color` (settable only by paste, as in the game's window).

   None needs work unless a user hits it.
8. **Doc hygiene:** `docs/settings-checklist.md` still marks almost every row "To do", though M4 built them. Updating it, or noting it as superseded by m4-design §9 and `WindowCoverage`, would stop it misleading future audits.

## Appendix 3: the blueprint item and the game's blueprint tools
Read-only audit, 2026-12-25, branch `m0-speed-spike` at `8e01b52`. Nothing was built or run, and the game wasn't started.
Evidence came from `doc-html/runtime-api.json` (application_version 2.1.28), `data/core/locale/en/core.cfg`, the user's
library (265 strings decoded with `mods/_shared/blueprint.py`), the repo's docs, and its code.

### Summary

- **41 features checked: 19 done, 11 partial, 10 missing, 1 unknown.**
- **Done:** the blueprint's content. That covers entities, tiles, wires, schedules, stock_connections and unknown fields kept,
  plus the tools that act on content: copy, cut, paste, turn and flip in hand, force and super-forced build, modules carried in,
  strings in and out, books with slots, the active blueprint, nested books, and the planners' main settings.
- **Missing:** nearly everything at the level of the blueprint item itself. There is no blueprint setup window. Icons,
  description and label colour can't be edited. Snap-to-grid and absolute snapping have no UI and no placement. Blueprint
  parameters have no parametrisation window and no parametrised-build prompt. There is no component or cost list. The code
  never mentions `snap-to-grid`, `absolute-snapping` or `position-relative-to-grid` (a grep over `src` and `tests` returns
  nothing). These fields survive only because unknown JSON is kept.
- **The user's library uses these fields.** Of 257 blueprints:

  | Field | Blueprints |
  |---|---|
  | `icons` | 218 |
  | `label` | 242 |
  | `description` | 42 |
  | `parameters` | 8 (all `type: id`: Crusher, Basic Crusher Left/Right, Item Filter, Line Filter, Diverter, Recycle Branch, Unnamed blueprint (9)) |
  | `snap-to-grid` | 4 (City Blocks\Basic Block and Round-About-Block at 100×100; Extension and Extension moduled at 16×24) |
  | `absolute-snapping` + `position-relative-to-grid` | 1 (Basic Block, {17,69}) |
  | `schedules` | 26 |
  | `stock_connections` | 8 |
  | `tiles` | 57 |
  | `wires` | 126 |
  | `label_color` | 0 |

  Of the 22 books (book.json), 3 have their own `icons` and none has a `description`.

### Table

Status words: done, partial, missing, unknown. "Kept" means the field survives a round trip untouched but the designer can't
show or edit it.

| # | Feature | What the game does (evidence) | Designer | Evidence in the repo |
|---|---|---|---|---|
| 1 | Round trip of unknown fields | n/a | **done** | `Blueprint.Json` keeps the whole object (`src/Blueprint.Format/Model.cs`); m2-plan step 9 round-tripped the whole library; m5 stage D did so again |
| 2 | `label` | `LuaItemCommon.label`; the setup window's name field (`gui-blueprint` unnamed-blueprint); `label-too-large`, `label-cannot-be-empty` | **partial** | F2 or Rename changes the label and the file name together (`MainWindow.Library.cs` `Rename_Click`, `LibraryOperations.Rename`); the header shows it (`BlueprintNameText`, read-only). There is no label length check |
| 3 | `label_color` | `LuaItemCommon.label_color` (Color) | **missing** (kept) | No code reads it; 0 uses in the library |
| 4 | `description`: edit | `blueprint_description`; setup window "Description"; library "Edit label, description and icons" (`blueprint-preview-edit-tooltip`) | **missing** (kept) | Read only by the library index for search (`LibraryIndex.cs`, `LibraryNode.Description`). The JSON view is read-only (`Dialogs.cs:68`) |
| 5 | `description`: shown | The game's library tooltip and setup window | **missing** | The tree tooltip is the path only (`LibraryNode.cs` `FileToolTip`); search hits say "in description" |
| 6 | `icons` (1–4 `BlueprintSignalIcon`): shown | `preview_icons` | **done** | The tree draws up to 4 (`LibraryOperations.ReadIcons`, m2-plan); a book without its own takes its active item's |
| 7 | `icons`: edit, icon pickers | Setup window "Icon" (`icon-tooltip`); "Blueprint has to have at least one icon" (`blueprint-icons-empty-error`) | **missing** | No icon editor for blueprints or books |
| 8 | Default icons on a new blueprint or a copy | `default_icons`: the game fills icons from the contents when a blueprint is made | **missing** | `Blueprint.CreateFile` writes no icons; `HeldBlueprint.Encode` writes "no icons" (m2-plan step 6). A new blueprint or a copy pasted into the library has no icon in the tree |
| 9 | `version` | The map version (2.1.28 here) | **partial** | Kept from the source; a new blueprint gets `DefaultVersion = 2L<<48`, which is 2.0.0.0 (`Model.cs:127`). The game migrates older versions, so this is low risk |
| 10 | `entities` | `get/set_blueprint_entities` | **done** | The other agents audit what's inside each entity |
| 11 | `tiles` | `get/set_blueprint_tiles` | **done** | `SetTiles`/`RemoveTiles` (`Edits.cs`); the tile brush; tiles placed with a blueprint |
| 12 | `wires` | `BlueprintWire` | **done** | `AddWires`/`RemoveWires`; copies keep the wires between the copied buildings |
| 13 | `schedules` | `BlueprintSchedule` | **done** | M5 stage E (`ScheduleEdits.cs`, `SetSchedules`); copied with a hub or a train (`HeldBlueprint.Schedules`) |
| 14 | `stock_connections` | `BlueprintRollingStockConnection` | **done** | `HeldBlueprint.Stock`, `SetTrains` (`Trains.cs`) |
| 15 | `snap-to-grid`: grid size | `blueprint_snap_to_grid`; setup window "Snap to grid", "Grid size", Width and Height (`gui-blueprint`); `invalid-snap-to-grid-value`; `snap-to-grid-value-has-to-be-multiple` (2 with rails) | **missing** (kept) | No code reads the key. There is no UI to set it and the canvas doesn't draw the grid |
| 16 | Absolute and relative snapping, grid position | `blueprint_absolute_snapping`, `blueprint_position_relative_to_grid`; "Absolute", "Relative", "Grid position" (Shift+click in the preview); `grid-position-and-absolute-position-need-to-match` | **missing** (kept) | Same as #15 |
| 17 | Placing a gridded blueprint (grid steps, drag along the grid, grid turns with R) | Relative: snaps to where the drag started; absolute: snaps to the global grid | **missing** | `SnapPrint` (`MainWindow.CopyPaste.cs:247`) centres on the cursor by 1 or 2 tiles (`PrintGrid`) and ignores the blueprint's grid; a drag lays copies end to end |
| 18 | `parameters`: the parametrisation window | Shortcut "Parametrise blueprint" (`parametrise-blueprint-tooltip`); `[gui-blueprint-parametrisation]`: Name, Value, Parameter, Variable, Formula, Independent, Ingredient of / Product of (item and fluid), `#n` dependency, evaluated top to bottom, available variables (crafting time, ingredient count, stack size, rocket capacity) | **missing** (kept) | No code reads blueprint-level `parameters` |
| 19 | `parameter-0`…`parameter-9` in pickers | Hidden by default; the setting `show-parameters-in-selection-lists` shows them | **partial** | Always hidden: `Signals.cs:92,106` and `MachineSettings.cs:203` skip `parameter` prototypes. This is right by default, but they can't be placed by hand. Entities that already hold them keep them |
| 20 | Parametrised build: the prompt for values when placing | `parametrise-build` = "Parametrised build" | **missing** | `PasteIntoHand` → `HeldBlueprint.Of` (`HeldBlueprint.cs:60`) copies entities, wires, tiles, schedules and stock only, so `parameters` is dropped. The pasted buildings land with `parameter-N` recipes and filters as they are, and no parameter list comes into the target blueprint. What the game then does with that result is unverified |
| 21 | Blueprint setup window as a whole (Settings: name, icons, description, grid; Components; Preview with remove and restore; "Save blueprint") | `[gui-blueprint]`; `blueprint-preview-hint-*`; `commit-blueprint` | **missing** | The header holds only the name and the Surface picker (`MainWindow.xaml:174-183`, toolbar-design §4). The canvas stands in for the preview, which is better for editing |
| 22 | Components list and `cost_to_build` (remove all of a type with Alt+Ctrl+right click) | `components-tooltip`; `cost_to_build` | **missing** | The status bar shows counts only |
| 23 | Blueprint tool: create from a selection, with Entities, Tiles, Modules, Vehicle fuel, Train stop names, Trains and Vehicles | `create_blueprint(include_entities, always_include_tiles, include_modules, include_fuel, include_station_names, include_trains)`; `blueprint-include-*`; Alt-select skips the window | **done** (2026-12-26) | The bar's Blueprint button (Alt+B): "Set up new blueprint" with the game's filters, its own Preview pane, leave-outs by hand; the new blueprint in hand, saved into a library slot ([blueprint-tool.md](blueprint-tool.md)); checked against the game's own blueprints, 0 differences in 11 (its step 5) |
| 24 | "Select new contents for the blueprint" (reassign) | `reassign-blueprint`, `reassigned-empty` | **partial (by design)** | The designer edits the contents directly, so this is mostly moot; there is no reassign command |
| 25 | Copy, cut, paste tools | `copy`/`cut`/`paste` shortcuts | **done** | `MainWindow.CopyPaste.cs`; checked in game (m2-plan step 6) |
| 26 | Turn and flip a blueprint in hand (refused for buildings that can't flip) | R, Shift+R, H, V | **done** | `RotatePrint`/`FlipPrint`; 332 of 334 single-building cases checked in game |
| 27 | Force build (Shift) and super-forced build (Ctrl+Shift) of a blueprint | `instruction-to-force-build`, `instruction-to-super-force-build` | **done** | `MainWindow.CopyPaste.cs` around lines 370–450 (`ForceBuild`, `check.Clears`, foundation laid) |
| 28 | A blueprint brings its modules and insert plans; pasting over the same building pastes its settings | `BlueprintInsertPlan` | **done** | CopyPaste.cs ("a blueprint brings its modules too", checked in game 2026-12-23); `SettingsPaste` (m4 6a) |
| 29 | Strings: export and import (blueprint, book, planners) | `export-to-string`, `import-string`, `*-string` | **done** | Library Copy string and Paste here; Import from Factorio or from a file (`library-import.md`) |
| 30 | Book export with nested books and empty slots | | **done** | Ctrl+C on a book or folder (m2-plan "Round trips") |
| 31 | Book window: slots, active blueprint, nested books, recursion limit | `active_index`; `too-deep-book-recursion` | **partial** | Slots, active blueprint, nesting, show empty slots and drag to a slot are done (`LibraryOperations.SetActive`, `MoveToSlot`). There is no nesting depth check |
| 32 | Book's own label, icons, description | `[gui-blueprint-book]` `icon-tooltip` ("When empty, the book shows the icon of the active blueprint") | **partial** | Label: rename. Icons: shown, with the active blueprint's as fallback, but not editable. Description: kept and searchable, not editable |
| 33 | A book in hand: cycle the active blueprint | `cycle-blueprint-forwards/backwards` | **partial** | Ctrl+V of a book puts only its active blueprint in hand (`ActiveBlueprint`); there is no cycling |
| 34 | Deconstruction planner: modes, filters, Trees/rocks only, tile selection mode | `[gui-deconstruction]`, `[deconstruction-tile-mode]` | **done** | `MainWindow.Planners.cs`, `DeconstructionSettings` (`Planners.cs`), checked by the export run |
| 35 | Deconstruction planner: a filter's quality and comparator | `entity_filters` are `ItemFilter` (name, quality, comparator) | **missing** | `DeconstructionSettings.SetFilter` writes only `{name, index}` and drops other keys of the slot it replaces (`Planners.cs:104-114`); toolbar-design §3 notes this form is still to confirm |
| 36 | Planners: name, icons, description | `planner_description`; `icon-tooltip` ("When empty, the … tool shows the selected filters") | **partial** | Name is editable (`Planners.cs:367-391`); icons and description are not (kept) |
| 37 | Upgrade planner: entity mappers with quality, downgrade | `[gui-upgrade]` From, To; `get/set_mapper`; Shift for downgrade | **done** | `UpgradeSettings`, `UpgradeRules`, `UpgradeEntities`; the From's quality and comparator are honoured when present (`QualityMatches`) |
| 38 | Upgrade planner: From at a set quality with a comparator; Modules tab (Entity filter, Count limit, Module slots) | `UpgradeMapperSource.comparator`/`module_filter`; `UpgradeMapperDestination.module_limit`/`module_slots`; `gui-upgrade` modules, module-limit, module-slots | **partial** | The From picker sets "any quality" (`MainWindow.UpgradePlanner.cs:124`); module fields are kept but not shown (toolbar-design step 5 "Not yet") |
| 39 | Upgrade a stored blueprint or a whole book with a planner | `upgrade-blueprint-tooltip`, `upgrade-blueprint-book-tooltip` | **partial** | Only with a box on the blueprint that's open; no command for a blueprint or a whole book in the library |
| 40 | A planner string pasted over the canvas goes into the hand | Import string → planner in cursor | **done** (2026-12-26, small-functions §2; was partial) | `PasteIntoHand` refuses it: "That string has no blueprint in it (a planner …)" (`CopyPaste.cs:175`). A library Ctrl+V saves it, and a click on it in the library takes it in hand |
| 41 | Rich text in labels and descriptions (`[item=…]`) in the library tree | Labels show rich text | **unknown** | There is a rich-text renderer (`MainWindow.Logistics.cs:613`), but the tree seems to bind plain names; not verified. 1 library description uses `[science]` |

Not counted: the library features that do match the game's (search, drag and drop, delete to the Recycle Bin, saved planners
used as quickbar slots, Import from Factorio); toolbar-design §2 records them. The game's "Game blueprints" shelf and other
players' storage are multiplayer and don't apply offline.

### Ranked gaps (most likely to matter first)

1. **Icons and description can't be set.** 218 of 257 blueprints have icons and 42 have descriptions.
   - Every blueprint made or copied in the designer has no icons: `CreateFile` and `HeldBlueprint.Encode` write none, and
     nothing fills `default_icons`. Such a blueprint shows blank in the tree and in the game's library.
   - The game's own setup window won't save a blueprint without one ("Blueprint has to have at least one icon").
   - Needed: a blueprint properties panel (name, 4 icon slots with the signal picker, description, and label colour if wanted),
     with icons filled automatically from the contents. The same panel serves books (icons, description) and planners
     (icons, description).
2. **No snap-to-grid or absolute snapping.**
   - 4 library blueprints use a grid: the City Blocks at 100×100, one of them absolute at {17,69}, and the Extensions at 16×24.
   - The values survive, but they can't be seen or set, the canvas draws no grid, and a gridded blueprint pasted into another
     ignores its grid (`SnapPrint`).
   - Needed: Snap to grid with width and height (a multiple of 2 with rails); Relative or Absolute; Grid position; the grid
     drawn on the canvas; and placing in hand by the grid, including drags and turning the grid with R.
3. **No blueprint parameters.**
   - 8 library blueprints are parametrised.
   - There is no parametrisation window: Name, Value or Parameter, Variable, Formula, Ingredient/Product-of dependencies.
   - Pasting such a blueprint drops its `parameters` (`HeldBlueprint.Of`) and lays its `parameter-N` placeholders unresolved,
     with no "Parametrised build" prompt.
   - The quickest win is either to prompt for values on paste, or to carry the parameter list into the target.
4. **Descriptions are never shown.** They are searched but appear in no tooltip or panel.
5. **Planner details are missing.**
   - The deconstruction filters' quality and comparator, and `SetFilter` rewrites a slot as `{name, index}` only.
   - The upgrade planner can't set a From quality with a comparator, and has no Modules settings (module_filter, module_limit,
     module_slots).
   - Planners' icons and description can't be edited.
6. **No blueprint tool with include toggles, and no one-step save of a selection.**
   - The copy tool always takes everything.
   - Saving a selection as a new library blueprint takes a clipboard round trip (Ctrl+C on the canvas, then Ctrl+V on the
     library).
   - There is no Components or cost list either.
7. **Smaller hand behaviours.**
   - A planner string pasted over the canvas is refused.
   - A book in hand can't cycle its blueprints.
   - Applying an upgrade planner to a stored blueprint or a whole book isn't possible.
   - There is no book nesting depth check.
8. **Housekeeping.** New blueprints are stamped with version 2.0.0.0, not the install's 2.1. `label_color` isn't supported
   (unused in this library). Rich text in tree labels is unverified.
