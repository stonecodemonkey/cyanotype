# Backlog

Wishes noted along the way, not yet scheduled. Each gets a spec before it is built.

- **Library search** (the user, 2026-12-24): a search box above the library tree that filters it as you type. Matching rows show with the folders and books that hold them; the rest hide. Spec: [library-search.md](library-search.md), approved 2026-12-24.
- **Lay out only what an edit touched** (m5-plan D8 step 5b, 2026-12-24): every edit lays the whole scene out again, 25 ms on a 4,695-entity platform (`--time-edits` measures it). Keep the last scene's items and lay out again only the edited buildings and their neighbours (belts' bends, pipes', walls' and heat pipes' joins, rail ends and signal spots, poles' facings, wires), checked against a full layout in tests.
- **Collapse Library** (the user, 2026-12-25): hide the library panel so the canvas gets the full width, and bring it back.
- **Companion mod: what the user's world knows** (the user, 2026-12-25; to be moved into the mod workspace, `C:\My\factorio\mods`): a small mod the user enables in their own save. A command or a key writes what the save knows to `script-output`, and the designer reads it as it reads `learned.json`, under a thin rule after the blueprint's and the library's names. The game's prototype dump holds none of this, a save file can't be read (binary, undocumented), and a `/c` command would turn off the save's achievements. What it could write, all readable through the runtime API:
  - **Trains:** every train stop's name (and limit), the train groups, and the force's interrupts with their conditions and targets (Add station, Change train group, Add interrupt; m5-schedules §5.1, §7.1, §8).
  - **Logistic groups:** the force's named logistic sections and their contents (Change logistic group, m4-design step 3).
  - **Research:** which recipes, buildings and quality levels are unlocked, so the palette and the recipe picker could mark what the save can't build yet.
  - **Space:** planets and space locations discovered, for a hub's Add station (m5-schedules §10 now offers every place), and the platforms' names.
  - Open questions for its spec: how the designer finds the right save's file when there are several, and how stale data shows.
- **Close the blueprint** (the user, 2026-12-25): close the blueprint open in the designer, leaving the canvas empty, with nothing selected in the library.
