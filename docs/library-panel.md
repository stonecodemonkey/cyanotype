# Hide the library, close the blueprint

Draft 3 (2026-12-26; reviewed three rounds, the last clean but for three precisions, folded in). **Approved by the user, 2026-12-26.** Built (`MainWindow.LibraryPanel.cs`) and tested by the user, 2026-12-26: **done**. Two backlog wishes for this release (the user, 2026-12-25 and 2026-12-26): hide the library panel so the canvas gets the whole width, and close the open blueprint, leaving the canvas empty with nothing selected in the library. Neither exists in the game (its library is a window over the map, and there is no "open blueprint"), so they follow the designer's own layout.

## 1. Hide the library

**Now:** the library is the window's left column, 280 px wide at every start (`MinWidth` 120; the user can drag the splitter, but the width isn't kept), with the 5 px splitter beside it. The canvas takes the rest.

**The rule:**
- **Hide it** with a button on the library's title row, left of the search magnifier: "«" (Segoe MDL2 `\uE76B`, chevron left, `PaletteTitleButton`), tooltip "Hide the library (Ctrl+L)". Or **View ▸ Library** (checkable, ticked while shown, `InputGestureText` Ctrl+L; the tick set in the View menu's `SubmenuOpened` handler, beside the theme's), or **Ctrl+L**.
- **Hidden:** column 0's `MinWidth` goes to 0 and its width to the strip's 28 px; the splitter collapses and column 1 goes to 0. In column 0 a strip down the window's left edge (below the menu bar, above the status bar) replaces the library's content: background `{DynamicResource NormalBrush}` (the status bar's, so it follows a theme switch), one button at its top, "»" (`\uE76C`), tooltip "Show the library (Ctrl+L)". A click anywhere on the strip shows the library too. The canvas and the blueprint header take the rest. The focus moves to the canvas, so a search box or the tree can't keep it (W/A/S/D panning needs it off a TextBox).
- **Shown again** by the strip, View ▸ Library or Ctrl+L, at the width it had, `MinWidth` 120 again, with its selection, expanded rows, scroll position and search as they were: only its visibility changes, nothing is rebuilt.
- **The buildings stay still on screen:** the canvas's left edge moves, so its view is moved by the same amount, in X only: `SetView(Origin − Δx / Scale, Scale)`, Δx the change in the canvas's left edge in pixels (positive when the library is hidden), measured as the canvas's screen position after `UpdateLayout()` less its position before. The canvas grows or shrinks on its left. Fit fits the new width.
- **Panels floating over the canvas move with it:** the building window, setup panel, Parametrise, picker and palette are centred over the canvas and move by half the change; the parametrised build's prompt, left-aligned, by all of it. Accepted: they stay where they belong, over the canvas.
- **It opens by itself** when the library is needed to finish what the user is doing:
  - an unsaved blueprint or planner comes into hand (the blueprint tool's Create, a pasted planner): from `SyncUnsavedHand`, when what it tracks becomes 1 or 2; the caller's own message (it already says to click an empty slot in the library) is kept, nothing added;
  - **Ctrl+F** when it falls through to the library search (not when the palette's, a picker's or a building's search takes it);
  - a paste into the library (the window's Paste command, Ctrl+V with the mouse off the canvas): shown, so the user sees where it went;
  - the two messages that send the user to the library with nothing open ("Open a blueprint first, or make one (right-click the library, New blueprint)…", `PasteIntoHand` and the editor's own in `MainWindow.Editing.cs`) show it too; the other "Open a blueprint first" messages don't point to the library and don't.
- **Remembered** in `settings.json`: `ShowLibrary` (initialised `= true`, so a settings file without it, and a new user, see the library) and `LibraryWidth` (the width last dragged to, written on the splitter's `DragCompleted`; 280 at first; clamped at start between 120 and half the window's width).
- **Keys while hidden:** the library's own keys (Enter, Delete, F2, Ctrl+C over the tree) have nothing focused to act on; Ctrl+C, Ctrl+X and Ctrl+V over the canvas work as now.

## 2. Close the blueprint

**Now:** a blueprint stays open until another is selected in the library. The canvas is empty only at the start, before anything is selected, or with no library.

**The rule:**
- **Close it** with a "×" button at the right end of the blueprint header (`\uE711`, `PaletteTitleButton`, docked right before `SurfaceBox` in the XAML so it sits at the far right), tooltip "Close the blueprint (Ctrl+W)"; or **Library ▸ Close blueprint** (`InputGestureText` Ctrl+W; greyed with nothing open, set by a new `SubmenuOpened` handler on the top Library menu, `LibraryTopMenu_Opened`: `LibraryMenu_Opened` is the tree's context menu's); or **Ctrl+W**.
- **What it does, in order** (`CloseBlueprint()`):
  1. Typing is committed and pending edits saved: `CommitSetupText`, `CommitPendingField`, `_history?.EndGroup()`, `FlushSave`.
  2. What belongs to the blueprint closes, and nothing else: the setup panel when it is the blueprint's (`SetupKind.Blueprint`; a book's or planner's setup edits a library item and stays), "Set up new blueprint" (`CloseDraft`), Parametrise (`CloseParametrise`), (which closes a "Set up new blueprint" setup itself), and the building window with its pickers (`CloseSettings`) when it shows one of the blueprint's buildings, tested before the call as `SettingsOpen && _settingsOf is not null`: `CloseSettings` clears a library planner's window and a mod's Fields view without condition, so they stay only if it isn't called. Closing the blueprint's setup closes every open picker (`CloseSetup` calls `CloseAllPickers`), a library planner's picker included: accepted, it holds nothing. The parametrised build's prompt belongs to the hand and stays, as the hand does.
  3. State that points into the blueprint is reset: a rail plan (`StopRailPlan`: `_railFrom`, `_railHeading`), a wire being laid (`_wireFrom`), a box being dragged (`_selectBox`); the copy and cut tools and the blueprint tool are put away (`SetTool(Tool.None)` when one of them is the tool).
  4. The blueprint's fields are cleared: `_file`, `_blueprint` (so game data arriving later can't draw it again), `_shownPath`, `_shownNode` (so a click on the same row opens it again), `_editFile`, `_editPath`, `_history` (undo and redo gone), `_surface` null (`UseSurface` sets it when a blueprint opens); `_showToken` is bumped, so a load still in flight is dropped. `UpdateUndoButtons()` (the toolbar's Undo and Redo and the shortcut bar grey) and `CommandManager.InvalidateRequerySuggested()` (Copy's `HasBlueprint`).
  5. The canvas is emptied: `Canvas.Scene` null, `Canvas.GridCell` and `Canvas.Problems` cleared, the hand's ghost and cursor boxes cleared. The blueprint header is hidden; the status bar's first field says "No blueprint", its tooltip cleared; the message says "Closed <name>."
  6. Nothing is selected in the library: the tree's selection cleared by `_selectedModel.IsSelected = false` (`TreeView.SelectedItem` is read-only; its expanded rows and scroll kept), then `_selectedPath` and `_selectedModel` cleared (so a refresh doesn't select it again), `LastSelected` in `settings.json` cleared, so the next start opens nothing.
- **The hand is kept** otherwise, as the game's cursor keeps what it holds: a building or tile, a copy of buildings, an unsaved blueprint or planner (still saved by a click on a slot), a planner, a module. What needs a blueprint says so when used (the messages that exist), and works again once one is opened.
- **Opening again:** a click on any blueprint or book in the library opens it, as now, the one just closed included.
- **A blueprint not in the library** (opened from a string, the clipboard or a file on the command line) closes the same way. Its edits were never saved (the status bar said so at each edit); closing doesn't ask: the string it came from is unchanged.
- **Deleting in the library:** a delete selects a neighbour, which opens if it is a blueprint or book, as now. When the deleted path is `_shownPath` or a folder holding it, the open blueprint is closed as above right after the delete, before the refresh; the neighbour then opens if it is a blueprint or book, so a neighbour that opens nothing (a folder, a planner, an empty book or slot, a file that won't read) leaves the canvas empty (now it keeps showing a blueprint whose file is gone). (As built: the refresh doesn't wait for the neighbour to load, so closing first avoids a race; the outcome is the rule's.)
- **Copy with nothing open:** Ctrl+C over the library copies the selected item as now; with nothing selected and nothing open it does nothing.

## 3. Keys

Ctrl+L and Ctrl+W are taken in `Window_PreviewKeyDown` beside `SearchKey` (Ctrl+F), before `EditorKey`, so they work while Parametrise or "Set up new blueprint" is open and while typing in a box (WPF's TextBox binds neither). Neither clashes: W/A/S/D panning refuses Ctrl (`StartPan`), and nothing else uses them. Ctrl+W closes the blueprint even with a panel open (step 2 closes the panels, committing their typing first).

## 4. Code and order of work

1. **Hide the library:** `ShowLibrary` and `LibraryWidth` in `Settings`; `SetLibraryShown(bool shown)` (the column's width and `MinWidth`, the splitter and column 1, the strip, the view kept still, the focus, the setting saved); the title row's button, the strip, View ▸ Library, Ctrl+L; the automatic show from `SyncUnsavedHand`, Ctrl+F's library path, the library paste and the "Open a blueprint first" messages; the splitter's `DragCompleted`.
2. **Close the blueprint:** `CloseBlueprint()` (§2's steps), the header's ×, Library ▸ Close blueprint with its `SubmenuOpened`, Ctrl+W; the delete's case.
3. **The check:** dev screenshots (`--screenshot`) with the library hidden and shown (the buildings at the same screen place), and after a close; tests where logic stands outside the window (the width's clamp). Then the user's test.

## 5. Not here

A library shown as a floating window or on the right; closing a book's blueprint while keeping the book selected (a close clears the selection); asking before closing (nothing is lost: edits are saved as they are made).
