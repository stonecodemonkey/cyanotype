# Library search: spec

> **Changed 2026-12-28:** [sorted-library.md](sorted-library.md): empty slots, swapping by a drop and New folder are gone; with something unsaved in hand, saving works while searching (§5.2).

**Status: draft 8, 2026-12-24,** with the user's answers to draft 1's questions (§10) and review rounds 1 to 7 folded in; round 7 found no real issues. **Approved by the user (2026-12-24).** Built (steps 1 and 2, `1cdf1be`; 627 tests) and checked by the user (step 3, 2026-12-24): **done**.

## 1. What it is

The user's wish (backlog, 2026-12-24): a search box above the library tree that filters it as you type. Matching rows show with the folders and books that hold them; the rest hide.

The game's blueprint library has the same thing: a magnifier on its title bar opens a search field, and typed text filters the library by name (the magnifier from memory, to be compared with a screenshot of the game's library; the game's `focus-search` control is Ctrl+F by default, per its `config.ini`). The designer's palette and pickers already search the same way (`PaletteSearch`, `PickerGrid.Search`): a magnifier toggle (`PaletteTitleToggle`, glyph `E721`), a TextBox under the title, case-insensitive substring match, "Nothing by that name." when nothing is found, Esc closes the search first. This feature reuses that look and those words, except where §2 says otherwise: the library's Esc first clears the text and only a second Esc closes the box (the palette's closes at once), because a library search is often long and refined.

Today's library (`C:\My\factorio\blueprints`): 255 `.txt` files, 31 folders of which 21 are books, 1.9 MB. The tree is about 300 rows. §6 plans for a hundred times that anyway.

## 2. The box

### 2.1 Where and how it looks

- **Behind a magnifier** (the user, §10 item 1), as in the game's library and the designer's palette: a magnifier toggle (`PaletteTitleToggle` style, glyph `E721`) at the right of the library's title (`LibraryTitle`, which shows the library folder's name; today a lone TextBlock, so it goes into a DockPanel with the toggle). A click on it, or Ctrl+F, opens the box between the title and the tree, full width with the title's 8 px side margins, and focuses it. Clicking the magnifier again closes the box, and closing it clears the filter.
- **Style:** a new `LibrarySearchBox` style in `Theme/Designer.xaml`, based on the theme's TextBox style in `Controls.xaml`, against the palette's brushes:
  - placeholder text "Search the library" in `MutedForegroundBrush`, shown while the box is empty;
  - a clear button (`E711`, the palette's close glyph) at the right, shown only while there is text; a click clears and keeps the focus in the box.
- **Under the box,** while text is typed, one muted line: "12 found" (§4.3), or "Nothing by that name." when nothing matches. Hidden when the box is empty.

### 2.2 Keys

- **Ctrl+F** opens a search box (if closed), focuses it and selects its text. Besides the library, three windows have searches of their own: the palette, the pickers (recipe, signal, item) and the building window (`BuildingSearchBox`). Ctrl+F goes, in this order (§10 item 2):
  1. to the search of the window under the mouse; where windows overlap, the topmost (a picker over a building window wins);
  2. else to the window whose search box has the keyboard focus (it stays there and selects its text);
  3. else to the library's box.
  A window under the mouse that has no search toggle (`BuildingSearchButton` collapsed: the building window without a grid, Fields, a Mods row, a planner) is skipped, and the rules go on; a window whose toggle is there but whose box is closed is not skipped. Opening a search by Ctrl+F sets the toggle's `IsChecked` and then runs that toggle's Click logic (the toggles act in `Click`, not `Checked`): show the box and focus it, and for the palette `ShowPalette()`.
  No Ctrl+F handler exists today, so all of this is new code, also for the palette, pickers and building window. It is handled in `Window_PreviewKeyDown`, before `EditorKey`'s text box guard (`if (Keyboard.FocusedElement is TextBox) return false;`), so it works with the focus in any text box.
- **Typing** filters at once (§6).
- **Esc in the box:** with text, clears it (the filter goes, §5.3); with an empty box, closes the box and moves the focus to the tree, as the palette's search closes on Esc. It is handled in `EditorKey` above its text box guard, where the palette's search Esc is handled today, so Esc in the box never empties the hand.
- **Down or Enter in the box** moves the focus to the tree and selects the first shown match (or keeps the selected row if it is shown). Selecting opens it on the canvas and saves `LastSelected`, as any selection does. The filter stays.
- **Ctrl+F in the tree** goes back to the box, unless the mouse is over another window with a search (rule 1). Keys in the tree (F2, Del, Enter, Ctrl+C, Ctrl+V, arrows) work as today on the shown rows; arrows skip hidden rows (WPF's tree navigates visible items only; checked in step 2).
- The editor's letter keys (E, Q, R, H, V, W/A/S/D) do nothing while the box has the focus: `Window_PreviewKeyDown` already leaves W/A/S/D to a focused TextBox, and `EditorKey`'s text box guard comes before E, Q, R, H, V, Ctrl+Z and the hand's Esc. Nothing to add.

## 3. What is matched

### 3.1 Text

- **The name shown on the row** (`LibraryNode.Name`): a blueprint's, book's or planner's file name without `.txt`, a folder's or book folder's name. Names come from labels (`Library.SafeName`), so this is the label as the tree shows it.
- **Rich text** in a name (`[item=iron-plate]`) is matched as written: "iron-plate" finds it; the icon's shown name ("Iron plate") does not (the user, §10 item 5).
- **Folding:** case and accents are ignored: text is decomposed, its marks dropped and lower-cased (§6), so "eta" finds "Éta". Leading and trailing spaces are trimmed.
- **Words:** the text is split at spaces; a row matches when every word is found in its name or description, in any order ("green max" finds "Max Green Circuits"). One word is the plain substring match the palette uses. The user left the choice to what searches best (§10 item 3): any-order words find what a player half-remembers, and one word behaves exactly like a plain substring.
- **Names are file names.** A row shows its file or folder name, which comes from the label through `SafeName` (characters a file name can't hold become spaces, cut at 120 characters) and `UniquePath` (" (2)"). Rows match by that shown name. Blueprints inside a book string have no file, so they match by their raw label. The difference is small and shown as is.
- **Descriptions** are searched too (the user, §10 item 9). Where they are:
  - a blueprint string: `blueprint.description`; a book string: `blueprint_book.description`; a planner: `deconstruction_planner.settings.description` or `upgrade_planner.settings.description` (the user's `Planners\Upgrade modules.txt` has one there and none at the top);
  - a book folder: `book.json`'s `book.description`, which `LibraryNode.Load` already reads (`ReadBookFile`, for the slots); the node keeps it, and it is not put in the index;
  - files: kept in `LibraryIndex` (§8), which reads only `*.txt`. A row whose name doesn't hold every word, but whose name and description together do, matches; it shows a muted "in description" after its name, and the words found in the name are highlighted.
- **Not matched:** the buildings a blueprint holds (the user, §10 item 4).

### 3.2 Which rows

- **Folders, books, blueprints and planners** on disk, at any depth, the Planners folder included.
- **Blueprints in a book folder** are rows like any other, so they are searched.
- **A book kept as a single `.txt` string** (`ItemKind.Book` on a file) shows as one row in the tree. The blueprints inside it are searched too (the user, §10 item 6): their labels and descriptions are kept in `LibraryIndex` (§8). The book's row matches when its own name does or when a blueprint inside it does; in the second case it shows a muted "holds 3 matches" after its name, and its tooltip lists the matching labels (in book order, nested books as "Book ▸ Blueprint"). That is all the search offers for them: a click on the row shows the book's active blueprint as today, and the matching blueprints inside are not opened from the search. (A book string can be turned into a book folder to reach them.)
- **Empty slots** never match, and hide while a filter is on (the user, §10 item 8). A drop works as today (§5.2).
- **Unreadable files** match by name like the rest.
- **The Mods folder** is hidden while a filter is on, and is not searched (the user, §10 item 7). It comes back, as it was, when the filter clears.

### 3.3 The rule for containers

- A row is **shown** when it matches, when a row under it matches (it is an ancestor), or when a folder or book above it matches.
- So a matching folder or book keeps all its contents: they show, collapsed under it, so the user can open it and browse. It is expanded only if a row under it matches in its own right.
- Every **ancestor of a match is expanded**, so every match is on screen without a click.

## 4. How results show

### 4.1 Rows

Hidden rows collapse (`Visibility.Collapsed` on the `TreeViewItem`, bound to a new `LibraryNode.IsShown`), so the tree is the same tree with rows taken out: no copy of the nodes, and selection, icons, the active blueprint's bold and the empty-slot style stay as they are.

### 4.2 Highlight

In a matching row's name, each matched word's first place in the name is highlighted: `AccentBrush` text, SemiBold (on the active blueprint's bold row the colour alone shows it). Rows shown only as ancestors or as a matching folder's contents are not highlighted. `RowName` becomes a TextBlock whose inlines come from the node's match spans (`LibraryNode.MatchSpans`, a list of start and length; an attached property builds the runs).

### 4.3 Count

"N found" counts rows that match in their own right (not ancestors, not contents of a matching folder); a book string counts once, however many of its blueprints match. "1 found" for one.

### 4.4 Nothing found

The tree is empty (except rows kept shown, §5.2) and the line under the box reads "Nothing by that name.", the palette's words. The canvas keeps what it shows.

## 5. What still works while filtered

### 5.1 Unchanged

Selection and opening a row (the canvas shows it as today), the active blueprint (Set as active blueprint, the bold), Copy string, Paste here, Reveal in File Explorer, View JSON, the planners' left and right clicks, Import (it refreshes the tree like any change, §5.2), auto-save, and the right-click menu. Nothing is written differently: the filter is a view only.

### 5.2 Changes made while filtered

- **A row the user makes or moves** (New blueprint, New book, New folder, New space platform, a new planner, Paste here, a drop, Rename) is selected and shown even if it doesn't match, with its ancestors, until the filter text changes. The designer keeps a small "kept shown" set of paths for this; any edit of the search text empties it. A row never vanishes under the user's hand.
- **A selected row that the filter hides** stays selected (so clearing the filter keeps it, and the canvas keeps showing it), but commands treat a hidden selection as no selection: `SelectedNode` and `SelectedRow` return null for a row with `IsShown` false. The selection itself is kept in the model, not read from the tree: a `_selectedPath` field, set in `LibraryTree_SelectedItemChanged` right after its null check and before its early returns (Mods rows, the row already shown), and by a refresh's restore. A null `NewValue` (a new `ItemsSource` fires one) never clears it. At most one model node is selected: whenever `_selectedPath` changes, the old node's `IsSelected` is cleared (the tree can't do it for a node it never made a container for, and a stale `IsSelected` would select a second row when the filter clears). (The tree's `SelectedItem` can't hold it: a new `ItemsSource` resets it, and a hidden row under collapsed rows never gets a container, so its model `IsSelected` never reaches the tree.) It is used only where the selection must survive: the refresh's restore (§5.2) and the clear-filter restore (§5.3). This covers the keys and the tree's right-click menu alike (the menu belongs to the whole tree, so a right click on blank space, as in the "Nothing by that name." state, opens it on the selection). With the selection hidden:
  - Del, F2 and Enter do nothing; in the menu, Rename, Delete, Set as active blueprint, View JSON, Copy string and Reveal in File Explorer are disabled (`LibraryMenu_Opened`);
  - Ctrl+C copies what the canvas shows, as it does today with nothing selected (`Copy_Executed` falls back to `_file`); for a hidden book folder that is the book's active blueprint, not the book;
  - Ctrl+V, Paste here, New blueprint, New book and New folder go to the library's root (`TargetFolder`'s fallback), and the new row is kept shown (above).
- **Delete** works as today, except that the next row selected is the next shown one (today it is the next sibling; new code in `MainWindow.LibrarySearch.cs`). Deleting a matching folder deletes its hidden contents too, and the confirmation counts them. (It counts empty slots as blueprints today, an existing bug fixed with this work: it counts `!IsDirectory && !IsEmptySlot`; a book string still counts as one blueprint, as it is one file.)
- **Drag and drop:** as today: a drop on a shown book puts the item in the book's first free slot (`LibraryOperations.Move`/`Copy`, `Library.Slots`), even a hidden one; a drop on a blueprint row inside a book goes into that row's slot and swaps (`DropTarget`, `MoveToSlot`).
- **A refresh** (`RefreshLibraryAsync`: the file watcher after an auto-save, Explorer, an import) builds new nodes. Today it gathers the expanded paths from the current nodes; while a filter is on, that would be the filter's expansion, so it uses the set saved when the filter started (§5.3) instead. After its awaits, it applies the filter with the box's text as it is then (the text may have changed meanwhile), and keeps the selection as today, read as `select ?? _selectedPath` (today it reads `SelectedRow?.Path`, which would drop a hidden selection); the restored node gets `IsSelected` in the model even when hidden. Rows expanded or collapsed by hand while filtered stay so across refreshes (§5.3).

### 5.3 Expansion before and after

- **When a filter starts** (the box goes from empty to text), the set of expanded paths is saved, as `RefreshLibraryAsync` saves it today. It is keyed by path: a folder renamed or moved while filtered comes back collapsed.
- **While filtering,** the filter's expansion (§3.3) is applied on each text change and after each refresh. The paths the user expands or collapses by hand are kept in a set, applied after the filter's expansion on each refresh (an auto-save after every edit would otherwise close what the user opened), and emptied when the search text changes.
- **When the filter clears,** every row shows again and the saved expansion comes back, plus the ancestors of the selected row (`_selectedPath`); once those are expanded and every row is shown, its node's `IsSelected` is set false and then true (setting it to true when it already is raises no change), so the tree selects it, then `BringIntoView` after layout (`Dispatcher.BeginInvoke` at Loaded priority: the rows under just-expanded ancestors get their containers only then), so the selection stays in view (`BringIntoView`). The selection is never lost by clearing.
- A refresh while filtering updates the saved set for rows added or removed (a deleted folder drops out of it). A folder made while filtering is not in the saved set, so it comes back collapsed (its new rows stay visible, as the selection's ancestors are expanded).

## 6. Speed

- The filter runs on every keystroke, on the UI thread, over the loaded nodes: names are in memory, nothing is read from disk. 300 rows take well under a millisecond.
- **Folded once:** each name, label and description is folded when the nodes and the index load, not per keystroke: decomposed (FormD), marks dropped, lower-cased (invariant), with a map from each folded character back to its place in the original, for the highlight. A search folds the typed words the same way and looks for them with ordinal `IndexOf`. (`CompareInfo.IndexOf` with `IgnoreNonSpace` folds on every call, through ICU, and is too slow for this.)
- **Target:** under 16 ms per keystroke (one frame) for a library of 30,000 rows; container visibility is one pass from the leaves up.
- If step 1's benchmark at 30,000 rows misses the target, typing is debounced by 100 ms; at today's size, no debounce.
- The tree is not virtualized today. Showing a large filter result may take longer than the match itself; step 2 measures it on a generated library and turns on `VirtualizingStackPanel.IsVirtualizing` for the tree if needed.

## 7. Persistence

The search text is **not remembered** between runs: the app starts with the box closed and the full tree, as the game's library does. Nothing new goes in `settings.json`. `LastSelected` is saved on selection as today, filtered or not.

## 8. Code

- `Blueprint.Library/LibrarySearch.cs`, no WPF:
  - `LibrarySearch.Parse(string text)` → the folded words (empty for blank text);
  - `Match(string name)` → null or the match spans in the original string;
  - `Filter<T>(IEnumerable<T> roots, Func<T, string> name, Func<T, IEnumerable<T>> children, Func<T, bool> searchable)` → for each node, Hidden, Shown (ancestor or contents), or Matched with its spans, whether the description matched, and for a book string the number and labels of its matching blueprints; and the count. Each inner blueprint is matched on its own label and description, and the book on its own name and description: words are never mixed across them.
- `LibraryIndex`, format 2: each file's entry also keeps its own `description`, and for a book string the label and description of every blueprint inside it (with its place in the book). The index is rebuilt once when a format 1 file is found, as it is learned today; entries update on auto-save and refresh as today. `LibrarySearch.Filter` takes the description and the inner labels through two more functions, so it stays free of the index.
- `LibraryIndex` format 2, more: a book string's blueprints are walked depth first, nested books included; each inner entry keeps its label, its description and its place as the chain of slot indexes from the outer book. The first refresh after the format changes waits for the full re-read before the tree shows (fine at 255 files; `RefreshLibraryAsync` already awaits the index on every refresh, and that stays as it is).
- `LibraryNode`: `IsShown`, `MatchSpans`, `MatchNote` ("in description", "holds 3 matches"), `Description` (for book folders), and `ToolTip` (computed today, with no change notification), all raising `PropertyChanged`.
- `MainWindow.LibrarySearch.cs`: the box's events, Ctrl+F and Esc, saving and restoring expansion, the kept-shown set, re-applying after a refresh.
- `MainWindow.xaml`: the magnifier on the Library title, the box and the count line in the library's DockPanel; `IsShown` and the highlight in the tree's styles. `Designer.xaml`: `LibrarySearchBox`.

## 9. Tests

In `tests/Blueprint.Library.Tests`, `LibrarySearchTests`, on a small tree of plain records:
- case and accents fold ("éta" ↔ "Eta"), spaces trimmed, blank text hides nothing; folded positions map back to the original for the spans;
- several words, any order, all needed; spans returned for each, in the original string's positions (a folded character never shifts them);
- a match deep in a book shows its book and folders, expanded; siblings hide;
- a matching folder shows all its contents, unexpanded, not counted;
- empty slots never match and hide; a non-searchable node (the caller's choice) never counts;
- rich text matched as written;
- a description match: shown, noted "in description", name words highlighted;
- a book string matched by an inner blueprint's label or description: noted, counted once;
- `LibraryIndex` format 2 round trip, and a format 1 file rebuilt;
- the count counts own matches only;
- 30,000 generated rows: a benchmark that prints the time, with a loose assertion (under 100 ms) so it never fails on a busy machine; the 16 ms target is read from its output.

The App's part (focus, keys, expansion restore, kept-shown rows) is checked by the user in step 3, from a checks list.

## 10. The user's answers (2026-12-24)

1. The box hides behind a magnifier on the Library title.
2. The user asked what else Ctrl+F could go to: the palette's, the pickers' and the building window's own searches. Drafted: the window under the mouse, then the one whose search has the focus, then the library (§2.2). To confirm.
3. "Whatever makes a good search experience": words in any order (§3.1).
4. No: buildings are not searched.
5. No: rich text is matched as written.
6. Yes: the blueprints inside a book string are searched (§3.2).
7. The Mods folder is hidden while filtering.
8. No: empty slots stay hidden while filtering.
9. Yes: descriptions are searched (`LibraryIndex` format 2).

## 11. Build order

1. **The matcher and the index:** `LibrarySearch`, `LibraryIndex` format 2, and their tests, the timing test included.
2. **The box and the filter:** the box, count line, `IsShown`, highlight, Ctrl+F and Esc, letter keys left to the box, expansion saved and restored, re-applied after a refresh, kept-shown rows; measured on a generated library of 30,000 rows.
3. **The user's check:** a checks list (search, open, rename, drop, delete, auto-save, clear and see the tree as it was), tested by the user. Done (2026-12-24).
Descriptions and book strings (`LibraryIndex` format 2) are part of steps 1 and 2.
