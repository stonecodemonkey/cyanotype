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
| Make selected | The book's selected blueprint (its `active_index`) becomes this one |
| New book | A new folder with a `book.json`; New folder makes a plain one |
| View JSON | The selected blueprint as indented JSON, read-only |
| Set library folder | Picks the root |

Changes made outside the app (Explorer, another program) show up straight away, through a `FileSystemWatcher`. A file changed outside while the app has unsaved edits to it: the app keeps its own and says so.

### Code

**Started (2026-12-19):** `Blueprint.Library` imports a string into folders and reads them back (`Library.Import`, `Library.Read`, `Library.Slots`), with 7 tests, the user's book among them. Until the tree exists, `Blueprint.App --import FILE --library DIR` saves every string in FILE into DIR and writes FILE-report.txt.


A new `Blueprint.Library` project (no WPF): the folder model, names, reading and writing, book to folder and back. The tree is WPF, in `Blueprint.App`. Recycle Bin through .NET's `Microsoft.VisualBasic.FileIO`, Explorer's sort through `StrCmpLogicalW`: both part of Windows and .NET, no third-party code.

### Tests

- `samples/starships.txt` into a folder and back: identical JSON, its 29 blueprints in the same slots (0 to 7, 9 to 14, 17 to 20, 23 to 32, 36) and its `active_index` kept.
- Slots: a file added from outside takes the first free slot; a missing file empties its slot; a rename keeps it; a move into a full slot swaps.
- Names: forbidden characters, reserved names, clashes, empty labels, very long labels.
- A nested book (a slot holding a folder); a book with a planner; a plain folder copied as a book.
- Auto-save writes nothing for an unedited blueprint.

## 2. Editing (to plan in detail once the library is done)

Palette, place, rotate, mirror, move, delete, undo and redo, with the game's controls (listed in the proposal, under Editing). Each edit is a command on the undo stack and is saved as it is made.
