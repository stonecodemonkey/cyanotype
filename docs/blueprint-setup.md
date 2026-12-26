# Blueprint setup

Draft 4 (2026-12-25: three review rounds; round 3 found nothing blocking). **Approved by the user, 2026-12-25.** Item 2 of the parity audit's order ([parity-audit.md](parity-audit.md), gaps 3 to 6; Appendix 3 rows 2 to 8 and 15 to 22): the blueprint item's own settings, as the game's "Blueprint item" window sets them. The plan has three stages:

- **A** the setup panel: name, icons (filled from the contents as the game fills them), description and components, for blueprints, books and planners.
- **B** snap to grid: the settings, the grid drawn, and placing by the grid.
- **C** parameters: the parametrisation window and the parametrised build. Only outlined here (§7); it gets its own spec, as the schedule editor did.

Stages A and B are specified in full. Section 1 lists the sources and sections 2 to 6 are the spec. *Italic* marks what is still to confirm (§9); the game session in §6 step 1 settles it before building.

## 1. Sources

- **The game's locale** (`core.cfg`):
  - `[gui-blueprint]`, the window's labels:
    - Blueprint item, Settings;
    - Icon ("Here you can change what icons will represent this blueprint."), Description;
    - Snap to grid ("Snapping the blueprint to a grid when being built."), Grid size ("Dimensions of building repetition pattern.") with Width and Height;
    - Grid position X and Y ("Shift + Left click in the preview to change the grid position.");
    - Absolute ("Snaps to global grid. The coordinates specify how the blueprint placement is positioned relative to the global grid.") with X and Y;
    - Relative ("Allows the blueprint to snap relatively to where the build by dragging started.");
    - Components ("Alt + Ctrl + Right click to remove all components of that type.");
    - Save blueprint, Unnamed blueprint.
  - The empty-icon tooltips:
    - book: "When empty, the book shows the icon of the active blueprint.";
    - deconstruction planner: "When empty, the deconstruction tool shows the selected filters.";
    - upgrade planner: "When empty, the upgrade tool shows the selected upgrade filters."
  - The errors:
    - "Blueprint has to have at least one icon.";
    - `label-cannot-be-empty`, `label-too-large`; *which rename these belong to is unknown: 15 of the library's blueprints have no label;*
    - "Snap to grid value for this blueprint has to be multiple of __1__.";
    - `grid-position-value-has-to-be-multiple`;
    - "Grid position and blueprint grid position coordinates need to be either all even or all odd.";
    - `invalid-snap-to-grid-value`.
  - Hand controls: `toggle-blueprint-snap-to-grid`, `move-blueprint-absolute-grid-up/down/left/right`, and the messages "Enabled relative snap to grid.", "Enabled absolute snap to grid." and "Disabled snap to grid."
  - `blueprint-preview-edit-tooltip`: "Edit label, description and icons."
- **The API** (`runtime-api.json`, 2.1.28), `LuaItemCommon`:
  - `label`, `blueprint_description` (blueprint or book);
  - `blueprint_snap_to_grid` (TilePosition, nil when off), `blueprint_absolute_snapping`, `blueprint_position_relative_to_grid` (nil unless absolute);
  - `default_icons`, `preview_icons`;
  - `BlueprintSignalIcon {index 1–4, signal}`, where the signal is a `SignalID` and may carry a quality.
- **The wiki's Blueprint page:** virtual signals may be icons. It says nothing on snapping or on how the default icons are chosen.
- **The planner export run** (toolbar-design, `tools/planner-probe`): a planner's `label` sits beside `settings`, and its `description` and `icons` sit inside `settings`, with icons written as `{signal: {name}, index}`.
- **The user's library** (2026-12-25), 260 blueprints counting those inside book strings:
  - 245 have a `label`, 218 `icons` (12 with a quality, such as `{"name":"solar-panel","quality":"legendary"}`), and 42 a `description`;
  - 3 books have their own `icons`, in `book.json` after `label` and before `active_index`;
  - 8 have `parameters`.
  - **4 are gridded:**
    - Basic Block: 100×100, absolute, `position-relative-to-grid` 17,69, with a straight rail and tiles from 0,0;
    - Round-About-Block: 100×100, relative, outline from 1,1;
    - Extension and Extension moduled: 16×24.
  - **Positions count from the grid cell's corner.** Basic Block's tiles run 0..99, Round-About's 1..100, and Extension's buildings run from 0.5 up to 31.5 against a 24-tall cell, so contents may spill past their cell.
  - **Key order** as the game exports a blueprint:
    - `description`, `snap-to-grid`, `absolute-snapping`, `position-relative-to-grid`, `icons`, `entities`, `wires`, `tiles`, `parameters`, `item`, `label`, `version`;
    - about 40 older blueprints have `item, label, description, entities, version`, so keys are always placed relative to those present (§5). A new blueprint (`CreateFile`, which writes `item, label, version`) gets its new keys before `item`, as the game's order puts them. The check confirmed this order with every key present.
    - book: `blueprints`, `item`, `label`, `description`, `icons`, `active_index`, `version` (the check);
    - planner: `settings` (`entity_filters`…, `tile_selection_mode`, then `icons`; `mappers`, then `description`), `item`, `label`, `version`. An upgrade planner with no mappers exports `settings` as null, dropping its icons (the check).
- **The game session** `tools/blueprint-setup-session` (2026-12-25), with shots in `game-reference\windows\blueprint-setup\`:
  - `setup.png`: the window.
  - `setup-absolute.png`, after ticking Snap to grid:
    - Grid size 9×14 (the blueprint's size), Grid position 0,0, and Absolute selected with 5,2. The session's steps had the tester choose Absolute after ticking, so this shot doesn't show what ticking alone selects. The check's tick-only shot (`setup-grid.png`) shows that ticking alone selects Absolute.
    - The preview's green dashed frame is the cell. A red flag marks the cell's centre: it stayed there when a Shift+click moved the contents (`setup-shift.png`).
  - `book.png` and `planner.png`: the book's and the planner's windows.
  - `grid-hand.png`: in hand, a gridded blueprint shows no grid lines.
  - Placing:
    - a relative 4×4 drag laid squares edge to edge, 4 apart;
    - an absolute 4×4 with offset 1,1 snapped to world tiles ≡ 1 (mod 4).
  - Eight groups read with `default_icons` (§3.3), and the parameters shots (§7).
- **The code**, two rename bugs found by the reviews:
  - **Fixed 2026-12-25:** a case-only rename ("Smelter" to "smelter") deleted the file. `LibraryOperations.Rename` wrote it in place, then deleted "the old path", which on Windows is the same file. It now writes in place and moves the file to its new case, with a test.
  - **To fix in stage A:** after F2 rename (`Rename_Click`), the open blueprint (`_editFile`) keeps its old label, so the next edit's auto-save writes the old name back into the renamed file.

## 2. Where it lives

The game's window has a settings column on the left and a preview on the right. In the designer, **the canvas is the preview**. The settings become a panel floating over the canvas like the building windows (m4-design §2): it opens centred, drags by its title bar, and closes with Esc or ×. The building windows' frame and controls are reused.

- **Blueprints:** "Blueprint item", as the game's title. It opens:
  - from a new pencil button beside the name in the blueprint's header (`BlueprintHeader`); a click on the name does the same. Tooltip: "Edit label, description and icons";
  - from the library tree's context menu, "Edit label, description and icons…". On a blueprint, that opens it in the canvas first.
  - Its edits are **edits of the open blueprint**: they go through `EditHistory`, undo, and auto-save as any edit does.
  - A typed field is one step, committed when it loses focus or on Enter. Pending text is also committed before anything else starts a step or moves the history:
    - a click on the canvas (`BeginGroup`);
    - Undo and Redo, by key or on the toolbar, since a toolbar or menu click raises no `LostFocus`;
    - opening another blueprint (`StartEditing`);
    - closing the panel with ×;
    - closing the app (in `Closing`, synchronously, before the last save).
  - Esc in a box puts back the committed text. Esc again closes the panel.
  - A typed name never joins a drag's step. Ctrl+Z in a box is the box's own undo until the text is committed.
  - **The canvas stays live while the panel is open**, unlike a building's window (`SettingsOpen` blocks canvas clicks). Shift+click sets Grid position (§4.1), and a click on the canvas commits pending text, then edits as usual. The panel is its own overlay, not a `BuildingWindow`.
  - From the tree's menu, the blueprint opens first (`StartEditing` closes windows), then the panel.
  - Edits that touch only the label, description or icons refresh the header and the panel, not the scene (no `Rebuild`). The header follows undo and redo too.
- **Books** ("Blueprint book"): name, icons and description only, no grid or components.
  - The panel opens from the tree's menu on a book and floats over whatever the canvas shows.
  - A book isn't open in the canvas, so its edits **save at once and can't be undone**. The panel says so in its footer ("Changes are saved at once").
  - A book folder's fields go in its `book.json`. A book string `.txt` is edited inside the string.
  - **A book string that is open in the canvas** (one of its blueprints shown) is edited in memory, in the open file, and saved through the auto-save, so the next save never writes stale fields back. F2 on such a book does the same.
- **Planners:** the deconstruction and upgrade windows exist already. The pencil by a planner's name opens the game's small edit dialog, "Deconstruction tool edit" or "Upgrade tool edit" (`planner-edit.png`): Name (with the rich-text image button), Description, Icon (four slots and the big icon), and Confirm. The fields are written inside `settings`.
  - They undo through the planner's own history (`PlannerView.History`) and save as the planner does now (`PlannerChanged`: a library planner to its file, a bar planner to settings.json).
  - The dialog applies on Confirm as one step, and × discards, as the game's does.
- **Deliberate differences from the game:**
  1. There is no Save button: the designer auto-saves.
  2. Icons are filled in when a blueprint with none gains contents (§3.3), where the game fills them only when a blueprint is made.
  3. Default icons keep following the contents while they haven't been changed by hand (§3.3).
  4. The Ctrl+arrow keys move the grid of the blueprint in hand, not the library's blueprint (§4.3).

## 3. Stage A: the setup panel

Top to bottom, as in `setup.png`.

### 3.1 Name

- A text box holding the open blueprint's `label`. Enter, or leaving the box, sets it: a key-level edit (§5), one undo step.
- **The file is renamed at once, with the edit**, never by a later auto-save, so a save never moves a file under Delete, drag-move or closing.
  - When a label edit, or its undo or redo, changes the label of a blueprint `.txt` in the library, the file is saved and renamed there and then, made safe for a file name as `LibraryOperations.Rename` does now.
  - Each holder of the path follows only if it held the renamed file: `_editPath`, `_shownPath`, the tree's selection, settings.json's last selection, and the book's `slots` (`RenameInBook`). The tree refreshes, keeping whatever is selected then.
  - **The file is moved, not rewritten:** the edit is saved through `SaveNow` first, then a move-only operation renames the file (`LibraryOperations.FollowLabel`, new) and its slot. `LibraryOperations.Rename`, which rewrites the label from the file, stays for F2 on things not open.
  - **Whether to move:** not when the current file name already matches the label, its stem being `SafeName(label)` or `SafeName(label) (n)`, compared ignoring case. A case-only difference moves to the new case.
  - When a free name is sought, the file's own path doesn't count as taken. So "Foo (2)" relabelled "foo" becomes "foo", or "foo (2)" if "foo" is taken by another file, never "foo (3)".
  - An empty label never moves the file.
  - If the rename fails (the file is locked, say), the label still changes, the file keeps its name, and the status bar says why.
  - Inside a book string (a `.txt` holding a book), only the inner blueprint's label changes, never the file's name.
  - A blueprint outside the library (opened from a string) has no file; nothing is renamed.
- **F2 / Rename on the open blueprint** goes through the same edit, which fixes the bug in §1. On anything else it stays as it is.
- An **empty name** is allowed and removes `label` (never writing `"label": ""`), since the library holds 15 such blueprints. The game agrees: an empty label removes it. The header and the box show "Unnamed blueprint" in grey, and the file keeps its name.
- **The limit is 200 characters**, as the game's (longer labels are cut to 200). The box takes no more.
- **Planner and book names** follow their own windows' rules (§2), with `label` placed right after `item`, as in both planner orders the game writes. The existing planner rename places it so already.
  - A library planner's file is renamed with its label, as a blueprint's is: at once, with every path holder following.
  - A bar planner has no file.

### 3.2 Icons

- Four slots, as the game's, with the big combined icon to their left: the tree's own drawing of up to 4 icons, made larger.
- **A click opens Select a signal**, the existing signal picker, with its quality row. It offers items, fluids, virtual signals, entities, recipes, space locations, asteroid chunks and qualities, but no wildcards. The check confirms the game takes and exports every one of these types, an item with a quality, and gaps (slots 1 and 3).
- **A right click clears the slot.**
- **Writing:** `icons` is a list of `{signal, index}` sorted by index.
  - Gaps keep their index: slots 1 and 3 filled are written as indexes 1 and 3.
  - A signal is written `type, name, quality`, with `type` left out for items and `quality` left out for normal, as the game writes them (the library's 12).
  - The key goes in its place by the export order (§1).
- **No icons, for a blueprint:** the game refuses to save one ("Blueprint has to have at least one icon."). The designer can't refuse an auto-save, so clearing the last icon of a blueprint with contents refills its default icons, in the same undo step, and shows the game's message in the status bar.
  - An empty blueprint has no default icons, so its last icon clears and `icons` is removed.
  - Undo brings the cleared icon back.
- **No icons, for a book or a planner,** is allowed. The slots show faintly what the item shows instead: the active blueprint's icons for a book (the tree does this already), and nothing for a planner.
- **A Default icons button** beside the slots refills them from the contents. This is the designer's own.

### 3.3 Default icons

The game fills a new blueprint's icons from its contents (`default_icons`; `preview_icons` equals it after `create_blueprint`). The session measured eight groups:

| Group | Contents | Game's icons |
|---|---|---|
| D1 | 10 belts, 3 inserters, 1 assembler 1 | belt, assembler |
| D2 | 6 belts, 5 inserters, 4 wooden chests, 3 small poles, 2 pipes, 1 assembler | assembler, belt |
| D3 | 3 each of steel, wooden and iron chests | wooden, iron |
| D4 | tiles only (concrete 12, stone path 4) | concrete |
| D5 | 6 straight rails and a locomotive | rail |
| D6 | an assembler 2 with modules, 1 belt | assembler 2 |
| D7 | 2 inserters on 20 concrete | inserter |
| D8 | a big pole | big pole |

**The rule**, settled by the check (`tools/blueprint-setup-check`, 2026-12-25: ten more groups, §10):

1. Count each building by the item that places it (the `Blueprintable` map). Curved rails and straight rails are all the item `rail`. Rolling stock counts (a locomotive is its own item). Modules and fuel don't count.
2. Score each item: the sum, over its buildings, of the **collision box's area, unrounded**. A belt scores 0.64, an inserter 0.09, an assembler 5.76, a straight rail 4, a curved rail A 7.55, a locomotive 6.24.
3. Sort high first. Ties go by item order (group, subgroup, item: the palette's order).
4. Take the first. Take the second if its score is more than **0.38** of the first's. The 18 groups measured put the boundary between 0.26 (left out) and 0.39 (taken), and the library matches best at the top of that range (170 of 208). Never more than two.
5. Tiles count only when there are no buildings (200 concrete beside one inserter: inserter alone). Then the same rule applies to tiles, by count.
6. An empty blueprint gets no icons.

Rounded-tile footprints are ruled out (1 belt + 1 inserter gave the belt alone), and so is selection-box area (it contradicts itself on the groups). The library's remaining misses are icons picked by hand: signal icons, three or four icons, a second icon dropped.

**When:**

- The fill runs only inside a forward edit, never on undo or redo. Undoing the edit takes the icons back with it.
  - The mechanism: the App applies an edit through one call that, after the edit, computes the icons. If they change, it adds a `SetKeys` edit to the same step before the step enters `EditHistory`, since `Changed` fires alike on undo and redo.
  - In a drag (a `BeginGroup` … `EndGroup` step), the icons are computed once at `EndGroup`, inside the group, not per building.
- A blueprint with **no `icons`** gets default icons on an edit that leaves it with contents. That covers a new blueprint, and one made in the game without icons.
- **Icons follow the contents while they are still the defaults.** If the icons before an edit equal the default icons of the contents before it, they are recomputed after it. So the first building placed doesn't decide the icons for good.
  - This is the designer's own, a third deliberate difference (§2).
  - It touches only blueprints being edited. An export without edits stays the same.
- Icons set by hand (anything other than the defaults) are never changed by an edit. Only the Default icons button changes them. Icons picked by hand that happen to equal the defaults are taken as defaults and follow.
- **The clipboard:** `HeldBlueprint.Encode` writes the icons it is given. The App computes them (GameData's `DefaultIcons`) and passes them in, so a copy pasted into the game shows icons (audit row 8). Ctrl+V on the tree saves that string as it is.
- **The library import** never adds icons: it brings strings in unchanged.

### 3.4 Description

- A multi-line box, as tall as the game's, holding `description`. Leaving the box writes it as a key-level edit, and an empty box removes the key.
- **The limit is 500 characters**, as the game's (longer descriptions are cut to 500). The box takes no more.
- **The image button** opens Select a signal and inserts the game's rich-text tag at the caret: `[item=iron-plate]`, `[fluid=water]`, `[virtual-signal=signal-A]` and so on. The box shows the tags as text.
- **The library tree's tooltip shows the description** under the name (audit row 5), with tags drawn as icons by the rich-text code the logistic sections already use (`MainWindow.Logistics.cs`).
- **The tree's icon:** `ReadIcons` searches only the first 4096 characters of a file's JSON, and `description` comes before `icons`, so a long description would hide the icons.
  - It reads past `description` to find `icons` (a description's length is known from its JSON string).
  - Only when the start holds neither, as in an older order, does it decode the whole string.
  - It reads quality too, so a legendary icon draws its badge.
- **After a save,** the tree's icons and `LibraryIndex` (the tooltip, search) refresh for that file.

### 3.5 Components

- The items the blueprint needs, each an icon with its count, sorted by count (high first), then by item order, as in `setup.png`. Modules are listed with them, counted from insert plans (`components-modules.png`: two speed and two efficiency modules first, then the beacon and the assembler). Curved rails count as above (§3.3). Tiles are listed in the same way.
- The tooltip gives the item's name and count.
- **Alt+Ctrl+right click** on one removes every building of that kind (or every tile of that kind), as one undo step through the existing `RemoveEntities` and `RemoveTiles` (wires and schedules handled as a delete handles them), as the game's does. The game's Alt+Ctrl+left click "adds them back", which undo does here.

### 3.6 Kept, not shown

- `label_color`: the game has no control for it (API only). It is kept unchanged.
- `version`: kept. A new blueprint's version stays as it is (audit row 9).

## 4. Stage B: snap to grid

### 4.1 The settings

These sit below Description in the blueprint panel, as in `setup.png`. **Only what the user types is checked.** A blueprint read from a file is never corrected or refused: Basic Block, made by the game, has an odd absolute offset over even tiles with a rail.

- **Snap to grid**, a checkbox.
  - **Ticking** writes `snap-to-grid` as the blueprint's size, from its outline (the game wrote 9×14), and **selects Absolute**, as the game does (`setup-grid.png`). The offset is the outline's top-left corner before the move, modulo the size: where the contents stood, so the blueprint places back where it was made. The game gave 5,2 for a blueprint made at −40,−40 (−40 mod 9 = 5, −40 mod 14 = 2).
    - In the same step it moves the contents so the outline's top-left is the cell's corner. That is Grid position 0,0, as the game showed; without the move, a blueprint centred on 0,0 would get a cell covering a quarter of it.
    - On the 2-tile grid, an odd size is rounded up to even, and the move is by even tiles. The outline may then start at 1, not 0, and Grid position shows that.
    - An empty blueprint gets 1×1.
  - **Clearing** removes `snap-to-grid`, `absolute-snapping` and `position-relative-to-grid`.
  - When it is clear, the fields below are disabled and empty, as the game shows them.
- **Grid size**, Width and Height: whole numbers from 1. The game's upper limit wasn't sought; the box takes up to 1,000 (the library's largest is 100). On the 2-tile grid (rails, the cargo landing pad: `PasteGrid`), a typed odd value shows "Snap to grid value for this blueprint has to be multiple of 2." and the field keeps its old value.
- **Grid position**, X and Y: the cell's corner counted from the contents' outline, so the negative of where the contents sit in their cell. The game showed 0,0 on ticking, and −4,−8 after a Shift+click moved the contents by +4,+8, unchanged on reopening (`setup-shift.png`, `setup-reopen.png`). Contents may stand outside the cell.
  - The string stores no such field; positions count from the cell's corner (§1). Changing Grid position **moves every building and tile** by the difference: one undo step, wires and schedules unaffected.
  - The field is worked out from the positions each time; nothing else stores it.
  - A Shift+left click on the canvas sets it, as the game's Shift+click in its preview does: the cell's corner moves to the clicked tile.
  - On the 2-tile grid, a change by an odd number of tiles, typed or clicked, is refused with the game's `grid-position-value-has-to-be-multiple`, so rails never leave their grid.
  - *The parity rules (`grid-position-value-has-to-be-multiple`, `grid-position-and-absolute-position-need-to-match`) are applied to typed values only once the session has shown what they compare;* Basic Block and Round-About-Block are their test cases.
- **Absolute** and **Relative**, radio buttons. They decide how the blueprint is placed later (§4.3). The open blueprint's own coordinates never move with the absolute offset.
  - **Absolute** writes `absolute-snapping: true` and `position-relative-to-grid`, with X and Y beside it; choosing it after Relative uses the same default as ticking.
  - **Relative** removes both keys, as Round-About-Block has neither.

### 4.2 The grid drawn

- **While a gridded blueprint is open,** the canvas draws its cell at the origin as a green dashed frame, as the game's preview does. Faint dashed lines repeat it one cell around, so a block's neighbours can be lined up. The repeated lines are the designer's own.
- **In hand:** nothing more than now. The game shows no grid in hand (`grid-hand.png`).
- Alt mode changes none of this.

### 4.3 Placing a gridded blueprint

**Taking it in hand.** A library blueprint comes into hand as now: Ctrl+C on it in the tree, then Ctrl+V over the canvas (`PasteIntoHand`). `HeldBlueprint` gains the grid:

- `Grid` (absolute, offset), read in `PasteIntoHand` from the pasted string;
- `Cell`, a whole-tile rectangle: the cell, starting at 0,0 with the grid's size. `Move`, `Rotate` and `Flip` transform it with the contents, about the same pivot, so its corner and its Width and Height (swapped by a quarter turn) always match the contents.
- `Encode` writes the grid keys when it has a grid, with positions counted from the cell's corner, so a copy taken back out keeps its grid.
- A copy made on the canvas has no grid.

The rules below replace `SnapPrint`'s 1- or 2-tile step for a held blueprint with a grid.

- **Relative, a click:** the blueprint centres on the cursor, rounded to whole tiles, exactly as `SnapPrint` does now. The grid's size plays no part in a click (the check: 4×4 and 3×5, turned too).
- **Relative, a drag:** copies go along one line, as now, but a grid cell apart (Width or Height) instead of the blueprint's length, anchored where the drag started. This is what the session's 4×4 drag did.
- **Absolute:**
  - "The world" is the blueprint being edited: its coordinates are the canvas's, and the game's world when it is built at its own origin.
  - The hand's `Cell` corner is moved onto a point `position-relative-to-grid` + (*i* × W, *j* × H): the cell under the cursor (the check: every placement of the 4×4, the 3×5 and Basic Block). A drag lays copies cell by cell along one line.
  - The test: the session's 4×4 with offset 1,1 has its cell's left and top edges on tiles ≡ 1 (mod 4).
  - **On the 2-tile grid,** if that corner would put the rails off their grid, it moves one tile further, right or down, in that axis. The check: a 6×4 cell with offset 1,1 and a rail at 1,1 landed with its corner on 2,2 (mod 6, 4), in every direction. Basic Block, whose rails sit on even tiles inside its cell, landed exactly on its offset, 17,69.
- **Turning (R) and flipping (H, V):**
  - The contents and the `Cell` turn together about a tile corner, as `PrintPivot` does now, so they never land on half tiles (a 9×14 cell's centre is at 4.5, 7).
  - The cell's Width and Height swap with a quarter turn by themselves.
  - With rails, the pivot is on even tiles (as `PrintPivot` is), so a turned odd-size cell may have its corner on an odd tile. `Encode` then counts positions from the corner rounded down to even, so rails stay on their grid.
  - The absolute offset doesn't change with a turn. A turned 3×5 with offset 2,1 became a 5×3 cell still on offset 2,1, the contents turned within it (the check, all four directions; the rail case also gets the parity step above).
- **The hand's keys**, as the game's (`controls-snap.png`, `controls-absolute-grid.png`):
  - Ctrl+Up, Down, Left and Right move the absolute grid by a tile. The game shows no message and writes the new offset into the item (the Keys test went from 1,1 to 16,7, not reduced by the size).
  - The designer moves the hand's grid only: the hand is a paste, not the library's item. That is a fourth deliberate difference (§2). The offset is kept reduced by the size.
  - Toggle blueprint snap to grid has no key by default; the designer has none either.
- **Unchanged:** force build, super-forced build, settings paste and foundation work as now. Only where the blueprint lands changes.

## 5. Code

- **Format:**
  - `SetKeys` (new): an edit that sets or removes a blueprint's own top-level keys and undoes only those keys. It is not `ChangeJson`, which copies the whole blueprint (slow on a 4,695-entity platform) and replaces the objects `BlueprintEntity` wraps.
  - `BlueprintSetup` (new):
    - `Icons`, `SetIcons`, `Description`, `SetDescription`;
    - `Grid` (record `GridSettings(int W, int H, bool Absolute, int OffsetX, int OffsetY)?`) and `SetGrid`;
    - every key placed relative to the keys present, by the export order (§1), as `ItemFilters.Set` does; the same calls work on a book's `book` and a planner's `settings`.
  - `MoveAll` (new), for Grid position.
  - `HeldBlueprint`: `Grid`, `Cell`, `Encode(icons)`, which also writes the grid.
- **GameData:**
  - `DefaultIcons.For(blueprint, prototypes)` (§3.3);
  - `Components.For(blueprint, prototypes)` (§3.5).
- **Library:**
  - `ReadIcons` reads past `description`, falls back to a full decode, and reads quality;
  - the tooltip shows the description;
  - book icons and description in `book.json` and in book strings;
  - `LibraryOperations.FollowLabel` (new, move-only) for a label edit; `Rename` kept for F2 on things not open (its case-only bug fixed).
- **App:**
  - `MainWindow.BlueprintSetup.cs`: the panel, the header's pencil, the tree's menu item;
  - the planner windows' Icon and Description;
  - F2 on the open blueprint through `SetKeys`;
  - `SnapPrint` and `PlacePrintAt` by the grid;
  - the grid drawn as a `Scene` overlay.
- **Tests:**
  - icons (with quality, gaps) and description written in the game's order, in both library key orders;
  - default icons on the eight groups and the session's new ones;
  - a label edit renames the file, undo renames it back, a case-only change keeps the file, a taken name stays " (2)", "Foo (2)" relabelled "foo" becomes "foo", an empty label keeps the file, and a book string keeps its file name;
  - default icons are never filled on undo, and follow the contents only while unchanged;
  - the four gridded blueprints round-trip;
  - grid settings written in their places;
  - Grid position moves contents;
  - placement steps, relative and absolute;
  - turning and flipping a 9×14 gridded blueprint keeps whole tiles and the cell around it;
  - typed values refused on the 2-tile grid, and files never refused.

## 6. Order of work

1. **A game session, unattended where it can be** (`tools/blueprint-setup-check`), for §9. Shots only where a script can't read the answer.
2. **Stage A:** Format, GameData and Library with their tests; then the panel, the header, the tree and the planners. The user tests.
3. **Stage B:** settings, the grid drawn, placing. The user tests.
4. **The check, in the game:**
   - blueprints made in the designer (icons set by hand and by default, a description, a relative and an absolute grid), built and read back in the game, the same key for key;
   - the absolute one placed where the designer placed it.
5. **Stage C's spec** (§7), then its build.

## 7. Stage C: parameters (outline)

This outline comes from research (2026-12-25): the game's locale, the dump and the API, the library's 8 parametrised blueprints, FFF #392, the wiki's Blueprint page (read twice; it says nothing on snapping, default icons' rule, rounding or the prompt's Cancel), and real strings decoded from forum posts (forums.factorio.com `p=625340`, `637984`, `638887`, `640886`, `673939`). Stage C's own spec turns it into a design and settles §7.6 with a game session.

### 7.1 What parameters are

A parametrised blueprint replaces chosen values (items, fluids, recipes, numbers) by placeholders. When it is placed, the game asks for the values ("Parametrised build") and builds with them. One blueprint can then make any recipe, filter any item, request any amount.

- The placeholders are prototypes: `parameter-0` … `parameter-9` as an item, recipe, fluid, asteroid chunk and simple entity, all flagged `parameter`, in the subgroup `parameters` (dump). That makes ten at most, and no virtual-signal parameters. (`signal-item-parameter` and the like are train-interrupt wildcards, a different thing.)
- In a blueprint, a placeholder stands wherever the value stood: a recipe, a splitter's `filter`, an inserter's or a request's `name` (library).
- Pickers hide them unless the game's setting `show-parameters-in-selection-lists` is on. The game shows "Recipe is parameter" on a machine built with one left unfilled.

### 7.2 The string

`blueprint.parameters` is a list of rows in the window's order, which the user can drag (Basic Crusher Right stores parameter-2, -1, -0). Key order varies between strings, so the reader must not depend on it.

- **An id row:**
  - `{"type":"id","name":"Filter","id":"parameter-0","quality-condition":{"quality":"normal","comparator":"="}}`;
  - unticked but named: `{"type":"id","name":"Output","id":"electronic-circuit","parameter":false}`;
  - depending on another row: `"ingredient-of":"parameter-0"`. *`product-of` is presumed and its fluid variants unknown.*
  - `name` and `quality-condition` are optional.
  - There is no index key: the ingredient a dependent row takes follows the rows' order (the first `ingredient-of` #0 takes ingredient 1, the next ingredient 2).
- **A number row** (`number` is a string):
  - `{"type":"number","number":"200","name":"Max Amount","variable":"X"}`;
  - unticked: `"not-parametrised":true` (seen in forum strings; an unticked id row writes `"parameter":false` instead, as the library shows);
  - computed: `{"type":"number","number":"160","formula":"L * W","dependent":true}`.
- **Values with no name and no tick are not written.**

### 7.3 The window: "Blueprint parametrisation"

The same window is also a **global replace** (FFF #392). Changing a row's Value without ticking Parameter changes every place that value is used, in one step: every iron plate becomes copper plate, every 100 becomes 50.

The window is shown in `parametrise-named.png`.

- One row per distinct value, as FFF #392 puts it, "practically every setting and number". The wiki names some: recipes, signals, values and constants in combinators, their descriptions, and rich-text tags in train stop names. Hovering a value shows where it was found (`[collector-context]`: Filter, Recipe, Request, in circuit condition, Schedule entry, Train stop limit, …).
  - Numbers are grouped by value, so two places holding 100 are one row.
  - One id at several qualities is one row, its quality fixed (the game's staff: as intended).
- **An id row:** Name, Value (the icon, purple and numbered once ticked), Parameter, and a dropdown:
  - Independent;
  - Ingredient of / Product of, with Item and Fluid variants;
  - `#n`, the row it depends on, which must be above ("Dependencies can only target parameters above them.").
- **A number row:** Name, Value, Parameter, Variable ("Optional, when specified, this variable can be used in formulas below."), and Formula ("Can contain math expression with all the variables specified above.").
- **Formulas** follow the API's `MathExpression`: numbers, `+ - * / ^`, brackets, `abs log2 sign max min`.
  - The built-in variables (the tooltip lists them; forum strings confirm the names):
    - `pN_s` stack size;
    - `pN_t` crafting time;
    - `pN_iK` the amount of ingredient K;
    - `pN_r` rocket capacity;
    - plus each named Variable above.
  - *Rounding is unknown.*
- Errors: "Nothing to parametrise", `used-before-available`, `cant-depend-on-itself`, `source-of-dependency-isnt-above`.

### 7.4 The parametrised build

The prompt is shown in `parametrised-build-named.png`.

- When placing, the game asks for each independent parameter, by name or "parameter-N", one slot each. Dependent and formula rows fill themselves.
  - An Ingredient of row takes the recipe's ingredient by position. For an item, the game uses its default recipe as Factoriopedia shows it, never an alternative recipe. With no such ingredient (a plate's ingredient #3, say), the row does nothing.
- **The preview updates live:** the alt-mode icons of the blueprint in hand change as values are chosen (FFF #392's GIF). Confirming builds.
- FFF #392's number example: a blueprint holding 100, 101 and 200, with 101 = `x + 1` and 200 = `x * 2` on the variable `x` of 100. Entering 10 builds 10, 11 and 20.
- **Quality:** ids written at normal quality let the builder pick both the item and its quality. Since 2.0.47, an id held at several qualities keeps each place's quality, and only the base id is replaced.
- The ghosts get the real values. Formulas live only in the blueprint. An id left unchosen keeps `parameter-N` in the ghost.

### 7.5 What the designer does

- **Parametrise:** a button in the blueprint panel opens the window. Used without ticking anything, it is the global replace (§7.3), which is useful on its own in the designer. It edits `parameters` and rewrites the placeholders in the blueprint's buildings, as one undo step.
- **Placing a parametrised blueprint** from the library asks for the values first, with the same slots and pickers, then places with them, the dependents and formulas worked out. *What a copy made on the canvas does with `parameters` waits on §7.6 item 7* (audit gap 3, row 20).
- **The blueprint being edited** shows placeholders as the game draws them: purple numbered icons in alt mode and in the windows.
- **`parameter-N` comes from ticking** a row in the window, which picks the next free number; the game's pickers hide them by default, and so do the designer's (row 19). *Whether the window lets a row's parameter number be picked is to confirm.*

### 7.6 To learn in the game, for stage C's spec

1. The `product-of` key and its fluid variants; whether `ingredient-of` skips fluids.
2. Formula rounding; whether `number` can hold a decimal.
3. Cancel in the build prompt.
4. Whether the prompt shows unnamed number rows.
5. Which fields the values replace, in full. The wiki confirms combinator signals and constants, their descriptions and train stop names; schedules and the blueprint's own description are still open.
6. The rows' order on a fresh parametrisation; whether a row's parameter number can be picked; what ticking does to a virtual signal (there are no virtual-signal parameters).
7. Whether a copy or a paste into a bigger blueprint keeps `parameters`.

## 8. Not here

- Label colour (no game control).
- The blueprint tool's include toggles and reassigning contents (audit gap 10, item 4 of the order).
- Rich text drawn as icons inside the description box (the tooltip draws them).
- The setup window's "Filters: Modules" checkbox, shown for a blueprint with modules (`components-modules.png`): the blueprint tool's include toggles are built in [blueprint-tool.md](blueprint-tool.md) for new blueprints; this checkbox on a blueprint that exists stays out (blueprint-tool §9).

## 9. Still to confirm

Nothing for stages A and B: the check's two parts (§10) settled every point. Stage C's questions are in §7.6.

## 10. The check's results

`tools/blueprint-setup-check`, unattended part, 2026-12-25. The results are in `%APPDATA%\Factorio\script-output\bpd-blueprint-setup-check\results.txt`.

- **Default icons**, ten new groups, game's choice and the second's score against the first, raw collision area:

  | Group | Game's icons | Ratio |
  |---|---|---|
  | G1 1 belt + 1 inserter | belt | 0.14 |
  | G2 4 straight rails + 1 locomotive | rail, locomotive | 0.39 |
  | G3 1 assembler + 4 belts | assembler, belt | 0.44 |
  | G4 1 assembler + 5 belts | assembler, belt | 0.56 |
  | G5 2 assemblers + 9 belts | assembler, belt | 0.50 |
  | G6 2 curved rails A + 2 straight | rail | one item |
  | G7 1 inserter on 200 concrete | inserter | tiles ignored |
  | G8 1 big pole + 3 inserters | big pole | 0.16 |
  | G9 1 big pole + 2 belts | big pole, belt | 0.76 |
  | G10 3 belts + 2 undergrounds | belt, underground | 0.67 |

  With the first session's eight (D5 at 0.26 left out), the boundary lies between 0.26 and 0.39.
- **Icons:** every signal type set by script was kept and exported (item, item with quality, fluid, virtual, entity, recipe, space location, asteroid chunk, quality, `parameter-0`), and gaps keep their index.
- **Labels:** cut to 200 characters; an empty label removes it. **Descriptions:** cut to 500.
- **Key orders:** as in §1.
- **Placing** (`build_blueprint`, which agrees with the earlier hand placement):
  - absolute 4×4, offset 1,1: always on tiles ≡ 1 (mod 4), in the cell under the cursor, in all four directions;
  - relative: centred on the cursor, rounded to tiles;
  - absolute 3×5, offset 2,1, turned: a 5×3 cell on the same offset;
  - rails 6×4, offset 1,1, rail at 1,1: corner on 2,2, one tile on, to keep the rail on its grid;
  - Basic Block: corner exactly on 17,69, also turned.

**Hands part** (`run.ps1 -Hands`, the user, 2026-12-25; shots `setup-grid`, `setup-shift`, `setup-reopen`, `controls-snap`, `controls-absolute-grid`, `components-modules`, `planner-edit`):

- Ticking Snap to grid selects Absolute, offset 5,2 from where the blueprint was made, and moves the contents to the cell's corner.
- A Shift+click moved the contents +4,+8. Grid position reads −4,−8, the same on reopening. The red flag stays at the cell's centre.
- Ctrl+arrows move the absolute grid and are written back into the item, with no message. The snap toggle has no key by default.
- Components lists modules. A blueprint with modules gets a Filters: Modules checkbox.
- A planner's pencil opens "Deconstruction tool edit": Name, Description, Icon, Confirm.
