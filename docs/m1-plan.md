# M1: the viewer

Goal (from the proposal): a generic sprite renderer, blueprint books and quality badges. **Done when** the user's own blueprints look right, except the types that depend on their neighbours (those are M3).

Built on M0. The rule from M0 holds: match what the game does. Detail follows zoom; sprites draw only where the game would show them.

## What draws how

| Kind | M1 draws |
|---|---|
| Most buildings (assemblers, furnaces, chests, poles, combinators, labs, drills, tanks, turrets, reactors, mods' buildings, ...) | **Sprites**, frame 0, by direction, shadows underneath |
| Belts, undergrounds, splitters, loaders, pipes, pipe-to-ground, heat pipes, walls, gates, inserters, rails, rail signals | Icon on footprint, as in M0 (M3 and M5 give them renderers) |
| Tiles in the blueprint (concrete, landfill, platform foundation) | Squares in the tile's `map_color`, under everything |
| Unknown names | Grey `?`, as in M0 |

## 1. Sprite data (Blueprint.GameData, no WPF)

A sprite layer, read from the dump: `File, X, Y, Width, Height, Shift, Scale, DrawAsShadow, Tint, ApplyRuntimeTint`. The reader turns any of the game's picture formats into a list of layers for frame 0 of one direction:

- **Sprite**: `filename`, `width`/`height` or `size`, `x`/`y` or `position`, `shift`, `scale`; or `layers`.
- **Animation**: frame 0 is at `x`/`y` of the first file (`filename`, or `filenames[0]`, or `stripes[0]`).
- **RotatedSprite** / **RotatedAnimation** (`direction_count`): pick a frame by index; laid out `line_length` to a row.
- **Sprite4Way / Animation4Way**: `north`/`east`/`south`/`west`, or `sheet`/`sheets` with `frames` (frame = direction; with 2 frames, east and west use frame 1), or one picture for all.
- Skipped: `draw_as_light`, `draw_as_glow`, and anything only shown while working.

**Which property, per type:** a table, first match wins, for example `graphics_set.animation`, `picture`, `pictures` (but `pictures.picture` for storage tanks), `sprites`, `animations`, `structure`, `graphics_set.base_visualisation.animation` plus `folded_animation` for turrets, `off_animation` for labs, `picture_off` for lamps, `chargable_graphics.picture`, `robot_door.animation` for 2.1 logistic chests, `pictures.<dir>.structure` for boilers, `horizontal_animation`/`vertical_animation` for steam engines. A type with no entry tries the common names; nothing found means icon.

Read at load for every placeable entity and its four directions, so drawing never touches JSON.

**Tests** (against the dump and install): every placeable entity outside the M3/M5 list resolves to at least one layer; every layer's file exists and its rectangle lies inside the PNG (read the size from the PNG header, no decoding); spot checks (assembler 2: base, animation frame 0, shadow; storage tank east uses frame 1).

## 2. Drawing sprites (Blueprint.Render)

- **Sprite cache:** cut each (file, rectangle, tint) once on a background thread, `Freeze()`, keep only the cut, not the sheet. Tint by multiplying pixels once at cut time. `apply_runtime_tint` layers get a default player colour.
- **Placement:** a layer of `Width × Height` pixels at `scale` covers `Width × scale / 32` tiles, centred on the entity's position plus `shift`.
- **Order:** shadows of everything in view first (at the game's shadow strength, about 50% black), then entities sorted by their position's y, each with its layers in order.
- **Threshold:** sprites from a zoom found by measuring (below).

## 3. Measure first

Sprites cost two to four draws an entity, and M0 found WPF tops out at about 1,500 to 2,000 image draws a frame here. Before polishing, benchmark sprites maximized at 24 and 32 px/tile on the dense generated blueprint. Pick the threshold where p95 stays at 16.7 ms, with icons between the footprint and sprite thresholds if the gap is worth it. If even 32 px/tile (the game's default zoom) drops frames, stop and bring the numbers to the user (cell bitmap caching is the fallback).

## 4. Quality badges

An entity with `quality` other than normal shows the quality's icon (from the `quality` prototypes) in its bottom-left corner, about a third of a tile, when sprites or icons are drawn.

## 5. Tiles and books

- **Tiles:** `blueprint.tiles` drawn as `map_color` squares under entities (the tile's real art can come later).
- **Books:** the picker from M0 stays; check it with a real book of the user's (nested books show as "Book / Inner / Blueprint").

## 6. The user's turn

Paste their own blueprints (factory sections, a platform, a book) and compare with the game. Note anything that looks wrong outside the M3/M5 list.
