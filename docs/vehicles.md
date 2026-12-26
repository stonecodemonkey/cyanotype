# Vehicles: cars, tanks and spidertrons

Status: **draft 1, not yet approved.** The user authorised building stage V1 overnight (2026-12-25) for review in the morning. Stages V2 and V3, the windows and the equipment grid, wait for approval of this spec. Item 3 of the parity audit's order ([parity-audit.md](parity-audit.md) gaps 7 and 8).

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
