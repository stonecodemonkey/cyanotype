# Backlog

Wishes noted along the way, not yet scheduled. Each gets a spec before it is built.

- **Library search** (the user, 2026-12-24): a search box above the library tree that filters it as you type. Matching rows show with the folders and books that hold them; the rest hide. Spec: [library-search.md](library-search.md), approved 2026-12-24.
- **Lay out only what an edit touched** (m5-plan D8 step 5b, 2026-12-24): every edit lays the whole scene out again, 25 ms on a 4,695-entity platform (`--time-edits` measures it). Keep the last scene's items and lay out again only the edited buildings and their neighbours (belts' bends, pipes', walls' and heat pipes' joins, rail ends and signal spots, poles' facings, wires), checked against a full layout in tests.
- **Collapse Library** (the user, 2026-12-25): hide the library panel so the canvas gets the full width, and bring it back.
