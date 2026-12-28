# Library import: spec

> **Changed 2026-12-28:** [sorted-library.md](sorted-library.md): whole books compare whatever their order, repeated names pair up in order and not by slot (§3.4 step 3), nothing added lands in an empty active slot (§4.1), and the review names no slots.

**Status: built and done** (the user, 2026-12-23: steps 1 to 3 committed `f6f61e8` and `6fad8e8`; the user's imports from the game stand as step 4's check). Draft 6, 2026-12-23. Round 6 found no issues. **Approved by the user, 2026-12-23.** It takes in review rounds 1 (14 issues, 6 major), 2 (9, 5 major), 3 (6, 2 major), 4 (5, 1 major) and 5 (2 minor). Not approved. Build nothing from it until an agent's review finds no issues and the user approves it.

## 1. What it is, and the user's rules

The user's blueprints live in two places: the game's library ("My blueprints") and the designer's library folder (m2-plan). This feature brings the game's library into the designer's: the game makes an export, and the designer merges it in. It goes one way only. A script can't write the game's "My blueprints" (`LuaRecord.valid_for_write` is false there), so a blueprint goes back to the game as it does today, as a string pasted in.

The user's rules (2026-12-23):
1. **An import never deletes and never overwrites** anything in the library. It only adds files, and adds slots to books (§4.4 says exactly how a book's `book.json` is touched).
2. **A blueprint only in the library stays**, whether or not the game has it.
3. **A collision** is a blueprint in both with the same name and different content. Collisions are shown to the user, never decided silently.
4. **Keep mine is the default** for a collision the user doesn't decide.

And one that follows from them: **importing the same export twice adds nothing the second time.** A record the user unticked is remembered as declined (§4.1), so it comes back unticked, not ticked.

## 2. Getting the export

Two ways, both on the library's menu and its right-click menu.

### 2.1 Import from Factorio…

The designer has the game export its own library:

1. **Factorio must be closed.** If it is running, the designer says so and stops; it never closes the game itself.
   **It asks first** (the user, 2026-12-23): it says it will start Factorio with the user's mods, export the library and close the game, that nothing changes before the review, and asks to start. Only OK goes on.
2. **The scenario:** the designer clears its own output folder, `script-output\blueprint-designer-export`, if a previous run left one. It then writes its export scenario, its own code, to `%APPDATA%\Factorio\scenarios\blueprint-designer-export\control.lua`.
   - The scenario carries a run token, a new random value each time. `done.txt` writes the token back, so output left by an earlier run can never be taken for this one.
   - These two folders are the only ones the designer ever deletes, and both are its own.
3. **What the scenario does,** as `tools/library-export` does today:
   - it takes every top-level record of "My blueprints" (`LuaPlayer.blueprints`), in the library's order;
   - it exports each one with the game's own `LuaRecord.export_record()`, so a book's string holds everything in it;
   - it writes one string a line to `library.txt`;
   - it writes a report of what was skipped;
   - it writes `done.txt` last, with the token.
4. **The game starts** from the install the designer already uses, on that scenario, with the user's enabled mods. On a Steam install, `SteamAppId` is set so the game starts directly.
   - A window shows "Factorio is exporting your library…" with a Cancel button.
   - It waits up to 3 minutes for a `done.txt` holding this run's token.
5. **The game closes normally** once the export is written: its main window is closed, as a player would close it. It is stopped only if it hasn't closed 30 seconds later, because a forced stop makes the next launch rebuild its sprite cache.
6. **The scenario is removed** from the user's `scenarios` folder, and the review (§4) opens on `library.txt`.

Cancel, a timeout, or the game closing before `done.txt` all end without importing anything. The message says what happened, with the report when there is one.

A timeout's message names the likely cause: the game stopped at a dialog before the scenario ran, for example a mod that failed to load or an update prompt. It asks the user to start Factorio once by hand, clear the dialog, close it, and try again.

### 2.2 Import from a file…

A text file of blueprint strings, one a line, chosen by the user: a `library.txt` from an earlier export, or strings the user gathered. Blank lines are skipped. A line that doesn't decode is reported in the review and skipped.

## 3. Matching

### 3.1 Before matching

- **The library is read as saved.** The designer's auto-save is flushed first, so the blueprint being edited is compared as the user left it.
- **The library holds still:** the review window is modal. While it is open, nothing else in the designer can be used, so nothing writes to the library.
- **Library files that don't read** (a `.txt` that doesn't decode, a `book.json` that doesn't parse) are listed under Skipped as "library file unreadable". They are never written.
- **Books that can't take additions** are found here, before matching, not at write time:
  - a book whose `book.json` doesn't parse;
  - a book whose `book.json` names a slot file that is missing.

  Such a book is listed under Skipped, with how to unblock it: restore the file, or remove that slot's line from `book.json`. No row offers anything into it.
- **A book with a missing slot file still takes part in matching,** by its label. The export book paired with it, with everything inside it, goes under Skipped ("library book can't take additions"), so nothing is written beside it.
- **An unreadable book's name:** a `book.json` that doesn't parse gives no label, so here the folder's name stands in. An export book whose name, through `SafeName`, is the folder name of an unreadable book in the same place goes under Skipped ("library book unreadable"), not New. Otherwise it would be written whole beside it as a duplicate.

### 3.2 Names and kinds

- **A blueprint's or planner's name** is its `label` as stored in the file, not its file name. Without a label it is "Unnamed blueprint" (or "Unnamed planner").
- **No label is its own name,** apart from any label: a record without a label never matches one labelled "Unnamed blueprint". "Unnamed blueprint" is only how the review shows it.
- **A book's name** is its `label`, and "Unnamed book" without one, by the same rule. **A plain folder** (one without `book.json`) has only a file name, so it matches a book whose label becomes that name through the library's file-name rule (`SafeName`: "A/B" becomes "A B").
- **Names compare exactly, case included.** "Power" and "power" are two names. In a folder they still get two files, "Power.txt" and "power (2).txt", because Windows file names ignore case.
- **Kinds must match exactly:**
  - a blueprint matches a blueprint;
  - a book matches a book or a plain folder;
  - a deconstruction planner matches a deconstruction planner, and an upgrade planner an upgrade planner.

  An export book "X" and a library blueprint "X.txt" don't match. The book is new, as the folder "X", and the two don't clash on disk.

### 3.3 The same, or different

Two blueprints are **the same** when their content is equal once normalised:
- **`version`** is ignored, everywhere: a game update re-exports every blueprint with a new version and no real change.
- **A book's `active_index`** is ignored: the game changes it when the user only looks at a book.
- **Key order** is ignored, and numbers compare by value (`1` and `1.0`).
- **Entities** compare as a multiset, each one keyed by its name, position and `direction`, with `entity_number` left out.
  - The game may number and order them differently after a blueprint is pasted into it and exported again.
  - Direction is part of the key because two rails of one name can share a position (a crossing).
  - A multiset, because a blueprint can hold true duplicates.
- **Everything that refers to entities by number** is compared through those keys instead:
  - `wires`: each `[e1, c1, e2, c2]` is an unordered pair of ends;
  - `schedules[].locomotives`;
  - `stock_connections` (`stock`, `front`, `back`);
  - in old 1.x strings, `connections` and `neighbours`.
- **Tiles** compare as a multiset, keyed by position and name.

Anything else that differs makes them **different**: entities' fields, wires, tiles, label, description, icons, snapping, schedules, parameters. A strict comparison of the JSON comes first, as a fast path; the normalised one runs only when it fails.

A book's own fields (label, description, icons) are compared apart from its contents.

**Two whole books** (for the equal-copy search in §3.4 step 5, and for declined records) are equal when their own fields and their contents are. Their contents compare by slot number when both are books with `book.json`, and in order, ignoring slot numbers, when either is a plain folder. Empty slots are ignored.

 A plain folder has no fields of its own (`Library.Read` makes them up), so for a plain folder they aren't compared.

### 3.4 Where, and in what order

Matching starts at the top of the library folder and the export's top-level records, and goes down through books, which can hold books.

Within one place (the top level, a book or a plain folder), **every match is one-to-one:** a library item, once matched, is out of the running. Steps run in order, each on what the earlier ones left:
1. **Content first.** An export record equal (§3.3) to a library item of its kind and name in that place is **up to date**. Equal pairs are taken in slot order in a book and in order elsewhere. This covers:
   - the user's own copy;
   - a "(game)" copy an earlier Keep both made (§4.2);
   - a copy an earlier import put at another slot.

   This is what makes a second import add nothing.
2. **Then by name,** among what's left: a name that occurs once on each side matches.
   - For blueprints and planners, a difference makes it a collision.
   - Books are only paired by steps 2 to 4. A pair whose own fields differ gets the book's own row (§4.2), and its contents always go through these steps again.
3. **Then by slot,** in a book: a record matches the item at the same slot number when that item has the same kind and name.
4. **Then by order,** anywhere: what is still left with the same kind and name pairs up in order, first with first (slot order in a book, Explorer's order in a folder, the game's in the export).
5. **Whatever is still unmatched** is **new**. If an equal item of its kind is anywhere else in the library, say a blueprint the user moved into a folder:
   - its row says "an equal copy is at …";
   - its tick is off.

   The user decides whether the library gets it here too, and the same goes at the top level and in books. A second import adds nothing either way. The search uses an index of every library item's normalised content, built once per review.

A matched book is matched again inside, by the same steps. A new book inside a matched book is added whole, as a subfolder at a slot (§4.1).

## 4. The review window

Nothing is written before the user confirms. The window opens with the export read and matched, and lists:

| Section | What it holds | Shown as |
|---|---|---|
| **New** | In the export only | A row each, with its place (book and slot), ticked |
| **Collisions** | Same name, different content | A row each, with a choice (§4.2) |
| **Up to date** | The same in both, in the same place | A count |
| **In the library only** | Not in the export | A count, with a list that opens on a click. Kept, always |
| **Skipped** | Records the game didn't export (the report's previews and errors), export lines that didn't decode, library files that don't read | A row each, with the reason |

### 4.1 New

Unticking a row leaves that record out.

**Declined records are remembered:** the normalised content (§3.3) of each record left unticked is kept in `%APPDATA%\Cyanotype\import-declined.json`. On a later import such a record is shown unticked, marked "declined before", so a plain click on Import doesn't add it. Ticking it adds it and forgets the decline.

A new record in a book goes:
- **at its game slot,** when that slot is free in the library's book: the game puts it there, so the book follows the game;
- **otherwise after the book's last used slot.**

**The order, per book:**
1. every ticked new record whose game slot is free in the book as read goes there, and those slots are reserved;
2. then the other new records, then the Keep both copies, in the export's order, each after the highest slot used or reserved so far.

So no two records ever claim one slot.

No other gap is filled: gaps are the user's layout, as in the game. Which slots are used is read the way the library reads a book (`Library.Slots`): it counts files in the folder that `book.json` doesn't name, at the slots the library gives them. So a new slot never moves one of the user's files.

A new book is added whole, as a new folder, and as a subfolder at a slot when it sits in a matched book.

**A matched plain folder** gets new files and new book folders, and no `book.json` of its own. No slots are worked out: it stays a plain folder, in Explorer's order, and what is added takes its place by name. A new book inside it is written whole, with its own `book.json`, as at the top level.

### 4.2 Collisions

Each row shows:
- **the name and place;**
- **what differs,** in a line, from the normalised comparison (§3.3):
  - entities added, removed and changed (matched by name and position);
  - wires added and removed;
  - tiles added and removed;
  - other fields, by name (label, description, icons, …);
- **the choice:**
  - **Keep mine (the default):** nothing is written;
  - **Keep both:** the game's version is saved beside the user's. Its **file name** is "*Name* (game)", with the library's usual numbering if that is taken. Its **label is unchanged**: the content is the game's exactly, so it pastes back into the game as it came. In a book it goes after the last used slot.

There is no "take the game's": it would overwrite. Keep both, then deleting the old copy by hand (which goes to the Recycle Bin), does the same with the delete in the user's hands.

- **Keep both for all** and **Keep mine for all** set every row at once.
- **A book's own fields:** Keep both isn't offered, because it would copy the whole book. The row says the library's book is kept.
- **A picture of each side:** selecting a row draws its two versions side by side (the user's, the game's). As built: the library has no preview, so the pictures sit below the list, each half the window's width and 320 px tall. Both are framed on the two versions together, at one scale, so a moved building shows as moved; scrolling or dragging one moves both. The first collision is selected when the review opens. A book's own row has no picture.

### 4.3 Confirm

- **Import** writes the ticked new records, then the Keep both copies.
- Then it reloads the library's tree from disk, and the tree takes edits again.
- The status line says what was done: "Imported 14 new blueprints, 2 kept both; 380 up to date; 6 collisions kept as yours."
- **Cancel** writes nothing.

### 4.4 Writing

- **New files** are written the way `Library.Import` writes them, with one change. `Library.Import` writes through `WriteAllTextSafely`, which moves into place with overwrite. The import uses a variant that moves without overwriting (`File.Move(temp, path, overwrite: false)`): if the name has appeared since it was chosen, it takes the next free name (`UniquePath`) and tries again. `WriteAllTextSafely` stays only for rewriting an existing `book.json` (below).
- **New folders** (a new book) are made the same way: if the chosen name exists when the folder is made, the next free name is taken. A new book's own `book.json` is written with the non-overwriting move too.
- **A book is written as one unit:**
  1. its `book.json` is checked first (below);
  2. if it fails, nothing is written into that book's folder, neither files nor subfolders nor Keep both copies, and the book is reported;
     a matched book inside it that already exists has its own `book.json` and its own check, and still takes its additions when that passes;
  3. otherwise its new files are written, then its `book.json`.

  A crash between the two leaves files that `book.json` doesn't name yet. The library shows them at its first free slots, taken in Explorer's order, so they can change the slots of other files `book.json` doesn't name. Nothing is deleted or overwritten. A later import counts them as up to date, and the user can drag them to the slots they want.
- **`book.json`** is the one user file an import changes. When it gets a new slot:
  1. it is read again just before writing; if it changed since the review opened, that book is skipped and reported;
  2. only new keys are added under `slots`; every other field, value and key order stays as it was;
  3. it is written with the indented layout the library uses, through `WriteAllTextSafely`. A hand-edited file may change its layout, but not its content;
  4. a book that can't take additions was already found before matching (§3.1), so nothing reaches this step for it.
- **Nothing is renamed, moved or deleted** in the library.

## 5. What it is not

- **Not a sync.** A blueprint deleted or renamed in the game isn't deleted or renamed in the library. A rename shows up as new, unless an equal copy exists (§3.4, step 5), and the old one stays.
- **Not undoable through Ctrl+Z:** the library's files aren't part of the edit history. It only adds, so nothing is lost; what it added can be deleted from the tree.
- **Not a writer into the game:** the game's library is read-only to scripts.

## 6. With mod support

Mod support learns from the whole library ([mod-support.md](mod-support.md) §5). An import adds the game's blueprints to the library, so it adds to what is learned, with nothing more to do. "(game)" copies are learned like any other blueprint.

## 7. Build order

1. **The merge, from a file:**
   - Import from a file…;
   - reading and matching (§3);
   - the review window with its sections and choices, without the pictures (§4);
   - writing (§4.4).

   Tests:
   - matching by content, name, slot and order;
   - nested books and unnamed books;
   - plain folders matched by their `SafeName`d name;
   - kinds that don't match (book against blueprint, the two kinds of planner);
   - the normalised comparison: renumbered entities, reordered wires, `version`, `active_index`;
   - new slots go at their game slot when free, otherwise after the last used one, and never move a file the library places by itself;
   - rail crossings and duplicate entities compare correctly;
   - one-to-one matching: two equal records against one library item add one;
   - two new records whose slots would clash (one at its game slot, one after the last used) get two slots;
   - a declined record comes back unticked;
   - the non-overwriting move takes the next name when the first appears in the meantime;
   - a book whose `book.json` fails gets nothing written into its folder;
   - a book with a missing slot file, or an unreadable `book.json`, is listed as Skipped before the review, with no rows into it and no duplicate beside it;
   - a matched plain folder gets files and no `book.json`;
   - a new book's folder takes the next name when the first appears in the meantime;
   - "(game)" file names with the label unchanged;
   - `book.json` with extra fields comes back, parsed, identical but for its new slot keys;
   - library files that don't read are skipped;
   - **importing twice:** the second import adds nothing, after Keep both too;
   - nothing deleted, renamed or overwritten in any case.
2. **The pictures** in the review.
3. **Import from Factorio…:**
   - the scenario with its run token;
   - clearing the designer's own folders;
   - the launch and the wait;
   - the normal close and the cleanup (§2.1).
4. **The check:** the user's whole game library imported into their current library folder:
   - most of it up to date;
   - nothing in the library changed except what was added;
   - a blueprint edited in the game shows as a collision, and Keep both adds it;
   - a second import adds nothing.

## 8. To confirm

1. **The previews:** what a "preview" record is (`LuaRecord.is_preview`), whether the user's library has any, and whether a wait or an action in the scenario loads them. Check with one export run. Check too whether a book's `export_record` leaves out, or fails on, a preview record inside it: the scenario checks `is_preview` only on top-level records.
2. ~~**The first import's size:** how many of the user's collisions are real differences once normalised (§3.3). A first run tells whether more needs ignoring, such as fields the game adds on export that the library's copies lack.~~ **Answered** (the user, 2026-12-23, after imports from the game): no collision showed a blueprint the user hadn't changed, and none read "entities N added, N removed" with equal counts. The game can place a blueprint at other coordinates (the review's pictures centre each on its own for that), but it didn't make false collisions here. §3.3 stays as it is.
3. **Game blueprints:** whether to offer the save's "Game blueprints" shelf too. It is per save, not per user, so probably not.
