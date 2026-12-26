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
- **V3, the equipment grid (proposed; needs approval):**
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
