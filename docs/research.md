# Research: how a designer outside the game can work

Findings from 2026-12-18, checked against Factorio 2.1.25 with Space Age on this machine. "Dump" means `data-raw-dump.json` from `factorio.exe --dump-data`.

## 1. The blueprint string

- **Encoding:** one version character (`0`, unchanged through 2.x), then base64 of zlib-compressed JSON. Decoding: drop the first character, base64-decode, inflate. 2.x also imports plain JSON pasted in directly. .NET has everything for this built in: `Convert.FromBase64String`, `ZLibStream`, `System.Text.Json`.
- **Top level:** one of `blueprint`, `blueprint_book`, `upgrade_planner`, `deconstruction_planner`. A book holds `blueprints` with an `index` each, and can nest books.
- **Version:** a 64-bit number made of four 16-bit parts. A blueprint from this save reads `0x0002_0001_0019_000A` = 2.1.25.10.
- **A blueprint** (from the user's egg burner): `icons`, `entities`, `wires`, `item`, `version`; also, when used, `label`, `description`, `tiles`, `schedules`, `parameters`, `snap-to-grid`, `absolute-snapping`, `position-relative-to-grid`.
- **An entity:** `entity_number`, `name`, `position` (the entity's centre, in tiles: an odd-sized entity sits on .5), `direction`, and whatever else applies: `quality`, `recipe`, `recipe_quality`, `mirror`, `items` (module and fuel insert plans), `control_behavior`, `override_stack_size`, `tags` (the Ratio combinator keeps its script in `tags.ratio_source`), and many type-specific fields.
- **Directions:** 16-way since 2.0. North 0, east 4, south 8, west 12. Most buildings only use those four. Rail pieces use only the eight even values (straight and half-diagonal rails 0, 2, 4 and 6; curves all eight); signals and rail ends use all 16 (corrected by [m5-research.md](m5-research.md) §0).
- **Wires:** since 2.0, one top-level `wires` array. Each wire is `[entity_a, connector_a, entity_b, connector_b]`. Connector IDs come from `defines.wire_connector_id` (red and green input; red and green output on combinators; copper ends on poles and power switches). Example from the user's save: `[5, 1, 15, 3]`.
- **The wiki page on the format is still marked as needing a 2.0 update.** The Lua API's `BlueprintEntity` and `BlueprintWire` pages are the current reference. They describe the format the game reads and writes.

**Consequence:** the format grows with every game version and every mod. The designer must keep every field it doesn't know about and write it back unchanged.

## 2. Game data from the user's install

- **Install:** found through Steam's `libraryfolders.vdf` (here `C:\Program Files (x86)\Steam\steamapps\common\Factorio`), or a folder the user picks. User data is in `%APPDATA%\Factorio`.
- **The dump:** `factorio.exe --dump-data` writes `%APPDATA%\Factorio\script-output\data-raw-dump.json`. It contains every prototype: 251 prototype types, and about 130 placeable entities across about 55 entity types in vanilla with Space Age. **It follows the user's enabled mods**, so modded buildings come for free. Re-run after a game update or a mod change. The game's version and the mod list say when.
- **Names:** the dump has internal names only. English names are in `data/<mod>/locale/en/*.cfg`, a simple INI format; for mods they're in the mod's folder or zip.
- **Icons:** each prototype names its icon file (`icon`, or layered `icons`), for example `__base__/graphics/icons/assembling-machine-3.png`.

## 3. Graphics

- **Size:** `data/base/graphics` holds 4,311 PNGs (1.1 GB). `space-age` holds 3,863 (1.5 GB), `elevated-rails` 186 (122 MB), `core` 523 (19 MB) and `quality` 13. That's about 2.7 GB in all. **Load lazily:** only the sheets of entities on screen, cached once cut.
- **Paths:** sprite filenames in the dump start with `__base__`, `__space-age__`, `__core__` and so on, which map to `data/<name>/`. A mod's `__name__` maps to `%APPDATA%\Factorio\mods\<name>` (a folder, which may be a junction, as the user's dev mods are) or `<name>_<version>.zip`. .NET reads zips with `System.IO.Compression`.
- **A sprite** has `filename`, `width`/`height` (or `size`), optional `x`/`y` into the sheet, `shift` (in tiles), `scale` (0.5 for the high-resolution art, which is all art since 2.0), `line_length`, `frame_count`, `direction_count`, and flags such as `draw_as_shadow`, `draw_as_glow` and `draw_as_light`. Several sprites stack as `layers`. Large animations may split across `filenames` or `stripes`.
- **Example, assembling machine 3:** `graphics_set.animation.layers` = base (196×192, scale 0.5), the working animation (64 frames, 8 per row) and a shadow layer (`draw_as_shadow`). Pipe covers per direction come from `fluid_boxes[].pipe_picture.north/east/south/west`.
- **Static first frame is enough.** A designer shows frame 0 of each animation; the shadow layer goes under, at reduced opacity.

### Entities whose look depends on their neighbours

Most entity types draw one sprite set chosen by direction. The following need rules of their own:

| Type | Why |
|---|---|
| Transport belts | `belt_animation_set` has 20 direction rows: straight, each corner, and the start and end pieces. Which one depends on the belts around it. |
| Underground belts, pipe-to-ground | Entrance and exit pairs. |
| Pipes | 18 shapes (`straight_vertical`, `corner_up_right`, `t_left`, `cross`, `ending_down`, ...) chosen by which neighbours connect. Heat pipes are the same. |
| Walls | Shapes by neighbour, plus gate links. |
| Inserters | Drawn from parts: platform, then a hand and arm placed from `pickup_position` and `insert_position`. |
| Rails | 2.0 has 11 rail types (straight, half-diagonal, curved A and B, ramps, elevated versions, supports), each with 16 directions. This is the biggest single piece of work. |
| Splitters, loaders | Belt underneath plus the structure on top. |
| Circuit wires | Drawn between the connector points each prototype lists, for each direction. |

**Fallback:** any entity with no renderer yet is drawn as its icon on a rectangle the size of its `collision_box`. So every blueprint opens from the start, and art is added type by type.

## 4. Rendering speed

- Big blueprints run to tens of thousands of entities, with several sprite layers each.
- **WPF:** a separate control per entity is far too slow. `DrawingVisual` (drawing without layout or events) is Microsoft's lightweight path. A single surface that draws only what's on screen is the usual answer. A `D3DImage` hosting Direct3D is WPF's GPU route, but Microsoft warns it's not as fast as a pure Direct3D app, and writing the Direct3D interop by hand, with no library, is a lot of work.
- **Common tricks, whatever the toolkit:** draw only the visible area; zoomed out, draw icons or plain rectangles instead of full sprites; cut each sprite frame once and reuse it; freeze bitmaps so WPF can share them.
- I found no benchmark of WPF drawing this kind of sprite load. **Measure it in a spike before committing** (see the proposal).

## 5. Rust

- **The news:** RSCode, a rebuild of VS Code 1.150 in Rust, drawn with GPUI (the UI framework from the Zed editor), published in mid-December 2026. Its author reports opening a 21,627-file project in 0.83 s, against 1.10 s for VS Code, and far lower memory use. These are the author's own figures, and testers report crashes and freezes. Reports also disagree on whether Windows is supported yet.
- **For this project:** Rust's speed in such projects comes mostly from drawing on the GPU, not from the language. Rust's standard library has no windows, drawing, zlib, JSON or PNG, so a Rust designer needs crates for all of them: for example `winit` and `wgpu`, or a UI framework such as GPUI, egui, iced or Slint, plus `flate2`, `serde_json` and `png`. Most are MIT or Apache, which works with PolyForm, but it breaks the "no libraries" rule. (Slint has its own licence terms; check them before picking it.) Rust's UI frameworks are also younger than WPF.

## Sources

- [Blueprint string format (Factorio wiki)](https://wiki.factorio.com/Blueprint_string_format)
- [BlueprintEntity (Lua API)](https://lua-api.factorio.com/latest/concepts/BlueprintEntity.html), [BlueprintWire (Lua API)](https://lua-api.factorio.com/latest/concepts/BlueprintWire.html)
- [Optimizing performance: 2D graphics and imaging (Microsoft)](https://learn.microsoft.com/nb-no/dotnet/desktop/wpf/advanced/optimizing-performance-2d-graphics-and-imaging)
- [Performance considerations for Direct3D9 and WPF interoperability (Microsoft)](https://learn.microsoft.com/en-au/dotnet/desktop/wpf/advanced/performance-considerations-for-direct3d9-and-wpf-interoperability)
- [RSCode rebuilds VS Code 1.150.0 in Rust (TLDR)](https://tldr.tech/story/501f3dbd-c91e-4b27-a4c0-e4511751e2e5), [RSCode hands-on (yoDEV)](https://www.yodev.dev/t/que-es-rscode-vs-code-reescrito-en-rust-sin-electron-que-extensiones-funcionan-y-que-pierdes-yodev-tested/6126)
- Local checks: the prototype dump, the install's `data/` folder, and a 2.1 blueprint from the user's save.
