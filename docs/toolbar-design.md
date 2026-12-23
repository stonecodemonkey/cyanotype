# Toolbar design

The designer's toolbar is rebuilt to look and work like the game's shortcut bar. Today's toolbar was made for the early milestones: a row of text buttons along the top, some for the blueprint being edited and some for the library and the app. This page specifies its replacement. Build it only once it is reviewed and approved.

Sources:
- the user's screenshot of the game's shortcut bar, `toolbar.png`;
- the deconstruction and upgrade planners' windows, `deconstruction-planner.png` and `upgrade-planner.png`;
- the game's `shortcut` prototypes in the dump: the name, `order`, `action`, `style` and icons of each button.

All three screenshots are in `C:\My\factorio\game-reference\toolbar`, never in the repo. Raised by the user, 2026-12-23.

## 1. The game's shortcut bar

- **Where:** at the bottom right of the screen, beside the quickbar.
- **Layout:** two rows of square buttons, filled column by column in the prototypes' `order`. The game's groups are:
  1. alt mode;
  2. blueprints: undo, redo, copy, cut, paste, import string, blueprint, book, deconstruction planner, upgrade planner;
  3. toggles: personal roboport, exoskeleton;
  4. wires: copper, green, red;
  5. remotes: spidertron, discharge defense, artillery;
  6. tall-entity visibility;
  7. mods' buttons (in `toolbar.png`, the user's Factory Stats and Railnet Health).
- **Looks:**
  - A plain button is grey.
  - The blueprint and book buttons are blue (`style: blue`), the deconstruction planner red, the upgrade planner green.
  - A switch that is on is lit orange: alt mode and the roboport in `toolbar.png`.
  - A button that can't act now is drawn faint: redo, with nothing to redo.
- **Icons:** each prototype has an `icon` (56 px) and a `small_icon` (24 px), from `__base__/graphics/icons/shortcut-toolbar/`.

## 2. The designer's toolbar

**Where and how it looks:**
- The game's bar, drawn as the game draws it, at the bottom right of the canvas: two rows of square buttons, over the canvas.
- Each button carries the game's own icon, read from the user's install at run time, as the sprites are; nothing is shipped.
- The look follows the game: grey buttons, the planners in their colours, switches lit orange while on, faint while they can't act.
- **Tooltips** carry the game's name and the key, as the game's do ("Undo (Ctrl+Z)").

**The buttons, in the game's order, the user's list (2026-12-23):**

| Button | What it does in the designer | Key | Today |
|---|---|---|---|
| Alt mode | Shows each building's settings on the canvas, lit while on | Alt | the Alt mode button |
| Undo | Undoes the last change to the blueprint; faint with nothing to undo | Ctrl+Z | the Undo button |
| Redo | Redoes it; faint with nothing to redo | Ctrl+Y | the Redo button |
| Copy | Puts the copy tool in hand: drag a box, and what's in it goes in the hand as a blueprint | Ctrl+C | key only (M2 step 6) |
| Cut | The same as copy; what's in the box is also removed, as one step of undo | Ctrl+X | key only |
| Paste | Puts the last copy or cut back in the hand | Ctrl+V | key only |
| Import string | Opens the game's "Import string" window: a text box and its check. A blueprint string pasted there goes in the hand, to place in the open blueprint (C2) | (C3) | none; today's "Paste" saves the clipboard into the library |
| Deconstruction planner | The planner in hand: drag a box, and what's in it is removed, as one step of undo (§3) | (C3) | none; holding the right button removes one building at a time (M2 step 5) |
| Upgrade planner | The planner in hand: drag a box, and what's in it is replaced by the planner's rules (§3) | (C3) | none |
| Copper wire | Wire in hand, to join poles and a power switch's two sides | (C3) | not built (M4 plan step 9) |
| Green wire | Wire in hand, as today | (C3) | the Green wire button |
| Red wire | Wire in hand, as today | (C3) | the Red wire button |

The buttons are drawn the game's way, which is not the order of this table:
- **Column by column**, in the game's `order`: alt mode and undo; redo and copy; cut and paste; import string and the deconstruction planner; the upgrade planner and copper wire; green wire and red wire. That gives two rows of six, with the colours above.
- **The game's buttons the designer has no use for are left out:**
  - blueprint and book, which the library makes;
  - the roboport and exoskeleton switches and the remotes, which belong to a player;
  - tall-entity visibility, until elevated rails (M5);
  - mods' buttons.

**A wire, a planner or a tool in hand:**
- Its button is lit while it is in hand, as the game lights the wire you hold.
- A second click on the same button, Q or Esc empties the hand, as in the game.
- Only one is in hand at a time: picking another drops the first, as today's red and green wire buttons already work.

## 3. The planners

**Deconstruction planner:**
- **The box:** a drag over the canvas removes every building, and every tile, inside the box, as one step of undo. The game's red box and the red marks on what will go are drawn as the drag goes.
- **Its window** (`deconstruction-planner.png`): Entities and Tiles tabs, each with Whitelist ◯ Blacklist and its filter slots; Trees/rocks only; the tile selection mode (Normal, Never, Always, Only). The filters decide what the box takes.
- **Built in two parts** (C4):
  1. the box with no filters, which removes everything;
  2. the window.

**Upgrade planner:**
- **Its window** (`upgrade-planner.png`): rows of From and To slots, four pairs to a row. Each pair names a building (or module) and what replaces it, at a quality.
- **The box:** a drag over the canvas replaces each From with its To, as one step of undo. Each replacement keeps the building's position, direction and settings, as fast replace does (M3); the green marks are drawn as the drag goes.
- **Where its rules come from:** the window opens on the first click of the button. With no rules, the box does nothing and says so.

**In the library.** The library already keeps planners as items (`Library.Kinds`); the user's library holds none today.
- A planner in the library opens in its window.
- A planner made in the designer can be saved to the library and copied as a string for the game, as blueprints are.
- **Round trips stay sacred:** a planner's fields the designer doesn't understand are kept.

## 4. The designer's own buttons

These aren't in the game's bar, and they move off it:

| Button | Where it goes |
|---|---|
| Fit (Home) | A small button at the canvas's corner, with the zoom; Home stays its key |
| Palette (E) | Kept on the bar, after the game's buttons, behind a separator: the game opens its inventory with E and has no button for it, but the designer's palette is how buildings are picked, so a button helps those who don't know E |
| Surface | Moves into the blueprint's header above the canvas, beside its name: it is a property of the blueprint being edited, not a tool |
| Paste (clipboard into the library) | Becomes the library's: Ctrl+V over the library tree, and "Import string" on a folder's right-click menu |
| Copy (the selected blueprint as a string) | Becomes the library's: Ctrl+C over the library tree, and "Copy string" on its right-click menu |
| Library folder…, About your Factorio | A slim menu bar along the top of the window, with the app's commands |
| Generate 20k, Benchmark | Development only: shown only when the app is started with `--dev` |

## 5. Keys

The game's keys, kept or added:
- Alt;
- Ctrl+Z, Ctrl+Y;
- Ctrl+C, Ctrl+X, Ctrl+V over the canvas;
- Q, E, Home.

The game's own key for import string, the deconstruction and upgrade planners and the wires is asked in C3. Keys that mean one thing over the library and another over the canvas follow where the mouse is, as Ctrl+C and Ctrl+V already do.

## 6. Order of work

1. **The bar:**
   - the game's look and icons, the buttons that already work (alt mode, undo, redo, copy, cut, paste, red and green wire);
   - the designer's own buttons moved (§4).
2. **Import string** (its window, a blueprint in hand).
3. **The deconstruction planner:** the box (C4), then its window.
4. **The upgrade planner:** its window, then the box.
5. **Copper wire by hand,** as M4 plan step 9 already says.

Where these go in the milestones is C1.

## 7. To decide with the user

1. **When:**
   - **Option A:** the bar (§6 step 1) between M4's steps, as a small step of its own; import string, the planners and copper wire in a later milestone.
   - **Option B:** all of it after M4.
2. **Import string's target:** the game puts the blueprint in the hand. Proposed: the same in the designer, with the library's own import (§4) for saving a string as a new blueprint. Or should it open as a new blueprint in the library?
3. **The game's keys** for import string, the planners and the wires on the user's machine. The game lists them under Settings, Controls. Only those set are used; a key the game leaves unset stays unset.
4. **The deconstruction planner in two parts:** the box first, with no filters, then the window. Or the window from the start?
5. **Position:** at the bottom right of the canvas, as the game's, or kept along the top of the window?
