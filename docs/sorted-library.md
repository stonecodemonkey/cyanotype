# A sorted library, and only books

Draft 3 (2026-12-28; reviewed two rounds, the last clean but for two lines, folded in). **Approved by the user, 2026-12-28, to build once the review was clean.** Built 2026-12-28 and accepted by the user. 21 of the user's books, copied out and imported by the game, came in in the tree's order with the same one active. The user, 2026-12-28: "it's a pain to find what I want when it isn't sorted"; "New Book vs New Folder is just confusing"; "one of the things I don't like in the game is that it doesn't sort"; "if I import an entire book back into the game, I'd want it to be sorted".

**Now:** the top of the tree and plain folders are sorted by name, but a book lists its contents by the game's slot numbers. 17 of the 22 books in the user's library are out of name order. This replaces the slot order chosen in [m2-plan.md](m2-plan.md).

## 1. The tree is always sorted

- **Order:** books and folders first, then blueprints and planners together, each by the name shown, as Explorer sorts: case ignored, numbers by value (mk2 before mk10). There is no setting and no button.
- **Everywhere:** at the top and inside every book and folder. The Mods folder and then the Planners folder stay above the rest, as now.
- **Names compare without `.txt`.** With it, Windows puts "Foo (2)" before "Foo" and "Foo Bar" before "Foo".
- **A book kept as a single `.txt` file** (Explorer can put one there) sorts with the books. Nothing can go inside it, as now: a paste or a drop on it goes into the folder that holds it.
- **A new, renamed, moved or imported item** appears in its sorted place, selected and in view when it is today.
- **The active blueprint** stays bold, and "Set as active blueprint" works as now.
- **Adding an item never changes the active blueprint.** A book's active number can name an empty slot; the first item is shown then. Today the next item added can land in that slot and take over (the user's Aquilo book is in that state). In such a book, unless it is empty, whatever is added takes the slot after the last used one or the active number, whichever is higher: saved, moved, imported, or dropped in from Explorer. Files `book.json` doesn't name count as used; adding an item, or setting the active blueprint, writes the slots they have into `book.json`, so they keep them.

## 2. A book copies out sorted

- **Ctrl+C on a book** (or Copy string) numbers its contents 0, 1, 2, … in the tree's order, with no gaps, books inside it too. Pasted into the game, it is in that order.
- **The active blueprint** stays the same item: `active_index` is its new number. When the old number named an empty slot, it is the item the designer shows for the book.
- **Every way of copying a book out sorts it:** a book kept as a single file, and a book string opened from outside the library and copied with nothing selected, too. These sort by their labels, made into file names as the designer does.
- **View JSON** on a book shows what Copy string gives.
- **Nothing else changes:** each blueprint and planner comes out exactly as it is, and so do the book's own fields. A single blueprint copies out as before.
- **`book.json` keeps its slot numbers**, out of sight. They say which blueprint is active, and copying doesn't rewrite them. No file in the library changes because of this work.
- **The project rule** "round trips are sacred" gets one exception: a book's contents come out in name order, so their `index` and the book's `active_index` may differ.

## 3. Only "New book"

- **"New folder" is removed** from the library's menu. Books go inside books, as in the game.
- **Plain folders keep working**, those there now and those made in Explorer: shown, opened, renamed, deleted, dropped into, and copied out as a book, as now.

**Where a new book goes** (added 2026-12-28, the user: "How can I put one in the root"). New book, New blueprint, New space platform and Paste go into the selected book, or beside the selected blueprint.
- **A right click on the empty space** below the rows selects nothing, so they go at the top level. The open blueprint stays open.
- **The name box's title says where:** "New book in Gleba", "New book at the top level". The same for a blueprint and a platform.
- **Library ▸ New book at the top level** (the window's menu bar) makes one there whatever is selected.

## 4. Empty slots go

- **"Show empty slots" is removed**, with its setting (an old `settings.json` that has it still loads).
- **Dragging** onto a book or folder puts the item in it. Dragging onto a blueprint puts it in that blueprint's book or folder. Within the same book a drag does nothing, since the order is by name; Ctrl+drag still makes a copy. The message names the book, not a slot.
- **Paste, New blueprint, New book** go into the selected book or folder, or the selected blueprint's, as now.

**With an unsaved blueprint or planner in hand** (changes [blueprint-tool.md](blueprint-tool.md) §5, [small-functions.md](small-functions.md) §2 and [library-search.md](library-search.md) §5.2):
- **A left click on a book or folder saves it there** (on the button's release, on the row it went down on), or Enter on a selected one. The click changes neither the selection nor the canvas, and starts no drag.
- **For the top of the library,** one row at the top of the tree, above Mods, says "Save at the top level". It shows only while something unsaved is in hand.
- **The arrow beside a book** still opens and closes it, and so does a right click on the book, as now.
- **A blueprint can't go in the Planners folder:** a click there says so and keeps it in hand. A planner can.
- **A click on a blueprint** opens it, as now, and saves nothing.
- **A single-file book takes nothing in:** a click there says so and keeps what is in hand.
- **It works while searching,** on the books the search shows; the top row always shows. The saved row stays shown until the search text changes, though it isn't selected.
- **The messages** say "click a book in the library to keep it".

## 5. Import from Factorio

Blueprints are matched by content, then name, so a book pasted back in name order raises no false conflicts. Three places still look at slots ([library-import.md](library-import.md)):

- **Two whole books** (a copy elsewhere, one declined before, a single-file book) are equal when they hold the same items, whatever their order. Records declined before stay declined: the old key is still checked, and ticking one forgets both.
- **Several items of one name that all changed** pair up in order, the game's by slot and the library's as the tree shows them. The step that paired them by slot number goes: after a sorted paste it would pair the wrong ones.
- **The review** no longer names a slot, only the book.

What an import writes is unchanged but for the slot rule in §1: it adds, never overwrites or deletes.

## 6. Order of work

1. `Blueprint.Library`: names compared without `.txt`; a book's children in name order; `Library.ReadForGame` for Copy string and View JSON (`Library.Read` stays exact, for copies inside the library and the round-trip tests); the import's keys and pairing. `NewFolder`, `MoveToSlot` and `CopyToSlot` go, with the tests of what they did.
2. The app: the tree, menu, dragging, saving from the hand, messages.
3. Docs: the README's lines on slot order and empty slots, the rule in `CLAUDE.md`, a pointer in each older spec named here.
4. **Checks:** tests for every rule in §1, §2, §4 and §5 that stands outside the window, including that a copied book holds the same contents as before, blueprint for blueprint, for every book in the user's library (read only). One paste of a sorted book into the game, by script. Then the user's test.

## 7. Not here

Sorting by date or kind; arranging slots by hand (the game does that); sorting the game's own library in place; turning a plain folder into a book.
