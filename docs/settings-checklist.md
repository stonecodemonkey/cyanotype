# Settings checklist: what can be set on every buildable

Every building the palette offers, with every setting the game lets a player change on it, where that setting lives in a blueprint, and whether the designer does it yet. This is the checklist for M4 and later: a type is done when every row under it is done.

**Status, 2026-12-26: every row is done.** M4 built the windows and panels to [m4-design.md](m4-design.md) (steps 2 to 6), M5 the rolling stock and schedules, [vehicles.md](vehicles.md) the vehicles; which window each type opens is `WindowCoverage` in code. Each field named below is read and written by the designer (checked by name, 2026-12-26). This file stays as the research record; the specs are where the details live.

Researched 2026-12-19 against Factorio 2.1.25 with Space Age, from four sources:

1. **The game's API reference** (`doc-html/runtime-api.json` in the install, the `BlueprintEntity` concept): the fields a blueprint can hold for each entity type. That list is complete for the format; names below are the JSON field names.
2. **The game's own windows:** each of the 119 palette buildings built in a test scenario, its window opened and screenshotted, plain and again with a red wire attached; rolling stock on rails; the platform hub. Then the circuit panel of each of 57 buildings, wired, opened by hand (pass 2). The screenshots are game art and stay outside the repo.
3. **The game's own export** of each, after wiring: which fields the game writes by itself, and their default values.
4. **The user's library** (208 files): which fields real blueprints use, and how often.

## How the game's window is laid out

- **The main window** holds the settings that don't need a network: recipe, filters, bar, requests, station name, and so on. Attaching a wire does **not** change it: 113 of 114 windows were identical plain and wired. The display panel is the one exception: its messages and their conditions are in the main window and appear when it is wired.
- **The circuit network panel** ("Circuit connection") opens beside the window from a button in its title bar (an icon of three connected boxes). The button is there whether or not a wire is attached, on every type that has circuit settings. Everything under `control_behavior` below lives there.
- **The panel has two parts.** **Input** holds what the network controls (enable if, set recipe, set filters, set requests, and so on). **Output** holds what the building reads onto the network (read contents, read fuel, and so on). Each part's header has red and green checkboxes: those are `input_networks` and `output_networks`. A type with only inputs or only outputs shows only that part: the accumulator, chests, labs' output side, pipes and reactors are output only; pumps, power switches, land mines and offshore pumps are input only.
- **Rows tied to a checkbox** stay visible but greyed until it is ticked: the condition under "Enable if", the signal under "Read working", "Include in crafting" under "Read contents", the pulse/hold choice under "Read hand contents".
- **Combinators, the display panel and the speaker** have no circuit panel: their whole window is circuit settings, with "Connected to" or "Not connected" at the top for each side.
- **The logistic network panel** ("Logistic connection") opens from a second button (a radio-mast icon), on types that have a logistic condition, when they stand inside a roboport's area. It has one checkbox, "Connect", and an "Enable if" condition, greyed until Connect is ticked: `connect_to_logistic_network` and `logistic_condition`.
- **Without a wire the panel is the same, all greyed out** (pass 7: inserter, assembling machine 2, iron and requester chests, belt, lamp, pump, roboport, heat exchanger, rocket silo, each shot unwired and wired). Its button is on the title bar either way and opens it either way. Every part, row and signal button is there, but nothing can be changed. R and G are both ticked by default; once a red wire is attached, R is drawn in orange. Ticked defaults show as ticked even unwired: the requester chest's Read contents, the assembler's Include in crafting. A mode with no default shows no radio chosen until the wire is attached. Then the game picks one: the roboport gets Read logistic network contents and the silo gets Read contents, which are the fields it writes into the blueprint. The belt's modes stay unchosen while Read belt contents is off. The game writes its circuit defaults into a blueprint only once a wire is attached. In the designer the panel should open unwired with everything disabled. Attaching a wire enables it and sets the game's fields.

## Settings every building has

| Setting | Blueprint field | Status |
|---|---|---|
| Quality | `quality` | **Done** (settings window, alt mode badge) |
| Direction, mirror | `direction`, `mirror` | **Done** (R, H, V) |
| Wires | `wires` (on the blueprint, not the entity) | **Done** (copper drawn and wired; red and green carried along a drag; red and green by hand, `8b5fe1b`; copper by hand, M4 6b) |
| Item requests (insert plans) | `items`: per item and quality, a list of inventory and slot | **Done** (modules; fuel for locomotives and vehicles in their windows, m5-plan §5 B6 and vehicles.md §8; the blueprint tool's Vehicle fuel filter) |
| Script tags | `tags` | Kept untouched (round trip); nothing to edit |

## Shared pieces

Several types use the same building blocks. Each wants one control in the designer, reused everywhere.

- **Signal** (`SignalID`): a type (item, fluid, virtual, entity, recipe, space location, asteroid chunk, quality), a name and an optional quality. Needs a signal picker by the game's groups, like the recipe picker.
- **Condition** (`CircuitCondition`): first signal, comparator (`<` by default; `=`, `>`, `<`, `≥`, `≤`, `≠`), and either a second signal or a constant.
- **Networks** (`input_networks`, `output_networks`): which wires a building reads from and writes to, red and green each on by default.
- **Enable/disable:** `circuit_enabled` with `circuit_condition`. On almost every type with circuit settings.
- **Logistic condition:** `connect_to_logistic_network` with `logistic_condition`. On the same types, in the logistic panel.
- **Logistic sections** (`request_filters` on chests, pads, hub, roboport; `sections` on the constant combinator): a list of sections, each with an optional group name, an active switch and a multiplier, holding filters. A filter is a signal (type, name, quality with a comparator, or any quality) with a count, an optional maximum, and on the hub a minimum delivery, an import planet and where to request from. On top: `trash_not_requested`, `request_from_buffers`.
- **Item filters** (`filters` on inserters, chests' slots, cargo wagons): a list of index and item, with quality and comparator.

## Per type

Status words: **Done**; **Drawn** (shown in alt mode, not yet editable); **To do**; **None** (nothing to set beyond the shared rows above).

### Production

**Assembling machines** (assembling-machine-1, 2, 3, biochamber, captive-biter-spawner, centrifuge, chemical-plant, crusher, cryogenic-plant, electromagnetic-plant, foundry, oil-refinery)
- Window: recipe `recipe` and recipe quality `recipe_quality`: **Done**. Modules (`items`, inventory 4): **Done**. The captive biter spawner has a fixed recipe the game writes itself (`biter-egg`).
- Circuit, input: enable if; set recipe `set_recipe`. Output: read contents `read_contents` with include in crafting `include_in_crafting` (default on); read fuel `read_fuel` (only on burner machines: biochamber, captive spawner); read ingredients `read_ingredients`; recipe finished `read_recipe_finished` with `recipe_finished_signal`; working `read_working` with `working_signal` (both signals empty by default); networks. **Done.**
- Logistic: logistic condition. **Done.**

**Furnaces** (stone-furnace, steel-furnace, electric-furnace, recycler)
- Window: no recipe to pick (the game picks by input). Modules: **Done**.
- Circuit: as assembling machines, without set recipe; read fuel on the stone and steel furnace. **Done.** Logistic condition: **Done.**

**Rocket silo**
- Window: recipe (fixed, `rocket-part`, written by the game). Modules: **Done**. "Automatic requests from space platforms" `use_transitional_requests`: **Done.** `launch_to_orbit_automatically` has no control in the 2.1 Space Age window; kept.
- Circuit, output only: mode of operation `read_items_mode` (read contents (default), read orbital requests, or none); read launched `read_launched` with `launched_signal` (default R); networks. **Done.**

**Labs** (lab, biolab)
- Window: modules: **Done**.
- Circuit, input: set research `set_research` with a list of conditions, each a condition and a technology name and level (`conditions`). No enable if. Output: read contents, read research cost `read_research_cost`, read technology level `read_technology_level` with `technology_level_signal` (default L). (`read_fuel` exists in the format but the panel doesn't show it.) **Done.**

**Mining drills** (burner, electric, big mining drill, pumpjack)
- Window: modules: **Done**. Resource filter `filter` (filters and whitelist/blacklist `mode`): **None in the game** (no drill in the 2.1 Space Age data has `filter_count`, checked 2026-12-26); a mod's drill that takes one keeps it and edits it in Fields (mod-support).
- Circuit, input: enable if. Output: read resources `circuit_read_resources` (on by default; the game writes it once wired) with read mode `circuit_resource_read_mode` (this mining drill (default) or the entire resource patch); networks. **Done.** Logistic condition: **Done.**

**Beacon**
- Window: modules: **Done**. No circuit settings, no wire.

**Agricultural tower**
- Window: nothing to set.
- Circuit, input: enable if; enable harvesting condition `enable_harvesting_condition` with `harvesting_condition`; enable planting condition `enable_planting_condition` with `planting_condition`. Output: read contents. **Done.** Logistic condition: **Done.**

**Asteroid collector** (platforms only)
- Window: chunk filters `chunk-filter` (a list of index and asteroid chunk name). `result-inventory` is written by the game. **Done.**
- Circuit, input: enable if; set filters `circuit_set_filters`. Output: read contents `circuit_read_contents` with include hands `include_hands` (on by default, checked in the game; the API reference says off). **Done.** Logistic condition: **Done.**

### Logistics

**Transport belts** (transport, fast, express, turbo)
- Circuit, input: enable if. Output: read belt contents `circuit_read_hand_contents` with mode `circuit_contents_read_mode` (pulse, hold, or hold for all belts; the game writes both, off and pulse, once wired). **Done.** Logistic condition: **Done.**

**Underground belts**
- `type` (input or output): **Done** (by placement). Nothing else.

**Splitters** (splitter, fast, express, turbo)
- Window: input priority `input_priority`, output priority `output_priority` (left, none, right), filter `filter` (an item with quality): **Done.**
- Window: each priority is a checkbox with a left/right switch beside it; the filter is one slot.
- Circuit, input only: set input side `set_input_side` with a left and a right condition; set output side `set_output_side` with a left and a right condition; set filter `set_filter`. The panel shows the conditions filled in before anything is set (left: signal I `<` 0, right: I `>` 0; output O likewise), yet the game's export holds none of it: those are the panel's defaults, not written. **Done.**

**Inserters** (burner, inserter, long-handed, fast, bulk, stack)
- Window: use filters `use_filters` with up to five filters `filters` and whitelist/blacklist `filter_mode` (on types that take filters); override hand size `override_stack_size`; spoil priority `spoil_priority` (spoiled first, fresh first). **Done.**
- `pickup_position`, `drop_position`: only written when changed in the game by a mod or script; kept by the round trip, nothing to edit.
- Window: every inserter shows the filter row, the burner inserter too.
- Circuit, input: enable if; set filters `circuit_set_filters`; set hand size `circuit_set_stack_size` with its control signal `stack_control_input_signal` (default S). Output: read hand contents `circuit_read_hand_contents` with `circuit_hand_read_mode` (pulse or hold); networks. **Done.** Logistic condition: **Done.**

**Chests** (wooden, iron, steel)
- Window: inventory limit (`bar`, the red X); slot filters `filters`. **Done.** (The game's chest window has no filter buttons for ordinary chests; `filters` is set by scripts and mods and is kept.)
- Circuit, output only: read contents `read_contents` (default on); read empty slots `read_empty_slots` with `empty_slots_signal` (default E). **Done.**

**Logistic chests** (active provider, passive provider, storage, buffer, requester)
- Window: inventory limit `bar`: **Done.**
- Requester and buffer: logistic requests `request_filters`: sections, filters, trash unrequested `trash_not_requested`; requester only: request from buffer chests `request_from_buffers`. Trash slots follow. **Done.** (The user asked for this one first.)
- Storage chest: one item filter, written as `request_filters` with one section holding one filter (name, quality, comparator `=`, count 0, and `import_from` set to the planet it was set on); confirmed by the unattended run, 2026-12-22. **Done.**
- Active and passive provider: nothing beyond the bar.
- Circuit, input: enable if `circuit_condition_enabled` with `circuit_condition` (on all five; the game writes it off once wired); set requests `set_requests` (requester and buffer). Output: read contents (default on); read empty slots with signal (default E); networks. **Done.**

**Roboport**
- Window: robot and repair-pack requests `request_filters` (sections, as chests'). **Done.**
- Circuit, output only: mode of operation `read_items_mode` (none, read logistic network contents (default), read logistic network requests); read robot statistics `read_robot_stats` with five signals (available logistic X, total logistic Y, available construction Z, total construction T, roboport count R; the game writes all five once wired). **Done.**

**Train stop**
- Window: station name `station` (the game writes an empty name unless the blueprint includes station names); colour `color`; train limit `manual_trains_limit` (with its switch); priority `priority` (default 50). **Done.**
- Circuit, input: enable if; send to train `send_to_train` (default on); set train limit `set_trains_limit` with `trains_limit_signal` (L in the panel); set priority `set_priority` with `priority_signal` (P). Output: read train contents `read_from_train`; read stopped train `read_stopped_train` with `train_stopped_signal` (T); read train count `read_trains_count` with `trains_count_signal` (C). The game writes only the T signal once wired; L, P and C are the panel's defaults. **Done.** Logistic condition: **Done.**

**Rail signals** (rail-signal, rail-chain-signal)
- `rail_layer` (ground or elevated): set by placement, with rails (M5).
- Circuit, input: close signal `circuit_close_signal` with its condition. Output: read signal `circuit_read_signal` (the game writes it on once wired) with red, yellow and green output signals, and blue for chain signals. **Done.**

**Rails** (straight-rail, rail-ramp, rail-support; curved and half-diagonal rails come from the rail planner): **None.** The planner is M5.

**Cargo landing pad**
- Window: trash unrequested, request sections `request_filters`, trash slots; inventory limit `bar`. `request_from_buffers` has no control here; the game writes it on. **Done.**
- Circuit, input: set requests. Output: read contents (default on); read empty slots with signal (default E). **Done.**

**Cargo bays** (cargo-bay, landing-pad-unloading-bay): **None.**

**Space platform hub** (not in the palette; in every platform blueprint)
- Window: requests `request_filters` (the game writes two sections, the second inactive); request missing construction materials `request_missing_construction_materials` (default on); provide to other platforms `providing_to_other_platforms`; inventory limit `bar`. **Done.**
- The hub's window also shows the platform's schedule (stations, interrupts, automatic or paused). **Correction (2026-12-20):** a blueprint does store it, in its top-level `schedules`, tied to the hub's entity number (13 of the user's 29 platform blueprints carry one). Shown still in M4, edited in M5; see [m4-design-space.md](m4-design-space.md).
- Circuit, input: set requests; send to platform `send_to_platform` (default on). Output: read contents (default on); read empty slots with signal (E); read moving from and to `read_moving_from`, `read_moving_to`; read speed `read_speed` with `speed_signal` (V); read damage taken `read_damage_taken` with `damage_taken_signal` (D). **Done.**

### Rolling stock (placed on rails, M5)

**Locomotive**
- Window: schedule `schedule` (stations, each with wait conditions joined by and/or; interrupts with their conditions and targets; the train group `group`); colour `color` with copy colour from train stop `copy_color_from_train_stop`; fuel requests (`items`, fuel inventory, 3 slots). **Done.**
- The game also writes `orientation`, `stock_connections` (which wagons it couples to) and `enable_logistics_while_moving`. Equipment `grid` on modded locomotives: kept, not edited.

**Cargo wagon**
- Window: slot filters and inventory limit (`inventory`: `filters`, `bar`); colour. **Done.**

**Fluid wagon**
- No window. Colour only. **Done.**

**Artillery wagon**
- Window: auto targeting `artillery_auto_targeting` (default on); colour. **Done.**

### Power

**Electric poles** (small, medium, big, substation): **None** (wires: see above).

**Power switch**
- Window: state `switch_state` (off/on switch; the game writes off). Circuit, input only: enable if. Logistic condition. **Done.**

**Accumulator**
- Circuit, output only: read charge level `read_charge` (default on) with `output_signal` (default A); networks. **Done.**

**Steam engine, steam turbine, solar panel, fusion generator, fusion reactor, lightning rod and collector, thruster**: **None.** (Fusion reactor and thruster take no wire.)

**Boilers** (boiler, heat exchanger)
- Circuit: boiler, input enable if, output read fuel `read_fuel`; heat exchanger, an Input part with only enable if, and no Output part (pass 7). **Done.** Logistic condition: **Done.**

**Reactors** (nuclear reactor, heating tower)
- Circuit, output only: read fuel; read temperature `read_temperature` with `temperature_signal` (default T). **Done.**

**Heat pipe**
- Circuit, output only: read temperature with signal (default T). **Done.**

### Fluids

**Pipe, pipe to ground, storage tank**
- Circuit, output only: mode of operation `circuit_mode_of_operation` (none, read contents (default), read pipeline contents); read fluid temperature with signal (default T). **Done.**

**Pump**
- Window: fluid filter `fluid_filter` ("Select filter", one slot). Circuit, input only: enable if; set filter `set_filter`. Logistic condition. **Done.**

**Offshore pump**
- Circuit, input only: enable if. Logistic condition. **Done.**

### Circuit network

**Constant combinator** (the user's mod's ratio-wagon-reader is one, but opens on Fields only; it neither gives nor takes pasted settings, `allow_copy_paste: false`; mod-support.md)
- Output off/on switch `is_on` (default on); sections `sections` (as logistic sections, with signals of any type; "Add section"); description `player_description` ("Add description"). **Done.**

**Arithmetic combinator** (ratio-combinator is one, but opens on Fields only; mod-support.md)
- Window: input (first signal or constant, its red/green checkboxes; operation; second signal or constant, its red/green checkboxes), output signal, the live input and output signals, description. First input (signal or constant, with its networks), operation (`*` by default; `+ - * / % ^ << >> AND OR XOR`), second input (signal or constant, with its networks), output signal; description. **Done.**

**Decider combinator**
- Conditions (a list, each joined to the previous by and/or; each a first signal, comparator, second signal or constant, each with its networks); outputs (signal, then a choice of 1 (a constant) or input count, with red/green checkboxes); else outputs `else_outputs` ("Add else"); description. The game writes one empty condition and one empty output. **Done.**

**Selector combinator**
- Mode `operation`: select input (`select_max`, index constant or signal with comparator `index_comparator`), count inputs (`count_signal`), random input (`random_update_interval`), stack size, rocket capacity, quality filter (`quality_filter`), quality transfer (source signal or fixed quality, `select_quality_from_signal`, destination signal), select quality (`select_highest_quality`), time (game tick, day tick and day length signals, new in 2.1); description. The window: a "Mode of operation" drop-down, a line explaining the mode, then that mode's rows (for select input: index comparator and constant or signal, and a sort descending/ascending switch for `select_max`). **Done.**

**Programmable speaker**
- All in the main window, in three blocks: circuit connection settings (condition; signal value is pitch; stop playing sounds; volume signal and signal value is volume), sound settings, alert. Playback mode shows as Local, Surface, Universe (`global`). Volume `playback_volume`, playback mode, polyphony `allow_polyphony`, volume from signal `volume_controlled_by_signal` with `volume_signal_id`; alert: show alert, show on map (default on), icon, message. Circuit: condition; instrument `instrument_id` and note `note_id`; signal value is pitch; stop playing sounds. **Done.**

**Display panel**
- Window: always show in alt mode `always_show`; show tag in chart `show_in_chart`. Unwired: one icon `icon` and text `text`. Wired: "Connected to" at the top and a list of messages ("Add new message"), each an icon, a label and a condition (`control_behavior.parameters`). The only window that changes when a wire is attached. **Done.**

**Lamp** (small lamp; the Ratio billboards are lamps, but open on Fields only; mod-support.md)
- Window: colour `color` (a swatch and an eyedropper in the title row); always on `always_on`. Circuit, input only: enable if; use colors `use_colors` with mode `color_mode`: color mapping, color components (red, green and blue signals) or packed RGB (one RGB signal); the game writes the four signals once wired. Logistic condition. **Done.**

### Defence

**Turrets** (gun, rocket, railgun, laser, tesla, flamethrower)
- Window: priority targets `priority-list` (list of entity names) with ignore unlisted `ignore-unprioritised`. **Done.**
- Circuit, input: enable if; set priority list `set_priority_list`; set ignore unlisted targets `set_ignore_unlisted_targets` with its condition `ignore_unlisted_targets_condition`. Output: read ammunition `read_ammo` (gun, rocket, railgun and flamethrower turrets; laser and tesla turrets have no output part). **Done.** Logistic condition. **Done.**

**Artillery turret**
- Window: auto targeting (default on). Circuit, input: enable if. Output: read ammunition (on by default, checked in the game; not written). Logistic condition. **Done.**

**Land mine**
- Circuit, input only: enable if. Logistic condition. **Done.**

**Wall** (stone-wall; circuit settings only beside a gate, where it takes a wire)
- Circuit: open gate `circuit_open_gate` with its condition; read sensor `circuit_read_sensor` with `output_signal`. **Done.** (The game's own scripts give a wall beside a gate no wire connector, so this row comes from the API and the user's library, which has a wired wall with both.)

**Gate, radar**
- Gate: **None.** Radar: circuit only, mode of operation `mode` (surface or universe) and a channel `universe_channel` for universe. **Done.**

### Everything else

- **Plants** (tree-plant, yumako-tree, jellystem): **None.** (The user's billboard-lab mod, a `simple-entity-with-owner`, was removed from the game, 2026-12-22; that type, whose game item is hidden, takes the fallback window, m4-design §5.12.)
- **Tiles** (13 in the palette): **None.**

## Inventories a blueprint can address

From each building, built in the game and asked for its inventories. `items` names an inventory by number; the designer needs the number, the slot count and whether it takes a bar or filters.

| Inventory | Number | On |
|---|---|---|
| Fuel | 1 | every burner (stone and steel furnace, boiler, burner inserter and drill, biochamber, captive spawner, heating tower 2, nuclear reactor, fusion reactor, locomotive 3) |
| Modules | 4 (crafters), 2 (drills), 3 (labs), 1 (beacon) | as the game's `module_slots` |
| Ammo | 1 | gun, rocket, railgun and artillery turret; artillery wagon |
| Chest | 1 | chests (bar), logistic chests (bar), cargo wagon (bar, filters), hub and landing pad (bar), asteroid collector (bar) |
| Trash | 2 | requester and buffer chest (20 slots), landing pad (20), hub (10) |
| Robots, repair packs | 1, 2 | roboport (7 each) |

The game itself writes item requests for **modules**, and **fuel** for locomotives; every request in the user's library is modules. The format allows any inventory, and the designer will keep whatever it finds.

## Defaults: what the game leaves out

A blueprint leaves out a setting at its default, and the game fills it back in on paste. The designer must do the same: write a field only when it differs from the game's default, and keep any field it finds. The defaults to use are the game's real ones, which the API reference gets wrong in places: checked in the game, the asteroid collector's `include_hands` and the artillery turret's `read_ammo` are both **on** by default and left out of the export (the reference says `include_hands` defaults to off). Where the panel shows a default and the export holds nothing (splitter conditions, train stop signals L, P, C), the same rule applies.

The exception is what the game writes as soon as a wire is attached (listed per type above: the E, S, T, L and A signals, the roboport's five, the lamp's four, `circuit_read_resources`, and so on). Attaching a wire in the designer should add the same fields, so a blueprint wired in the designer matches one wired in the game.

## Still open

Nothing: the wall beside a gate was built in M4 step 4a (`MainWindow.OtherTypes.cs`).

## Proposed order

All done (M4 steps 2 to 6, M5); kept as it was planned.

1. **Shared controls:** signal picker, condition editor, network selection, enable/disable, logistic condition. Every later step uses them.
2. **Logistic requests:** logistic sections (requester, buffer, storage, landing pad, hub, roboport, constant combinator's sections), inventory bar, trash unrequested, request from buffers.
3. **Window settings** of everything above that isn't circuit: inserter filters and hand size, splitter priorities and filter, drill filters, pump filter, turret priorities, train stop, lamp, speaker, display panel, power switch, asteroid collector, silo, hub switches.
4. **Circuit panels**, type by type, laid out as the game's: input part, output part, each with its red and green checkboxes, greyed out until a wire is attached. Attaching a wire adds the fields the game adds.
5. **Combinators:** arithmetic, decider, selector, constant.
6. **Copy and paste settings** (the old step 3), once there is something to copy.
7. Red and green wires by hand.
8. Rolling stock, schedules and the rail planner go with M5.
