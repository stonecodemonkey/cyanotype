# M0: the speed spike

Goal: answer the biggest unknown, whether WPF can draw a big blueprint smoothly, with the smallest app that opens real blueprints. Everything here is kept and built on later; nothing is throwaway except the test generator.

**Done when:** the app opens the user's own blueprints, draws every entity as its icon on its footprint, and pans and zooms a generated 20,000-entity blueprint smoothly, measured at under 16 ms a frame at mid zoom. If it can't, write down the numbers and stop: the canvas then needs another approach (see "If WPF is too slow").

## 1. Solution

```
src/BlueprintDesigner.sln
src/Blueprint.Format/       classlib, net10.0
src/Blueprint.GameData/     classlib, net10.0
src/Blueprint.Render/       classlib, net10.0-windows, UseWPF
src/Blueprint.App/          wpf, net10.0-windows
tests/Blueprint.Format.Tests/    mstest (dev-only, never shipped)
tests/Blueprint.GameData.Tests/  mstest
```

No NuGet packages in the four `src` projects. Test projects may use the MSTest packages that `dotnet new mstest` adds.

## 2. Blueprint.Format

- `BlueprintString.Decode(string) -> JsonNode` and `Encode(JsonNode) -> string`: drop or add the leading `0`, base64, `ZLibStream`. Also accept plain JSON (starts with `{`).
- Model on top of `System.Text.Json.Nodes`: each entity keeps its own `JsonObject`; typed properties (name, position, direction, quality) read and write that object. Unknown fields are never touched.
- Handle `blueprint` and `blueprint_book` (list the book's blueprints; M0 can open the first, or the one chosen from a simple list).
- **Round-trip test:** for every `samples/*.txt`, decode, build the model, write back, encode, decode again, and compare the two JSON trees exactly (same keys, same values, numbers like `110.5` unchanged). Compare trees, not strings: the zlib bytes differ between compressors.

## 3. Blueprint.GameData

- **Find the install:** parse `C:\Program Files (x86)\Steam\steamapps\libraryfolders.vdf` (the `"path"` entries; check each for `steamapps\common\Factorio\bin\x64\factorio.exe`), else ask for a folder. User data is `%APPDATA%\Factorio`.
- **The dump:** in M0, read it from a path (default `C:\My\factorio\mods\_shared\data-raw-dump.json`, in place, never copied into the repo). Running `factorio.exe --dump-data` from the app comes later; check then whether it works while the game is open.
- **Placeable entities:** every item with `place_result` names an entity. Find that entity's prototype by name across the entity prototype types (assembling-machine, transport-belt, inserter, ...; not technology or tips). Keep for each: name, type, `collision_box`, `icon` / `icons`, and the item's icon as fallback.
- **Paths:** `__base__/x` -> `<install>/data/base/x`, the same for `core`, `space-age`, `quality`, `elevated-rails`; `__<mod>__/x` -> `%APPDATA%\Factorio\mods\<mod>\x` (a folder or a junction) or inside `<mod>_<version>.zip` (`System.IO.Compression`). M0 needs folders; zips can wait unless a sample uses a zipped mod.
- Tests run against the real dump and install on this machine.

## 4. Blueprint.Render

- **Icons:** 2.x icon PNGs are 120×64: the 64×64 icon plus smaller mipmaps to its right. Cut the left 64×64 (`CroppedBitmap`), `Freeze()` it, cache by path. `icons` with several layers: in M0, the first layer is enough.
- Load lazily, the first time an entity of that kind is on screen.

## 5. Blueprint.App

- One window: a canvas filling it, a status bar (entity count, frame time, zoom), and Ctrl+V to open a string from the clipboard (also a "Paste" button).
- **The canvas is one `FrameworkElement` that draws in `OnRender`**, never a control per entity. Keep a world-to-screen transform (tiles to pixels, 32 px per tile at zoom 1).
- **Culling:** a spatial grid (for example 32×32-tile cells) of entity indexes; draw only cells in view.
- **Each entity:** a rectangle the size of its `collision_box` (rotated for east and west: swap width and height) with the icon centred on it. Unknown entity names (a mod not installed): grey rectangle 1×1 with a question mark.
- **Zoomed far out:** rectangles only, no icons.
- **Pan:** drag with the right or middle button. **Zoom:** wheel, keeping the point under the cursor still.
- **Frame time:** time `OnRender` with a `Stopwatch`, and frames with `CompositionTarget.Rendering`; show both in the status bar.
- **Test generator** (dev only, a menu item or command-line flag): a 20,000-entity blueprint of random placeable entities in a grid, so the test doesn't depend on a big real blueprint.

## 6. The user's turn

When the app runs, give the user explicit steps, for example:

1. Run `dotnet run --project src/Blueprint.App`.
2. Copy a blueprint in game (or from `samples/`), press Ctrl+V in the app.
3. Pan and zoom; read the frame time in the status bar.
4. Use the generator, pan and zoom again, report the frame times.

## If WPF is too slow

Record the frame times at each zoom. Options, in order: cache rendered cells as bitmaps and redraw only changed cells; draw into a `WriteableBitmap` by hand; host Direct3D through `D3DImage` (hard with no library). Bring the numbers to the user before choosing.
