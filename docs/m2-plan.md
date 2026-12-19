# M2: the editor

Goal (from the proposal): palette, place, rotate, mirror, move, delete, undo; export. **Done when** every sample round-trips and an edited blueprint pastes in game.

The library comes first: editing needs somewhere to save. The rule from M0 and M1 holds: match the game where it matters (controls, what is kept), not its look.

## 1. The library

Decided with the user (2026-12-19):

- **Files and folders,** shown as a tree like VS Code's Explorer. A blueprint is a file; a book is a folder; books inside books are subfolders.
- **Root:** `C:\My\factorio\blueprints` (changeable). Settings live in `%APPDATA%\BlueprintDesigner\settings.json`, never in OneDrive.
- **Format:** one blueprint per `.txt` file, holding the game's string, as in `samples/`. Small (Aquilo Class Mk3a: 110 KB, against 1.7 MB of JSON), and it pastes straight into the game.
- **Saving is automatic,** as in the game's library; undo puts mistakes right.
- **Books keep the game's slots** (revised the same day: users will expect the game's behaviour). Inside a book, blueprints sit in numbered slots with gaps, in the order the game shows them, and the book's selected blueprint is kept. Folders that aren't books (the root, folders made only to group things) sort as Explorer does: folders first, then files by name, numbers in order ("Crusher 2" before "Crusher 10").
- **JSON view:** a blueprint can be shown as indented JSON, read-only, with a copy button.

### On disk

```
C:\My\factorio\blueprints\
  Starships\                  a book
    book.json                 hidden from the tree: the book's fields and its slots
    64x64.txt                 one blueprint, the game's string
    Crusher.txt
    Crusher (2).txt           two blueprints called "Crusher"
  Loose blueprint.txt         blueprints can sit outside any book
```

- **File names come from the label,** minus the characters Windows refuses (`\ / : * ? " < > |`), trailing dots and spaces, and reserved names (`CON`, `NUL`, ...), cut to 120 characters. No label gives "Unnamed blueprint". Clashes get " (2)", " (3)", ...
- **Names come from labels, and the label inside stays the game's name.** A folder or file renamed in Explorer keeps its label; F2 in the app changes both.
- **The book's own fields:** `book.json` keeps the rest of the book's own fields (icons, description, `active_index`, and anything the designer doesn't know) and its slots, so a book copied back to the game comes back as it went in:

  ```json
  { "book": { "item": "blueprint-book", "icons": [ ... ], "active_index": 0, "version": ... },
    "slots": { "0": "64x64.txt", "1": "10x10.txt", "8": "Unnamed blueprint.txt", "9": "Crusher.txt" } }
  ```

  A slot can hold a file or a subfolder (a book inside a book). A folder with a `book.json` is a book; one without is a plain folder.
- **Files changed outside the app keep working.** A file or subfolder the slots don't name (dropped in from Explorer) takes the first free slot. A slot whose file is gone is emptied, with a message. A rename seen while the app runs moves the slot with it.
- **Planners** (deconstruction, upgrade) inside a book are saved as `.txt` files too, with their icon; they open as a message, not on the canvas, and go back into the book on copy.
- **Writes are safe:** to a temporary file, then swapped in (`File.Replace`), so a crash never leaves half a file.

### Round trips

- A blueprint file opened and saved without edits keeps the same JSON (the rule since M0).
- A book pasted in and copied back out gives the same JSON: the same blueprints in the same slots, gaps included, and the book's own fields. Turning a plain folder into a book (Ctrl+C on it) numbers its contents 0, 1, 2, ... in tree order.

### In the app

| Action | Does |
|---|---|
| Click a blueprint | Shows it on the canvas |
| Click a book | Shows its selected blueprint, as the game does |
| Ctrl+V | Saves the clipboard's blueprint as a file in the selected folder (a book becomes a folder, nested books subfolders), selects it and shows it |
| Ctrl+C | A blueprint: copies its string. A folder: copies it as a book, subfolders as books inside |
| F2 | Renames: the label and the file name together |
| Delete | To the Recycle Bin |
| Drag | Moves a blueprint or book into another folder, or to another slot in a book (onto a full slot: the two swap, as in the game); Ctrl+drag copies |
| Show empty slots | Toggles dimmed rows for a book's empty slots, so a blueprint can be dragged into one; off by default |
| Set as active blueprint | The book's active blueprint (its `active_index`, the one the game hands you) becomes this one |
| New book | A new folder with a `book.json`; New folder makes a plain one |
| View JSON | The selected blueprint as indented JSON, read-only |
| Set library folder | Picks the root |

Changes made outside the app (Explorer, another program) show up straight away, through a `FileSystemWatcher`. A file changed outside while the app has unsaved edits to it: the app keeps its own and says so.

### Getting the library out of the game

Factorio 2.1's Lua API reads the blueprint library (checked in the install's `doc-html/runtime-api.json`, API 2.1.25): `LuaPlayer.blueprints` is the "My blueprints" shelf, an array of `LuaRecord`, read-only; `LuaGameScript.blueprints` is "Game blueprints", read/write. A record has `type`, `label`, `contents` (a book's slots, a sparse dictionary) and `export_record()`, which returns the game's string; a book's string holds everything in it. `is_preview` marks records not fully loaded.

So a few lines of Lua can export the whole library: one `export_record()` per top-level record, written with `helpers.write_file` to `script-output`, then read by the importer. Run from our own capture scenario (as `tools/game-capture` does) or a tiny mod of our own, written from scratch: the mod `blueprint-exporter-fork` (github.com/serjevski/blueprint-exporter-fork, no licence stated) does this and is a reference for the API only. Writing back into "My blueprints" isn't possible (read-only); paste stays the way in.

**Built (2026-12-19):** `tools/library-export` (our own `control.lua` and `run.ps1`) exports every top-level record as a scenario and stops the game; the first run exported all 48 of the user's records, none a preview, and all imported with identical JSON. Unlabelled blueprints come in as "Unnamed blueprint (n)"; naming them from their icons is a possible improvement.

### Code

**Built (2026-12-19):**

- `Blueprint.Library`: `Library` (import a string into folders, read them back, slots, names) and `LibraryOperations` (save into a book's first free slot, rename label and file together, move and copy between books, forget a deleted item, new book or folder, a book's selected item, an item's kind from its first bytes). 14 tests, the user's book among them.
- The tree in `Blueprint.App` (`MainWindow.Library.cs`, `LibraryNode.cs`): the library on the left with a splitter; click to draw (a book draws its selected blueprint); Ctrl+V saves into the selected folder; Ctrl+C copies a blueprint, or a folder as a book; F2, Delete (Recycle Bin), drag to move, Ctrl+drag to copy; New book, New folder, View JSON, Show in Explorer on the right-click menu. Changes from outside show up through a watcher. The folder and the last selection are kept in `%APPDATA%\BlueprintDesigner\settings.json`; the library folder is asked for once.
- **Icons in the tree:** each item's icons (up to 4) as the game's own images, 16 px, in a fixed-width column so names line up. Read from the first few KB of each file (icons come first in the JSON) and a book's book.json; a book with no icons of its own shows its selected item's, as the game does. Signals map to icons through `Prototypes.SignalIcon` (items, fluids, virtual signals, entities, recipes, planets, asteroid chunks, qualities).
- **Empty slots:** "Show empty slots" on the right-click menu (kept in the settings, off by default) adds a dimmed row for each gap in a book and one after its last slot. Dropping onto an empty slot puts the item there; onto a blueprint in a book, the two swap, within a book or between books (what was in the slot goes where the dragged one came from); onto a folder or book, inside it. Ctrl+drag onto an empty slot copies into it; onto a full one, into the first free slot (nothing moves out for a copy). Pasting with an empty slot selected saves into that slot. `LibraryOperations.MoveToSlot`, `CopyToSlot`, `SlotOf`; 6 more tests (21 in the library).
- **Set as active blueprint** (the plan's "Make selected"): on the right-click menu for an item in a book; it sets the book's `active_index` to the item's slot (`LibraryOperations.SetActive`), the blueprint the game hands you when you pick the book up. Each book's active item is in bold in the tree, a book shows it on the canvas, and a book without icons of its own takes its icons. The root and plain folders keep name order (decided: the game's API gives the "My blueprints" shelf as a plain list, without positions, so there is nothing to match).
- Still to do: auto-save once there are edits to save (M2 editing).
- `Blueprint.App --import FILE --library DIR` stays as a dev tool.


A new `Blueprint.Library` project (no WPF): the folder model, names, reading and writing, book to folder and back. The tree is WPF, in `Blueprint.App`. Recycle Bin through .NET's `Microsoft.VisualBasic.FileIO`, Explorer's sort through `StrCmpLogicalW`: both part of Windows and .NET, no third-party code.

### Tests

- `samples/starships.txt` into a folder and back: identical JSON, its 29 blueprints in the same slots (0 to 7, 9 to 14, 17 to 20, 23 to 32, 36) and its `active_index` kept.
- Slots: a file added from outside takes the first free slot; a missing file empties its slot; a rename keeps it; a move into a full slot swaps.
- Names: forbidden characters, reserved names, clashes, empty labels, very long labels.
- A nested book (a slot holding a folder); a book with a planner; a plain folder copied as a book.
- Auto-save writes nothing for an unedited blueprint.

## 2. Editing

Palette, place, rotate, mirror, delete, copy and cut, undo and redo, with the game's controls. Every edit is a command on the undo stack and is saved as it is made. **Done when** an edited blueprint pastes in the game and builds as drawn, and an unedited one still comes back with the same JSON.

Decided with the user (2026-12-19): selection works as the game's copy and cut tools (Ctrl+C or Ctrl+X, then drag a box); Ctrl+C and Ctrl+V act on what is under the cursor (the canvas or the tree); deleting takes each building's own mining time; placement follows the game's rules for the surface, from the game data.

### What the user sees

- **A blueprint opens for editing when it is clicked in the tree,** as now; there is no separate edit mode. A book draws its active blueprint, and edits go to that blueprint's file. **New blueprint** on the tree's menu makes an empty one in the selected folder or book.
- **The palette** sits beside the tree: the game's item groups as tabs (Logistics, Production, Intermediate products, Space, Combat, ...), each with its subgroups as rows of icons, in the game's order, and a search box. Only items that place a building are listed (137 in the dump). Clicking one puts it **in hand**.
- **In hand,** the building follows the cursor as a see-through sprite, snapped to the grid, tinted by where it would go (see Placement below). Left click places it and keeps it in hand, so a row is click, click, click; left drag places along the drag, as the game does. R and Shift+R rotate it, F and G mirror it, Q empties the hand. Q over a building picks it up (pipette): same name, direction, mirror and quality.
- **R over a placed building** (hand empty) rotates it where it stands, as in the game; Shift+R back.
- **Deleting:** hold the right button over a building; it goes after its mining time, as mining by hand does (the building's `mining_time` over the character's mining speed, 0.5: 0.2 s for most, 0.4 s for many others, up to a few seconds for the biggest). Sweeping while held deletes more.
- **Copy and cut, as the game's tools:** Ctrl+C with the cursor over the canvas turns the cursor into the copy tool; drag a box and the buildings in it go into the hand, ready to place, and onto the clipboard as a blueprint string (so the game can paste it too). Ctrl+X does the same as the cut tool, removing them. Moving buildings is cut and place, as in the game. Escape or Q cancels a tool.
- **Paste:** Ctrl+V with the cursor over the canvas puts the clipboard's blueprint in hand, from this app or from the game, to place in any blueprint. Over the tree, Ctrl+C and Ctrl+V copy and paste library items, as now. Where the cursor is decides, not which panel has focus.
- **Undo and redo:** Ctrl+Z and Ctrl+Y (and Ctrl+Shift+Z), back to when the blueprint was opened, kept per blueprint while the app runs.
- **Saving is automatic,** about a second after the last edit, into the library file (safe write: temp file, then replace). The status bar says "Saved". The tree's watcher ignores the app's own writes. If the file changes outside the app while it has unsaved edits, the app keeps its own and says so (decided above).

### Placement: the game's rules, from the game data

A blueprint doesn't say which surface it is for, so the designer works it out and lets the user change it: a blueprint with platform foundation or a hub is for a **space platform**; anything else is for a **planet**, Nauvis unless the user picks another (a surface picker on the toolbar; the choice is remembered per blueprint in the app's settings, never written into the blueprint). Three checks, as the game makes them:

1. **Surface conditions** (`surface_conditions` on the building, against the surface's `surface_properties`): the platform has no gravity or pressure, so buildings that need gravity (most of them on a planet) can't go on a platform, and platform-only buildings (thrusters, asteroid collectors: gravity 0) can't go on a planet; some need a pressure or a magnetic field only one planet has (Vulcanus, Fulgora, Gleba). Values not listed take `surface-property` defaults. **Refused:** drawn red and not placed, as the game refuses them.
2. **Tiles under it** (the building's `collision_mask`, or its type's default from the game's utility constants, against the tiles' `collision_mask`): on a platform, a cell with no foundation is empty space, which collides with nearly everything. **Allowed but not buildable yet,** as in the game, which takes the blueprint but won't build until foundation closes the gap: placed, and drawn with a warning tint, and counted in the status bar ("3 buildings off the foundation"). On a planet the ground under a blueprint is unknown, so only the blueprint's own tiles count (water and the like, where a blueprint has them).
3. **Tile rules of four buildings** (`tile_buildability_rules`): the thruster needs foundation under it and empty space behind it; the asteroid collector, the offshore pump and the rail ramp have their own. Checked against the blueprint's tiles, with the same warning tint when not met.

And between buildings: **overlap,** footprints from `collision_box` against each other's collision masks. **Refused:** red, not placed.

### Other rules the game follows, kept here

- **Grid:** a building's position is its centre: on a tile's centre along a side of odd length, on a tile edge along a side of even length, after rotation (a 2x3 turned east is 3x2). `build_grid_size` 2 (the cargo landing pad) snaps to even tiles. Rails need their own planner: in M2 they can be placed piece by piece, deleted, copied and cut; laying track with curves as the game's rail planner does is M5 (see the proposal).
- **Directions:** 16 values in the format, 0 north, 4 east, 8 south, 12 west. R turns by the building's own steps (four for most; two for things that only go north and east, as the storage tank; none for things that don't turn).
- **Mirroring:** F flips left to right, G top to bottom, on the hand. Positions reflect across the hand's centre, directions reflect (east and west swap under F; north and south under G), and buildings that can mirror in 2.0 (crafting machines with fluid connections, such as the chemical plant) toggle their `mirror` field. The exact list comes from the game: checked in game before this step is called done.
- **Entity numbers:** new buildings take the next free number; deleting leaves a gap and removes the wires to the deleted building. Cut and placed buildings keep the wires among themselves. The game accepts gaps: checked in game as part of this milestone.
- **Tiles are not buildings** (from the user, 2026-12-19): deleting a building, by the held right button or any other way, never removes the foundation, concrete or other tiles under it. Right-click never removes tiles at all; only a deconstruction tool does, and only for a box with no buildings in it (the game takes the buildings first, and the tiles take a second pass once they are gone). The deconstruction tool comes with placing tiles, after M2. Whether the game's copy and cut tools take tiles with the buildings is checked in game before step 5.
- **What isn't touched:** an entity's other fields (recipe, modules, filters, tags, anything unknown) travel with it untouched, through copy, cut and paste too. Nothing is re-sorted or renumbered. An unedited blueprint is never written.

### How it is built

- **Edits in `Blueprint.Format`** (no WPF, so it can be tested): a small set of commands, each with Do and Undo, working on the JSON through the model: add buildings (with their wires), remove buildings (keeping their JSON, place in the array and wires, to put back exactly), rotate, mirror. A command list per blueprint, with undo and redo. An undo brings back the same JSON, not just the same look.
- **Placement rules in `Blueprint.GameData`:** surface properties, surface conditions, collision masks (with the type defaults), and tile buildability rules, read from the dump; a check that answers "allowed", "allowed, not buildable yet (why)" or "refused (why)". Tested against cases checked in the game.
- **Redrawing after an edit:** the scene is built once today. Step one measures rebuilding it for the largest ship (4,695 buildings, Aquilo Class Mk3a). Under about 30 ms, a rebuild per edit is enough; otherwise the scene gets an update for the buildings an edit touches (its spatial grid can take adds and removes). The view keeps its place and zoom: no refit after an edit.
- **The hand and the tools** are drawn by the canvas over the scene: see-through sprites with their tint, the box of the copy and cut tools.
- **The palette** is WPF in `Blueprint.App`, from `item-group`, `item-subgroup` and the items' `place_result`, with icons from the icon cache.
- **Auto-save** in `Blueprint.App`: a timer after each edit; encodes the edited blueprint and writes it with the library's safe write.

### Steps, each tried before the next

1. Edits and undo in `Blueprint.Format`, with tests (add, remove, rotate, mirror, each undone back to the same JSON; wires kept and removed as above). Measure the scene rebuild.
2. The hand: palette, ghost at the cursor, place, rotate (in hand and in place), Q, overlap in red. Auto-save from here on. **Your turn:** place a few buildings, paste the result in the game.
3. Belts as the game draws them (brought forward from M3, with the user, 2026-12-19: belts are most of what gets placed, and a bend that doesn't show makes the editor feel broken; other blueprint designers don't show it in hand). See **Belts** below. **Your turn:** lay a belt line with turns in the app and the game, and compare.
3b. Undergrounds and splitters (brought forward from M3, with the user, 2026-12-19): an underground placed from the palette had no `type`, which the game reads as an entrance, so two in a row were two entrances. See **Undergrounds and splitters** below. **Your turn:** lay underground pairs and splitters in the app, paste in the game.
4. Placement rules: the surface (worked out, and the picker), surface conditions, tiles, tile rules. Checked in game: a platform blueprint with buildings off the foundation, a thruster, an asteroid collector; a planet-only building on a platform.
4b. The startup check (added with the user, 2026-12-19): a screen before the designer that confirms the user's Factorio, so the app never fails silently. See **The startup check** below. **Your turn:** start the app normally; then with the dump renamed, with the game running, and pointed at a wrong folder.
5. Delete with the held right button, at each building's mining time.
5b. Electric poles connect themselves when placed, as in the game: copper wire to the poles in reach (decided with the user, 2026-12-19; drawing red, green and copper wires by hand stays in M4).
6. Copy and cut tools, paste, and strings to and from the game.
7. Undo and redo through the window.
8. Mirror (F and G), checked in game building by building for the ones that mirror.
9. Done check: every sample still round-trips unedited; an edited blueprint (each kind of edit) pastes in the game and builds as drawn.

### The startup check (step 4b)

The app needs the user's own Factorio (it ships no game files), so a missing or wrong install has to be said plainly, never shown as a blueprint of unknown buildings. A small window in the theme opens before the designer and lists what it checks, each line green, amber or red, with a button that fixes what isn't green:

- **Factorio install:** its path, version (`data/base/info.json`), Steam or standalone, and the expansions found (Space Age, Quality, Elevated rails). Found through Steam (registry and every library in `libraryfolders.vdf`), then the standalone installer's folder (`Program Files\Factorio`), then the folder last chosen. **Choose folder…** otherwise, kept in the settings.
- **User data:** where the game keeps mods and script output, read from the install's `config-path.cfg` (a zip install may keep it beside the game rather than in `%APPDATA%\Factorio`), and the enabled mods from `mod-list.json`.
- **Game data:** the prototype dump's date, and amber when it is older than the game or the mod list (an old dump draws the wrong thing quietly). **Make it now** runs `factorio.exe --dump-data` itself (about 5 s); with the game running, it says so and offers to wait.
- **Library:** its folder and how many blueprints are in it. **Choose folder…**

When every line is green the window shows only while the game data loads, then gives way to the designer. When one isn't, the designer doesn't open: the window says in plain words what is wrong and offers the fix. The same list stays available, read only, as **About your Factorio** on a Help menu, with buttons to open each folder. Problems later on (a sprite a removed mod took with it) are logged as now and shown as a count in the status bar that opens the list, never as a blank building.

**Licensing:** no check is possible from outside the game: Wube publishes no licence API, Steam's ownership check needs its SDK and our own app ID (and a third-party library), and signing in with the token in `player-data.json` would be handling the user's credentials, which the app never does. The install is the requirement in practice (nothing draws without the game's own files), and a Steam install's app manifest (`appmanifest_427520.acf`) is shown as where the game came from, not as proof of purchase. What Wube would like here is a question for the email planned once there is something to show.

### Undergrounds and splitters (step 3b)

- **Sprites:** each underground's housing (`structure`: the entrance and exit pictures, by direction) over the belt piece under it, and each splitter's body (`structure` and `structure_patch`) over its two belt pieces, from the same belt sheets. Checked against a game capture as the belts were.
- **Pairing, as the game pairs them:** an underground placed facing the same way as an unpaired entrance behind it, within that tier's `max_distance`, becomes the exit; otherwise it is an entrance. The hand shows which before the click. An entrance and its exit are drawn as a pair.
- **Turning:** R on a placed underground swaps entrance and exit, end for end (the capture: undergrounds turn only end for end once placed). The pair's other end follows, as in the game. Checked in game.
- **Belts:** an exit feeds the belt ahead of it, an entrance takes in the belt behind it, and a splitter does both on its two lanes, as the belt step already works out.
- **Later (M3):** loaders, the lane splitter, splitter filters and priorities.

### Belts (step 3)

- **Sprites:** transport belts drawn from their `belt_animation_set` (one still frame, as the game shows a blueprint's belts): straight, the curves, and the start and end pieces where a belt line begins or ends, for each direction and each tier. Undergrounds and splitters keep their icon and arrow until M3, unless they come cheaply with the same sheets.
- **Bends, worked out as the game does:** a belt curves when a belt (or an underground's exit, or a splitter) feeds into one of its sides and nothing feeds it from behind; fed from both sides, or from behind, it stays straight. The shape is never stored in the blueprint: it is worked out from the neighbours each time the scene is built, so it can't break a round trip.
- **In hand:** the belt in hand shows the shape it would take where it stands, from the belts around it, before it is placed, as the game shows it; and a placed belt next to it shows the shape it would change to. Placing it is what changes them, nothing else.
- **Laying a line:** dragging places belts in the hand's direction. Checked in game by the user (2026-12-19): a drag never turns a corner; it builds along the one line it started on, and moving off that line builds nothing; a new click starts a new line. The designer does the same for every building: the first move away from the first building picks the row or column, and every spot along it is filled however fast the mouse moves.
- **Checked against the game:** a capture of a belt test pattern (every curve and end, each tier, fed from the side, from behind, from both sides, undergrounds and splitters feeding in), compared piece by piece as the platform edges were.

### Built

- **Step 1 (2026-12-19):** `Blueprint.Format/Edits.cs`: `IEdit` with `AddEntities` (fresh numbers, the wires among the added), `RemoveEntities` (and the wires to them, each put back at its old place in its array), `ChangeEntities` (each building's JSON kept before and after, restored key by key), `EditHistory` (undo, redo, and whether there is anything to save), and `Transform.Rotate` and `Transform.Flip` for a group (which buildings turn or mirror is the caller's, from the game data). The model gained `Mirror`, `NextEntityNumber` and `EntityOf`; `direction` and `mirror`, when added back, go after `position` as the game writes them, so four quarter turns give back the same JSON. 7 tests.
- **Redrawing, measured** on Aquilo Class Mk3a (4,695 buildings, 19,179 tiles), Release: a whole scene takes 43 ms (worst 62 ms), over the 30 ms aimed for; without its tiles, 8.5 ms (worst 20 ms). The tiles (shapes and edges) are the cost, and no M2 edit changes them, so an edit rebuilds the buildings and keeps the scene's tiles: no incremental update needed.
- **Step 2 (2026-12-19, in test):** the palette (the game's item groups and subgroups, a search box), a building in hand drawn see-through at the cursor and snapped as the game snaps it, its footprint red over another building; left click or drag places, R and Shift+R turn, Q picks up or empties the hand, Escape empties it, Ctrl+Z and Ctrl+Y undo and redo; each change is saved to its file a second later; New blueprint on the library's menu. Buildings still drawn as icons (belts, splitters, rails, inserters) show an arrow for their direction. A tree refresh after a save no longer opens the blueprint afresh (it lost the undo and refitted the view).
- **Turning, checked in the game (2026-12-19):** a capture built every palette building and turned it with the game's own `rotate`, 124 in all. Once placed, the game is stricter than in hand: rails, signals, train stops, rail ramps and supports, offshore pumps, steam engines and turbines, asteroid collectors and turrets don't turn; a building longer than it is wide (splitters, pumps, combinators, boilers, the flamethrower turret) and underground belts turn only end for end; assembling machines 2 and 3, foundries, biochambers and the like (pipes shown only for fluid recipes) turn only with a recipe, and the crusher not at all. `PlacedTurn` in the game data says which, from the prototypes, and matches all 124. Gun, laser, rocket and tesla turrets have no facing (`supports_direction` is nil), so they don't turn in hand either.
- **Step 3, belts (2026-12-19, in test):** a game capture of a belt pattern (lines each way, the eight corners, a lone belt, side-loads from each side, a belt fed from both sides) matched piece by piece against the sheet: the default rows hold (the dump names none), corners are named from the side fed to the way out (`west_to_north`), and the line ends sit on the tile beyond the belt: `ending_<way>` past the end, `starting_<side>` behind the start (behind a belt going east is `starting_west`). A belt curves when one side feeds it and nothing feeds it from behind; a straight belt with nothing behind it gets a start; a belt whose next tile doesn't take it in gets an end, side-loads included. Undergrounds (both ends face the way items travel, checked on the user's library) and splitters feed and take in as belts do. `BeltArt` and `BeltShapes` in the game data, 8 tests; the designer drawn at the game's zoom matches the capture for every case. The belt in hand takes its shape among the placed belts, and placed belts it would change are shown changed. Belts show frame 0 (the game animates them). A drag stays on its line, as the game's does (checked by the user). Loaders don't join belt lines yet.
- **Step 3b, undergrounds (2026-12-19, in test):** a game capture of undergrounds each way (pairs with belts, lone entrances and exits, loaded from the side), built through the game's own API and copied back into a blueprint (identical: directions and `type` mean the same to both, and every pair linked). Matched against the sheets: an entrance takes the `direction_in` picture for its own way, an exit the `direction_out` picture for the opposite way; the side-loading pictures are for one going east or west loaded from the south (that belt passes in front). Under the housing the tile is drawn as a belt in the line: a straight piece, with a start behind an entrance nothing feeds and an end ahead of an exit nothing takes from (better than the alternatives for all 8 lone ones). An underground in hand becomes the exit when the nearest underground of its kind facing the same way behind it, within `max_distance`, is an entrance; else the entrance; `type` is written last, as the game writes it. R on a placed one turns the pair end for end, entrance and exit trading places. 3 tests. Not yet: dragging undergrounds (the game places a pair at full reach).
- **Step 3b, splitters (2026-12-19, in test):** a game capture of splitters each way (alone, both lanes fed and taken from, one lane only), whose copy came back identical. Each tile under a splitter is drawn as a belt in the line from the splitter's own belt sheet (a straight piece, a start where nothing feeds that lane, an end where nothing takes from it), then `structure_patch` (going east or west only: the top of the body, on the tile north of the middle; north and south name the game's blank picture) and `structure` over them. The designer matches the capture in all 12 cases. Undergrounds and splitters near a building in hand are shown changed too, as belts were. `SplitterArt` in the game data, 2 tests. The lane splitter takes the same path.
- **Step 4, placement rules (2026-12-19, in test):** `Placement` in the game data reads each placeable building's collision mask (its own, or its type's from `utility-constants.default_collision_masks`), `surface_conditions` and `tile_buildability_rules`, each tile's collision mask, and the surfaces: the planets in the game's order and the space platform, each property not given taking the `surface-property` default. A check answers allowed, not buildable yet (why) or refused (why): surface conditions refuse (a chest needs gravity 0.1, a thruster or the hub no pressure); a tile under the collision box on a shared layer (a platform's empty space, wherever the blueprint has no foundation) waits; so does a tile rule not met (areas turned with the building: the thruster's foundation under it and empty space behind it, the asteroid collector's space in front of it). On a planet only the blueprint's own tiles are known. Buildings overlap only when their masks share a layer (elevated rails pass over). The toolbar's **Surface** picker, worked out from the blueprint until the user picks one (kept per file in the settings); placed buildings the game wouldn't build are tinted red (refused) or amber (waiting) and counted in the status bar, the hand likewise, and a refused building isn't placed. Every building in the user's 29 starships passes except 3 that really are partly off the foundation (a module made to join another ship). 7 tests.
- **Step 4, as the game does it in hand (from the user, checked in the game, 2026-12-19):** with a building in hand, cells missing foundation show as small red boxes and a click doesn't place it; **Shift+click** (the game's force build) places it and lays foundation on those cells, one step of undo (`SetTiles` and `CombinedEdit` in the format, tiles written where and as the game writes them). A cell a rule wants clear (the thruster's flame path, the asteroid collector's reach) refuses the building, Shift or not, marked red over the footprint and the whole area. Pasted or opened blueprints with gaps stay as they are (the game doesn't fill them): amber, counted, and with the hand empty the status bar says why a tinted building is tinted when the mouse is over it.
- **Tiles in the palette (from the user, 2026-12-19; brought forward from after M2):** the game's tile items (foundation on the space tab, concrete, landfill and the soils with the terrain) put a tile in hand: a square brush (Numpad + and -, 1 to 16) drawn in the tile's map colour, a click or drag lays it on every cell it passes, and each item's `place_as_tile` says where: not on its `condition` layers (concrete not on water or empty space), or only on them with `invert` (platform foundation only on empty space), only on its `tile_condition` tiles (landfill on water), and never over a tile that `allows_being_covered` false (platform foundation). On a planet the ground beyond the blueprint's tiles is taken as fit, except for foundation. Removing tiles waits for the deconstruction tool.
- **Brush and loose foundation (from the user, checked in the game, 2026-12-19):** the tile brush starts at 8×8, about the game's own start, and one size serves every tile, kept between runs as the game keeps it. Foundation can be laid anywhere on a platform, not only next to other foundation, but the game builds it only once it joins the platform: on a platform with a hub, foundation not joined to the hub's (side to side, cell to cell) is tinted amber and counted, with the reason on hover; a blueprint with no hub (a ship's part) isn't checked. None of the user's ships with a hub has any.
- **No holes in a platform (from the user, 2026-12-19):** foundation isn't laid where it would shut a patch of empty space off from the space around the platform (a "donut"); those cells are marked red under the brush and skipped, and Shift+click won't place a building whose foundation would close one. A brush is tried whole first (it may fill what it encloses), then cell by cell; holes already there may be filled. Empty cells count as joined side to side. `PlatformHoles` in the game data, 1 test.
- **New space platform** on the library's menu (from the user, 2026-12-19): a blueprint of what the game's starter pack makes, read from `space-platform-starter-pack` (the building its trigger creates, the hub, at the centre, on its 100 foundation tiles), so a mod's starter pack comes out as the mod makes it. Not a palette item: in the game a platform's hub comes only with its starter pack. Shown only when the game has one (Space Age).
- **Step 4b, the startup check (2026-12-19, in test):** `StartupWindow` opens before the designer with four lines (Factorio, the game's own files, game data, library), each green, amber or red with the button that fixes it, and the unofficial notice; with every line green it reads the game data (350 ms here) and gives way to the designer, so it shows only for a moment. `GameCheck` in the game data reads the version (`data/base/info.json`), Steam or standalone (the app manifest in the Steam library), the expansions, where the game keeps its files as the game works it out (`config-path.cfg`, then `[path] write-data` in `config.ini`), the mods on (`mod-list.json`), and whether the game data is out of date. Dates alone mislead there: the game rewrites `mod-list.json` every time it closes, and the user's own mods are linked folders, so it compares the game's program, enabled mods' zips, and the prototype files (`.lua` but `control.lua`, and `info.json`) of mods in folders against the dump's time, and the mods on and their settings against a fingerprint kept when the dump was last read. **Make it now** runs `factorio.exe --dump-data` (refused, with the reason, while the game runs). The install search adds the folder chosen before and Program Files to Steam's libraries. **About your Factorio** on the toolbar shows the same list read only (changes apply at the next start). Runs for tools (a blueprint file, `--screenshot`, `--bench`, `--generate`, `--import`, `--install`, `--dump`) skip it. 6 tests. Not yet: a count of later problems (a sprite a removed mod took) in the status bar.
- **Step 5, delete (2026-12-19, in test):** hold the right button over a building and it goes after its own mining time, as mining by hand does: the prototype's `minable.mining_time` over the character's `mining_speed` (0.5), so 0.2 s for a belt, 0.4 s for an assembler, 2 s for a rocket silo. The building is outlined with a progress bar under it; moving onto another building starts that one from nothing, and keeping the button held mines each building the cursor rests on in turn: one of the same kind as the last one mined in the sweep takes a quarter of its time (the user's check in game: belt after belt goes much faster, a different building starts slow again; the share is judged by eye). Its wires go with it, and its entity number is left as a gap. What has no `minable` (the space platform hub) says it can't be mined, once. A building the game data doesn't know (its mod removed) takes 0.2 s. Tiles stay. Mining works with something in hand, as in the game; it doesn't build or pan meanwhile. Each building is one undo step for now (one step per sweep is step 7). 1 test.
- **E opens and closes the palette** (from the user, 2026-12-19), as it opens the game's inventory; Escape closes it too; a Palette button on the toolbar does the same, and the app remembers whether it was open.

### Not in M2

Properties (recipes, modules, filters), placing tiles (foundation, concrete: the warning tint shows where foundation is missing, but laying it is later), circuit wires by hand, rail planning (M5), upgrade and deconstruction planners: later milestones, as in the proposal.
