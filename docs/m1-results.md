# M1 results so far

Built per [m1-plan.md](m1-plan.md), steps 1 to 5. Waiting on the user's own blueprints (step 6).

## What was built

- **Sprite data** (`Blueprint.GameData`): `SpriteReader` reads Sprite, Animation, RotatedSprite, Sprite4Way/Animation4Way, sheets, layers, stripes, `filenames` and lists of pictures into flat layers for frame 0 of one direction; lights, glows and additive layers are left out. `EntityGraphics` holds the per-type table of where pictures live, plus a fallback list, and adds working visualisations marked `always_draw` (they hold the electric mining drill's body, the foundry's pipe connections and more; status lamps are left out). Read at load for every placeable entity and four directions.
- **Drawing** (`Blueprint.Render`): `SpriteCache` cuts each frame once on a background thread, keeps only the cut and multiplies in tints (`apply_runtime_tint` layers take the default player colour). Order: tiles, footprints of icon-drawn entities, their icons, all shadows at half strength, then sprite layers with entities sorted top to bottom, then quality badges.
- **Tiles**: their art from 24 px/tile (where sprites start), as `map_color` squares below that. Each kind of tile is one draw: a 16×16-tile patch laid out once from the tile's variations (`main` sheets, bigger squares placed with their probability; or `material_background` panels) and repeated as a brush over the tiles' merged shape. Edges, where a platform meets space: the game draws the platform's underside into the empty cells around it (the transition's `background_layout`, drawn under the tiles; its overlays are blank and its masks empty). Each empty cell takes a piece by the sides and corners its neighbours close: side, outer corner, inner corner, double side (a 1-wide gap), U (a 1-wide notch), or the `o` cover for a hole. Each piece is a tile wide and up to 8 tiles tall, its top tile on the cell, the rest hanging below; pieces lower down cover those above. The sheets' rows are the direction (sides: the side the tiles are on, north 0, east 1, south 2, west 3; corners: NE 0, SE 1, SW 2, NW 3; double side: 0 north and south, 1 east and west; U: the closed side facing the opening). Found by matching every piece against the game's screenshots of test patterns (mean error about 3 of 255 for the right piece, 15 to 25 for the next best). The game picks variants at random; the designer picks them by a hash of the cell, so the look matches but not each piece. Drawn from 24 px/tile, only pieces in view: 764 on the largest Starships ship.
- **Turrets** (added after the user saw them all pointing north): pictures with `direction_count` (rotated sprites and animations) take the frame for the entity's direction, and a sheet split over `filenames` picks its file by `line_length` times `lines_per_file` (the artillery barrel, 256 directions). Checked on the railguns of Into the Darkness. Gun, laser, rocket and tesla turrets aim freely, so a blueprint keeps no facing for them (not even inside the game: a gun turret item reads `direction` nil, and its exported string builds facing north); they are drawn facing north, as the game builds them from a string. Only turrets with `turret_base_has_direction` (the railgun) save one.
- **Book list**: a book's blueprints in a list beside the canvas, each with its building count; it never takes keyboard focus, so W, A, S, D keep panning.
- **Controls**: left drag pans (middle too), W, A, S, D and the arrows pan while held, the wheel zooms, as in the game. The right button is kept free for deleting in M2; the full list is in the proposal under Editing.
- **Wires**: red, green and copper, from the blueprint's `wires`, between the connectors' points in the dump (`connection_points` for poles, input/output points for combinators, `circuit_wire_connection_points`, `circuit_connector`), with a slight sag and the game's shadow points, 0.03 tiles thick as in the game. Drawn from 24 px/tile. An entity with a red or green wire also gets its circuit connector box (`circuit_connector.sprites`: base, wire pins, the blue LED off, and their shadows), as the game adds it.
- **Quality badges** bottom-left of the footprint.
- Special types (belts, pipes, inserters, walls, rails, vehicles, ...) still draw as icons on footprints, as planned for M3 and M5.

Found on the way, all from the dump:
- 2.1 logistic chests have no `picture`; theirs is `robot_door.animation`.
- The cargo bay keeps a list of pictures per direction (`picture.north` is a list).
- The tesla turret's `base_visualisation` is a list of parts; the gun turret's is one part.
- The electric mining drill's body is an always-drawn working visualisation, not part of `graphics_set.animation`.
- The cargo bay has a second look for space platforms (`platform_graphics_set`); a blueprint with a platform hub or foundation tiles now uses it. Inserters also have a `platform_picture` (for M3).
- The hub, cargo bays and landing pad join up through `connections`, now drawn. Worked out from the game's own Lua (`data/base/graphics/entity/cargo-hubs/connections/connections.lua` names the 12 pieces) and checked against screenshots the game took of the user's platform and of test layouts:
  - Cells are 2×2 tiles. Each cell takes an 8-bit mask of its neighbours, clockwise from the top-left (bit 0 top-left, 1 top, ..., 7 left; the API docs' "right tile has bit 7" is a slip). `tileset_mapping` turns the mask into pieces; walls pick one of two groups by cell parity, then a variation.
  - Bridges join different entities where they meet, on the corner between cells: wide where a seam runs through the interior, a crossing where three or four entities meet, narrow (on the edge cells' centre line) where a seam reaches the outer edge.
  - Pictures keep their `render_layer` and the canvas now draws by render layer first, then top to bottom.
  - Cargo hatches draw closed (frame 0): the bay's lids at their `offset`, the hub's and pad's big covers (`giga_hatch_definitions`).
- Ground truth: a dev-only scenario (outside the repo) builds a blueprint in game and saves `game.take_screenshot` shots. Run with the `SteamAppId` environment variable set, `factorio.exe` starts directly instead of restarting through Steam. The screenshots stay outside the repo.

## Tests

35 pass. The GameData tests check every placeable entity outside the special list has sprites, every layer's rectangle lies inside its PNG (size read from the PNG header), and spot checks: assembler layers, directions (storage tank's 2-frame sheet, steam engine's north/east only), drill and foundry always-drawn parts, all six turrets' bases, tile colours and art, quality icons, the cargo bay's platform look, connection pieces, render layers and hatches, wire points, circuit connectors. The Format tests read the platform's 113 wires and round-trip the user's 29-blueprint book.

## Speed

Dense generated blueprint, Factorio closed, sprites from 24 px/tile (the threshold chosen in M0 for icons; no change needed):

| px/tile | maximized 1920Ã—960: avg / p95 | entities | images | windowed 1384Ã—812: avg / p95 | images |
|--:|--:|--:|--:|--:|--:|
| 24 | 16.7 / 16.7 ms | 1,229 | 2,080 | 16.7 / 16.7 ms | 1,139 |
| 32 | 16.7 / 16.7 ms | 606 | 1,046 | 16.7 / 16.7 ms | 598 |
| 64 | 16.7 / 16.7 ms | 152 | 263 | 16.7 / 16.7 ms | 169 |

About 2,000 sprite draws hold vsync here, more than M0's icon draws did. (Since M0 the canvas draws everything under one world transform; that may be why.) The zoom to watch is 16 px/tile, outlined footprints over about 8,500 entities: one maximized run had 33 ms frames there (avg 17.7 ms), as M0's runs ran close (17.0 to 17.3 ms).

## Still to do

- The user's own blueprints, including a book and a platform with tiles: compare with the game.
- Confirmed by the user (2026-12-19): wires, connector boxes, and the Starships book's ships, for every type M1 draws.
- Tile edges: done (see Tiles above), a draw per piece in view, well under the sprite budget. Planet tiles draw no transitions: the ground under a blueprint is unknown.
- Wire attachment points of a few types (power switch, some modded entities) fall back to the entity's centre.
