# Toolbar design

The designer's toolbar is rebuilt to look and work like the game's shortcut bar. Today's toolbar was made for the early milestones: a row of text buttons along the top, some for the blueprint being edited and some for the library and the app. This page specifies its replacement. Build it only once it is reviewed and approved.

**Status:** draft 4 (2026-12-23), after two review rounds by agents (the dump, the API docs, `style.lua`, the user's `config.ini`, the app's code) and the user's answers to §7. **Approved by the user, 2026-12-23.** §6 step 1, the bar, built 2026-12-23 (`ShortcutButton`, `GuiSprites`, `MainWindow.ShortcutBar.cs`, `Shortcut`, `GameLocale`; the menu bar, the blueprint's header, Fit at the top right; `--dev` shows Generate 20k and Benchmark), tested by the user (a crash on the first Cut, the cursor icon and its loader calling each other, fixed). The planners' buttons are shown faint until their steps.

Sources:
- the user's screenshot of the game's shortcut bar, `toolbar.png`;
- the deconstruction and upgrade planners' windows, `deconstruction-planner.png` and `upgrade-planner.png`;
- the game's `shortcut` prototypes in the dump: the name, `order`, `action`, `style`, `associated_control_input` and icons of each button;
- the API docs (`doc-html/runtime-api.json`, `prototype-api.json`) for the planners' settings;
- the user's `%APPDATA%\Factorio\config\config.ini`, `[controls]`, for the keys.

All three screenshots are in `C:\My\factorio\game-reference\toolbar`, never in the repo. Raised by the user, 2026-12-23.

## 1. The game's shortcut bar

- **Where:** at the bottom right of the screen, beside the quickbar.
- **Layout:** square buttons in rows, filled column by column (top, then bottom) in the prototypes' `order`. Two rows is the game's default (`shortcut-bar-rows` in `config.ini`), not a fixed rule. The game's groups are:
  1. alt mode;
  2. blueprints: undo, redo, copy, cut, paste, import string, blueprint, book, deconstruction planner, upgrade planner;
  3. toggles: personal roboport, exoskeleton;
  4. wires: copper, green, red (orders `d[wires]-a[copper-wire]`, `-a[green-wire]`, `-b[red-wire]`: today's designer shows red before green);
  5. remotes: spidertron, discharge defense, artillery;
  6. tall-entity visibility;
  7. mods' buttons (in `toolbar.png`, the user's Factory Stats and Railnet Health).
- **Looks:**
  - A plain button is grey.
  - The blueprint and book buttons are blue (`style: blue`), the deconstruction planner red, the upgrade planner green.
  - A switch that is on is lit orange: alt mode, the roboport and the exoskeleton in `toolbar.png`. The orange is the engine's toggled state, not a Lua style. Which are lit comes from the game's own toggle actions; no built-in shortcut sets `toggleable`, which is for mods.
  - A button that can't act now is drawn faint: its style inverts the picture's colours (`invert_colors_of_picture_when_disabled`). There are no "unavailable" icons; only the names `undo-unavailable` and `redo-unavailable`, both plain "Undo" and "Redo".
- **The style** (`data/core/prototypes/style.lua`): `shortcut_bar_button`, a `slot_sized_button` of 40 px with padding 2 (a 36 px picture). `slot_sized_button`'s nine-slice pictures (corner 8) are in `__core__/graphics/gui-new.png`: default {312, 744}, disabled {329, 744}, hovered {346, 744} with its glow, clicked {363, 744}; the blue, red and green ones are `slot_sized_button_blue`, `_red` and `_green`. The bar's panel is `shortcut_bar_inner_panel` (spacing 0) in `shortcut_bar_window_frame` (padding 4 on the left and bottom).
- **Icons:** each prototype has an `icon` of 56 px (`icon_size`) and a `small_icon` of 24 px, at `__base__/graphics/icons/shortcut-toolbar/mip/<name>-x56.png` and `-x24.png`. The bar draws the 56 px one; the small one is for the game's shortcut picker.
- **Names and tooltips:** the names are the locale's `[shortcut]` section ("Toggle "Alt-mode"", "Make copper wire", "Upgrade planner", "Import string", ...); a tooltip with a key reads `__1__ (__2__)` (`inline-keybind-format`).

## 2. The designer's toolbar

**Where and how it looks:**
- The game's bar, drawn as the game draws it, at the bottom right of the canvas: two rows of square buttons, over the canvas (§7.5).
- Each button carries the game's own icon, read from the user's install at run time, as the sprites are; nothing is shipped.
- The look follows the game: grey buttons, the planners in their colours, switches lit orange while on, undo and redo faint while they can't act.
- **Tooltips** carry the game's name from the locale and the key, in the game's format ("Undo (Ctrl+Z)").

**The buttons, in the game's order, the user's list (2026-12-23):**

| Button | What it does in the designer | Key | Today |
|---|---|---|---|
| Alt mode | Shows each building's settings on the canvas, lit while on | Alt | the Alt mode button |
| Undo | Undoes the last change to the blueprint; faint with nothing to undo | Ctrl+Z | the Undo button |
| Redo | Redoes it; faint with nothing to redo | Ctrl+Y, Ctrl+Shift+Z | the Redo button |
| Copy | Puts the copy tool in hand: drag a box, and what's in it goes in the hand as a blueprint | Ctrl+C | key only (M2 step 6) |
| Cut | The same as copy; what's in the box is also removed, as one step of undo | Ctrl+X | key only |
| Paste | Puts the string on the Windows clipboard in the hand: the last copy or cut, or a string copied in the game; a book gives its active blueprint | Ctrl+V | key only (`PasteIntoHand`) |
| Blueprint | The blueprint tool in hand: drag a box, and "Set up new blueprint" makes a new blueprint of what's in it, with the game's filters; Shift+drag skips the window ([blueprint-tool.md](blueprint-tool.md), added 2026-12-26) | Alt+B | none |
| Deconstruction planner | An empty planner in hand: drag a box, and what's in it is removed, as one step of undo (§3) | Alt+D | none; holding the right button removes one building at a time (M2 step 5) |
| Upgrade planner | An empty planner in hand: drag a box, and what's in it is replaced by the planner's rules (§3) | Alt+U | none |
| Copper wire | Wire in hand, to join poles and a power switch's two sides | Alt+C | the Copper wire button (M4 step 6b) |
| Green wire | Wire in hand, as today | Alt+G | the Green wire button |
| Red wire | Wire in hand, as today | Alt+R | the Red wire button |

The buttons are drawn the game's way, which is not the order of this table:
- **Column by column**, in the game's `order`, top then bottom: alt mode over undo; redo over copy; cut over paste; the deconstruction planner over the upgrade planner; copper wire over green wire; red wire alone at the top of the last column. That gives a top row of six and a bottom row of five, as the game fills a bar with those buttons.
- **The game's buttons the designer has no use for are left out:**
  - import string: Ctrl+V over the canvas already puts a string from the Windows clipboard in the hand, from the designer or the game (the user, 2026-12-23: no button needed);
  - book, which the library makes (the blueprint button came back with the blueprint tool, 2026-12-26: twelve buttons, two rows of six, still column by column in the game's `order`);
  - the roboport and exoskeleton switches and the remotes, which belong to a player;
  - tall-entity visibility, until elevated rails (M5);
  - mods' buttons.

**A wire, a planner or a tool in hand:**
- Its button is lit while it is in hand, as the game lights the wire you hold.
- A second click on the same button, Q or Esc empties the hand, as in the game.
- Only one thing is in hand at a time: a wire, a planner, the copy or cut tool, a building or tile from the palette, a module, a blueprint, or copied settings (m4-design-step6 §2.1). Picking another drops the first, as today's wire buttons already do.
- **The cursor shows what is in hand,** as the game's: a wire's or a planner's item icon beside the cursor, the way a module from the palette or copied settings show today (`CursorItem`). Today's Copper, Red and Green wire buttons don't yet (raised by the user, 2026-12-23, after 6b's test).

**Paste's other strings:** a book gives its active blueprint, as today. A deconstruction or upgrade planner goes in the hand as that planner, with its rules, once §3 is built; until then it is refused with a message.

### 2.1 How the bar is built (review round 2)

- **Drawn from the game's own files:** the buttons' backgrounds are the nine-slice pictures of §1, cut from the user's `gui-new.png` at run time (nothing shipped); hovered, clicked and faint as the game's style. Lit: the style's `selected_graphical_set` ({363, 744}, the clicked picture), which is the game's orange (found while building: the orange is in `gui-new.png` after all); hovered while lit, the hovered picture, as `selected_hovered_graphical_set`. Faint: inverted and drawn at 45 %, matching the game's faint redo in `toolbar.png`.
- **Sizes:** a slot is 40 DIP with a 36 DIP picture, drawn at the screen's DPI through `IconCache`, which already cuts the mipmaps: the x56 files are 84 × 56 (the 56 px picture and a 28 px one beside it). The frame's padding as §1.
- **Order:** by `order`, and by prototype name where two tie (`give-copper-wire` before `give-green-wire`, both `d[wires]-a[...]`).
- **Tooltips:** the `[shortcut]` locale name ("Upgrade planner", not the `[controls]` "Make new upgrade planner") and the key in `inline-keybind-format`; undo and redo keep their name when faint, as the game's ("Undo (Ctrl+Z)"), in place of today's "Nothing to undo".
- **Lit:** a wire or planner while it is in hand; copy and cut only while their box tool is held (not once the copy is a blueprint in hand); paste is never lit and always pastes; alt mode while on; the palette while open.
- **Faint:** undo and redo with nothing to undo or redo; copy, cut, paste, the wires and the planners with no blueprint open (their tooltip then adds "Open a blueprint first"). While a planner's window is shown in place of the canvas, only undo and redo act, on the planner.
- **The cursor's icon** comes from what is held, not from `_cursorItem` (which means a module in hand, and which `SetTool` clears): the items `copper-wire`, `red-wire` and `green-wire`, the planners `deconstruction-planner` and `upgrade-planner`, and the tools `copy-paste-tool` and `cut-paste-tool`, each found by its own prototype type, not only `item`.
- **Focus:** the bar's buttons are `Focusable="False"`, so a click leaves the focus on the canvas and Space or Enter doesn't repeat it. The bar sits over the canvas, so keys that act on what's under the cursor (R, Q, Ctrl+C) do nothing over the bar, as over any window. In the XAML the bar comes before the building window, the palette and the picker, so they draw over it.

## 3. The planners

The settings below are the API's (`LuaItemCommon` and its concepts). How the game writes them in a string isn't in the docs: one export of each planner, with every setting changed, confirms the keys before they are built.

**The export run** (`tools/planner-probe`, 2026-12-23; results in `%APPDATA%\Factorio\script-output\planner-probe`):
- **The string:**
  - `{"deconstruction_planner" or "upgrade_planner": {"settings": …, "item", "label", "version"}}`;
  - a fresh planner's `settings` is `null`;
  - `label` sits beside `settings`, while `description` and `icons` sit inside it;
  - `icons` entries are `{signal: {name}, index}`, with the `type` left out for items.
- **The deconstruction planner:**
  - `entity_filter_mode` and `tile_filter_mode` are 0 or 1;
  - `entity_filters` and `tile_filters` are sparse lists of `{name, index}`, with indices from 0;
  - `tile_selection_mode` is 1, 2 or 3, left out when normal (0);
  - `trees_and_rocks_only` is `true`, left out when off;
  - a fresh planner has no filters: the count grows as filters are set.
  - A filter with quality wasn't captured (the probe overwrote it); its form is still to confirm.
- **The upgrade planner:**
  - `mappers` is a sparse list of `{from, to, index}` with indices from 0;
  - `from` is `{type, name, quality?, comparator?}`, `to` is `{type, name, quality?}`;
  - modules map as `type: "item"`;
  - no slot limit showed: index 39 was taken.
- **The rule isn't enforced on scripts:** `set_mapper` took wall → gate, pipe → pipe to ground, long-handed → fast inserter and belt → underground. The API's rule (below) is what the game's window lets a player pick. The designer's window follows the rule; a string that holds such a pair keeps it, and the box applies it only where the rule allows.

**Deconstruction planner:**
- **The box:** a drag over the canvas removes the buildings inside the box, as one step of undo. Tiles follow `tile_selection_mode`: in the default, normal, tiles come only in a box with no buildings, as the copy tool already does. The game's red box and the red marks on what will go are drawn as the drag goes.
- **Its window** (`deconstruction-planner.png`): Entities and Tiles tabs, each with Whitelist ◯ Blacklist and its filter slots; Trees/rocks only; the tile selection mode (Normal, Always, Never, Only). The filters decide what the box takes. The window also has the planner's name, icons and description, which a planner saved to the library needs.
- **Settings:** `entity_filter_mode` (whitelist 0, blacklist 1); `entity_filters`, each an item filter `{index, name, quality, comparator}`; `tile_filter_mode` and `tile_filters`; `tile_selection_mode` (normal 0, always 1, never 2, only 3); `trees_and_rocks_only`; and the item's `label`, `icons` and `description`. With whitelist and no filters it takes everything, as the game's fresh planner does.
- **Trees/rocks only:** a blueprint holds no trees or rocks, so with it on the box takes nothing. Kept for round trips.
- **Not in the designer:** the game's Alt drag cancels deconstruction and its super-forced drag also marks what's in the way; the designer removes at once, so there is nothing to cancel.
- **Upgrade planner modules** (round 2): a pair that maps a module changes that module in the buildings in the box, as the game does; built with the buildings in §6 step 5.
- **Built in two parts** (§7.4):
  1. the box with no filters, which removes all buildings (tiles by the rule above);
  2. the window.

**Upgrade planner:**
- **Its window** (`upgrade-planner.png`): rows of From and To slots, four pairs to a row (slot count to confirm with the export). Each pair names a building or module and what replaces it.
- **Settings:** each mapper's From `{type: item or entity, name, quality, comparator, module_filter}` and To `{type, name, quality, module_limit, module_slots}`, with the item's `label`, `icons` and `description`. `module_filter`, `module_limit` and `module_slots` are kept for round trips until a later step shows them.
- **Which To is allowed** (the API's `UpgradeItemPrototype` page; the user, 2026-12-23: the API is the standard, so build to it and fix it later if the game differs):
  - **A From** must be minable, have no `not-upgradable` flag and not be hidden, and its mining result must not be a hidden item.
  - **A To** must be built by at least one item that isn't hidden.
  - **From and To** must have the same `fast_replaceable_group`, the same `collision_box` and the same `collision_mask`. A mask the prototype leaves out is its type's default (`utility-constants.default_collision_masks`). An underground belt never maps to a belt, nor a belt to an underground.
  - **Quality:** any building also maps to itself at another quality. That is all a building outside a group gets.
  - **The automatic upgrade** (a From with no To set, as the game's plain planner does) follows `next_upgrade`; rolling stock has none.
  - **Worked out at run time** from the game data, never kept as a list, so mods' buildings follow it.
  - **For the user's game** (the dump with their mods, 2026-12-23), ten groups:
    - assembling machines 1 → 2 → 3;
    - stone → steel furnace;
    - burner, inserter → fast → bulk and stack inserter;
    - belts, undergrounds and splitters, each yellow → red → blue → turbo;
    - wooden, iron and steel chests with the five logistic chests: one group (same group, box and mask; corrected 2026-12-23, when the demo was made);
    - rail signal and rail chain signal (found the same day);
    - small and medium poles;
    - steam engine and steam turbine.
  - **Everything else (86 buildings) maps to quality only,** including some that surprised us:
    - the long-handed inserter is its own group;
    - wall and gate share a group and box, but the gate's mask adds `train`;
    - pipe and pipe to ground have different boxes;
    - every rail and train piece other than the signals;
    - the Ratio buildings.
  - The export run (§6 step 2) adds wall → gate and pipe → pipe to ground, to see the game refuse them.
- **The box:** a drag over the canvas replaces each From with its To, as one step of undo. Each replacement keeps the building's position, direction and settings, as fast replace does (M3); the green marks are drawn as the drag goes. **A right drag** (the game's `reverse_select`) downgrades: each To back to its From; Shift+drag is the game's cancel upgrade (`alt_select`), nothing to cancel in a blueprint. The game's Alt drag cancels upgrades; the designer has none waiting, so it does nothing.
- **Where its rules come from:** the game's button hands out a fresh, empty planner and opens no window (`action: spawn-item`). With no rules, the box does nothing and says so. How the designer opens the window is §7.6.

**In the library: saved planners** (the user, 2026-12-23: "no one wants to rebuild planners every time"). The library already keeps planners as items (`Library.Kinds`), shown today as "nothing to draw"; the user's library holds none. Planners are kept there as the game's library keeps them:
- **Their own folder:** a **Planners** folder at the top of the library tree, first after the Mods folder ([mod-support.md](mod-support.md) §4) (above the folders sorted by name), holds the user's planners (the user, 2026-12-23). It is a plain folder, `Planners`, in the library folder, made when the first planner is saved. A planner elsewhere, such as one in a book pasted from the game, stays where it is.
- **Made:** "New deconstruction planner" and "New upgrade planner" on the library's right-click menu, beside New blueprint, make one in the Planners folder; "Save to library" in a planner's window saves the one in hand there.
- **Used** as a quickbar slot is (the user, 2026-12-23): a left click on a saved planner puts it in hand, with its rules, to drag over the open blueprint, on every click; a right click opens its window, in the building window's frame (the library's menu isn't shown on planners; F2 and Del still rename and delete). The bar's buttons are slots too: each keeps its own planner between uses, and a right click opens the window of the planner in hand.
- **Changed:** its window's edits save as a blueprint's do (auto-save), each one a step of undo. Today's `EditHistory` works on a `Blueprint`, so a planner gets a history of its own over its JSON, with its own save path; the bar's Undo and Redo act on whichever is shown.
- **The folder's rules:** only at the library's root, only a plain folder (no `book.json`), matched with case ignored, and only in the tree (book slots keep the game's order). It is always shown at the top, made on disk with the first planner saved. It can't be renamed or deleted from the designer (a message says why); anything may be dragged in or out. If a book, or a file, already holds the name, the designer asks the user to rename it before saving a planner. New planners are named as New blueprint names blueprints ("Deconstruction planner", "Deconstruction planner 2", ...), and show the game's item icon in the tree, in place of today's glyphs.
- **Shared:** Copy string and Paste here work on planners as on blueprints, so a planner moves to and from the game.
- **Round trips stay sacred:** a planner's fields the designer doesn't understand are kept.

## 4. The designer's own buttons

These aren't in the game's bar, and they move off it:

| Button | Where it goes |
|---|---|
| Fit (Home) | A small button at the canvas's top right corner (the bar has the bottom right); Home stays its key |
| Palette (E) | Kept on the bar, in a column of its own after a gap, in the top cell; lit while the palette is open: the game opens its inventory with E and has no button for it, but the designer's palette is how buildings are picked, so a button helps those who don't know E |
| Surface | Moves into a new header above the canvas: a slim row in the theme's style with the blueprint's name and the Surface picker; hidden with no blueprint open; with a planner's window shown, the planner's name and no picker. It is a property of the blueprint being edited, not a tool |
| Paste (clipboard into the library) | Becomes the library's: Ctrl+V over the library tree and "Paste here" on its right-click menu, both there today |
| Copy (the selected blueprint as a string) | Becomes the library's: Ctrl+C over the library tree and "Copy string" on its right-click menu, both there today |
| Library folder…, About your Factorio | A slim menu bar along the top of the window, with the app's commands |
| Generate 20k, Benchmark | Development only: shown only when the app is started with `--dev` |

**The menu bar and Alt:** a WPF menu bar takes the focus on a bare Alt and uses Alt+letter for its access keys, and both are the game's: Alt for alt mode, Alt+C, Alt+G, Alt+R, Alt+D and Alt+U for the wires and planners. The menu has no access keys, and the window handles Alt before the menu sees it.

**The status bar** stays as it is: the counts, the zoom, the frame time and the messages, which is how refusals reach the user.

## 5. Keys

The game's defaults (every binding in the user's `config.ini` is left at its default, so these are the user's keys):

| Control | Key |
|---|---|
| Alt mode (`show-info`) | left Alt |
| Undo | Ctrl+Z |
| Redo | Ctrl+Y, and Ctrl+Shift+Z (the app has both today) |
| Copy, cut, paste over the canvas | Ctrl+C, Ctrl+X, Ctrl+V |
| Deconstruction planner (`give-deconstruction-planner`) | Alt+D |
| Upgrade planner (`give-upgrade-planner`) | Alt+U |
| Copper, green, red wire (`give-copper-wire`, `-green-`, `-red-`) | Alt+C, Alt+G, Alt+R |
| Pipette, palette, fit | Q, E, Home |

**How the keys are taken** (round 2): Alt+C arrives in WPF as `Key.System` with `SystemKey` C, so these keys test `SystemKey`, and Alt then a letter doesn't also toggle alt mode (any other key already clears it). They act anywhere in the window except while typing in a text box (as the editor's keys); a building window stays open. Alt mode takes the left Alt only, as the game's `LALT` (right Alt is AltGr on some layouts). A mouse press while Alt is down also clears it, so an Alt drag doesn't toggle alt mode on release.

Import string has no control in the game (its shortcut has no `associated_control_input`), so it has no key. Keys that mean one thing over the library and another over the canvas follow where the mouse is, as Ctrl+C and Ctrl+V already do.

## 6. Order of work

1. **The bar:**
   - the game's look and icons, the buttons that already work (alt mode, undo, redo, copy, cut, paste, copper, green and red wire), and the cursor icon for a wire in hand;
   - the designer's own buttons moved (§4);
   - the wire keys Alt+C, Alt+G and Alt+R.
2. **One export run:** a deconstruction and an upgrade planner with every setting changed, to confirm §3's keys and the slot counts. It also tries wall → gate and pipe → pipe to ground in an upgrade planner, which §3's rule says the game refuses.
3. **The deconstruction planner's box** with no filters, as the game's fresh planner (§7.4); Alt+D. Built and tested by the user (2026-12-23).
4. **Saved planners:** the Planners folder, New and Save to library, a planner's window in place of the canvas, Use; with the deconstruction planner's window and filters. Built (2026-12-23), awaiting the user's test: the Planners folder at the top of the tree; New deconstruction planner on the library's menu; a planner is used as a quickbar slot is (the user, 2026-12-23): a left click takes it in hand, every time, a right click opens its window in the building window's frame (name, Trees and rocks only, Entities and Tiles, Whitelist or Blacklist, 30 slots picked from the palette's buildings or tiles, right click clears, the tile selection mode); edits save at once with their own Ctrl+Z; Use also takes it in hand; the bar's button is a slot of its own, its planner kept between uses, and a right click on it opens the window of the planner in hand; Save to library saves a copy; Copy string. Filters pick only the palette's buildings and tiles for now (no trees or rocks to pick).
5. **The upgrade planner:** its window (saved as in step 4), then the box and the downgrade (a right drag, the game's reverse_select; first built on Shift+drag, corrected 2026-12-26); Alt+U. Built (2026-12-23), awaiting the user's test: the rule as `UpgradeRules` (GameData, from the dump at load), the settings as `UpgradeSettings` and the in-place change as `UpgradeEntities` (Format); the window's From and To pairs, four to a row with a free row below; From picks the palette's buildings the rule lets a planner take and its modules, at any quality; To picks what the rule allows for that From (or the other modules), at the quality picked (normal keeps the building's own); the box green, yellow with Shift; New upgrade planner in the library; the bar's button and Alt+U, a right click for its window. Not yet: a From at a set quality, `module_limit` and `module_slots`, and an underground belt's other end (the game upgrades both ends of a pair).

Where these go in the milestones is §7.1.

## 7. To decide with the user

1. ~~**When**~~ **Answered** (the user, 2026-12-23: "sooner the better, it would make these tests easier"): the bar (§6 step 1) right after 6b, before 6c; the rest after it, when its turn comes.
2. ~~**Import string**~~ **Answered** (the user, 2026-12-23): no button. Ctrl+V keeps reading the Windows clipboard into the hand, which is what the game's import does.
3. ~~**The game's keys**~~ Answered from the user's `config.ini`: every control is at the game's default (§5). Import string has no key in the game.
4. ~~**The deconstruction planner in two parts**~~ **Left to the designer** (the user, 2026-12-23): the box first, then the window with saved planners (§6 steps 3 and 4).
5. ~~**Position**~~ **Answered** (the user, 2026-12-23): as the game's, at the bottom right of the canvas. The floating palette and building windows go over it, as the game's windows do.
6. **Opening a planner's window** (the user asked for saved planners, now in §3 "In the library"; this question is only about the button's fresh planner): the game's button gives an empty planner and opens nothing; its window opens from the planner itself. Proposed: the button gives an empty planner, as the game's, and a right click on its button (or opening the planner in the library) opens its window; a left click on the lit button still empties the hand. To approve with the spec.
