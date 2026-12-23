# M4 design: building windows

What every building's settings look like in the designer, how they behave and what they write, specified before any of it is built. [settings-checklist.md](settings-checklist.md) says *what* can be set on each building; this says *how the designer shows it*. Each type's entry is checked against the game's own window (the research screenshots, kept outside the repo) before it is built and again after.

Agreed with the user, 2026-12-20:

- **Game layout, app theme.** Each window has the game's sections, in the game's order, with the game's names and the same kind of control (checkbox, switch, slider, slot, radio, dropdown). It is drawn with MonolithTheme's colours, fonts and control styles, not the game's bevelled frames.
- **Live parts keep their place, shown still.** The building's picture is shown, not animated. Inventories the game shows are empty slots, so the inventory limit's red X sits where it does in the game. Rows of live signals (the combinators' "Input signals" / "Output signals") keep their place, drawn empty. Status text ("No power", "Working") is left out. "Connected to: N" counts show what the blueprint holds: "Connected" or "Not connected".
- **One specification:** the shared parts first, then one entry per building type. Nothing is built until this is approved.

## 1. Principles

1. **The game is the bar** for layout, wording and behaviour. Where the designer must differ (no simulation, no player), the difference is listed, in the type's entry or in §1.7.
2. **Quality is chosen before placing, never in the window** (§3). A placed building's quality changes only the way the game changes it: by replacing it with one of another quality (a later upgrade-planner step).
3. **A blueprint holds settings, not state.** The window edits only what a blueprint stores (checklist fields). Everything else is shown still or left out.
4. **Every change is one step of undo** and is written as the game's export would write it: defaults left out (checklist, "Defaults"), except the fields the game writes on placing (the decider's empty condition and output, the power switch's state, the train stop's empty name). Clicks, switches and slots write at once; text writes when it is committed (§4.6).
5. **Greyed, never hidden.** Where the game greys a row (no wire attached; a checkbox not ticked; Connect not ticked), the designer greys the same row. Nothing appears or disappears with a wire, except where the game does it (the display panel, §5.10).
6. **Wiring a building adds what the game adds** (the checklist's per-type list: S, E, T signals and so on), as part of the same step of undo as the wire. Taking the last wire away keeps the building's circuit settings, as the game does (§7, B2, answered).
7. **Differences from the game, everywhere:**
   - The logistic button shows on every type with a logistic condition. The game shows it only inside a roboport's area, which a blueprint cannot know.
   - The Character panel and Factoriopedia button are left out.
   - The palette offers only what can be placed; the game's Set ghost cursor offers every item (§3).

## 2. The window frame

The game's building window, top to bottom, as the screenshots show it:

```
┌ Title ─────────────────────── [⊞ circuit][📡 logistic][✕] ┐ ┌ Circuit connection ┐
│ ┌ building column(s) ─────────────────────────────────────┐ │ │ Input        ☑R ☑G │
│ │ header row: only the controls the game puts there       │ │ │  rows...           │
│ │ ┌ picture: the building, still, on the checkered ground ┐│ │ │ Output       ☑R ☑G │
│ │ └────────────────────────────────────────────────────────┘│ │ │  rows...           │
│ │ sections, separated by thin lines                         │ │ └────────────────────┘
│ └───────────────────────────────────────────────────────────┘ │
└───────────────────────────────────────────────────────────────┘
```

- **Title bar:** the building's name (the game's locale name when the designer reads locale; until then its prototype name as words). On the right, as small icon buttons in the game's order: search (on windows that show Ghost cursor selection, §4.9; `machine-dialog.png`), circuit connection (on types with a circuit panel), logistic connection (on types with a logistic condition; §1.7), close.
- **Columns:** the game's left "Character" panel is the player's inventory, not the building's, and is left out. From the map view the game shows a **"Ghost cursor selection"** panel there instead (`machine-dialog.png`, `landing-pad.png`, `roboport.png`; standing by the building it shows the Character inventory, `roboport-with-character.png`). The designer is always as the map view, having no player (§7 D, the user, 2026-12-23), so **every building window with a left column shows Ghost cursor selection** (§4.9). The hub keeps none, as its screenshot (`space-platform-hub.png`) shows. Every column the game gives the building is kept. Most have one. The cargo landing pad has Ghost cursor selection and two building columns; the hub has three, the third its route plan ([m4-design-space.md](m4-design-space.md)).
- **Header row:** the game's status row. Its status text is left out. The row stays only where the game puts controls on it:
  - the lamp's colour eyedropper and swatch, at the right of its status row;
  - the train stop's name, rename pencil, eyedropper and swatch, in a row above its status (the map button is left out).
  - Elsewhere there is no header row.
- **Picture:** the building as the designer draws it (its sprite, facing and quality badge), still, centred on a checkered strip the width of the column, as in the game.
- **Sections** follow, each separated by a thin rule, in the game's order (§5).
- **Side panels** (circuit, logistic) open beside the window's right edge, top-aligned, from their title-bar buttons. The button shows pressed while its panel is open. Both can be open at once (§7, A4 answered, `logistic-connection.png`): they stack beside the window, circuit always on top, logistic under it; closing the circuit panel moves the logistic panel up to the window's top edge.
- **Placement:** opens centred over the canvas, as the game centres its windows, and can be dragged by its title bar (the user, 2026-12-22). Every window opens centred, every time; a dragged position is not kept (the user, 2026-12-22). One window at a time.
- **Closing:** Esc (once the hand is empty: Esc empties it first, §3), E, or the close button. **Clicks on the canvas do nothing while it is open,** on empty ground or on another building: the window stays open on the building it was opened for (the user, 2026-12-22). Something taken from Ghost cursor selection (§4.9) is placed once the window is closed.
- **Overlays:** building windows, pickers and the palette are all drawn inside the designer's window, over the canvas, and kept inside the canvas area (§3), not separate Windows windows. Undo and redo keep it open and show the change; if the building is gone (undone, mined) it closes.
- **Combinators, the display panel and the speaker** have no side panel. Their frame differs (§5.10): under the title, a bar "Input: Connected / Not connected" and "Output: ..." (one "Connected / Not connected" for one-sided ones).

## 3. The palette ("Set ghost cursor")

Every building in the designer is placed as a ghost, so the palette is the game's **"Set ghost cursor"** window, the one map view opens (`set-ghost-cursor.png`). It is the picker window of §4.2, built once and used by every picker (§4.3). The palette is that window offering what can be placed. Agreed with the user, 2026-12-22: the game's windows open centred and can be dragged by their title bar; the crafting window (`crafting.png`), Set ghost cursor and Select a signal (`select-signal/p*.png`) are one window offering different groups.

**Approved by the user, 2026-12-22**, after five review rounds.

```
┌ Set ghost cursor ──────────────────── [🔍][✕] ┐   ← drag by the title bar
│ [tab ][tab ][tab ][tab ]                       │   ← groups, up to six to a row
│ ┌──────────────────────────────────────────┐ │
│ │ ▢▢▢▢▢▢▢▢▢▢   each subgroup starts a row;  │ │
│ │ ▢▢▢▢▢          ten slots to a row;         │ │
│ │ ▢▢▢▢▢▢▢▢▢▢   empty slots fill the rest     │ │
│ └──────────────────────────────────────────┘ │
│ [N][U][R][E][L]                           [✓] │   ← quality row, check at its right
└───────────────────────────────────────────────┘
```

**The window**
- **An overlay inside the designer's window**, over the canvas, not a separate Windows window. It is drawn in MonolithTheme and cannot leave the canvas area, as the game's windows cannot leave the screen. It leaves the left column: the library takes its whole height.
- **Size, fixed (no resizing):** ten slots of 40 px at 100 % scale wide (the §4.1 slot); a grid fourteen slots tall, as `set-ghost-cursor.png` shows it, padded with empty slots. A longer grid scrolls. The grid frame keeps a right margin for the scrollbar whether or not it scrolls, as the screenshots show (the scrollbar in `select-signal/p1.png`, the same margin empty in `set-ghost-cursor.png`), so the width never changes. Fourteen rows is the palette's height. The signal picker's follows `select-signal/p1.png` (§4.2), and so does every other picker's, which has no screenshot of its own: the window is p1's height and the grid takes what the tab rows leave. The constant panel of §4.4 takes its height from the grid.
- **Placement:** opens centred over the canvas every time, as every game window (the user, 2026-12-22). Dragged by its title bar; the dragged position is not kept. If the app's window shrinks, or the scale or monitor changes, while it is open, it is moved back just inside the canvas area.
- **One window at a time, as the game shows one.** Opening a building's window hides the palette; the building's window opens centred (§2). Closing the building's window shows the palette again if it was open. (The building's window has its own Ghost cursor selection column, §4.9.)
- **Clicks on the window never reach the canvas under it.** Building goes on wherever the window does not cover.

**Title bar, tabs and grid**
- **Title bar:** "Set ghost cursor", then a search button and close, as the game's.
- **Search:** the search button shows a search box under the title, with the keyboard in it. Search covers every tab, not only the open one (the user, 2026-12-22): typing shows the matching slots of all groups together, in group order, and no tab is pressed while it is on. Clearing the box goes back to the open tab.
- **Tabs:** the groups that hold something placeable, in the game's order, the open one pressed. Six to a row. When they all fit in one row, fewer than six widen to fill it, as the five tabs of `crafting.png` do; on a second row, a short row is filled out with empty tab cells, as `select-signal/p1.png` shows. Large tabs with the group's icon, as the game's.
- **Grid:** every building and tile the designer can place, in its item's group and subgroup, in the game's order (as the palette is built now). Each subgroup starts a new row (a long one wraps onto more); empty slots fill the end of each row.
- **Difference from the game:** the game's Set ghost cursor offers every item (`set-ghost-cursor.png` has intermediate products and unsorted tabs, guns and ammunition). The palette offers only what can be placed, because nothing else can go on the canvas, and modules (§4.9, the user's test of step 2). With Space Age that leaves logistics, production, space and combat. Enemies, environment, fluids and signals never appear; intermediate products and unsorted only if a mod puts something placeable there. Seeds (`plant_result`, in intermediate products) are not offered: whether a blueprint can hold plants is checked before they are added. (Listed in §1.7.)

**Taking a building**
As the game's Set ghost cursor works (the user, 2026-12-22; chosen for the palette over the E window, where a click takes at once):
- **A click on a slot selects it** (highlighted); nothing changes in hand yet. **Q** with the mouse over a slot selects it too.
- **A double-click on a slot**, or **the green check** with a slot selected, puts that building (or tile brush) in hand at the pressed quality and **closes the palette**. It replaces whatever was in hand: a building, a tile brush, or a blueprint from copy or paste. One building at a time: E opens the palette again for the next.
- **When the palette opens**, the slot of what is in hand starts selected, so pressing another quality and the check changes the hand's quality. Nothing is selected when the hand is empty or holds a blueprint.
- **Keys:**

| Where | Keys |
|---|---|
| Mouse over the canvas | As now: R, Shift+R, H, V turn and flip the hand; Q picks up or empties the hand; Ctrl+C, Ctrl+X, Ctrl+V; numpad + and − change the tile brush. Esc empties the hand if it holds something, else closes the palette. |
| Mouse over the palette | Q over a slot selects it. R, H and V do nothing (the user, 2026-12-22). E closes the palette. Esc empties the hand if it holds something, else closes the palette. |
| In the search box | Keys type. Esc closes the search box (its filter is cleared); a second Esc acts as above (the user, 2026-12-22). |
| A building's window open | Esc empties the hand (cursor, §4.9) if it holds something, else closes the building's window. E closes the building's window. Closing it shows the palette again if it was open. Over the window, R, H and V do nothing (the user, 2026-12-22) and Q over a Ghost cursor selection slot acts as a click (§4.9); anywhere else, Q with something in the cursor empties it, as the game's Q does (the user's test of step 2). Over the canvas, R, H and V turn and flip the hand only, never a placed building, and Q only empties the cursor, as clicks do nothing there. *(Guess: the game's keys over the world while a building's window is open.)* |
| A crafting machine's "No recipe" window (§5.1), which is a picker | As a picker open, below: Q over a recipe acts as a click; while its search box is open, Esc closes it first. |
| A picker open (over a building's window) | While its search box is open, keys type in it, and Esc closes the search box first. Otherwise Esc and E close the picker unchanged (the user, 2026-12-22: E closes an open window). R, H and V do nothing. Q over a slot acts as a click (§4.2), as Q over a palette slot acts as one there. |

With no building's window or picker open and the keyboard not in a text box, E opens and closes the palette, and so does the toolbar's Palette button. Whether it is open is remembered between runs, as now.

**Quality** (the row along the bottom)
- One button per quality, with its icon; the pressed one is the quality the next building is taken at. **Normal each time the window opens** (the user, 2026-12-22), in every window with a quality row but Set orbital request opened on a full slot, which starts at the request's own quality ([m4-design-space.md](m4-design-space.md) §3); nothing is remembered between openings or runs. It can always be pressed, even with a tile brush or a blueprint in hand.
- **Pressing a quality only presses it.** The green **check** at the row's right takes the selected slot at the pressed quality and closes the palette (above). It is greyed when no slot is selected. A tile brush ignores the quality (tiles have none).
- **When the game data has only normal quality** (the quality mod is off), the row and its check are hidden. The same goes for the quality rows of the pickers in §4.
- What is in hand shows its quality badge on the ghost, as alt mode badges a placed building, and placing writes `quality`. A pole's reach and supply area are its quality's.
- **Q (pipette)** over a building on the canvas takes it **at its quality**. The palette's row is not changed: it starts at normal whenever the palette opens.
- Placing a building over the same building at another quality replaces it, as fast replace does. This is the designer's rule whatever the game does, because it makes blueprinting easier (the user's decision, 2026-12-22).
- The **settings window has no quality setting** (removed from step 2's window).

## 4. Shared controls

Each is one control in the designer, used by every window that has it.

### 4.1 Slot

A square button the size of the game's (40 px at 100 %), dark, with a thin border. It holds an icon or is empty, and lightens on hover. Used for signals, items, filters and modules.

- **Icon with quality:** the item's icon, with the quality's mark in its lower-left quarter (not for normal).
- **A number** in place of an icon where the slot holds a constant (§4.4), right-aligned in the game's number style ("1.5k").
- **Left click** opens the slot's picker (§4.3); on a module slot it puts in the module held in the cursor (§4.9). **Right click clears it**, as in the game.
- **Disabled** (greyed row): drawn at reduced opacity, no hover, clicks ignored.

### 4.2 Signal picker ("Select a signal")

Taken from the user's screenshots of every tab (`C:\My\factorio\game-reference\select-signal`):

- **The window:** a floating window titled "Select a signal", opened centred over the canvas, on top of the building's window, and dragged by its title bar, as every game window (the user, 2026-12-22). Its height follows `select-signal/p1.png` (two rows of tabs, a taller grid than the palette's). Its title bar has a search button and close. Pressing search shows a search box below the title, as in the game.
- **Tabs:** the item groups that hold any offered signal, in the game's order, six to a row (logistics, production, intermediate products, space, combat, fluids; signals, enemies, environment, unsorted).
- **Grid:** ten slots to a row. Each subgroup starts a new row, and empty slots fill the end of a row, as the game draws them. The grid scrolls when it is longer than the window.
- **What is offered** (`SignalCatalog`, tested against every tab): items, fluids, virtual signals, recipes with their own icon, entities no item places, space locations, asteroid chunks and qualities. The wildcards are only those the use allows (table below).
- **Quality row** along the bottom sets the quality the signal is picked at. A green **confirm** (check) button sits at its right (§7, A2, answered).
- **Choosing** (the user, 2026-12-22, for every picker but three: Set orbital request, whose check writes its whole form, [m4-design-space.md](m4-design-space.md) §3; the palette, which follows the game's Set ghost cursor, §3; and the recipe pickers, below): **clicking a signal writes it** to the slot at the row's quality and closes the picker (one step of undo). **Pressing a quality only presses it.** The **check confirms quality**: it writes the slot's current signal at the pressed quality and closes (one step of undo). It is greyed when the slot holds no signal (empty, or a constant, §4.4) or its signal is already at that quality. When the picker opens on a filled slot, its signal shows highlighted, with its quality's mark. The row starts at normal every time it opens (the user, 2026-12-22).
- **A click on the current entry:** at the pressed quality, the signal picker closes unchanged (a right click on the slot clears it, §4.1); Ghost cursor selection empties the hand (§4.9); the recipe picker clears the recipe (§5.1). At another quality, each of these writes it at the pressed quality. (The palette selects on a click and takes on a double-click or the check, §3.)
- **The recipe pickers** (the "Select a recipe" window of a machine with none, and the picker its gears button opens) select as the palette does (the user's test of step 2, 2026-12-22): a click selects a recipe; a **double-click** on it, a **double-click on a quality**, or the check takes the selected recipe at that quality and closes. The check is greyed with nothing selected, or when the selection is the machine's recipe at the pressed quality. Taking the machine's own recipe at its own quality (by a double-click) clears the recipe. Q over a recipe selects it.
- **A double-click on a quality** in the palette takes the selected slot at that quality, as the check does (the same test).
- **The item pickers** (inserter, splitter and storage chest filters) select first too, as the recipe pickers (the user's test of step 3, 2026-12-23: a click that closed the storage chest's picker was wrong).
- **Closing:** Esc, E, close or a click outside closes it unchanged.

**Wildcards by use** (Everything ✱, Anything ∃, Each ∀):

| Use | Wildcards offered |
|---|---|
| Enable-if and every other circuit or logistic condition in a side panel; display panel messages; speaker condition | Everything, Anything |
| Decider condition, first slot | Everything, Anything, Each |
| Decider condition, second slot | none |
| Decider output | Everything; Each only when a condition uses Each |
| Arithmetic first and second input | Each |
| Arithmetic output | Each only when an input uses Each |
| Selector, constant combinator, every slot that sets an output signal | none |

The table is the game's rule as the wiki and the API docs state it. Each row is checked in the game when its window is built.

### 4.3 Pickers, by what the slot takes

The same window as §4.2: same tabs, rows, search and quality row, each limited to what the slot takes.

| Picker | Offers | Used by |
|---|---|---|
| Signal | §4.2 | conditions, circuit signal slots, combinators, constant combinator and display panel, the speaker's alert icon (`icon_signal_id`, a signal; no wildcards) |
| Item | items | inserter filters, splitter filter, storage chest filter, logistic sections |
| Fluid | fluids | pump filter |
| Recipe | recipes the machine can make, with "Ingredient quality" | §5.1 |
| Target | the signal picker's enemies and environment tabs, plus the items' tabs where the game offers them (§7, C) | turret target priorities |
| Resource | the resources the drill mines | drill filters |
| Asteroid chunk | asteroid chunks | asteroid collector filters |
| Technology | technologies | labs' Set research (§7, C) |

Ordinary chests have no filter control (checklist). Module slots have no picker: they are filled from the Ghost cursor selection column (§4.9).

### 4.4 Condition

The game's row, left to right:
- **first slot**: a signal;
- **comparator**: a small dropdown with `>`, `<`, `=`, `≥`, `≤`, `≠`, in that order; `<` by default, as the game shows it;
- **second slot**: a signal, or a constant shown as a number; 0 by default.

**The second slot's constant** (§7, A1, answered): clicking the second slot opens the same signal picker (§4.2) with an extra panel along its bottom, under the quality row: a header "Or set a constant", then a slider, a number box showing the current constant, and a green **Set constant** button. Set constant (or Enter in the box) writes the constant, clears any second signal and closes the picker. Set constant is its own commit, and the quality row does not apply to it. Clicking a signal sets it (at the row's quality) and drops the constant. Only second slots that take a constant (conditions, the arithmetic and decider inputs) show the panel.

It is written as the game writes it (`Condition`, tested):
- nothing at all without a signal;
- the constant, 0 included, unless there is a second signal;
- ≥, ≤ and ≠ as those characters.

### 4.5 Part header (circuit panel)

A dark header bar: the part's name ("Input" / "Output") on the left, **☑R ☑G** on the right (the networks it uses; both ticked by default). A wire of that colour attached shows its box in the accent colour, as the game shows R in orange. Writes `input_networks` / `output_networks` only when not both.

### 4.6 Checkbox row, switch, radio group, slider, dropdown, text

- **Checkbox row:** a checkbox and its label; the rows it governs (a condition, a signal slot, a radio group) sit under it, indented, greyed until it is ticked.
- **Switch:** the game's two-position switch with a word on each side ("Whitelist ◯ Blacklist", "Left ◯ Right", "Off ◯ On"); the chosen word bright, the other dim.
- **Radio group:** one row per choice, as the game lists them; none chosen where the game shows none (a mode with no default until wired).
- **Slider with a number box:** the game's slider and, beside it, a box showing (and taking) the value; greyed with its checkbox. The slider covers the game's small everyday range (its ends taken from the game's window when the type is built); the box takes any value the blueprint field holds, typed directly: inserter hand size `override_stack_size` 1 to 255 (uint8), train stop `priority` 0 to 255 (uint8), `manual_trains_limit` 0 to 4,294,967,295 (uint32), per the runtime API's `BlueprintEntity`. A typed value beyond the slider's end leaves the slider at its end.
- **Dropdown:** the theme's combo box, the game's wording for each entry.
- **Text:** a single-line box (station name, alert message) or a multi-line one (display panel text, combinator descriptions), as the game has.
  - **When it is written:** a single-line box writes on Enter or when it loses focus. A multi-line box writes when it loses focus, or on its green confirm button where the game has one (the display panel).
  - **Undo:** each write is one step of undo. Esc in a box undoes the typing, not the window.
- **Colour:** the eyedropper and swatch (lamp, train stop). As the game has it (`color-picker.png`, the user, 2026-12-22): the eyedropper, a toggle, opens a flyout under it, outside the window's edge if need be, with three rows R, G and B, each a slider over its colour's ramp and a box, 0 to 255. The swatch shows the colour and opens the flyout too. Dragging shows the colour at once; letting go, or Enter in a box, writes `color` as `{ r, g, b, a: 1 }` from 0 to 1, one step of undo. *(Guess: whether the game writes `color` for white, which a new lamp leaves out.)*

### 4.7 Logistic sections

The game's section block, used by requester and buffer chests, the roboport, the cargo landing pad, the hub and the constant combinator. Taken from the user's screenshots of 2026-12-23 (`requester-chest.png`, `requester-extra-row.png`, `buffer-chest.png`, `roboport.png`, `set-request.png`, `change-logistic-group.png`, `change-logistic-group-multiplier.png`, in `C:\My\factorio\game-reference\windows`):

- **The block:** one dark frame holding every section, one under another, and the wide **"Add section"** button at its bottom, inside the frame.
- **Section header,** one bar: the active checkbox (`active`); the group name in bold, "[No group assigned]" when none, and **"5 × " before it when the multiplier is not 1** (`change-logistic-group-multiplier.png`; §7 B3, answered: every section header shows it that way, the multiplier itself being set in Change logistic group); the pencil, which opens Change logistic group (below); the bar's empty striped rest; the red delete button at the right.
- **Group names may hold rich-text icons** (`[item=construction-robot]`, from the name box's icon button; the shot shows one drawn after "GroupX"). The header and the group list draw them as icons; the name is stored as typed.
- **Filters:** rows of ten slots under the header. A section shows the rows its last filled slot needs, **plus one empty row whenever a filter sits in the last slot of a row** (`requester-extra-row.png`, the user, 2026-12-23: a request in slot 10 adds a second row), and at least one row; a filter keeps its slot (`index`), so requests can sit after empty slots (`requester-chest.png`: the first slot empty, requests in 2 to 4).
- **A request slot:** the item's icon with its quality mark; the count at the bottom right in the game's number style; with a maximum, the maximum above the count (`requester-chest.png`, the third request: "100" over "100"; the user, 2026-12-23: the top number is the maximum). The game tints an unsatisfied request red; that is the network's state, and the designer leaves it out (§1.3).
- **Clicks:** a click on a slot opens the request editor; a right click clears the slot (one step of undo).
- **The request editor ("Set request",** `set-request.png`), on the requester, buffer, roboport and landing pad; the hub opens Set orbital request instead ([m4-design-space.md](m4-design-space.md) §3), its larger sibling:
  - the title "Set request", with search and close;
  - the item tabs and grid of the item picker (§4.3). The items already requested in this section are tinted dark red; the slot's own item shows selected (orange);
  - the quality row, with the **quality comparator dropdown** on its left (`=` by default), as Set orbital request has it; it writes `quality` and `comparator`;
  - the count row: a minimum box, **one slider with two handles** (minimum and maximum) and a maximum box, which shows "inf." for no maximum; then the green check;
  - a click on an item selects it; the check writes the slot (item, quality, comparator, `count`, `max_count`, and `import_from` as §7 B3) and closes, one step of undo; Esc or close leaves the slot as it was. Opening on a full slot shows its values, as Set orbital request does.
- **Change logistic group** (`change-logistic-group.png`, `change-logistic-group-multiplier.png`), from the pencil:
  - opens beside the pencil, over the building's window (not centred), as the game's does;
  - the title, with search and close;
  - a name box (with the game's rich-text icon button at its right), "×" and the **multiplier** box (`multiplier`, 1 by default and then not written), and a green Enter button, which sets the group and multiplier and closes;
  - under it, the list: "[No group assigned]", then every group, each with the number of sections using it and a red delete button. In the designer the list holds the group names in this blueprint and counts its sections (groups are shared within one blueprint, [m4-design-space.md](m4-design-space.md) §3, decided with the user);
  - **Enter** writes the box's name and multiplier to this section only, one step of undo. A name new to the blueprint gives this section that name, keeping its filters; other sections of the old group keep theirs ([m4-design-space.md](m4-design-space.md) §3). An existing name joins that group (below).
  - **Choosing a row** puts the section in that group and copies the group's filters into it, taken from the first other section in the blueprint (in entity order, then section order) with that name, as space §3 says (if there is none, the filters stay as they are); the box's multiplier is written with it. "[No group assigned]" takes the name off this section, keeping its filters and multiplier.
  - **The multiplier** is a float (`LogisticSection.multiplier`, 1 by default and then not written). Its box takes any number above 0, decimals included (the user, 2026-12-23); the header shows a whole number as is ("5 × ") and a fraction with two decimals ("1.50 × ", `roboport-multiplier-decimal.png`).
  - **It is the section's own,** never carried to other sections of the group, and never multiplied into the slots: a slot shows its count as written (`roboport.png` and `change-logistic-group-multiplier.png` both show 50 at × 1 and × 5). A section with no group shows "5 × [No group assigned]". *(Guess: the game's text for a multiplier without a group.)*
  - **The counts** beside each group are the sections in this blueprint with that name, the constant combinator's included (space §3: one set of names).
  - **Delete** takes the name off every section in the blueprint that has it, keeping their filters and multipliers, one step of undo (the designer's rule: the game's delete acts on the save).
- **Set request on an empty slot:** nothing selected; normal pressed, comparator "="; the minimum box empty and the maximum "inf."; the check greyed until an item is selected. Selecting an item fills the minimum with its stack size (the user, 2026-12-23). The comparator dropdown offers, in the game's order (`quality-comparator.png`), any quality, `>`, `<`, `=`, `≥`, `≤`, `≠`; while the minimum is above 0, only "=" and any quality (the API's `LogisticFilter.min`), as Set orbital request.
- **Items already requested** in the section (tinted red at their own quality) can't be chosen again at that quality: a click does nothing. At another quality they can (the user, 2026-12-23). Choosing the slot's own item edits that slot.
- **Writing** (`request_filters` in the shape of the game's own export, §7 B3; the roboport's too):
  - **Only edits write.** Filters and sections not edited keep every field as they came, including filters without `quality` or `import_from`, `type`, and keys the designer doesn't know. Pressing the check with nothing changed writes nothing and adds no step of undo.
  - An edited filter writes `index`, `name`, `quality` (also "normal") and `comparator` (any quality writes neither), `count`, `max_count` when there is one, and `import_from`: kept as it was while the item is unchanged, otherwise the new item's `default_import_location`, else "nauvis" (the pad and hub set it in their own editor). Every other key the filter came with (`type`, keys the designer doesn't know) is kept.
  - **A new requester or buffer chest** (placed in the designer) writes `request_filters: { sections: [{ index: 1 }] }`, as the game's export does (the user's export of a new requester, 2026-12-23: exactly that, nothing else, so Trash unrequested and Request from buffer chests are off by default); so do a new roboport and a new storage chest (the user's export, 2026-12-23: both wrote exactly `request_filters: { sections: [{ index: 1 }] }`). Clearing the storage chest's one filter, or a section's last request, leaves that section as `{ index: 1 }` (its other fields kept). A building that came with no `request_filters` (an older blueprint) shows one empty section, written only once a slot is set.
  - **"Add section"** writes `{ index: N }` after the last. **Deleting a section** removes it and renumbers the rest from 1, keeping their order; the last section can be deleted, leaving `sections` out; `request_filters` keeps its other fields (the user's export, 2026-12-23: a requester with no sections wrote `request_filters: { trash_not_requested: true }`), and is left out when nothing is left in it.
  - `trash_not_requested` and `request_from_buffers` sit beside `sections` in `request_filters`, false by default and written only when true, as the game writes them (the pad and hub write `request_from_buffers: true`, space §3).

### 4.8 Inventory with a limit

- **Slots:** empty slots, the building's inventory size at its quality, in rows of ten.
- **The limit:** the red **X** button sits after the last open slot, as the game draws it. Slots past the limit are drawn red-tinted, as in the game.
- **Setting it:** clicking a slot sets the limit there. The `bar` value this writes is the game's: the number of open slots, from 0 (§7, B1, answered). Clicking the X when it sits at the end means no limit.
- **The hub's size** is its prototype's `inventory_size` plus each cargo bay's `inventory_size_bonus` in the blueprint (prototype fields).

### 4.9 Ghost cursor selection

The left column of every building window with one (§2 Columns, §7 D), as the game has it (`machine-dialog.png`): the header "Ghost cursor selection", the item tabs and grid of §4.2 (items only, the game's whole list), and the quality row along the bottom.

- **Size and search:** its grid is fourteen slots tall, as `machine-dialog.png` shows it; the window's search button (§2) filters it as §3's search does.
- Clicking an item puts it in the cursor at the row's quality, as the game does: the cursor shows its icon over the window. The cursor is the designer's hand (§3): a building taken here can be placed on the canvas. This row has no check (`machine-dialog.png`): a quality pressed here applies to the next item taken.
- With a module in the cursor, clicking a module slot puts it there; slots it may not go in (§5.1, module rules) ignore the click. Shift+click fills every empty slot.
- A click on the item already in the cursor empties the cursor when the row's pressed quality is the cursor's; at another quality it puts the item in the cursor at the pressed quality. **Q** over a slot acts as a click.
- Right click on a module slot empties it. Right click or Esc with something in the cursor empties the cursor.
- Items that are not modules can be picked, as in the game, but go nowhere yet: fuel and ammunition requests are a later step.
- **Modules from the palette** (the user's test of step 2, 2026-12-22): the palette offers modules in their game group and row (production, modules), as the game's Set ghost cursor does. Taken, a module goes in the cursor, not the hand; nothing is placed. Over the canvas with a module in the cursor: **Ctrl+click** on a machine puts it in every module slot, replacing the modules there (the user, 2026-12-23; one step of undo; a machine that refuses it with its recipe says so); a **click** opens the machine's window with the module still in the cursor, to put it in chosen slots, replacing what is there. Esc or Q empties the cursor; taking a building, a tile brush, a blueprint or a tool replaces it. Closing a window keeps a module in the cursor.
- Each module put in or taken out is one step of undo; a Shift+click fill is one step.

## 5. Per type

Each entry gives three things:
- the **main window** under the picture, top to bottom;
- the **circuit panel**'s Input and Output parts;
- the **logistic panel**.

Every inventory the game shows (fuel, source, result, science packs, ammunition, robots, trash) is drawn as empty slots in its place, even where an entry doesn't name it. Field names are the blueprint's (checklist). "Game screenshot" names the research crop the entry is checked against.

**Mods' buildings** take the entry for their prototype type, unless the mod replaces that type's window. **A mod building whose window the mod replaces** (its `on_gui_opened` opens its own window, ghost included) never gets its type's window, since that window would offer settings the game never shows for it. The Ratio mod replaces every one of its buildings' windows (its `control.lua`, `on_gui_opened`; checked 2026-12-22):
- `ratio-combinator` (an `arithmetic-combinator`) and the billboards `ratio-billboard-medium`, `-large` and `-xl` (lamps) open the mod's Ratio window: their program (`tags.ratio_source`) as text, and the Game alerts box. That window gets its own page, written and agreed before M4 plan step 10. Until then they take the fallback window (§5.12).
- `ratio-wagon-reader` (a `constant-combinator`) opens the mod's read-only window, so signals can never be set on it. It takes the fallback window.

All of them keep their fields as they are. The user's other mods (Railnet Health, Factory Stats) replace no building's window.

### 5.1 Crafting machines (assembling machines, chemical plant, refinery, centrifuge, foundry, biochamber, ...)

- **No recipe:** the window *is* the recipe picker, titled "Select a recipe for <machine>". It has the recipe tabs and rows of §4.2 (only recipes the machine can make), and an **"Ingredient quality"** row at the bottom with a confirm button (`recipe_quality`), greyed here, as no recipe is set yet. It works as §4.2: clicking a recipe writes `recipe` and `recipe_quality` (at the pressed ingredient quality; one step of undo) and turns the window into the machine's window.
- **With a recipe** (`machine-dialog.png`, §7 A3 answered): the window is the machine's own window. Left column: Ghost cursor selection (§4.9). Right column, top to bottom:
  - picture;
  - the **recipe row**: the recipe's icon (with its quality mark) and name, and on the right a **gears button** that reopens "Select a recipe" (clicking a recipe there changes `recipe` and `recipe_quality`; the check changes only `recipe_quality`, §4.2). To clear the recipe: in that picker, a click on the current (highlighted) recipe, with the pressed ingredient quality the recipe's (§4.2), clears `recipe` and `recipe_quality`; the window then goes back to the "No recipe" picker. (How the game clears a ghost's recipe is §7, C; this is the designer's way until then, as step 2 built it.)
  - a rule; the **crafting row**: the ingredient slots, a progress bar at 0 %, the result slot (all still);
  - a rule; the **module slots** (filled from the left column, §4.9).
- **Module rules:** a module goes in only if both the machine and the recipe allow it: its category (`allowed_module_categories` on each) and each good effect (the machine's `allowed_effects`, the recipe's allow flags). Already built and checked against all 421 of the game's `set_recipe` and `can_insert` answers in Factorio 2.1 (step 2; `MachineRules`). Changing the recipe to one a placed module does not suit takes that module out, as the game does on a built machine and on a ghost (§7, B5, answered). The slot count follows quality only where a machine sets `quality_affects_module_slots`; none in the game's data does, and the rule is read from the data so mods are covered.
- **Fixed recipe** (captive biter spawner): placing writes the recipe the game writes (`biter-egg`, checklist). No picker opens; the window shows the recipe still.
- **Inventories:** fuel slots on burner machines (still).
- **Circuit, Input:**
  - Enable if, with its condition;
  - Set recipe.
- **Circuit, Output:**
  - Read contents, with Include in crafting under it (ticked by default);
  - Read fuel (burner machines only);
  - Read ingredients;
  - Read recipe finished, with a Control signal slot;
  - Read working, with a Control signal slot.
- **Logistic:** Connect; Enable if + condition.
- Game screenshot: `assembling-machine-2` (no recipe).

### 5.2 Furnaces, recycler

As 5.1 without a recipe picker: the window shows the picture, the source and result slots (and fuel on stone and steel furnaces), then the module slots. The circuit Input has no Set recipe. Read fuel is on stone and steel furnaces.

### 5.3 Inserters

- **Main**, top to bottom:
  - picture; the hand slot (still, empty); a rule;
  - **Use filters** checkbox, with the **Whitelist ◯ Blacklist** switch under its label and **five filter slots** on the right (item picker, with quality); a rule;
  - **Override hand size** checkbox, slider and number box; a rule;
  - **Spoiled priority** checkbox, with **Spoiled first / Fresh first** radios on the right.
- **Circuit, Input:**
  - Enable if + condition;
  - Set filters;
  - Set hand size, with a Control signal slot (S).
- **Circuit, Output:** Read hand contents, with Pulse / Hold radios under it.
- **Logistic:** Connect; Enable if + condition.
- Not edited, kept: `pickup_position` and `drop_position` (adjustable inserters, a mod's feature; the game writes them only when moved).
- Game screenshots: `fast-inserter`; the pass 7 inserter, unwired and wired.

### 5.4 Belts, splitters

- **Belt:**
  - Main: picture only.
  - Circuit, Input: Enable if + condition.
  - Circuit, Output: Read belt contents, with Pulse / Hold / Hold (all belts) radios.
  - Logistic: Connect; Enable if.
  - **The reader's rails** (the user's test of step 2): the game draws its `belt_reader` sprites (each belt type's `belt_animation_set`) along the belts a reader reads. **Which belts "Hold (all belts)" reads**, from `tools/belt-probe` (2026-12-22, items on each belt read back through the wire): the belt line joined head to tail, through turns, underground pairs and belt tier changes, round a loop; it ends at a splitter or lane splitter, which belongs to the line coming in (the belts after it are another line); belts side-loading onto it are a line of their own, and a side-loading line does not read the belt it feeds. Two readers on one line read the same belts. **How the game draws them**, from its own screenshots (`tools/belt-probe/capture.lua`, 16 layouts, kept in `C:\My\factorio\game-reference\belt-reader`, never in the repo): only on a reader with a circuit wire attached; Pulse and Hold put the yellow box on the reader belt alone; Hold (all belts) puts the box on the reader and rails along both edges of every other belt of its line, curved round turns, with posts; underground belts and splitters draw none, though they are read. **Built 2026-12-22** (`BeltReaders`, `BeltArt.Reader` and `Frame`), matched piece by piece against 28 of the game's screenshots: every wired belt takes the game's frame (`connector_frame_sprites`), row by shape (1 east–west, 2 north–south; a turn by the two sides it joins: 3 south and east, 4 south and west, 5 north and east, 6 north and west), column by state (0 wired, 1 enable or disable, 2 reading, 3 both), and wires attach at that row's `circuit_connector` points; the reader sheet's pieces are 0–3 the rail along a tile's top, right, bottom and left edge, 4–7 the reader's box, 8–11 a turn's outer arc, 12–15 caps. A straight belt takes its two side edges, and where its rail stops, the cap of the opposite side on the tile beyond (as a belt's end pieces); a turn takes its outer arc and the caps of the two sides it joins.
- **Splitter:**
  - Main: picture; **Input priority** checkbox and **Left ◯ Right** switch; a rule; **Output priority** checkbox and **Left ◯ Right** switch, with the **Filter** slot on the right.
  - Circuit, Input only:
    - Set input side, with Left and Right conditions (their panel defaults I < 0 and I > 0 are shown, not written);
    - Set output side, Left and Right (O);
    - Set filter.
- Game screenshots: `transport-belt`, `splitter`.

### 5.5 Chests

Every chest's window has Ghost cursor selection at its left (§4.9, §7 D) and, at its right, the picture, then the inventory with its limit (§4.8).

- Not edited, kept, on every chest: `filters` (inventory slot filters; the game's chest window has none, and scripts and mods set them, checklist). The storage chest's one filter is written in `request_filters`, below.
- Logistic chests are told apart by the game data's `logistic_mode` (requester, buffer, storage, active-provider, passive-provider), not by name, so a mod's chests get their window too.
- **Wooden, iron and steel chests:**
  - Main: picture; inventory with limit (§4.8).
  - Circuit, Output only: Read contents (ticked); Read empty slots, with an Output signal slot (E).
- **Requester chest** (`requester-chest.png`):
  - Main, after the inventory and a rule: the **Logistic requests** header (the game's status light at its right is left out); a click on a header's pencil follows §4.7; **Trash unrequested** (`trash_not_requested`); **Request from buffer chests** (`request_from_buffers`); the section block (§4.7); then **Trash slots**, the prototype's `trash_inventory_size` (20: two rows of ten) with the trash icon, still.
  - Circuit, Input: Enable if + condition; Set requests.
  - Circuit, Output: Read contents (ticked); Read empty slots, with its signal (E).
- **Buffer chest** (`buffer-chest.png`): as the requester, without Request from buffer chests.
- **Storage chest** (`storage-chest.png`):
  - Main, after the inventory and a rule: the **Logistic filters** header (its status light left out) and the prototype's `max_logistic_slots` filter slots (1; the item picker, §4.3, at the row's quality; a right click clears it). Written as one section with one filter: `count: 1`, `comparator: "="`, `quality`, `import_from` (§7 B3).
  - Circuit: as the requester, without Set requests.
- **Active and passive provider:** picture; inventory with limit. Circuit as the storage chest.
- Game screenshots: `requester-chest`, `buffer-chest`, `storage-chest` (and `iron-chest`, the step 2 chest).

### 5.6 Roboport

- **Main** (`roboport.png`): Ghost cursor selection at the left (§4.9); at the right the picture; the robot slots and the repair-pack slots, each a row of ten whose first `robot_slots_count` and `material_slots_count` slots (7 and 7) are usable and the rest greyed, as the game draws them, still and empty (what is in them is state, not in a blueprint); then **Robot requests** with the game's info mark, whose tooltip reads "Requests worker robots from other roboports to station in this roboport.", and the section block (§4.7). No trash and no checkboxes. Its Set request offers the robots only, construction and logistic robots (items placing a `construction-robot` or `logistic-robot`; the user, 2026-12-23).
- **Circuit, Output only:**
  - Mode of operation radios: None / Read logistic network contents / Read logistic network requests;
  - Read robot statistics, with five signal slots: Available logistic bots (X), Total logistic bots (Y), Available construction bots (Z), Total construction bots (T), Roboports in network (R).
- Game screenshot: `roboport`.

### 5.7 Train stop, rail signals

- **Train stop:**
  - Header row (§2): name (editable, pencil); colour (eyedropper and swatch).
  - Main: picture; **Enable train limit** checkbox, slider and number box; **Priority** slider and number box (50 by default). The game's "Trains on the way / Trains with this stop" tabs are left out, as a blueprint holds no trains.
  - Placing writes the empty name the game writes (checklist).
  - Circuit, Input:
    - Enable if + condition;
    - Send to train (ticked);
    - Set train limit, signal (L);
    - Set priority, signal (P).
  - Circuit, Output:
    - Read train contents;
    - Read stopped train, signal (T);
    - Read train count, signal (C).
  - Logistic: Connect; Enable if + condition.
- **Rail signals:**
  - No main settings.
  - Circuit, Input: Close signal + condition.
  - Circuit, Output: Read signal, with red, yellow and green signal slots (blue too on chain signals).
  - Rail placement is M5. `rail_layer` (ground or elevated) is set by placing them, in M5, and kept as it is until then.
- Game screenshot: `train-stop`.

### 5.8 Space: cargo landing pad, platform hub, asteroid collector, silo

- **Landing pad and hub:** their own page, [m4-design-space.md](m4-design-space.md): columns, circuit panels, request sections and groups, the "Set orbital request" editor, and the hub's route plan (shown still in M4, edited in M5).
- **Asteroid collector:**
  - Main: picture; chunk filter slots (asteroid chunk picker); the result inventory (still).
  - Not edited, kept: `result-inventory`, written by the game.
  - Circuit: Enable if; Set filters; Read contents, with Include hands (ticked).
  - Logistic: Connect; Enable if.
- **Rocket silo:**
  - Main: picture; the silo's inventory slots (still); module slots; Automatic requests from space platforms (`use_transitional_requests`).
  - Not edited, kept: `recipe` and `recipe_quality` are fixed (`rocket-part`) and written on placing, as the spawner's (§5.1); `launch_to_orbit_automatically` has no control in the 2.1 window (checklist).
  - Circuit, Output only: Mode of operation radios; Read launched, signal (R).
- Game screenshots: `cargo-landing-pad`, `space-platform-hub`, `rocket-silo`.

### 5.9 Power, fluids, heat, defence, other

Each follows the checklist's rows, with the picture and the game's sections:

- **Power switch:** picture; the **State** section, with its switch (Off ◯ On; `switch_state`, off by default, always written by the game). Circuit, Input only: Enable if. Logistic.
- **Accumulator:** picture. Circuit, Output only: Read charge (ticked), signal (A).
- **Boiler / heat exchanger:** picture; fuel slots (boiler, still). Circuit, Input: Enable if. Boiler Output: Read fuel. Logistic.
- **Reactor, heating tower, heat pipe:** picture; fuel slots (reactor, heating tower; still). Circuit, Output only: Read fuel (reactors); Read temperature, signal (T).
- **Pipe, pipe to ground, storage tank:** picture. Circuit, Output only: Mode of operation radios (None / Read contents / Read pipeline contents); Read temperature, signal (T).
- **Pump:** picture; fluid filter slot (fluid picker). Circuit, Input only: Enable if; Set filter. Logistic.
- **Offshore pump:** picture. Circuit, Input only: Enable if. Logistic.
- **Mining drills:**
  - Main: picture; module slots; resource filter slots with Whitelist ◯ Blacklist, only on a drill whose prototype has `filter_count` above 0. No drill in the 2.1 game data does, so the slots appear only on a mod's drill.
  - Circuit, Input: Enable if.
  - Circuit, Output: Read resources (ticked), with This miner / Entire patch radios.
  - Logistic.
- **Labs:**
  - Main: picture; science-pack slots (still); module slots.
  - Circuit, Input: Set research, with its conditions (layout §7, C).
  - Circuit, Output: Read contents; Read research cost; Read technology level, signal (L).
- **Agricultural tower:**
  - Main: picture.
  - Circuit, Input: Enable if; Enable harvesting + condition; Enable planting + condition (layout §7, C).
  - Circuit, Output: Read contents.
  - Logistic.
- **Turrets:**
  - Main: picture; ammo slots (still, ammo turrets); the **Target priorities** row of slots (target picker); Ignore unlisted targets.
  - Circuit, Input: Enable if; Set priority list; Set ignore unlisted targets + condition.
  - Circuit, Output: Read ammunition (not on laser and tesla turrets).
  - Logistic.
- **Artillery turret:** Auto targeting (ticked). Circuit: Enable if; Read ammunition (ticked). Logistic.
- **Land mine:** circuit Enable if. Logistic.
- **Radar:** picture. Circuit: Mode of operation (Surface / Universe) and the channel for Universe (layout §7, C).
- **Lamp:**
  - Header row (§2): the colour eyedropper and swatch.
  - Main: picture; **Always on**.
  - Circuit, Input only: Enable if; Use colors, with Color mapping / Color components (Red, Green, Blue signal slots) / Packed RGB (RGB slot) radios.
  - Logistic.
  - Game screenshot: `small-lamp`.
- **Wall beside a gate:** circuit only: Open gate + condition; Read sensor, with its signal (G by default, not written). Wiring it writes `circuit_open_gate: true` and `circuit_read_sensor: false`, and a wall with no gate beside it takes no wire (§7, B4, answered).

### 5.10 Combinators, speaker, display panel (no side panel)

Frame: title and close only. Under the title comes the **Input / Output connection bar**, then the picture, then the entries below.

- **Constant combinator:**
  - **Output** label and the **Off ◯ On** switch;
  - sections (§4.7, any signal type);
  - "Add description".
- **Arithmetic combinator:**
  - **Input** (left): ☑R ☑G, first slot; the operation dropdown (`*` by default; `+ - * / % ^ << >> AND OR XOR`); ☑R ☑G, second slot (signal or constant).
  - **Output** (right): the output slot.
  - The "Input signals" / "Output signals" rows (still, empty).
  - "Add description".
- **Decider combinator:**
  - **Conditions** (left): each row is ☑R ☑G, first slot, comparator, ☑R ☑G, second slot, delete ×. Rows after the first are joined by an And/Or choice. "+ Add condition" ends the list.
  - **Outputs** (right): each row is a slot, then "1" (a constant, editable) or "Input count" radios (Input count by default), with ☑R ☑G for the input count, and delete ×. "+ Add output" ends the list.
  - **Else outputs**, added with "+ Add else".
  - The input and output signal rows (still, empty).
  - "Add description".
  - Placing a decider writes one empty condition and one empty output, as the game does (checklist).
- **Selector combinator:**
  - the **Mode of operation** dropdown, with its one-line explanation under it;
  - the mode's own settings: Select input has an Index comparator and value, and Sort descending ◯ Sort ascending; Count inputs has an output signal; Random input has an interval; the other modes are §7, C;
  - "Add description".
- **Programmable speaker:**
  - **Circuit connection settings**: condition; Signal value is pitch; Stop playing sounds; a rule; volume signal slot; Signal value is volume.
  - **Sound settings**: Volume slider; Playback mode radios (Local / Surface / Universe); Category/Instrument dropdown; Sound/Note dropdown; Allow polyphony.
  - **Show alert** checkbox; alert icon slot and message; Show icon on map (ticked).
- **Display panel:**
  - Always show in "Alt-mode"; Show tag in chart.
  - **Not wired:** an icon slot and a text box with the game's confirm button.
  - **Wired:** a list of messages, each an icon, text and condition; "Add new message".
  - This is the one window that changes with a wire, as the game's does.
- Game screenshots: `constant-combinator`, `arithmetic-combinator`, `decider-combinator`, `selector-combinator`, `programmable-speaker`, `display-panel`.

### 5.11 Nothing to set

A click on any of these shows the window with the picture (and modules where it takes them), so the user sees there is nothing more:
- electric poles; beacons (picture and module slots);
- engines, turbines, solar panels, fusion, lightning;
- thrusters, rails, cargo bays, underground belts;
- gates (checklist: none); walls not beside a gate; plants; tiles.

**Rolling stock** (locomotives and wagons: fuel, filters, schedules) is M5, with trains, as the M4 plan says.

### 5.12 Coverage: every type, its entry and the game's window

**Approved by the user, 2026-12-22**, after seven review rounds.

The game data names no window: the engine picks a building's window from its prototype **type**. The runtime API lists the game's windows (`defines.relative_gui_type`, 79 names), and its `BlueprintEntity` lists, type by type, the fields a blueprint stores (local `doc-html/runtime-api.json`, Factorio 2.1). This table joins the two:
- every type the palette can place (read from the user's game data, 2026-12-22);
- every other type a blueprint can hold settings for;
- the entry above that covers it.

The **game window** column pairs a type with the API name that matches it, by name only. *(Guess where marked "?": no API name matches the type plainly.)* The **fields** column is the API's list for that type, beyond the fields every entity has (`entity_number`, `name`, `position`, `direction`, `mirror`, `quality`, `items`, `tags`, `wires`, `burner_fuel_inventory`). A field listed here that its entry does not mention is kept as it is and not edited in M4; the entries name these (chests, asteroid collector, silo, inserter, rail signals).

| Type | Entry | Game window | Fields a blueprint stores |
|---|---|---|---|
| `assembling-machine` | §5.1 | `assembling_machine_gui`; `assembling_machine_select_recipe_gui` (No recipe) | `recipe`, `recipe_quality`, `control_behavior` |
| `furnace` | §5.2 | `furnace_gui` | `control_behavior` |
| `inserter` | §5.3 | `inserter_gui` | `use_filters`, `filter_mode`, `filters`, `override_stack_size`, `spoil_priority`, `pickup_position`, `drop_position`, `control_behavior` |
| `transport-belt` | §5.4 | `transport_belt_gui` | `control_behavior` |
| `splitter` | §5.4 | `splitter_gui` | `input_priority`, `output_priority`, `filter`, `control_behavior` |
| `container` | §5.5 | `container_gui` | `bar`, `filters`, `control_behavior` |
| `logistic-container` | §5.5 | `container_gui` ? | `bar`, `filters`, `request_filters`, `control_behavior` |
| `roboport` | §5.6 | `roboport_gui` | `request_filters`, `control_behavior` |
| `train-stop` | §5.7 | `train_stop_gui` | `station`, `color`, `manual_trains_limit`, `priority`, `control_behavior` |
| `rail-signal`, `rail-chain-signal` | §5.7 | `rail_signal_base_gui` | `rail_layer`, `control_behavior` |
| `cargo-landing-pad` | §5.8, space page | `cargo_landing_pad_gui` | `bar`, `request_filters`, `control_behavior` |
| `space-platform-hub` | §5.8, space page | `space_platform_hub_gui` | `bar`, `request_filters`, `request_missing_construction_materials`, `providing_to_other_platforms`, `control_behavior` |
| `asteroid-collector` | §5.8 | `asteroid_collector_gui` | `chunk-filter`, `result-inventory`, `control_behavior` |
| `rocket-silo` | §5.8 | `rocket_silo_gui` | `recipe`, `recipe_quality`, `launch_to_orbit_automatically`, `use_transitional_requests`, `control_behavior` |
| `power-switch` | §5.9 | `power_switch_gui` | `switch_state`, `control_behavior` |
| `accumulator` | §5.9 | `accumulator_gui` | `control_behavior` |
| `boiler` | §5.9 | `boiler_gui` | `control_behavior` |
| `reactor` | §5.9 | `reactor_gui` | `control_behavior` |
| `heat-pipe` | §5.9 | `heat_pipe_gui` | `control_behavior` |
| `pipe`, `pipe-to-ground`, `storage-tank` | §5.9 | `pipe_gui` ? | `control_behavior` |
| `pump` | §5.9 | `pump_gui` | `fluid_filter`, `control_behavior` |
| `offshore-pump` | §5.9 | `pump_gui` ? | `control_behavior` |
| `mining-drill` | §5.9 | `mining_drill_gui` | `filter`, `control_behavior` |
| `lab` | §5.9 | `lab_gui` | `control_behavior` |
| `agricultural-tower` | §5.9 | `agriculture_tower_gui` | `control_behavior` |
| `ammo-turret`, `electric-turret`, `fluid-turret`, `turret` | §5.9 | `turret_gui` | `priority-list`, `ignore-unprioritised`, `control_behavior` |
| `artillery-turret` | §5.9 | `turret_gui` ? | `artillery_auto_targeting`, `control_behavior` |
| `land-mine` | §5.9 | `generic_on_off_entity_gui` ? | `control_behavior` |
| `radar` | §5.9 | `radar_gui` | `control_behavior` |
| `lamp` | §5.9; by name, the Ratio billboards (`ratio-billboard-medium`, `-large`, `-xl`) take the Ratio page (step 10), the fallback until then (§5, Mods' buildings) | `lamp_gui` | `always_on`, `color`, `control_behavior` |
| `wall` | §5.9 beside a gate; §5.11 otherwise | `wall_gui` | `control_behavior` |
| `constant-combinator` | §5.10; by name, `ratio-wagon-reader` takes the fallback (§5, Mods' buildings) | `constant_combinator_gui` | `player_description`, `control_behavior` |
| `arithmetic-combinator` | §5.10; by name, `ratio-combinator` takes the Ratio page (step 10), the fallback until then (§5, Mods' buildings) | `arithmetic_combinator_gui` | `player_description`, `control_behavior` |
| `decider-combinator` | §5.10 | `decider_combinator_gui` | `player_description`, `control_behavior` |
| `selector-combinator` | §5.10 | `selector_combinator_gui` | `player_description`, `control_behavior` |
| `programmable-speaker` | §5.10 | `programmable_speaker_gui` | `parameters`, `alert_parameters`, `control_behavior` |
| `display-panel` | §5.10 | `display_panel_gui` | `text`, `icon`, `always_show`, `show_in_chart`, `control_behavior` |
| `beacon` | §5.11 | `beacon_gui` | none (modules are `items`) |
| `electric-pole` | §5.11 | `electric_network_gui` ? | none |
| `generator`, `solar-panel`, `fusion-generator`, `fusion-reactor`, `lightning-attractor` | §5.11 | `entity_with_energy_source_gui` ? | none |
| `thruster`, `cargo-bay`, `gate`, `plant` | §5.11 | none ? | none |
| tiles (palette items that place a tile, not an entity) | §5.11 | none ? | not entities: a blueprint's `tiles` |
| `underground-belt` | §5.11 | none ? | `type` (entrance or exit, set by placing) |
| rails: `straight-rail`, `half-diagonal-rail`, `curved-rail-a`, `curved-rail-b`, `elevated-straight-rail`, `elevated-half-diagonal-rail`, `elevated-curved-rail-a`, `elevated-curved-rail-b`, `rail-ramp`, `rail-support` | §5.11 | none ? | none (rails are M5) |
| `legacy-straight-rail`, `legacy-curved-rail` (1.1 rails, no item places them) | the fallback | none ? | none |
| `locomotive`, `cargo-wagon`, `fluid-wagon`, `artillery-wagon` | M5; the fallback in M4 | `train_gui` | `orientation`, `color`, `copy_color_from_train_stop`, `enable_logistics_while_moving`, `grid`, `stock_connections`; locomotives `schedule`; cargo wagons `inventory`; artillery wagons `artillery_auto_targeting` |
| `car`, `spider-vehicle` | M5 (proposed, below); the fallback in M4 | `car_gui`, `spider_vehicle_gui` | `orientation`, `grid`, `trunk_inventory`, `ammo_inventory`, `request_filters`, `driver_is_main_gunner`, `selected_gun_index`, `enable_logistics_while_moving`; spidertrons also `color`, `label`, `automatic_targeting_parameters` |
| `construction-robot`, `logistic-robot` | not offered (below) | none | none |
| everything else (below) | the fallback | per type | per type |

**Rolling stock and vehicles:** a click on one in M4 shows the fallback window, and its fields are kept as they are, as the round-trip rule asks. Rolling stock is in the palette today. **Proposed:** the car, tank and spidertron go to M5 with rolling stock, whose fields they share: `orientation` (placed at any angle, not by direction), `grid` and inventories. Until then the palette leaves them out, as it does today (`NotInBlueprints` in `Prototypes.cs`). That code's reason, "blueprints hold no cars or spidertrons", is wrong: the API stores fields for both. The comment is corrected in §9 step 2, and M5 adds them to the palette.

**Robots:** a robot's item places it in the game, but the palette offers none (as today: they fly off at once). A blueprint the game makes never holds one (§7 B7, answered by the unattended run, 2026-12-22).

**The fallback** covers every type without an entry. That includes the editor's own types (`infinity-container`, `infinity-pipe`, `infinity-cargo-wagon`, `linked-container`, `linked-belt`, `proxy-container`, `heat-interface`, `electric-energy-interface`, `lane-splitter`), `loader` and `loader-1x1`, the 2.1 `valve`, and any type a mod adds. Its window has:
- the frame (§2);
- the building's picture;
- the module slots, if it takes modules;
- one line: "Its settings are kept as they are; this designer doesn't edit them yet."

None of the fields in its row are touched, so they round-trip. A type later gets its own entry only by an update to this table.

**The fallback window's** title follows §2: the game's locale name when the designer reads locale, otherwise the prototype name as words, for a mod's type too. It takes modules when its prototype has `module_slots` above 0.

**Kept honest by a test:** the designer holds this table as code, one row per type. A test reads the game data and checks two directions:
- every placeable type has a row. "Placeable" uses the palette's own rule (`ReadPalette`): a non-hidden item whose `place_result` is an entity. Tile items are skipped, as they have their own row. Types whose only items are hidden (e.g. the hub, `burner-generator`, valves, loaders and the editor's types) need no row: they take the fallback unless they have one, as the hub does;
- rows can name a prototype as well as a type, for the exceptions of §5's Mods' buildings (`ratio-combinator`, the three Ratio billboards, `ratio-wagon-reader`);
- every type in the API's `BlueprintEntity` variant groups has a row or is in the fallback list above, so a new API version can't add a type silently. The same test runs on a mod's data through the user's dump. This is §9 step 2's first piece of work.

## 6. Wiring

- **Red wire** and **Green wire** on the toolbar (as built):
  - Click a building, then another; the wire goes on from the second.
  - A click on a pair already joined removes that wire.
  - On a combinator, the half clicked picks its side.
  - Reach is the game's (`CircuitWiring`, checked against `can_wire_reach` and `get_max_circuit_wire_distance` for every building, with quality).
- A wire added by hand adds the fields the game adds once wired (Principle 6), in the same step of undo. Each type's fields are added when its panel is built (§9).
- Copper wire by hand (between poles, and a power switch's two sides) and wires drawn sagging with shadows stay in M4 plan step 9.

## 7. To confirm before building

**A. Asked of the user, one at a time** (all four answered 2026-12-20; A2 corrected 2026-12-22):

1. ~~The second slot of a condition: how the game sets a constant there.~~ Answered (user's screenshot `select-signal/selector-with-constant.png`): the signal picker with an "Or set a constant" panel at the bottom (§4.4).
2. ~~The signal picker's green check: what it confirms.~~ Answered by the user. First answer (2026-12-20): the picker's OK, for both the signal and its quality. **Corrected by the user, 2026-12-22:** in the signal and recipe pickers a click on a slot takes it, and the check only confirms quality (§4.2). The palette follows the game's Set ghost cursor: a click selects, a double-click or the check takes and closes (§3). Set orbital request's check writes its whole form ([m4-design-space.md](m4-design-space.md) §3).
3. ~~A crafting machine's window with a recipe set (layout of recipe, modules).~~ Answered by the user with `machine-dialog.png`: the machine's own window, a gears button to reopen the recipe picker, and the Ghost cursor selection panel for modules (§4.9, §5.1).
4. ~~Whether the circuit and logistic panels can be open at the same time.~~ Answered by the user: they coexist, circuit always on top; closing it slides logistic to the top edge (§2).

**B. Checked by one unattended game run before step 2 of §9** (exports only, no screenshots):

1. `bar`: the value written after limiting a chest to N open slots.
2. Taking the last wire away: which `control_behavior` fields the game keeps.
3. The exact shape of `request_filters` and `sections` for requester, buffer, landing pad, hub, roboport and the constant combinator, with a count, a max, a group and a multiplier; and which types' section headers show a multiplier (`LuaGuiElement` reads of the open window, not screenshots).
4. A wall beside a gate: whether `can_wire_reach` lets a wire reach it, and the `output_signal` it writes once wired (G in the game's panel?).
5. A machine with modules whose recipe is changed to one they do not suit: whether the game removes them from the ghost's requests.
6. The landing pad and hub items: [m4-design-space.md](m4-design-space.md) §6 B1 to B3.
7. Robots: whether a blueprint the game makes can hold a construction or logistic robot (§5.12).

**Results of the unattended run, 2026-12-22** (`tools/m4-probe`, Factorio 2.1 with Space Age; the game's own export strings, read back with the decoder):

1. **`bar` is the number of open slots,** counted from 0: a chest limited to no open slots writes `bar: 0`, to five writes `bar: 5`. (The API's `set_bar(n)` takes the first red slot, 1-based, so it is one more.) No limit: no `bar`.
2. **Taking the last wire away keeps everything.** An inserter, a belt, a lamp and an assembling machine each wrote exactly the same `control_behavior` before and after their only wire was removed. The designer keeps it too. Keys as the game writes them: `circuit_enabled` (not `circuit_enable_disable`), a belt's read contents as `circuit_read_hand_contents` with `circuit_contents_read_mode: 0`, an assembler's as `set_recipe` and `read_contents`.
3. **The shape of request sections**, the same on the requester, buffer, landing pad and hub:
   - `request_filters: { sections: [...], request_from_buffers }`. Each section is `{ index, filters, multiplier, group, active }`, each field written only when it isn't its default: multiplier 1, no group, active.
   - Each filter is `{ index, name, quality, comparator: "=", count, max_count }`, plus on the pad and hub `minimum_delivery_count`, `import_from` and `request_from`.
   - The requester, buffer, landing pad and constant combinator each start with an **empty first section**, `{ index: 1 }`, which the game writes. The hub's starter pack starts with two, the second `active: false`.
   - The constant combinator's sections sit one level deeper: `control_behavior: { sections: { sections: [...] } }`. Its filters carry no comparator when the signal has no quality (a virtual signal).
   - ~~**The storage chest's filter** is written as one section holding one filter with `count: 0`~~ (a script's write; the game's window writes `count: 1`, below), with `import_from` (`"nauvis"`).
   - **Corrected by the user's export from the game's own windows (2026-12-23;** the run above set requests by script, which wrote less): every request set in a window carries **`quality` (the request's own quality, written even when it is `"normal"`), `comparator: "="` and `import_from`**, on the requester, buffer and storage chest too, not only the pad and hub. `import_from` is the item's `default_import_location` (yumako and jellynut soil `gleba`, ice platform `aquilo`, tesla ammo `fulgora`), or `"nauvis"` when it has none. `max_count` is written only when a max is set. The storage chest's filter is `count: 1`, not 0. A section holding requests has no other fields (`{ index: 1, filters }`); the active and passive provider write nothing. The designer writes requests and the storage filter this way.
   - ~~**Still open, to §7 C:** which section headers show a multiplier; and the roboport's Robot requests~~: both answered by the user's screenshots and export of 2026-12-23 (§4.7).
4. **A wall beside a gate takes a wire.** On wiring, the game writes `control_behavior: { circuit_open_gate: true, circuit_read_sensor: false }`. The output signal, G (`signal-G`), is the default and isn't written. **A wall with no gate beside it has no circuit connector at all**, although `can_wires_reach` answers true: the wire tool skips it.
5. **Modules that don't suit a new recipe are taken out,** on a built machine and on a ghost alike. On a ghost, its whole `items` request goes; changing an assembler from gear wheels to iron chests removed all four productivity modules.
6. The landing pad and hub: [m4-design-space.md](m4-design-space.md) §6, results.
7. **Robots never go into a blueprint.** A blueprint made over a construction robot, a logistic robot and a chest held only the chest. The palette leaves robots out, as it does today.

**C. Asked of the user when that type is built** (one screenshot each, only then):
- ~~colour swatch and eyedropper (lamp)~~: answered with `color-picker.png` (§4.6, Colour);
- ~~the request editor on the requester, buffer and roboport~~: answered with `set-request.png` (§4.7);
- labs' Set research;
- radar;
- the selector's other modes;
- the agricultural tower's conditions;
- the turret target picker's tabs;
- ~~which ghost windows show Ghost cursor selection~~: every window with a left column, as from the map view (§7 D);
- ~~which logistic section headers show a multiplier~~: every header, as "N × name" when it is not 1; it is set in Change logistic group (§4.7);
- ~~the roboport's Robot requests: what the game writes~~: the requester's shape, `import_from` set (the user's export, 2026-12-23);
- whether a click on a ghost with nothing to set (§5.11; a wall not beside a gate among them), or on a fallback type (§5.12), opens a window at all, and what it shows;
- the landing pad and hub items, [m4-design-space.md](m4-design-space.md) §6 C;
- how the game clears a ghost machine's recipe.

**D. Raised by the screenshots of 2026-12-23** (answered by the user the same day):
- **Ghost cursor selection is the map view's column.** The game shows it in place of the Character inventory when the player opens a window from the map view (`roboport.png`), and the Character inventory when standing by it (`roboport-with-character.png`). The designer has no player and no inventory, so it is always as the map view: **every building window whose game window has a left column shows Ghost cursor selection** (§2, §4.9). Types with no left column in the game (combinators, display panel, speaker, §5.10) and the hub keep none; every other building window has it, with the title bar's search button that goes with it. The windows built in step 2 (inserter, belt, lamp, iron chest) gain it in step 3.

## 8. What is kept from the work so far

- **Kept as built and tested:**
  - the blueprint side: `SignalId`, `Condition`, `Networks`, `ControlBehavior`;
  - the signal catalogue;
  - wire reach and the wire tool;
  - the combinator arrow;
  - quality reach for poles.
- **Kept with corrections:** circuit panel types (`CircuitPanels`). Train stop, asteroid collector and artillery need Logistic = true; check each row against §5.
- **Rebuilt to this specification:**
  - the settings window and its side panels (step 2's window and step 3's panels);
  - the signal picker's window;
  - the module list, replaced by Ghost cursor selection (§4.9);
  - quality, moved to the palette.

## 9. Order of work, once approved

Each step names the M4 plan steps it covers. Once this spec is approved, the plan changes in two places:
- its step 2 line, "quality", moves to the palette (§3);
- its step 9 keeps copper wire by hand and sagging wires. Red and green by hand are built, and adding the game's fields on wire moves into each type's panel.

1. **Quality in the palette** (§3); quality out of the window. (Plan step 2, corrected.) Built 2026-12-22 as a row in the docked palette, without the check: pressing a quality there changes the hand at once. Step 1b replaces it.
1b. **The palette as a floating window** (§3): the picker window of §4.2 built once, with its tabs, grid, search, quality row and check, and used first as the palette, with its keys, placement and the one-window-at-a-time rule. The quality saved by step 1 (`HandQuality` in settings.json) is removed: the row starts at normal on every opening. Step 2's pickers reuse it.
2. **The coverage table as code and its test (§5.12), with `NotInBlueprints`' wrong comment corrected; the frame (§2), the shared controls (§4.1 to 4.6), the pickers (§4.3) and Ghost cursor selection (§4.9).** Shown on the inserter, belt, lamp, chest and assembler (§5.1, 5.3 to 5.5, lamp), each compared with its game screenshot, with their circuit and logistic panels and the fields added on wire. (Plan steps 3, 5 and 6 for these types.) **Built and tested by the user 2026-12-22** (the test blueprints in the library's `Step 2 tests`; its fixes: recipe pickers select first, Q empties the cursor, modules in the palette with Ctrl+click, the lamp's colour flyout, ingredients at the recipe's quality): `WindowCoverage` and its tests; `WiredDefaults` (the game's fields on a building's first wire, from the research exports); the frame, shared controls, `PickerGrid` (every picker, the recipe window and Ghost cursor selection) and the five types. Every other type shows the fallback window, with its module slots, until its step. Guesses to check in the game: ~~an inserter filter at a quality other than normal is written with `comparator: "="`~~ (confirmed by the user's export, 2026-12-23: an inserter filtered on epic advanced circuits wrote `{ index: 1, name, quality: "epic", comparator: "=" }` and `use_filters: true`); ~~the hand size slider runs 1 to 4 (1 to 16 on bulk and stack inserters)~~ (corrected by the user's export, 2026-12-23: it ends at 1 + the prototype's `stack_size_bonus` + every research's capacity bonus, `bulk-inserter-capacity-bonus` on a `bulk` inserter and `inserter-stack-size-bonus` on the rest: 4 on inserter, long-handed and fast, 12 on bulk, 16 on stack; read from the game data); requester and buffer chests are told by name until step 3 reads `logistic_mode`.
3. **Logistic sections (§4.7) and the inventory limit (§4.8); Ghost cursor selection on every window with a left column (§7 D), the step 2 windows included:** requester, buffer, storage, roboport, landing pad, hub; the landing pad and hub as [m4-design-space.md](m4-design-space.md) §7 (their columns, the request editor, groups, the route plan shown still with its delete, copy, paste and fast-replace rules and their round-trip test). (Plan step 4.) Built in two parts. **3a, built 2026-12-23, for the user's test** (the library's `Step 3 tests`): `Requests` (the section model, `Blueprint.Format`, tested against the user's exports), `LogisticInfo` and `ItemFacts` (logistic mode, slot counts, import planet, stack size, robots), the section block, Set request, Change logistic group, the requester, buffer and storage chests and the roboport, and Ghost cursor selection on every window with a left column. **3a committed `ea4e08a`, tested by the user. 3b, built 2026-12-23, tested by the user** (the library's `Step 3b tests`): the landing pad and the hub, their columns and circuit panels, Set orbital request (`OrbitalFields`), the route plan shown still, and `schedules` kept tied to the hub on delete, copy, paste and fast replace (`ScheduleTests`); New space platform writes the starter pack's hub. The pad's and hub's `WiredDefaults` are not known yet (left empty).
4. **The remaining main windows and circuit panels** (§5), each with its fields added on wire. (Plan steps 5 and 6.) Built in two parts.
   - **4a, built 2026-12-23, tested by the user** (`MainWindow.OtherTypes.cs`; the library's `Step 4 tests`): furnaces (source, result and fuel slots, `SlotCounts`), splitters, the train stop (name, colour, train limit, priority), rail signals, the roboport's circuit panel, the power switch, accumulator, boiler and heat exchanger, reactor and heating tower, heat pipe, pipes and tank, pump (fluid filter), offshore pump, mining drills, the artillery turret, the land mine and a wall beside a gate; their logistic panels; the train stop gets its Connect. **Checked by the export run of 2026-12-23** (`tools/m4-probe-4a`: 32 types, each exported plain, wired and with every option set; the windows' screenshots, circuit panels included, in `C:\My\factorio\game-reference\windows\probe-4a`):
     - on a first wire the game writes: drills `circuit_read_resources: true, circuit_resource_read_mode: 0`; the train stop `train_stopped_signal` T; rail signals `circuit_close_signal: false, circuit_read_signal: true` and their red, yellow (`orange_output_signal`), green and (chain) blue signals; the accumulator `output_signal` A; heat pipes, pipes, pipes to ground and tanks `temperature_signal` T; the lab `technology_level_signal` L; a wall beside a gate `circuit_open_gate: true, circuit_read_sensor: false`. Nothing on furnaces, splitters, the power switch, boilers, reactors and heating towers, pumps, the artillery turret, the land mine, turrets, the radar, the agricultural tower, the asteroid collector, the silo, **and the roboport** (the checklist's five roboport signals were not written);
     - modes: the roboport's `read_items_mode` 0 none, 1 contents (the default, unwritten), 2 requests; the silo's `read_items_mode` (not `read_mode`) 2 for orbital requests; pipes' `circuit_mode_of_operation` 2 for pipeline contents; drills' `circuit_resource_read_mode` 1 for the entire patch; the radar's `mode` 2 for universe;
     - keys as built: the splitter's `input_left_condition`, `input_right_condition`, `output_left_condition`, `output_right_condition`; furnaces' as the assembler's; `read_temperature`; the asteroid collector's `circuit_set_filters`, `circuit_read_contents`, `include_hands`; the power switch's `switch_state` and the artillery turret's `artillery_auto_targeting` are always written.
   - **4b:** labs, the radar, the agricultural tower and the turrets (§7 C), the asteroid collector (ten chunk filter slots, from the run's screenshot) and the rocket silo, from the run's screenshots; the lab's Set research conditions and the turret's target picker from the user's (`tools/m4-snap`, guided). **Built (2026-12-23):** `MainWindow.MoreTypes.cs`. The lab's research conditions sit in its main window while Set research is ticked (`control_behavior.conditions`, each `{condition, name, count}` as the API's `ResearchCondition`), with a technology picker (one tab, every technology not hidden, in the game's order; `Prototypes.Technologies`) and the level shown on the card, not edited. Turret targets are `priority-list` `[{index, name}]` with `ignore-unprioritised` (both from the user's library); their picker is the signal picker's entities (its enemies tab holds the same 31 as the game's), already listed ones tinted. Chunk filters are `chunk-filter` `[{index, name}]`. The radar writes `mode: 2` for Universe and leaves Surface out. The silo shows one row of ten rocket slots (the game's window; its rocket's prototype says 20). **Confirmed by an export run** (`tools/m4-probe-4b`, 2026-12-23): `chunk-filter` `[{index, name}]` and `priority-list` keep gaps (indexes 1 and 3); `use_transitional_requests: true` at the entity's top level; `universe_channel` a signal beside `mode: 2`; the lab's `conditions` as `{condition, name, count}` in that order, `count: 0` on every condition that sets no level, an entry without a technology or a condition kept. The collector's `filter_slot_count` reads 0 through the API; its window shows ten slots. Tested by the user (2026-12-23).
5. **Combinators, speaker and display panel** (§5.10). (Plan step 7.) **Built (2026-12-23):** `MainWindow.Combinators.cs`, from an export and screenshot run (`tools/m4-probe-5`: each of the six built plain, wired and set through the API, every selector mode, exported and its window screenshotted; 31 shots in `C:\My\factorio\game-reference\windows\probe-5`), which also answers §7 C's selector modes. What the game writes:
   - **on placing** (`PlacedDefaults`): arithmetic `{second_constant: 0, operation: "*"}`; decider `{conditions: [{}], outputs: [{}], else_outputs: []}`; selector `{operation: "select", select_max: true, index_constant: 0}`; constant combinator one empty section; speaker `parameters` and `alert_parameters`. **On a first wire:** the speaker's `circuit_parameters` (all off, instrument and note 0), the display panel's `parameters: [{}]`; the combinators nothing more.
   - **arithmetic** (`Arithmetic`): the first operand a signal or `first_constant` (left out at 0), the second a signal or `second_constant` (always), `operation`, `output_signal`, then each operand's wires when not both. **Decider** (`DeciderCondition`, `DeciderOutput`): left out at their defaults: comparator `<`, constant 0, both wires, `compare_type` "or" (only "and" is written), `copy_count_from_input` true and the output constant 1.
   - **constant combinator:** `is_on: false` when off; each signal with `type` (not for items), `quality` and `comparator: "="` always; `player_description` on the combinators. The game edits a slot's value in a popup; the designer shows the selected slot's signal and value under the sections *(layout to confirm)*.
   - **selector:** `operation` and the mode's own keys only; select's `select_max` and `index_constant` always, `index_comparator` when not "="; the mode list in the API's order *(the game's dropdown order to confirm)*; Quality transfer's fixed quality written as `quality_source_static: {name}` *(the run's string form was dropped by the game: to confirm)*.
   - **speaker:** the whole window greyed until wired, as the game's; with Signal value is pitch the condition is only its signal; Universe is `playback_mode: "global"`; instruments and notes from the prototype, by index.
   - **display panel:** `always_show`, `show_in_chart`, `icon`, `text` at the top level; wired, `control_behavior.parameters`, each `{condition, icon, text}`.
6. **Copy and paste settings; the Ratio window's page and window (the Ratio combinator and billboards); the done check.** (Plan steps 8, 10 and 11.) Copper wire by hand and sagging wires (plan step 9) fit before the done check.
