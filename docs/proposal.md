# Blueprint Designer: proposal

A Windows app for designing Factorio blueprints outside the game. Paste a blueprint string or start empty, see it drawn with the game's own graphics, place and edit buildings, then copy the new string back into the game. Research and sources are in [research.md](research.md).

## Ground rules

- Built from scratch, licensed PolyForm Noncommercial 1.0.0, with no third-party libraries in the app.
- Ships no game files. The art, the prototype data and the building names are all read from the user's own Factorio install.
- **What you open is what you export.** Anything the designer doesn't understand, including fields from future game versions and from mods, is kept and written back unchanged.

## How it works

### 1. Setup: reading the game

On first start the app finds Factorio through Steam (or asks for the folder) and runs `factorio.exe --dump-data`. That gives it every prototype the user's game has, **including their enabled mods**. It then reads the English names from the locale files. All of it goes into a cache in `%LOCALAPPDATA%`, and is redone automatically when the game version or mod list changes.

A startup check comes before the designer (added in M2, step 4b): the install, its version and expansions, the user data folder, whether the game data is up to date with the game and mods, and the library, each with a button that fixes it. The app never opens onto a blueprint it can't draw, and the same list stays on hand as **About your Factorio**. It can't check that the game is paid for (Wube has no API for that); that question goes to Wube.

### 2. Opening a blueprint

A string is decoded with built-in .NET (base64, zlib, JSON) into a model that holds each entity's raw JSON plus the fields the app edits: position, direction, mirror, quality, recipe, modules, wires and tags. Blueprint books open as a list to pick from.

### 3. Drawing

- **One drawing surface** that paints only what's on screen. Graphics load lazily: there are 2.7 GB of PNGs in the install, and a blueprint uses a few megabytes of them.
- **Generic renderer:** layers, shift, scale, frame 0, shadows underneath. This covers most buildings straight from the prototype data.
- **Special renderers,** added one by one, for buildings whose look depends on their neighbours: belts, undergrounds, pipes, heat pipes, walls, inserters, splitters and rails.
- **Fallback:** a building with no renderer yet is drawn as its icon on its footprint, so every blueprint opens from day one.
- **Zoomed out,** sprites give way to icons and then to coloured footprints.

### 4. Editing

| Feature | How |
|---|---|
| Palette | Item groups and subgroups from the game data, with icons and names, plus search |
| Place, rotate, mirror | Footprints from `collision_box`; red highlight on overlap |
| Select, move, copy, delete | Box select; drag; copy and paste within and between blueprints |
| Undo and redo | Every edit is one command on a stack |
| Properties panel | Recipe (only those the machine can make), modules (slots and allowed effects from the data), quality |
| Circuit wires | Drag red or green between connectors |
| Mods' settings | A mod building's own settings (`tags`) shown and edited in the Fields view, learned from the user's library, for every mod ([mod-support.md](mod-support.md)) |
| Export | Copy string; also save to file |

**Controls match the game's defaults,** so hands already know them (checked against the game's Controls settings when M2 starts):

| Input | Does | When |
|---|---|---|
| Mouse wheel | Zoom at the cursor | Done |
| Left drag on empty ground | Pan, as in the map and remote views (middle drag too) | Done |
| W, A, S, D, arrows | Pan while held, at the same screen speed at any zoom | Done |
| Left click | Place the building in hand | M2 |
| Right button held | Delete the building under the cursor after its mining time, as mining by hand does; keep holding and sweep to delete more | M2 |
| R, Shift+R | Rotate, rotate back (the hand, or the building under the cursor) | M2 |
| H, V | Flip horizontally, vertically (the hand, or the building under the cursor) | M2 |
| Q | Pick up the building under the cursor (pipette); with one in hand, clear the hand | M2 |
| Ctrl+C, Ctrl+X, Ctrl+V | Copy and cut tools (drag a box; it goes into the hand and the clipboard), paste into the hand; over the tree, library items | M2 |
| Ctrl+Z, Ctrl+Y | Undo, redo | M2 |
| Shift+left click, Shift+right click | Copy settings, paste settings | M4 |
| Alt | Alt mode: recipe and setting icons on buildings | M4 |

### 5. Checking it works

- **Round-trip tests:** each of the user's blueprints in `samples/` opens and exports to identical JSON.
- **Visual checks:** the user pastes a test blueprint in game; the app's drawing is compared with an in-game screenshot.
- **Data tests:** footprints, rotations and connection points are checked against the dump.

## Technology: C# and WPF, or Rust?

| | C# + WPF | Rust |
|---|---|---|
| What you know | Your favourite | New to this project |
| Libraries | None needed | Needs crates for windows, GPU, zlib, JSON and PNG |
| Drawing speed | Good with one surface and culling. GPU only through `D3DImage`, hard without a library | Fast: GPU drawing through `wgpu` or GPUI |
| UI (panels, lists, property grid, dialogs) | Mature, rich | Young frameworks, more built by hand |
| Platforms | Windows only | Windows, Mac and Linux |

**Recommendation: C# and WPF, with a speed test first.** Rust's advantage in projects like RSCode comes from drawing on the GPU, and that only matters for the canvas. The rest of the app (palette, properties, books, dialogs) is exactly what WPF does well. If the spike below shows WPF can't draw a big blueprint smoothly, only the canvas needs another approach. The rest of the code stays.

Rust is the right choice if Mac and Linux players matter to you, or if you want the learning project. It would mean dropping the no-libraries rule.

## Code layout (when we start)

```
src/
  BlueprintDesigner.sln
  Blueprint.Format/     string <-> JSON <-> model; no UI; keeps unknown fields
  Blueprint.GameData/   find install, run the dump, read prototypes and locale, resolve __mod__ paths
  Blueprint.Render/     sprite loading, cutting and caching; generic and special renderers
  Blueprint.App/        the WPF app: canvas, palette, properties, undo
tests/
  Blueprint.Format.Tests/   round trips over samples/
  Blueprint.GameData.Tests/ against the dump on this machine
```

The format and game-data projects have no UI, so most of the app can be tested without opening a window.

## Milestones

| | Goal | Done when |
|---|---|---|
| **M0 spike** | Game data loads; a string opens; every entity drawn as icon plus footprint; pan and zoom | A 20,000-entity blueprint pans smoothly; decides WPF vs another canvas |
| **M1 viewer** | Generic sprite renderer; blueprint books; quality badges | Your own blueprints look right, except connected types |
| **M2 editor** | Palette, place, rotate, mirror, move, delete, undo; export; belts drawn with their bends, in hand too (brought forward from M3) | Every sample round-trips; an edited blueprint pastes in game |
| **M3 connections** | Pipes and pipes to ground, heat pipes, walls and gates, inserters (belts, undergrounds and splitters were brought forward into M2) | A smelter column and an overgrowth row look as they do in game |
| **M4 settings** | Recipes, modules, quality, circuit wires | A wired circuit setup made in the app works in game (the Ratio setup moved to mod support, 2026-12-23) |
| **M5 rails** | All 2.0 rail types, signals, stops, elevated rails; a rail planner that lays track with curves as the game's does | A rail blueprint looks right and pastes; track laid with the planner, curves included, builds in game as drawn |

M0 is small and answers the biggest unknown: whether WPF draws fast enough.

**The rail planner (M5)** is a chance to do better than other blueprint designers, which place rail pieces one by one and can't lay curves (noted by the user, 2026-12-19). As in the game: pick up rail, click a start, and the planner lays a chain of straight, half-diagonal and curved pieces (2.0's `straight-rail`, `half-diagonal-rail`, `curved-rail-a` and `curved-rail-b`, on their 2-tile grid and in their 16 directions) from there to the cursor, redrawn as the cursor moves; then elevated rails and ramps. Built from the game's own rail geometry, checked against the game by laying the same track in both.

## Decisions (2026-12-18)

1. **C# and WPF**, starting with the M0 speed test.
2. **Name: Blueprint Designer.**
3. **Mods' buildings are supported** automatically through the dump.
4. **The email to Wube waits** until there's something to show.
5. **Windows only.**
