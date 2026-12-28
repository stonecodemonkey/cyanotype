# The blueprint tool

> **Changed 2026-12-28:** [sorted-library.md](sorted-library.md): no empty slots: an unsaved blueprint in hand is saved by a click on a book or folder, or on the row at the top of the tree (§5, §5.1).

Draft 4 (2026-12-26), after three review rounds (round 3 found one blocking point, fixed here) and the user's answers on where a new blueprint goes. **Approved by the user, 2026-12-26.** Amended while testing: §5.1, drilling into books (the user's design); draft 5, the window's own Preview pane (§4.1, two review rounds, **approved by the user 2026-12-26**). The game session (§7) ran the same day; its answers are in §10 and written into the spec below. Item 4 of the parity audit's order, gap 10 ([parity-audit.md](parity-audit.md); Appendix 3 rows 23 and 24): the blueprint tool, which makes a new blueprint from a box drawn over the open one, with the game's include filters. The new blueprint comes into the hand, as the game's comes into the cursor, and the user saves it by putting it somewhere in the library. Components are done already (blueprint-setup §3.5).

Section 1 gives the sources and sections 2 to 6 are the spec. The points that were to confirm were settled by the game session (§7, results in §10).

## 1. Sources

- **The game's locale** (`core.cfg`):
  - `[gui-blueprint]`:
    - the titles: "Set up new blueprint" (`new-blueprint`), as against "Blueprint item" for one that already exists;
    - the sections: Settings, Icon, Description, Snap to grid, Components, and **Filters** (`filters`);
    - the buttons: "Create blueprint" (`create-blueprint`), "Save blueprint" for an existing one, and "Unnamed blueprint";
    - **the filters** (`blueprint-include-*`):
      - Entities;
      - Tiles;
      - Modules;
      - Vehicle fuel;
      - Train stop names;
      - Trains ("Include trains in the blueprint");
      - Vehicles ("Include vehicles (other than trains) in the blueprint");
    - Components' tooltip: "Alt + Ctrl + Right click to remove all components of that type. Alt + Ctrl + Left click to add all components of that type back."
    - the preview's hints:
      - `blueprint-preview-hint-generic`: "Right-click to remove, Left-click to restore.";
      - `blueprint-preview-hint-specific`: the player's mine and build controls;
    - `empty-blueprint-error`: "The blueprint is empty.";
    - `reassign-blueprint` ("Select new contents for the blueprint.").
  - **`instruction-to-alt-select`:** "__1__ and drag to select and bypass the configuration window." So a Shift+drag with the blueprint tool makes the blueprint straight away, with no window (parity-audit row 23).
- **The API** (`runtime-api.json`, 2.1.28):
  - `LuaItemCommon.create_blueprint` takes these flags:
    - `include_entities` (default true);
    - `always_include_tiles` (default false: "only included if no entities exist in the setup area");
    - `include_modules` (true);
    - `include_fuel` (true; "train fuel");
    - `include_station_names` (false);
    - `include_trains` (false).

    The API has no Vehicles flag; only the window has one.
  - **Events:** `on_player_setup_blueprint` fires on the selection, before the filters are applied; `on_player_configured_blueprint` fires on the window's confirm button.
- **The game data** (the dump):
  - **The `blueprint` item:**
    - `select` (left drag): border (57,156,251), modes `blueprint`, `any-entity`, `any-tile`;
    - `alt_select` (Shift+left drag, the bypass): border (0.3,0.8,1), the same modes;
    - no `reverse_select`.
  - **The shortcut `give-blueprint`:** order `b[blueprints]-g[blueprint]`, style `blue`, named by `shortcut.make-blueprint`. Its control is `custom-input.give-blueprint`, key `ALT + B`.
  - **The copy and cut tools'** `select` modes add `avoid-rolling-stock` and `avoid-vehicle`. The designer keeps taking trains on purpose (§9).
- **The game's shots** (`game-reference\windows\blueprint-setup\`) are of the window for a blueprint that already exists ("Blueprint item", "Save blueprint"):
  - `setup.png`: no modules and no Filters section;
  - `components-modules.png`: a blueprint with modules ends in "Filters" with one ticked checkbox, "Modules".

  They suggest that a filter is shown only when there is something for it to act on. For the new window, §7 Q1 settled it (§10).
- **The user** (2026-12-26):
  - In the game, the blueprint made by a drag stays in hand. The player drops it on a hotbar slot, or opens the blueprint library and drops it into a slot or a book. With a blueprint in hand, a right click on a book opens it and shows its slots.
  - So the designer must not pick a slot for it: the user chooses where it goes.
  - The canvas stays on the current blueprint; the game doesn't open a new one.
  - While it is in hand it can be placed at once. Q or Esc before it is saved loses it.
- **The designer today:**
  - The copy tool takes everything in the box onto the hand and the clipboard, trains and cars included (`SelectionDone` in `MainWindow.CopyPaste.cs`). It takes tiles only when there are no buildings, as the game does.
  - A blueprint in hand stays there when another blueprint is opened, so a copy can be placed in another blueprint.
  - `HeldBlueprint.Copy` carries the source's parameter rows the copy needs (`ParameterCopy.Needed`), the stock connections among the vehicles taken (`Trains.Of`), and the schedules of the locomotives and hubs taken (`Schedules.Of`). It has a grid cell (`Cell`, `SetGrid`).
  - `HeldBlueprint.Encode` writes icons, the grid keys, schedules and stock connections, but no `label` and no `description`.
  - The library tree shows a book's empty slots (the gaps, and one after the last) only with "Show empty slots" on, which is off by default (m2-plan). Pasting with an empty slot selected saves into it. `SaveIntoLibraryAsync` saves into the selection and then opens what it saved.
  - The setup panel (`MainWindow.BlueprintSetup.cs`, blueprint-setup §2) edits the open blueprint:
    - its Alt+Ctrl+right click on Components deletes buildings (`RemoveComponent`);
    - its default icons follow the contents through `DefaultIconFollower` on each undo step;
    - its planner kind keeps draft fields until Confirm (`SetupTarget`).
  - toolbar-design §2 left the bar's blueprint button out "because the library makes blueprints"; this spec brings it back.

## 2. What the game does

Known from the sources:

1. The blueprint tool is a blueprint item in hand.
   - A drag draws a blue box. On release, the "Set up new blueprint" window opens with the preview, the settings and the filters.
   - "Create blueprint" makes the blueprint, which stays in the cursor. A Shift+drag draws a light blue box and makes it at once, with no window.
   - The player then places it, or puts it in a slot or a book. Putting it away loses it.
2. **Each filter changes what goes in.** The API describes it like this:
   - Entities off leaves only tiles.
   - Tiles on takes tiles even with buildings in the box; off takes them only from a box with no buildings.
   - Modules off drops modules.
   - Fuel off drops fuel.
   - Train stop names off drops the stops' names.
   - Trains off drops locomotives and wagons.
   - Vehicles off drops cars, tanks and spidertrons. This one is from the locale only.
3. In the preview, the right button removes a building and the left restores it. Components removes or restores whole types with Alt+Ctrl+right or left click.
4. An empty result is refused: "The blueprint is empty."

Asked in §7, answered in §10:

- **Q1.** What each filter needs to be shown.
- **Q2.** The filters' defaults in a fresh save, whether a change is remembered for the next box, and what a Shift+drag uses.
- **Q3.** What each filter, unticked, does to the blueprint's JSON. For example:
  - Does Entities off with Tiles off still take the tiles?
  - Does Modules off drop only the module `items`, or every insert plan?
  - Does "Vehicle fuel" cover locomotives and cars alike, and spidertrons' ammunition?
  - Does a stop without its name lose `station` entirely?
  - Does Trains off drop the trains' `schedules` and `stock_connections` with them?
- **Q5.** In the window:
  - what a removed building looks like in the preview;
  - what Alt+Ctrl+right click does on a module's icon in Components (drop the modules, or the machines);
  - whether removals change the default icons and the filters shown.
- **Q6.** Whether a copy (Ctrl+C) follows the blueprint filters (modules, stop names).
- **Q7.** The label a new blueprint gets: none (the box shows "Unnamed blueprint"), or a default.

(Q4, the Shift+drag, is answered by the locale, above.)

## 3. The tool

- **The bar's Blueprint button comes back.**
  - It is blue, as the game draws it. Its icon and name come from the game, and its key is Alt+B, the game's.
  - It sits in the game's order, after paste and before the planners. The bar then has twelve buttons in six columns:
    - top row: alt mode, redo, cut, blueprint, upgrade planner, green wire;
    - bottom row: undo, copy, paste, deconstruction planner, copper wire, red wire.
  - toolbar-design §2's table and layout change to match, and §2.1's list of cursor icons gains the `blueprint` item.
  - It is faint with no blueprint open, and lit while the tool is in hand.
- **Taking the tool** drops whatever was in hand, as the copy tool's button does (`Take(null)`, then `SetTool`). An unsaved new blueprint in hand is lost then too (§5).
- **In hand:**
  - the tool cursor, and a box drag in the game's blue (57,156,251);
  - with Shift held, the light blue (0.3,0.8,1), updated live as Shift goes down and up, as the upgrade planner's border is;
  - the game's cursor boxes on what the box takes, as for copy;
  - Q, Esc or a second click on the button puts it away.
- **The box takes** what the game's `blueprint` mode does: every building whose selection box it touches, and the tiles whose cells it overlaps. The filters (§4.4) then decide what goes in.
  - An empty box gives the designer's own message, "Nothing there to make a blueprint of.", and keeps the tool in hand.
- **On release:**
  - **A plain drag** opens the "Set up new blueprint" window (§4).
  - **A Shift+drag** makes the blueprint at once, with no window. It uses the filters §6 gives, the default icons, and no name; the blueprint goes into the hand (§5).

## 4. "Set up new blueprint"

### 4.1 Where it lives

**The window makes a new blueprint; nothing in it changes the blueprint the box was drawn on.** Leaving out, the filters and the grid act on the new blueprint only.

**Amended 2026-12-26 (draft 5), the user's choice while testing:** the window has its own Preview pane, as the game's has (`filters-full.png`). In draft 4 the canvas behind the window was the preview, but the window opened over the box and hid it.

- **The window** is the setup panel's frame (blueprint-setup §2), titled "Set up new blueprint", laid out as the game's:
  - **Left column:** the fields of §4.2, at the setup panel's width, scrolling when they don't fit.
  - **Right, the Preview pane:** a "Preview" header with the game's hint at its right, "**Right-click** to remove, **Left-click** to restore." (the two clicks in the game's light blue), and under it a view of the box.
  - **Its size:** it fills the canvas's area less a margin of 40 pixels on each side, as the game's fills the screen. For this kind `SetupPanel` is stretched with that margin, `SetupOffset` stays 0 and the title doesn't drag (`SetupTitle_MouseDown` ignores it); it follows the canvas's area when the main window is resized. Other setup kinds keep their centred, draggable panel.
  - Esc or × closes it and makes nothing, and the tool stays in hand for another box.
- **It edits a draft, not the open blueprint.** This is a new `SetupKind.NewBlueprint`, with draft fields as the planner kind has. The name, icons, description, grid, filters and what is left out all live in the draft, and nothing goes through the open blueprint's `EditHistory`.
- **The Preview pane** is a canvas of its own (a second `BlueprintCanvas`, as the import window has), drawing the box's contents in the open blueprint's coordinates:
  - **What is drawn** is what the box took as the filters leave it, with the modules left out by hand already gone but the buildings and tiles left out by hand still in: the filtered clone of §4.4 made with only the module leave-outs (the clone `ShowDraftComponents` makes for its zeros). So a filter's change shows at once: with Modules off the machines lose their module icons; with Trains or Vehicles off, those aren't drawn, as in the game's (`filters-full.png`: no train, car or spidertron). A module left out by hand goes from its machine (`leave-out.png`: the cyan assembler shows 2 module icons where `filters-full.png` shows 4). Tiles are drawn when the Tiles filter takes them (§4.4); a tile type left out by hand stays drawn, tinted cyan, like a building.
  - **Module icons:** the pane is drawn with alt mode on (`AltMode`), whatever the main canvas's, since the designer draws machines' module icons only in alt mode and the game's preview shows them.
  - **The scene** is `Scene.Build` of the clone with the open blueprint's surface (`_surface?.Platform`). The pane's ground is plain dark, as the game's: no tile grid, no checkers (not `Picture` mode, which also stops hit testing). `BlueprintCanvas` gains `ShowGrid` (true by default), false for the pane. With Tiles off on a platform, no foundation is drawn.
  - **What is left out by hand** stays drawn, tinted cyan (`Canvas.LeftOut`), as the game's preview tints it (`leave-out.png`). The designer fills the building's box with translucent cyan where the game tints the sprite; that is close enough.
  - **The building under the mouse** carries the copy tool's cursor box (the main canvas's `AddDraftBoxes` art), a left-out building included, so it is clear what a click takes. The buildings that will go in carry no box of their own in the pane; the hover box is enough, as in the game.
  - **From a click to the open blueprint:** the clone is a copy, and leave-outs are kept as the open blueprint's own entities (a reference set). So `BlueprintFilters.Apply` returns, beside the clone, a map from each cloned entity to its source (`Sources`). A click is `scene.ItemAt(world)` → the clone's entity → its source in `Sources`, and the source goes into or out of `Left.Entities`. Entity numbers aren't relied on.
  - **It opens fitted** to the box (not the scene's bounds, which can be empty) with a margin, never closer than twice the canvas's `PixelsPerTile`, as the import window's `Fit`. The wheel zooms about the mouse; a drag with the left or middle button pans, as `BlueprintCanvas` does by itself. A left click that doesn't move restores; a right press leaves out (the pane's `MiningButton(true)`). A building isn't moved or placed here. The pane is made with `Focusable = false`, so neither its opening nor a click takes keyboard focus from the fields, and W/A/S/D never pan it. **Shift+click** in the pane only moves the grid cell (§4.2 item 4); it doesn't restore or leave out, and doesn't pan.
  - **With Snap to grid on**, the draft's grid cell is drawn here in the game's green dashed frame with the red flag at its centre (blueprint-setup §4.2), and Shift+click here moves it (§4.2 item 4).
  - The draft is redrawn into the pane on every change: a filter, a leave-out, the grid.
- **The main canvas** keeps only the box drawn, behind the window, with the open blueprint's own grid cell; the left-out tint, the cursor boxes and the draft's grid cell are in the pane. It is locked while the window is open: a blocker over it takes the clicks and the wheel in its 40-pixel margin: a new one like `ParamBlocker`, declared before `SetupPanel` in the same grid cell so the window stays above it; keys other than Esc and those typed into the fields do nothing (W/A/S/D, Ctrl+Z, Ctrl+Y included). Placing, deleting, undo and redo wait until the window closes.

### 4.2 The fields, top to bottom

Top to bottom, as in `components-modules.png`:

1. **Name:** empty, with "<Unnamed blueprint>" shown in its place, as the game's header shows it (§10). It becomes the label. With no name, the blueprint has no label and, when saved, its file is "Unnamed blueprint.txt", then "Unnamed blueprint (2).txt" and so on, as `Library.UniquePath` names an import with no label.
2. **Icon:** the four slots and the big icon. They start as the default icons of what will go in (blueprint-setup §3.3). The draft works them out again on every change of a filter or a leave-out, until an icon is set by hand. After that they stay as set.
3. **Description:** as in the setup panel.
4. **Snap to grid:** off at first. Ticking it suggests the size of what will go in and selects Absolute, as the game does and as the setup panel does (blueprint-setup §4.1).
   - **The draft has its own cell**, `HeldBlueprint.Cell`. Its corner starts at the top left of what will go in, in the open blueprint's coordinates. Grid position, the cell's corner counted from the outline, therefore starts at 0,0, as the game shows on ticking.
   - **Shift+click in the Preview pane**, or typing in Grid position's X and Y, moves the draft's cell. It doesn't move buildings, which belong to the open blueprint. `Encode` counts positions from that cell (`Cell`), as it does for a copy with a grid.
   - **The absolute offset** (`position-relative-to-grid`) starts at the cell's corner, in the open blueprint's coordinates, modulo the size. A new absolute grid then lines up with where its source sits, as the game's does with the world (blueprint-setup §4.1).
   - **On the 2-tile grid** (rails in what will go in), the rules are blueprint-setup §4.1's: an odd size is rounded up to even, the corner moves by even tiles (so Grid position may start at 1), and an odd Shift+click or typed change is refused.
5. **Components:** built from everything the box took, less what the filters leave out (`Components.For`). A building or tile type left out by hand stays listed with the count 0 on a red slot, as in `leave-out.png`, so it can be clicked back. The Alt+Ctrl clicks of §4.3 work on its icons.
6. **Filters:** the checkboxes the game shows for this selection, in the game's window order (`filters-full.png`): Modules, Entities, Tiles, Train stop names, Trains, Vehicle fuel, Vehicles.
   - **Shown when:** Entities and Tiles always (both shots); Modules when a building in the box has modules; Train stop names when a train stop is in it; Trains when rolling stock is; Vehicle fuel when a locomotive or vehicle with fuel is; Vehicles when a car, tank or spidertron is.
   - **Ticked at first, every time:** Modules, Entities, Train stop names and Vehicle fuel; Tiles, Trains and Vehicles not. The game doesn't remember a change (§6).
   - A tick takes effect at once in the Preview pane, Components and the default icons.
   - The section is hidden when none applies.
7. **"Create blueprint"**: the game's green confirm button, at the bottom right.
   - With nothing left to go in, it refuses with the game's message, "The blueprint is empty."
   - Otherwise the window closes and the new blueprint goes into the hand (§5), in place of the tool.

### 4.3 Leaving out by hand

The game's preview hints, in the Preview pane:

- **One building:** a right click on it leaves it out, and a left click puts it back. While the window is open, the right button doesn't delete; the game's preview takes the mine control too.
- **A whole type**, on a Components icon:
  - Alt+Ctrl+right click leaves out every building of that type, and Alt+Ctrl+left click puts them back.
  - On a tile's icon, it does the same for that tile.
  - On a module's icon, it leaves out those modules from their machines, which stay (`leave-out.png`: the assembler kept its other two modules until it was left out itself). The module's icon then leaves the list, as the game's does.
  - A building or tile type left out stays in the list with 0 on a red slot.
- **Tiles** are left out by type only, not one by one.
- **Wires** go with their buildings. A wire to a building left out is dropped, as a copy drops it.

### 4.4 What each filter does

From the session's exports (§10).

| Filter | Unticked |
|---|---|
| Entities | the buildings stay out; with Tiles off nothing is left, so the result is empty ("The blueprint is empty."); with Tiles on, only the tiles. Vehicles are not under Entities, but under Vehicles |
| Tiles | (off at first) tiles stay out of a box that has buildings; a box with no buildings always takes its tiles |
| Modules | module insert plans dropped from `items` (the key goes when nothing is left); fuel insert plans stay |
| Vehicle fuel | fuel insert plans of locomotives and vehicles dropped (`trains-no-fuel`). Spidertrons' ammunition never goes in, ticked or not |
| Train stop names | the stop's `station` written as `""`, not dropped |
| Trains | (off at first) locomotives and wagons dropped, with their own `schedules` and `stock_connections`. A hub's route plan stays with the hub |
| Vehicles | (off at first) cars, tanks and spidertrons dropped |

When each is shown: §4.2 item 6.

**The order:** `BlueprintFilters` makes a filtered deep clone of the open blueprint: what the box took, less what the filters and the leave-outs drop, with `items` and `station` stripped as the filters say, its tiles, and the open blueprint's `schedules`, `stock_connections` and `parameters`. `HeldBlueprint.Copy(clone, clone.Entities, clone.Tiles)` then makes the new blueprint from the clone, so the parameter rows, stock connections and schedules it carries are only those of what went in. The open blueprint is never touched (`Copy` matches entities by reference, so filtering clones alone would give nothing, and filtering in place would change the open blueprint).

**Cases a filter or the box can produce:**

- **Part of a train in the box:** `stock_connections` are kept only among the stock taken, and a schedule goes with the locomotives it names. This is what `HeldBlueprint.Copy` already does for a copy (`Trains.Of`, `Schedules.Of`).
- **A parametrised source:** the new blueprint keeps the parameter rows its contents need, as a copy does (`ParameterCopy.Needed`, blueprint-parameters C4). The game can't be asked, since the world has no parameters.
- **A gridded source:** the source's grid isn't carried over. The new blueprint has only the grid set in the window.

## 5. The new blueprint in hand, and saving it

**As in the game**, following the user (2026-12-26):

- **In hand.** After Create, or a Shift+drag, the new blueprint is in hand in place of the tool, with its name, icons, description and grid.
  - The canvas stays on the open blueprint.
  - It places as any blueprint in hand does: click to place, R turns, H and V flip, by its grid if it has one. Placing doesn't take it out of the hand.
  - Opening another blueprint keeps it in hand, as a copy is kept.
  - It isn't put on the clipboard: the game's lives only in the cursor. The copy tool's still is.
  - The message says: ""Smelter row" in hand, not saved yet: click an empty slot in the library to keep it (a right click opens a book or folder). Q or Esc throws it away."
- **The library while it is in hand** (more in §5.1):
  - **Every book shows its empty slots**, the gaps and one after the last, as if "Show empty slots" were on. The tree loads with `ShowEmptySlots || an unsaved blueprint in hand`, and reloads when one comes into the hand and when it leaves.
  - **Every plain folder, and the library's root, shows one empty slot at its end**, so saving anywhere is a click on an empty slot. The Planners folder gets none; the Mods rows none.
  - **A left click on an empty slot** (on mouse-up, as planner rows are taken) or **Enter on a selected one** saves the blueprint into that slot. Selecting a slot by the arrow keys or a right click doesn't save, and doesn't change the blueprint shown.
  - **A right click on a book or a plain folder opens or closes it**, as the game's right click opens a book with a blueprint in the cursor (§5.1).
  - **A click on a blueprint row** opens that blueprint as usual, and the new one stays in hand. It isn't saved over anything.
  - **While the library is filtered by a search**, slots aren't listed, so the message says to clear the search to save into a slot.
- **After saving:**
  - The hand is emptied, as the game's cursor is when the blueprint is dropped into a slot.
  - The tree's selection stays on the open blueprint; the saved row is brought into view. `SaveIntoLibraryAsync` gets the place chosen and a "don't open" choice; it no longer looks at the tree's selection for this.
  - The message says: "Saved "Smelter row" in Factory."
  - Saving is not a step of the open blueprint's undo. It writes a new library file, which Delete in the library removes, as with New blueprint.
- **Lost without saving:** Q, Esc, taking another tool or building from the bar or the palette, taking a planner from the library, a Ctrl+V of another string, or closing the app. Each drops it with no question, as Q does in the game. The message after Q or Esc says so: "The unsaved blueprint was thrown away."
- **What is written:** `HeldBlueprint.Encode` learns to write the label and the description. Every key goes in the game's order, `BlueprintSetup.BlueprintOrder`. The version is the install's, as for everything the designer makes new (amended 2026-12-26, docs/small-functions.md §3a). §8 step 5 checks the result against the game's own blueprint.

### 5.1 Drilling into books (the user, 2026-12-26)

The tree knows when an unsaved blueprint is in hand, and a right click means something else then:

- **In hand, a right click on a book or a plain folder** (a nested one too) opens it if closed, closes it if open, on the button's release. No menu, and the selection and the canvas don't move. A collapsed tree is drilled into a level at a time, as the game's books are opened one inside another.
- **In hand, a right click anywhere else** (a blueprint row, a slot, the empty space, the Mods rows) does what it does with an empty hand: the library's menu, or, on a planner, its window.
- **The Planners folder** is a plain folder here: in hand, a right click opens and closes it. It has no slot.
- **With an empty hand**, or a copy or a library blueprint in hand, a right click gives the menu as before.
- **Saving is a left click on an empty slot**, a book's or a folder's (or Enter on one). A folder's slot saves into that folder; the root's into the library's top. There is no "Put the blueprint here" menu item.

## 6. The filters are not remembered

The game starts every box from its defaults (§4.2 item 6): a change isn't kept for the next box (`filters-reopened.png`), and a Shift+drag uses the defaults (§10). So the designer keeps nothing in `settings.json` for them.

## 7. The game session

A prepared session (`tools/blueprint-tool-session`), with one question per scenario. A panel in the game says the test, the steps and what is expected. A script records the results: on `on_player_configured_blueprint`, and on a cursor change for the Shift+drag and copies, it exports the cursor's blueprint to `script-output`. The unattended part comes first.

1. **Unattended.** In `on_init`, over a prepared area, `create_blueprint` runs on an item stack in a script inventory:
   - once with the defaults;
   - once with each flag flipped from its default (`include_entities`, `always_include_tiles`, `include_modules`, `include_fuel`, `include_station_names`, `include_trains`);
   - once with `include_entities` off and `always_include_tiles` on.

   Each result is exported. That answers Q3 for every flag the API has. The area holds:
   - an assembler with modules;
   - a chest;
   - a car with fuel;
   - a locomotive with fuel, a wagon and a schedule;
   - a train stop with a name;
   - a spidertron with ammunition;
   - concrete under part of it.
2. **By hand**, in the same save. Each step starts with Alt+B for a fresh blueprint, since the game leaves the last one in the cursor.
   1. **Q1:** draw a blueprint box over a second, plain area (buildings on concrete, with no modules, vehicles or stops) and take a screenshot. Expected: only Entities and Tiles.
   2. **Q1, Q2, Q7:** draw a box over the full area and take a screenshot, to see every filter and its default. Untick Modules and Vehicles, then Create. The export answers Vehicles off (Q3) and the label (Q7).
   3. **Q2:** a Shift+drag over the full area. Its export shows whether the unticked filters were remembered and used.
   4. **Q5:** a box over the full area. In the window:
      - right-click the chest in the preview;
      - Alt+Ctrl+right click a module's icon in Components;
      - Alt+Ctrl+right click the assembler's icon;
      - take a screenshot, then Create.
   5. **Q6:** Ctrl+C over the assembler and the stop, with Modules still unticked from step 2. The script exports the cursor.
3. **The results** go into this spec (§2's list, §4.4's table) and the shots into `game-reference\windows\blueprint-tool\`.

## 8. Code and order of work

- **Format:**
  - `BlueprintFilters` (Entities, Tiles, Modules, Fuel, StationNames, Trains, Vehicles) and the leave-outs: a filtered deep clone of the open blueprint (§4.4), which `HeldBlueprint.Copy` then copies whole.
  - `HeldBlueprint` gains a label, a description and icons, and a way to set the cell's corner. `Encode` writes them in `BlueprintSetup.BlueprintOrder`.
  - Tests take every row of §4.4 against the game's exports (§7).
- **GameData:** which filters apply to a selection, by the rule of §4.2 item 6: modules by `Prototypes.ModuleSlots`, fuel by burner and fuel categories, rolling stock and vehicle types.
- **App:**
  - `Tool.Blueprint`, the bar's button (`BarShortcuts`, `BarKeys` with "Alt+B", the key handler), and the live Shift border in `SelectionChanged`;
  - `SetupKind.NewBlueprint` with its draft (`MainWindow.BlueprintSetup.cs`: Components, icons and the grid section write to the draft for this kind);
  - `MainWindow.BlueprintTool.cs`: the box, the Shift+drag bypass, the preview's clicks, and Create into the hand;
  - the library while an unsaved blueprint is in hand (`MainWindow.Library.cs`, `LibraryNode.Load`): empty slots shown (books, and one per plain folder and the root), the mouse-up and Enter on a slot, a right click opening a book or folder (§5.1), and `SaveIntoLibraryAsync` with a place and "don't open";
- **Docs:**
  - toolbar-design §2: the button back, the new layout, and the cursor icon;
  - blueprint-setup §8: the Filters line points here (§9);
  - parity-audit: row 23 and gap 10.

Order of work:

1. The game session (§7), with its results written into this spec. **Done 2026-12-26** (§10).
2. `BlueprintFilters` and `Encode`, with tests from the exports.
3. The tool, the window, and the blueprint in hand.
4. Saving into the library.
5. **The check:** a blueprint made with each filter off, in the designer and in the game, over the same buildings, compared key for key (`compare.py`, as the planner check does). **Done 2026-12-26, 0 differences** (`tools/blueprint-tool-check`, the designer's side `BlueprintToolGameCheck`): the game built the session's full area, exported it whole as the source, and ran `create_blueprint` with every flag given (defaults, Modules off, Fuel off, Train stop names off, Tiles on, Trains on, Entities off, Entities off with Tiles); the designer made each from the source as Create does. The API has no Vehicles flag, so those runs take Vehicles on; Vehicles off, the Shift+drag defaults and the leave-outs by hand were compared with the window's own exports from the session (§10). All 11 matched entity for entity, with tiles, wires, schedules, stock connections, icons and key order; positions from the top left, as the game moves a blueprint on export. A pairing of different runs gives differences, so the comparison does see them.

## 9. Not here

- **The copy and cut tools keep taking trains and vehicles.** The game's plain Ctrl+C leaves them out (`avoid-rolling-stock`, `avoid-vehicle`), but the user kept the designer's way as an improvement (m5-plan §5, 2026-12-24).
- **The Filters section in the setup panel of a blueprint that already exists** (`components-modules.png`: Modules, on a saved blueprint). In the game, unticking it there strips modules from a stored blueprint; in the designer, modules are removed on the canvas. It stays out unless the user asks for it.
- **Saving a copy (Ctrl+C) into the library from the hand:** the game's copy can't be kept in a slot; a library Ctrl+V still saves one.
- **A hotbar:** the designer has none; the library is where blueprints are kept.
- **Reassigning a blueprint's contents** ("Select new contents for the blueprint"): the designer edits the contents directly (audit row 24).
- **Leaving pieces out in the preview of a blueprint that already exists:** the designer edits it on the canvas.
- **A book in hand cycling its blueprints:** audit gap 7, separate.

## 10. The session's results

`tools/blueprint-tool-session`, 2026-12-26: the unattended runs (`auto`, and three added later, run at the start of `filters-shown`) and the four hand cases; results in `%APPDATA%\Factorio\script-output\bpd-blueprint-tool\`, shots in `game-reference\windows\blueprint-tool\`.

- **Q1** (`filters-plain.png`, `filters-full.png`): the plain area showed Entities and Tiles only; the full area all seven, in the order Modules, Entities, Tiles, Train stop names, Trains, Vehicle fuel, Vehicles.
- **Q2:** ticked at first: Modules, Entities, Train stop names, Vehicle fuel (Train stop names is on, where the API's default is off). After unticking Modules and Vehicles and creating, the next window started from the defaults again (`filters-reopened.png`), and a Shift+drag took the modules and left the vehicles out: the defaults. Not remembered.
- **Q3** (`create_blueprint` and the window):
  - Modules off drops the module plans; Train stop names off writes `"station": ""`;
  - Trains on brings rolling stock with `schedules` and `stock_connections`;
  - fuel off with trains on drops both the locomotive's and the car's fuel. With trains off, the API's `include_fuel = false` kept the car's coal, an oddity of the API (the window's Vehicle fuel is checked again in §8 step 5);
  - Entities off: the API kept the car and spidertron (vehicles are their own filter in the window); over an area with no vehicles and tiles at their default, nothing (`plain-no-entities`: empty); with `always_include_tiles`, the tiles only;
  - Vehicles off (window) drops the car and the spidertron;
  - spidertron ammunition is never written.
- **Q5** (`leave-out.png`): a building left out is tinted cyan in the preview; a type left out by Alt+Ctrl+right click stays in Components with 0 on a red slot; a module's Alt+Ctrl+right click takes those modules out of the machines and its icon leaves the list. The result held only what was left (the stop and the rails), with the default icon of what went in (rail).
- **Q6:** a Ctrl+C copy doesn't follow the window's filters: it kept the modules and the stop's name after Modules had been unticked. Copies keep working as now.
- **Q7:** the header shows "<Unnamed blueprint>"; the blueprint has no `label`.
