# Vehicles: cars, tanks and spidertrons

Status: **approved by the user (2026-12-25)**; V1 built and committed (`9dd2c09`). §8, the V2 windows, is **approved by the user (2026-12-26)** after three review rounds, and **built** (§8.9): 767 tests pass; the game check (§8.7) passed with 0 differences; the user's session (2026-12-26) confirmed all three window writes. **V2 done.** Item 3 of the parity audit's order ([parity-audit.md](parity-audit.md) gaps 7 and 8).

## 1. What the game does

The prototype types are `car` (car, tank) and `spider-vehicle` (spidertron). Blueprints hold them: the API's `BlueprintEntity` lists their fields, and the game's own exports write them (§2). They are placed off the grid, at any angle, and drawn from 64-direction pictures. They carry inventories, an equipment grid, and for a spidertron a colour, label, logistic requests and auto-targeting.

Sources:
- The API docs (`doc-html/runtime-api.json`, `prototype-api.json`).
- The export run `tools/vehicles-probe` (2026-12-25, unattended). Its results are in `%APPDATA%\Factorio\script-output\bpd-vehicles-probe\results.txt` and its screenshots in `C:\My\factorio\game-reference\vehicles\`, which hold game art and stay outside the repo.
- The check `tools/vehicles-check` (§7).

## 2. The fields a blueprint writes

The game exports each placed plain vehicle like this, in this order (positions left out):

| Vehicle | Keys after `name`, `position` (and `quality` when not normal) |
|---|---|
| car | `enable_logistics_while_moving: true`, `trunk_inventory: null`, `ammo_inventory: null`, `driver_is_main_gunner: false`, `selected_gun_index: 1`, `orientation` (written even when 0) |
| tank | as the car, with `request_filters: {"sections":[{"index":1}]}` before `orientation` (the tank has a trash inventory, `trash_inventory_size` 20) |
| spidertron | as the tank, with `automatic_targeting_parameters: {"auto_target_without_gunner": true, "auto_target_with_gunner": false}` before `selected_gun_index`, and **no `orientation`** |

With settings, the "set" export shows the full key order: `name, position, quality, enable_logistics_while_moving, grid, trunk_inventory, ammo_inventory, driver_is_main_gunner, automatic_targeting_parameters, selected_gun_index, request_filters, orientation, color, label, items`.

- `trunk_inventory: {"filters":[{index, name, quality, comparator}]}`. A car's trunk has no bar: `set_bar` errors with "Given inventory does not have a bar".
- `grid: [{"equipment":{"name", "quality"?}, "position":{x,y}}]`. Each piece is also an `items` entry `{"id":{name, quality?}, "items":{"grid_count":1}}`.
- Fuel goes in `items` with `in_inventory`, inventory 1. Ammo was not exported. `selected_gun_index` set to 2 by script didn't stick.
- A spidertron's requests: `request_filters.sections[].filters[]` with `index, name, quality, comparator, count, max_count`, the same model as a requester chest (`Requests`).
- A car's colour is never written. A spidertron's is written (`color {r,g,b,a}`), as is its `label`.

## 3. Placing, turning, flipping

- **Positions** are whole 1/256ths of a tile. A vehicle placed at the cursor drops the rest **toward zero**: 20.37 gives 5214/256 and −20.37 gives −5214/256 (the check, §7).
- **From the item:**
  - a car or tank lands exactly at the cursor, with no grid snap;
  - its orientation is the hand's direction / 16, so each R adds 0.25;
  - H and V do nothing;
  - a spidertron always faces north (orientation 0).
- **A blueprint in hand:**
  - holding vehicles alone, it lands with its vehicle at the cursor (a lone car at −20.37, −30.71 gave −20.3671875, −30.70703125);
  - with buildings, the buildings snap as usual and the vehicle keeps its offset, which turns and flips with them;
  - turning east adds 0.25 to an orientation, so a car at 0.1 stands at 0.35;
  - flipping left to right gives 1 − o (0.9), top to bottom 0.5 − o (0.4);
  - a spidertron has no orientation and keeps none.
- **Placed,** R and H/V leave a car, tank or spidertron as it is.
- **What blocks one** is the prototype's collision mask, with the box turned with the vehicle. The game, with the item over an iron chest:
  - car: refused;
  - tank: refused;
  - spidertron: allowed (its mask is only `trigger_target`).

## 4. Drawing

- **Car and tank:**
  - `animation` (body, a runtime-tinted mask, a shadow) and `turret_animation`, each 64 directions;
  - the frame is picked with the game's projection, as rolling stock is (`RollingStockArt.Project`);
  - the turret lies along the body;
  - most layers come in `stripes`: a band of stripes side by side holds `frame_count` columns, one row per direction;
  - a band's first stripe holds frame 0; a mask that does not move lists its stripe twice, once per frame.
- **Spidertron:**
  - `graphics_set`: the base and torso are raised by `height` (1.5), with shadows on the ground;
  - its eight legs come from `spider_engine.legs`;
  - fitted from the game's shot of a spidertron at rest:
    - each foot stands at its `ground_position` as given;
    - each hip is at `mount_position` from the raised torso;
    - each knee is at the foot × (1 − `knee_distance_factor`/2), raised by `knee_height`;
  - each leg part (upper and lower) draws its top and bottom ends turned along it, and its middle turned and stretched between `middle_offset_from_top` and `middle_offset_from_bottom`.
- **Colour:**
  - a car's or tank's mask takes the entity's `color` when it has one, else white (the game's shots of script-made cars show white);
  - a spidertron's mask takes its `color`, else the API's default orange.
- **Not drawn yet:** the spidertron's leg shadows (`upper_part_shadow`, `lower_part_shadow`). Its body shadow is drawn.

## 5. Stages

- **V1, built:** drawing, palette, hand, placing, turning and flipping (§3, §4), the unloading bay (§6), and the check (§7).
- **V2, windows (proposed; needs approval):**
  - the car's and tank's window: trunk filters, ammo filters, fuel (`items`), logistics while moving, the driver as gunner, the selected gun;
  - the spidertron's window adds the label, the colour, auto-targeting with and without a gunner, and logistic requests through the existing `Requests` sections and Set request.
  - Layout to the game's screenshots, specified in its own section before building, as m4-design requires.
- **V3, the equipment grid (spec in §9):**
  - a grid editor for `grid` and its `items` entries;
  - shapes and sizes come from the equipment prototypes and `equipment_grid`.
- **Then:**
  - settings paste between vehicles of a type;
  - the upgrade planner (car to tank is not an upgrade in the game; to be checked);
  - leg shadows.

## 6. The landing pad's unloading bay

`landing-pad-unloading-bay` (2.1) is a `cargo-bay` with `has_direction: true` and a north, east, south and west `picture`. A cargo bay that says it has a direction now turns (four directions), and each direction draws its own picture. The plain cargo bay still doesn't turn. This was parity-audit gap 8, the one mismatch in the old turn check.

## 7. The check (done, 2026-12-25, unattended)

`tools/vehicles-check`:
- **The blueprint:** an iron chest, two cars (one turned once, one turned twice), a tank turned three times and a spidertron, all placed with the designer's hand (`--hand`, `--key R`, `--click`).
- **What the game did:** it built the blueprint through the cursor and revived the ghosts. Its export matches the designer's **key for key, 0 differences in 5 entities**: positions relative to the chest, orientations, fields and their order.
- **A lone car's blueprint** landed at the cursor, which is how the toward-zero rounding was found and fixed.
- **Items over a chest:** car and tank were refused, the spidertron allowed, as the designer decides.

To run it:
1. Write the designer's strings into a Lua file: `return { designer = "...", lone = "..." }`.
2. Run `run.ps1 -Data FILE`.
3. Run `python compare.py DESIGNER.txt results.txt`.

## 8. V2: the windows (spec, draft 3, approved 2026-12-26)

From the game's own windows: `tools/vehicles-windows`, unattended, 2026-12-25. It took 13 shots, filed in `C:\My\factorio\game-reference\windows\vehicles\`:
- each vehicle plain, set up by script, and as a ghost;
- the tank with its logistics off and with logistics while moving off;
- the tank's and spidertron's equipment grids;
- the exports of each, in `results.txt` there.

The windows are built as m4-design's (§1, §2, §4) and m5-plan's B6 rolling stock windows.

### 8.1 What the shots and exports settle

- **Window columns:** the game's left column, the Character inventory, becomes **Ghost cursor selection**, as in every building window (m4-design §2). The title bar keeps its search button.
  - car: one column after it;
  - tank and spidertron: two, the vehicle and **Vehicle logistics**.
- **Vehicle logistics** (the header's checkbox) writes `request_filters.enabled: false` when off (the `tank-logistics-off` export). This key is not in the API's `BlueprintLogisticSections`; the game writes it all the same. When on, it is left out.
- **Enable logistics while moving** is not in the main window. It is a checkbox at the top of the **equipment grid** window (`spidertron-grid.png`). Turned off by script, the main window's shot is unchanged (`tank-moving-off`). It writes `enable_logistics_while_moving`, which every export writes, true or false. A car has no grid, so it has no control for it.
- **Ammo** in a vehicle is not blueprinted (`car-set` held 10 magazines, `tank-set` 5 shells; neither export has them). Ammo **filters** are blueprinted: `ammo_inventory: {"filters":[{index, name}]}`, one index per ammo slot. Only **fuel** goes into `items` (inventory 1, as the locomotive's).
- **No control in any window:**
  - `driver_is_main_gunner` (set true by script, no checkbox in the car's shot) and `selected_gun_index`: the game sets both from the driver's seat;
  - the right-hand status light beside Trash unrequested (left out, as m4-design §5.5 leaves the chests' light);
  - the burn bar beside the fuel slots;
  - the Trash slots, which are still.
- **Which parts a vehicle gets comes from its prototype,** not its name, so a mod's vehicle gets the right ones:
  - the fuel row when its `energy_source` is `burner` (car 1 slot, tank 2; the spidertron's is `void`);
  - the Vehicle logistics column when `trash_inventory_size` > 0 (tank, spidertron);
  - the grid button when `equipment_grid` is set (tank `medium-equipment-grid`, spidertron `spidertron-equipment-grid`);
  - the label and colour header and Auto targeting on type `spider-vehicle`;
  - the trunk's size from `inventory_size`, the same at every quality (car and spider-vehicle prototypes have no `quality_affects_inventory_size`; only cargo wagons, containers and items with an inventory do).
- **Status text is left out,** as m4-design §1 says. B6 showed it for rolling stock; here it would always read "Ghost": the game's ghost shots show "Ghost" with a yellow dot, and its built ones "Working" or "No fuel".
- **Inventories:** the trunk is 80 slots at every quality. The car's trunk has no bar (`set_bar` errors), and no shot shows a red X, so no vehicle window has a limit.

### 8.2 The car and tank window (`car-set.png`, `tank-set.png`, ghosts `car-ghost.png`, `tank-ghost.png`)

The vehicle column, top to bottom:
1. **No status line** (§8.1).
2. **Preview:** the vehicle drawn still, facing as it stands.
3. **Fuel row:**
   - the prototype's `fuel_inventory_size` fuel slots (car 1, tank 2), each set as the locomotive's Fuel tab sets its slots;
   - a click opens the fuel picker (fuels of the energy source's `fuel_categories`) with a count, up to the stack size;
   - a right click clears;
   - written to `items` as `{"id":{name, quality?}, "items":{"in_inventory":[{inventory: 1, stack: k−1, count}]}}`, as `car-set` exports it;
   - the burn bar beside the slots is drawn empty.
4. A rule.
5. **Guns row:** each of the prototype's `guns` as its icon, still. Under each gun, its ammo slot:
   - an empty slot shows the game's ammo placeholder;
   - a click opens the item picker of the ammo the gun fires, by the categories in its `attack_parameters` (`ammo_category`, or the list `ammo_categories`, as the API allows either): car bullet; tank cannon shell, bullet, flamethrower; spidertron rocket (capture-robot-rocket is a `rocket`, so it appears there, as in the game);
   - the chosen ammo becomes the slot's filter, shown as the filtered empty slots are elsewhere (the item greyed);
   - written as `ammo_inventory.filters[]` `{index, name, quality, comparator: "="}`, quality from the picker's quality row, as the trunk and the cargo wagon write theirs;
   - a right click clears; with no filter left, `filters` is dropped, and `ammo_inventory` goes back to `null` when nothing else is left in it (as `Vehicles.Settle` does for a wagon's `inventory`);
   - the tank (and spidertron) end the row with the **grid button** (§8.5).
6. A rule.
7. **Trunk:** the label "Trunk", then `inventory_size` slots, ten to a row.
   - A click on a slot opens the item picker (any item, at its quality). The choice becomes the slot's filter `{index, name, quality, comparator: "="}`. That is how the game exports a filter given a quality (`car-set`, set by script with a quality); one given none is exported as `{index, name}`. What the game's own window writes is asked in §8.7.
   - A right click clears.
   - With no filter left, `filters` is dropped, and `trunk_inventory` goes back to `null` when nothing else is left in it.

### 8.3 The spidertron window (`spidertron-set.png`, ghost `spidertron-ghost.png`)

As §8.2, with these differences:
- **A header row at the top of the vehicle column, above the preview** (kept because it holds controls, m4-design §2):
  - the label (else the vehicle's name, "Spidertron") with its pencil;
  - the eyedropper (still, as the locomotive's in B6);
  - the colour swatch.
- **The pencil** edits `label` in place, as the train stop's name. Empty removes it.
- **The swatch** opens the lamp's colour flyout (M4) and writes `color {r,g,b,a}`. The swatch shows the API's default orange when there is none.
- **No fuel row:** its energy source is `void` (§8.1's rule).
- **No status line,** as §8.2.
- **Colour:** a picked colour is always written, even one equal to the default orange; only a spidertron that was never given one has no `color`. Clearing a colour is not offered, as the game offers none.
- **The guns row:** four rocket launchers with their ammo slots and the grid button.
- **Auto targeting** at the row's right: **Without gunner** and **With gunner**, two checkboxes writing `automatic_targeting_parameters` with both keys always, as every export writes it.

### 8.4 The Vehicle logistics column (tank and spidertron)

As the requester chest's logistic part (m4-design §4.7, §5.5), from the shots:
1. **Header:** the **Vehicle logistics** checkbox (§8.1, `request_filters.enabled`).
2. **Trash unrequested** (`trash_not_requested`). The status light at the row's right is left out.
3. **The section block:**
   - sections, groups, the multiplier, Add section and the delete button, as §4.7, through `Requests`;
   - a slot shows max over min, as the shot's "100 / 50";
   - Set request edits a slot;
   - there is no Request from buffer chests: the shots show none, so it is not written;
   - a request set with Set request writes `import_from`, as the requester's do (m4-design §7 B3). The vehicle exports have none, but they were set by script, and scripts write less than the windows do. The user's game session asks (§8.7).
   - Deleting the last section follows §4.7: `sections` left out, and `request_filters` dropped when nothing is left in it. The game does the same: a tank whose one section was removed by script exports no `request_filters` (`tank-no-sections`). A vehicle with no `request_filters` (that one, or an older blueprint) shows no sections, only Add section, as the game's window would after deleting them; this differs from the chests' one empty section (§4.7), since a vehicle's absent key means its sections were deleted.
4. **Trash slots:** `trash_inventory_size` (20, two rows of ten), with the trash icon, still.

`Requests` keeps flags that default to false and writes them only when true. `enabled` is the opposite: it defaults to true and is written only when false. A new `Requests.SetEnabled` does that, and is used only here.

Inside `request_filters` the order is fixed, whatever order the clicks come in: `sections`, `trash_not_requested`, `enabled`. The game writes that order whichever was set first (`tank-trash-and-off`, `tank-off-and-trash`).

### 8.5 The equipment grid window: the grid read-only in V2, its checkbox edits (`spidertron-grid.png`, `tank-grid.png`)

The grid button opens a window titled "<Vehicle> Equipment grid" **in place of** the vehicle's window, as the game does (it opens the grid as the player's opened GUI). m4-design §2 keeps one window at a time. The grid window's ×, and Esc once the hand is empty (m4-design §2), go back to the vehicle's window; a second Esc closes that. Going back is the designer's choice: where the game returns has not been seen. The grid window has these columns:
1. Ghost cursor selection.
2. **Equipment grid:**
   - the **Enable logistics while moving** checkbox (`enable_logistics_while_moving`, written true or false);
   - the grid, `width` × `height` cells from the vehicle's `equipment_grid` prototype (tank 6 × 8, spidertron 10 × 6);
   - each piece of `grid` drawn at its `position` with its equipment's `sprite` over its shape;
   - **Equipment grid size: W×H**.

The game's other statistics (shield capacity, the roboport's lines) are left out.

Placing and removing equipment is V3. In V2 the grid shows what the blueprint holds, and its `items` `grid_count` entries are kept as they are.

### 8.6 Code

- **`WindowKind.Vehicle`:** car, tank and spidertron, chosen by the prototype. It replaces the two Fallback rows in `WindowCoverage`, and the coverage table points at this section.
- **`MainWindow.VehicleWindows.cs`:** the windows. It reuses:
  - the locomotive's fuel slots;
  - the cargo wagon's filter slots (`Vehicles.SetFilter`, `Filters` and `Settle` in `Trains.cs`). They are fixed to the key `inventory` today and gain a key parameter (`trunk_inventory`, `ammo_inventory`). Note that `Vehicles` in Format (`Trains.cs`) holds rolling stock's settings, while `VehicleArt` in GameData (`Vehicles.cs`) holds the pictures;
  - `ItemFilters`;
  - `Requests` with Set request;
  - the train stop's rename;
  - the lamp's colour flyout.
- **`VehicleArt`** gains the guns' ammo categories, the fuel slot count and categories, and the grid's size, from the game data.
- **Edits** go through `FieldEdits` and `SetKeys` like the other windows, so a click is one step of undo.
- **Key order:** a new key goes where the game writes it. The shared writers don't do that: `BlueprintEntity.SetSlot` puts a new `items` after `quality` or `position`, though the game writes it last; `Requests` and `Vehicles.Settle` append. So a new helper, `VehicleKeys.Place(entity, key)`, moves a key just added to its place in §2's list (name, position, quality, enable_logistics_while_moving, grid, trunk_inventory, ammo_inventory, driver_is_main_gunner, automatic_targeting_parameters, selected_gun_index, request_filters, orientation, color, label, items). It runs after every vehicle edit that adds a key. It places a key just after the nearest key before it in the list that the entity holds, so its places are relative to the list's own keys; keys outside the list (`entity_number`, unknown ones) stay where they are. A test sets fuel on a car with no `items` and checks `items` comes last.
- **Round trips:** keys the windows don't touch stay as they are, including `grid`, `items` other than fuel, `driver_is_main_gunner`, `selected_gun_index` and unknown ones. The `{ }` toggle to Fields shows every key, as for every game building.

### 8.7 Tests and the check

- **Tests:**
  - each control writes the export's key and value (from `results.txt`);
  - clearing the last filter writes `null` when nothing else is left in the inventory;
  - `enabled` is written only when false;
  - the ammo picker offers only the gun's ammo;
  - fuel slots match the prototype;
  - the window coverage table covers both types.
- **The check, unattended (the game builds the designer's blueprint):** a car, tank and spidertron set up in the designer with every V2 control (trunk and ammo filters, fuel, label, colour, targeting, logistics off, trash unrequested, two request sections, logistics while moving off). The game builds them through the cursor (`tools/vehicles-check`, extended), and its export is compared key for key.
  - Where the game builds something different, the designer is changed to write as the game does.
- **Settled by script already:** the order inside `request_filters` and the export with no sections (§8.4).
- **The user's prepared game session (what the game's own windows write; a build can't show it).** One scenario per question, each with a panel saying the test, the steps and what to expect, results recorded by script:
  1. **Trunk filter:** on a placed car, set a trunk slot's filter in its window; the script exports it. Does it carry `quality` and `comparator`?
  2. **Ammo filter:** on a placed tank, set the cannon's ammo slot filter; exported. The same question.
  3. **Request:** on a placed spidertron, set a request with Set request; exported. Does it carry `import_from`?
  Answers change only what the designer writes; the windows' layout stands.
  The session is `tools/vehicles-session` (`run.ps1 -Case trunk-filter | ammo-filter | spider-request`): each time the vehicle's window closes, the script blueprints it and records the key in question, shown in the panel and written to `script-output\bpd-vehicles-session\<case>.txt`.
  **Results (the user, 2026-12-26; copies `trunk-filter.txt`, `ammo-filter.txt`, `spider-request.txt` in `game-reference\windows\vehicles`):** all three as the designer writes them, so nothing changed.
  1. Trunk filter: `{"index":1,"name":"iron-plate","quality":"normal","comparator":"="}`, quality and comparator written.
  2. Ammo filter: `{"index":1,"name":"cannon-shell","quality":"normal","comparator":"="}`, the same.
  3. Request: `{"index":1,"name":"iron-plate","quality":"normal","comparator":"=","count":100,"import_from":"nauvis"}`, `import_from` written.

### 8.9 As built (2026-12-26)

Built to §8.1 to §8.6 (`MainWindow.VehicleWindows.cs`, `VehicleKeys`, `Requests.SetEnabled`, `Vehicles.SetFilter`'s key, `VehicleArt`'s window parts, `Prototypes.Equipment`, `IconCache.Sprite`). The user's own window shots (2026-12-26, filed as `*-user.png`, `*-grid-user.png` and `*-set-request.png` in `game-reference\windows\vehicles`) added three details, built so:
- A car-type vehicle with `allow_remote_driving` (the tank, not the car) shows **Drive remotely** under its picture, still, as the locomotive's. The spidertron, which has it too, shows none.
- The spidertron's label is bold text with a pencil, which turns it into a box (not a box all the time).
- An empty fuel slot shows the game's faint fuel mark (`empty-fuel-slot.png`), as an empty ammo slot shows its ammo mark; the locomotive's Fuel tab too.
- The car has no logistics (the user: an early game vehicle, loaded by hand), which §8.1's rule already gives: it has no trash slots.

The grid window's pieces fill their cells on the grid's own grey, as the game draws them.

Tests (`VehicleWindowTests` against the game's exports, and `VehicleTests`): every control writes the export's key and value in the game's order; clearing the last filter gives `null` back; `enabled` only when off and last; deleting the last section drops `request_filters` and Add section gives it back; the ammo picker's categories; fuel slots, trash, grid and Drive remotely from the prototype; the coverage table.

**The game check (2026-12-26, unattended):** `VehiclesGameCheck` (run with `BPD_VEHICLES_CHECK=FILE`) writes the designer's blueprint through the windows' own writers: a car with trunk filters at a quality and at any, an ammo filter and coal; a tank with two ammo filters, solid fuel, logistics off, Trash unrequested, two request sections and logistics while moving off; a spidertron with label, colour, Auto targeting, an ammo filter, a trunk filter and a request. `tools/vehicles-check` built it through the cursor and exported it. The one difference was the colour's numbers: the game keeps colours in single precision (0.2 comes back as 0.20000000298023224), so the colour flyout now writes them so, for every building with a colour. After that, **0 differences in 4 entities**. Copies of the blueprint and results: `v2-check-designer.txt`, `v2-check-results.txt` in `game-reference\windows\vehicles`.

### 8.8 Left for later

- V3, editing the grid.
- Settings paste between vehicles: what the game pastes, from car to car and spidertron to spidertron, is to be found in a game run first.
- The upgrade planner.
- Leg shadows.

## 9. V3: the equipment grid (spec, draft 5, approved by the user 2026-12-26)

V2's grid window (§8.5) shows `grid` read-only. V3 makes it editable: put equipment in and take it out, at a quality, as the game's grid window does in remote view (§9.6, the user's answers). Evidence: the API (`BlueprintEquipment`, `ItemInventoryPositions.grid_count`, `LuaEquipmentGrid`, `EquipmentPrototype.take_result`, `EquipmentGridPrototype.locked`, `QualityPrototype.equipment_grid_*_bonus`), the game data, and the unattended run `tools/vehicles-grid` (2026-12-26; `grid-results.txt` and three shots, `tank-order-grid.png`, `tank-ghost-equipment-grid.png`, `spidertron-legendary-grid.png`, in `game-reference\windows\vehicles`), with the user's own shots of §8.9.

### 9.1 What the run and the docs settle

- **Size grows with the vehicle's quality.** Width and height each grow by the quality's `equipment_grid_width_bonus` and `equipment_grid_height_bonus`, which default to its `level` (the prototype docs). The run measured: tank 6×8, 7×9, 8×10, 9×11, 11×13 from normal to legendary (levels 0, 1, 2, 3, 5); spidertron 10×6 to 15×11. A legendary spidertron took an exoskeleton at (13, 7), past the normal grid, and exported it there.
- **Pieces are written in the order they were placed,** not by position: shield at (0, 4), then batteries at (3, 0) and (0, 0), then solar panels, came back in that order.
- **One `items` entry per item and quality,** its `grid_count` the number of pieces: two batteries gave one entry with `grid_count: 2`; a rare solar panel its own entry, `"id": {"name", "quality": "rare"}`.
- **The `items` entries' order is consistent with the game's menu order,** normal before higher qualities; the check confirmed it (§9.8). The grid's entries came back as solar panel, rare solar panel, battery, shield. That is the menu order, but also the placing order (shield, battery, battery, rare solar, solar) read backwards; only `tank-ghost-equipment` (battery, then shield; written battery, shield) tells the two apart, and it is one small case. By the menu: all three are in the combat group (order `e`); the solar panel and battery in subgroup `equipment` (order `e`), the shield in `military-equipment` (`g`); within `equipment`, solar `a[energy-source]-a[solar-panel]` before battery `b[battery]-a[battery-equipment]`. Fuel's entry came before the grid's (coal, then a solar panel), which the same rule gives: coal's group, intermediate products, has order `c`. Every vanilla fuel is in intermediate products, so fuel always sorts first in the game's data. The order of two fuels together, and of a mod's fuel in a later group, was not seen; the check asks (§9.5).
- **Quality on a piece:** `"equipment": {"name", "quality"}`; normal writes no quality.
- **Ghost pieces are written as pieces.** A built tank with a battery and a ghost shield exported both alike, each with its `grid_count`. So a blueprint can't tell a planned piece from a placed one, and the designer holds only pieces, drawn plain (not with the game's blue ghost tint).
- **A vehicle ghost has no grid in the game** (`LuaEntity.grid` is nil for a tank's ghost), yet a ghost built from a blueprint keeps the blueprint's grid and exports it unchanged (the run pasted `tank-order` as a ghost and exported it again: the same `grid` and `items`, its `item_requests` in the blueprint's order). The game's player can't edit a ghost's grid; the designer can, as it edits everything as a plan (memory: editing may go further than the game for easy blueprinting).
- **What fits:** a piece fits a grid when one of its `categories` is in the grid's `equipment_categories` (every vanilla piece and grid is `armor`). A piece covers its `shape`: `full` covers its width × height; `manual` covers only its `points` (none in vanilla; mods may use it). Pieces may not overlap or reach past the grid's edge. A grid with `locked: true` takes no edits.
- **A piece's item** is its equipment's `take_result`, which defaults to the equipment's own name (the prototype docs; in vanilla only the personal roboports set it, each to its own name). Ghost cursor selection offers the items whose `place_as_equipment_result` is an equipment that fits, leaving hidden items out (the electric energy interface's).
- **Other keys on a piece** (`power_production`, `power_usage`, `buffer_size` for the electric energy interface; `burner_fuel_inventory` for a burner generator) are kept as they are, with their piece.

### 9.2 The window

The grid window of §8.5, with these changes:
1. **Ghost cursor selection** (the left column) is where equipment comes from, as in the game's grid window (the user, §9.6). While the grid window is open it also offers the equipment items (§9.1), each in its own group and subgroup as the game's menus place it (the combat group), with its quality row. A click on one puts it in the cursor at the pressed quality, as Ghost cursor selection puts a building in the hand elsewhere (m4-design §4.9). A piece that doesn't fit this grid's categories can be taken, and shows red over the grid. A building picked there does what it does in every window. Going back to the vehicle's window, or closing, empties the cursor.
2. **The grid** is `width + bonus` × `height + bonus` cells at the vehicle's quality (§9.1). The size line under it says so ("Equipment grid size: 11×13"), and the grid button's tooltip in the vehicle's window gives the same size.
3. **With equipment in the cursor,** its shape follows the mouse, snapped to cells, centred under the cursor (the user: it leans to the centre): its top-left cell is floor(mouse ÷ cell − size ÷ 2 + 0.5), in cells (rounding halves up, not to even), from the mouse's position over the grid. It is green where it fits, red where it doesn't (overlap, edge, category). A left click where it fits places it (one step of undo), and the equipment stays in the cursor for the next, as a building stays in the hand. Q or Esc empties the cursor (the user); a right click does nothing then.
4. **A click on a placed piece, left or right, with an empty cursor, takes it out** (one step of undo). In the game either click marks the piece for deconstruction and robots take it out (the user); a blueprint holds no such mark, so the designer takes the piece out of `grid` at once. With equipment in the cursor, a click over a piece is a placing click, refused where it overlaps. There is no moving a piece: the game has none; take it out and place it again.
5. **Pieces** are drawn as V2 draws them, on a backing a shade lighter than the cells (the shots), over only the cells their shape covers (a `manual` shape's points), with the quality badge at the lower left for any quality but normal (`tank-order-grid.png`'s rare solar panel). A piece's tooltip says its name and quality. A piece whose equipment the game data doesn't know (a mod not installed) is drawn as a 1×1 box with its name, and that cell blocks placing (its true size is unknown); a click takes it out like any other, and the designer never drops it on its own.
6. **Pieces outside the grid** (the vehicle's quality was lowered after they were placed, or a blueprint from elsewhere): the canvas grows to show them past the grid's edge, in red, with a line under the grid, "N pieces don't fit this grid". Overlapping ones are drawn in `grid`'s order, the later on top; a click takes out the top one. The designer never removes them on its own (round trips).
7. **A locked grid** (`locked: true`, mods) is shown read-only, as in V2, with "This grid is locked" under it.
8. The game's statistics lines (battery and shield capacity, solar power, movement bonus) stay left out, as in V2.

### 9.3 What an edit writes

- **`grid`:** a placed piece is added at the end, `{"equipment": {"name", "quality"?}, "position": {"x", "y"}}`; a removed one leaves the list. The last one removed takes `grid` away (a vehicle with none writes no `grid`, as every plain export). A new `grid` goes in its place by `VehicleKeys.Place` (after `enable_logistics_while_moving`).
- **`items`, after every grid edit and every fuel edit on a car, tank or spidertron** (V2's fuel slots too, since `BlueprintEntity.SetSlot` appends a new entry at the end). The locomotive shares the fuel row but is left as it is: its order with two fuels hasn't been seen.
  - the `grid_count` of each item and quality is worked out again from `grid`, counting the pieces whose equipment the game data knows; an item with none left loses its `grid_count`;
  - entries the designer can't account for are kept as they are: an entry whose item is no known equipment's `take_result` keeps its `grid_count` (a mod's equipment not installed);
  - the entries are then put in menu order (item group, subgroup, item `order`, name), and by quality level within an item, a quality the game data doesn't know after the known ones in its original order; an entry with both `in_inventory` and `grid_count` sorts by its item like any other; entries the game data can't place in the menus keep their order, after the others;
  - entries of the same item and quality are merged into one, the earlier entry's `in_inventory` places first (an item that is both fuel and equipment, none in vanilla, would otherwise get two, since `SetSlot` merges only into an entry that has `in_inventory`); an empty `in_inventory` list is dropped (`SetSlot` leaves one when a mixed entry loses its last slot);
  - an entry left with nothing goes, and an empty `items` goes; a new `items` is put in its place by `VehicleKeys.Place` (last, as every export writes it; `SetSlot` would put it after `position`).
  - So a hand-made blueprint whose `items` doesn't match its `grid` is put right by its first grid or fuel edit; an unedited one round-trips byte for byte.
- **Keys** are untouched where the window doesn't edit them.

### 9.4 Code

- **Format, `EquipmentGrid`:** `Pieces(entity)`, `Place(entity, name, quality, x, y)`, `Remove(entity, index)`, and `SettleItems(entity, itemOf, menuKey)`, which rewrites the `grid_count` entries and the order of §9.3; pure JSON, so tested without the game. `itemOf` returns null for equipment the game data doesn't know.
- **GameData:** `EquipmentArt` gains its categories, its `manual` points and its item (`take_result`, else its name); `EquipmentGridSize` gains its categories and `locked`; `GridAt(grid, quality)` gives the size with the quality's bonus (read from the quality prototypes, defaulting to `level`); the menu key of an item (group order, subgroup order, item order, name), from `MachineSettings`' menu order.
- **App, `MainWindow.VehicleWindows.cs`:** the grid's cursor, hover, placing and taking out; Ghost cursor selection offering the equipment items while the grid is shown; the grid button's tooltip and `GridColumns`' canvas sized by `GridAt`; V2's fuel slots (`FuelSlotsRow` in `MainWindow.TrainWindows.cs`, shared with the locomotive) run `SettleItems` after their edit for a vehicle only, through a callback the vehicle window passes. V2's text changes: the grid button's tooltip gives the `GridAt` size, and the line "Placing equipment comes later" goes.

### 9.5 Tests and the check

- **Tests:** against `grid-results.txt`: pieces placed in the run's order give its `grid` and `items` exactly (`tank-order`); fuel then a solar panel (`tank-fuel`), and pieces first then fuel, which must give the same order; a rare piece; the legendary spidertron's size and its piece at (13, 7). Overlap, edge, category and a locked grid refused; a `manual` shape covers only its points; removing a piece keeps the others' order and keys; removing the last piece removes `grid` and its items; an unknown piece's entry kept; sizes at every quality from the game data equal the run's; an unedited vehicle with a grid round-trips.
- **The check, unattended:** a tank and a spidertron set up in the designer, so that the candidate rules (placing order, placing order backwards, position, menu order) give different answers:
  - the tank: pieces placed shield at (0, 0), solar panel at (5, 7), battery at (2, 0) (position order: shield, battery, solar; menu order: solar panel, battery, shield; placing order backwards: battery, solar, shield), a rare solar panel, two batteries, one piece taken out; coal in fuel slot 1 and wood in slot 2 (menu order: wood, then coal; both in `raw-resource`, wood `a[wood]`, coal `b[coal]`);
  - the spidertron: pieces of several qualities, past the normal grid at its quality.
  The game builds them through the cursor (`tools/vehicles-check`). A ghost copies the blueprint's `grid` and `items` as written (the run's paste), so comparing a ghost proves nothing about order. So the script makes the game write them itself:
  1. `revive()` each vehicle ghost; it returns the vehicle, whose grid holds equipment ghosts, and an item-request proxy;
  2. export at once (a built vehicle writes its ghost pieces itself, in the game's own order, as `tank-ghost-equipment` showed); this export is compared on `grid` and the `grid_count` entries only, since the fuel still comes from the proxy, in the blueprint's order;
  3. then `grid.revive(equipment)` each equipment ghost, put the fuel in with `get_inventory(defines.inventory.fuel)` (its stacks as the plan says), destroy the proxy so its pending requests aren't written, and export again.
  It also pastes the same tank with its `items` deliberately out of order and does the same, to see that the game writes its own order. Both exports are compared with the designer's, key for key; differences are fixed in the designer, as for V2. If the menu-order rule is disproved, only §9.3's sort changes.

### 9.6 For the user to answer (game knowledge, not a check)

Answered by the user (2026-12-26):
1. In remote view, can you put an equipment ghost into a placed vehicle's grid? **Yes; robots load it.**
2. Where does the equipment come from? **Ghost cursor selection** (the grid windows in the user's shots, §8.9).
3. A left click on a placed piece? **Marks it for deconstruction; robots unload it.**
4. A right click on a placed piece? **The same.**
5. Where does a piece in the cursor land? **It leans to the centre, under the cursor.** Each piece takes its own number of cells (an exoskeleton 2×4), which pieces a grid takes is in the game data, and grids grow with the vehicle's quality (all in §9.1).
6. What empties the cursor? **Q or Esc.**

### 9.7 Left for later

- The statistics lines (they depend on every piece's quality multipliers).
- Equipment in settings paste and the upgrade planner.
- Mods' grids on rolling stock (`equipment_grid` on a locomotive or wagon): the same window would serve; not offered until a mod is seen using it.

### 9.8 As built, and the check (2026-12-26)

- **Code:** `EquipmentGrid` in Format (`Pieces`, `Place`, `Remove`, `SettleItems`); in GameData `QualityInfo.GridWidthBonus`/`GridHeightBonus`, `ItemFacts.PlacesEquipment`, `MachineSettings.MenuKey`, `EquipmentGridSize.Categories`/`Locked`/`At`/`Fits`, `EquipmentArt.Categories`/`Points`/`Item`/`Cells`, `Prototypes.EquipmentItems`; the grid section of `MainWindow.VehicleWindows.cs`; `FuelSlotsRow` takes a settle callback, passed for cars, tanks and spidertrons only. Ghost cursor selection already listed every item, so the equipment was in its Combat tab without a change. Dev: `--open X,Y --grid` with `--screenshot` saves a vehicle's grid window.
- **Tests:** `VehicleGridTests` (14, against `grid-results.txt`); 781 tests pass.
- **The check** (`tools/vehicles-check` in its grid mode; data from `BPD_GRID_CHECK=FILE dotnet test --filter MakeTheGridCheck`; `compare.py DESIGNER RESULTS CASE`): the tank and legendary spidertron of §9.5, and the same tank with its `items` written backwards. **0 differences** in all four exports: the revived vehicles with their pieces still ghosts (grid and counts), and after the pieces were revived and the fuel put in (key for key). The backwards tank came back in the designer's order: **the game writes `items` in menu order** (group, subgroup, item order), then by quality level: wood before coal, fuel before equipment, rare solar panel before battery on the spidertron, normal battery before uncommon. Copies in `game-reference\windows\vehicles` (`v3-check-*.txt`).
