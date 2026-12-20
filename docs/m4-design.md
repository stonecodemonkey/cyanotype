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
6. **Wiring a building adds what the game adds** (the checklist's per-type list: S, E, T signals and so on), as part of the same step of undo as the wire. What happens when the last wire is taken away follows the game (§7, B2).
7. **Differences from the game, everywhere:**
   - The logistic button shows on every type with a logistic condition. The game shows it only inside a roboport's area, which a blueprint cannot know.
   - The Character panel and Factoriopedia button are left out.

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

- **Title bar:** the building's name (the game's locale name when the designer reads locale; until then its prototype name as words). On the right, as small icon buttons in the game's order: circuit connection (on types with a circuit panel), logistic connection (on types with a logistic condition; §1.7), close.
- **Columns:** the game's left "Character" panel is the player's inventory, not the building's, and is left out. The game's ghost window shows a **"Ghost cursor selection"** panel there instead (`machine-dialog.png`, `landing-pad.png`), and the designer keeps it (§4.9): every building in a blueprint is a ghost. Which ghost windows show it is §7 C; the designer shows it on buildings with module slots and on the landing pad until then. The hub has none: the game never makes a hub a ghost, and its window (`space-platform-hub.png`) is a built hub's. Every column the game gives the building is kept. Most have one. The cargo landing pad has Ghost cursor selection and two building columns; the hub has three, the third its route plan ([m4-design-space.md](m4-design-space.md)).
- **Header row:** the game's status row. Its status text is left out. The row stays only where the game puts controls on it:
  - the lamp's colour eyedropper and swatch, at the right of its status row;
  - the train stop's name, rename pencil, eyedropper and swatch, in a row above its status (the map button is left out).
  - Elsewhere there is no header row.
- **Picture:** the building as the designer draws it (its sprite, facing and quality badge), still, centred on a checkered strip the width of the column, as in the game.
- **Sections** follow, each separated by a thin rule, in the game's order (§5).
- **Side panels** (circuit, logistic) open beside the window's right edge, top-aligned, from their title-bar buttons. The button shows pressed while its panel is open. Both can be open at once (§7, A4 answered, `logistic-connection.png`): they stack beside the window, circuit always on top, logistic under it; closing the circuit panel moves the logistic panel up to the window's top edge.
- **Placement:** centred over the canvas, as the game centres its windows. One window at a time; clicking another building replaces it.
- **Closing:** Esc, E, the close button, or a click on empty ground. Undo and redo keep it open and show the change; if the building is gone (undone, mined) it closes.
- **Combinators, the display panel and the speaker** have no side panel. Their frame differs (§5.10): under the title, a bar "Input: Connected / Not connected" and "Output: ..." (one "Connected / Not connected" for one-sided ones).

## 3. Quality in the palette

- The palette gets a **quality row** along its bottom, as the game's signal picker and recipe window have: one button per quality, with its icon; the chosen one pressed. Default normal; remembered between runs.
- **When the game data has only normal quality** (the quality mod is off), the row is hidden. The same goes for the quality rows of the pickers in §4.
- What is taken from the palette is held at that quality. The ghost shows the quality badge as alt mode does. Placing writes `quality`.
- **Q (pipette)** over a building takes it **at its quality**, and the palette's row follows.
- The **settings window has no quality setting** (removed from step 2's window).
- Tiles have no quality: the row is greyed while a tile brush is in hand.

## 4. Shared controls

Each is one control in the designer, used by every window that has it.

### 4.1 Slot

A square button the size of the game's (40 px at 100 %), dark, with a thin border. It holds an icon or is empty, and lightens on hover. Used for signals, items, filters and modules.

- **Icon with quality:** the item's icon, with the quality's mark in its lower-left quarter (not for normal).
- **A number** in place of an icon where the slot holds a constant (§4.4), right-aligned in the game's number style ("1.5k").
- **Left click** opens the slot's picker (§4.3); on a module slot it puts in the module held in the cursor (§4.9). **Right click clears it**, as in the game.
- **Disabled** (greyed row): drawn at reduced opacity, no hover, clicks ignored.

### 4.2 Signal picker ("Select a signal")

Taken from the user's screenshots of every tab (`C:\My\factorio\screenshots\select-signal`):

- **The window:** a floating window titled "Select a signal", opened under the slot. Its title bar has a search button and close. Pressing search shows a search box below the title, as in the game.
- **Tabs:** the item groups that hold any offered signal, in the game's order, six to a row (logistics, production, intermediate products, space, combat, fluids; signals, enemies, environment, unsorted).
- **Grid:** ten slots to a row. Each subgroup starts a new row, and empty slots fill the end of a row, as the game draws them. The grid scrolls when it is longer than the window.
- **What is offered** (`SignalCatalog`, tested against every tab): items, fluids, virtual signals, recipes with their own icon, entities no item places, space locations, asteroid chunks and qualities. The wildcards are only those the use allows (table below).
- **Quality row** along the bottom sets the quality the signal is picked at. A green **confirm** (check) button sits at its right: the picker's OK (§7, A2, answered).
- **Choosing:** the picker holds two choices, the signal and its quality. Clicking a signal highlights it; clicking a quality selects it. Neither changes the slot yet. The check is greyed until a signal is highlighted, with one exception: the recipe picker opened on a machine that has a recipe, where the check with nothing highlighted clears the recipe (§5.1). When the picker opens on a filled slot, its signal and quality start highlighted.
- **Closing:** the check writes both choices to the slot and closes the picker (one step of undo). Esc, close or a click outside closes it unchanged.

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

**The second slot's constant** (§7, A1, answered): clicking the second slot opens the same signal picker (§4.2) with an extra panel along its bottom, under the quality row: a header "Or set a constant", then a slider, a number box showing the current constant, and a green **Set constant** button. Set constant (or Enter in the box) writes the constant, clears any second signal and closes the picker. Set constant is its own commit: it writes the constant whatever is highlighted, and the quality row does not apply to it. Highlighting a signal and pressing the check sets the signal (at the row's quality) and drops the constant. Only second slots that take a constant (conditions, the arithmetic and decider inputs) show the panel.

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
- **Colour:** the swatch and eyedropper (lamp, train stop). What they open and what the eyedropper copies from follow the game (§7, C).

### 4.7 Logistic sections

The game's section block, used by requester and buffer chests, the cargo landing pad, the hub, the roboport and the constant combinator:

- **Header line:** a checkbox (the section active); its group name ("[No group assigned]" when none) with an edit (pencil) button; a multiplier field on the types where the game shows one (which types: §7, B3); a red delete button.
- **Filters:** rows of ten slots. Each holds an item (or a signal, on the constant combinator) with its quality and a count: a minimum, plus a maximum where the game has one. On the pad and the hub a filter also has the fields of [m4-design-space.md](m4-design-space.md) §3 (minimum delivery, import planet, where to request from); which rows the pad's editor shows is that page's §6 C2.
- **Editing a filter:**
  - Clicking a slot opens the request editor: on the pad and the hub, "Set orbital request" ([m4-design-space.md](m4-design-space.md) §3); on the requester, buffer and roboport, the game's own version of it (§7, C). Right click clears the slot.
  - Group names are shared within one blueprint ([m4-design-space.md](m4-design-space.md) §3, decided with the user).
- **"Add section"** sits below the last section.
- **Writing:** `request_filters` / `sections` are written in the shape of the game's own export (§7, B3).

### 4.8 Inventory with a limit

- **Slots:** empty slots, the building's inventory size at its quality, in rows of ten.
- **The limit:** the red **X** button sits after the last open slot, as the game draws it. Slots past the limit are drawn red-tinted, as in the game.
- **Setting it:** clicking a slot sets the limit there. The `bar` value this writes is the game's (§7, B1). Clicking the X when it sits at the end means no limit.
- **The hub's size** is its prototype's `inventory_size` plus each cargo bay's `inventory_size_bonus` in the blueprint (prototype fields).

### 4.9 Ghost cursor selection

The left column of a ghost window (§2 Columns), as the game has it (`machine-dialog.png`): the header "Ghost cursor selection", the item tabs and grid of §4.2 (items only, the game's whole list), and the quality row along the bottom.

- Clicking an item puts it in the cursor at the row's quality, as the game does: the cursor shows its icon over the window.
- With a module in the cursor, clicking a module slot puts it there; slots it may not go in (§5.1, module rules) ignore the click. Shift+click fills every empty slot.
- Right click on a module slot empties it. Right click or Esc with something in the cursor empties the cursor.
- Items that are not modules can be picked, as in the game, but go nowhere yet: fuel and ammunition requests are a later step.
- Each module put in or taken out is one step of undo; a Shift+click fill is one step.

## 5. Per type

Each entry gives three things:
- the **main window** under the picture, top to bottom;
- the **circuit panel**'s Input and Output parts;
- the **logistic panel**.

Every inventory the game shows (fuel, source, result, science packs, ammunition, robots, trash) is drawn as empty slots in its place, even where an entry doesn't name it. Field names are the blueprint's (checklist). "Game screenshot" names the research crop the entry is checked against.

**Mods' buildings** take the entry for their prototype type. The Ratio combinator's own window (its program, `tags.ratio_source`, as text, and its Game alerts box; M4 plan step 10) gets its own page, written and agreed before that step. The Ratio billboards are lamps; billboard-lab (`simple-entity-with-owner`) has nothing to set.

### 5.1 Crafting machines (assembling machines, chemical plant, refinery, centrifuge, foundry, biochamber, ...)

- **No recipe:** the window *is* the recipe picker, titled "Select a recipe for <machine>". It has the recipe tabs and rows of §4.2 (only recipes the machine can make), and an **"Ingredient quality"** row at the bottom with a confirm button (`recipe_quality`). It works as §4.2: clicking a recipe highlights it, and the check writes `recipe` and `recipe_quality` (one step of undo) and turns the window into the machine's window.
- **With a recipe** (`machine-dialog.png`, §7 A3 answered): the window is the machine's own window. Left column: Ghost cursor selection (§4.9). Right column, top to bottom:
  - picture;
  - the **recipe row**: the recipe's icon (with its quality mark) and name, and on the right a **gears button** that reopens "Select a recipe" (choosing there changes `recipe` and `recipe_quality`). To clear the recipe: in that picker, a click on the current recipe unhighlights it and the check clears `recipe` and `recipe_quality`; the window then goes back to the "No recipe" picker. (How the game clears a ghost's recipe is §7, C; this is the designer's way until then, as step 2 built it.)
  - a rule; the **crafting row**: the ingredient slots, a progress bar at 0 %, the result slot (all still);
  - a rule; the **module slots** (filled from the left column, §4.9).
- **Module rules:** a module goes in only if both the machine and the recipe allow it: its category (`allowed_module_categories` on each) and each good effect (the machine's `allowed_effects`, the recipe's allow flags). Already built and checked against all 421 of the game's `set_recipe` and `can_insert` answers in Factorio 2.1 (step 2; `MachineRules`). Changing the recipe to one a placed module does not suit does to that module what the game does (§7, B5). The slot count follows quality only where a machine sets `quality_affects_module_slots`; none in the game's data does, and the rule is read from the data so mods are covered.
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
- Game screenshots: `fast-inserter`; the pass 7 inserter, unwired and wired.

### 5.4 Belts, splitters

- **Belt:**
  - Main: picture only.
  - Circuit, Input: Enable if + condition.
  - Circuit, Output: Read belt contents, with Pulse / Hold / Hold (all belts) radios.
  - Logistic: Connect; Enable if.
- **Splitter:**
  - Main: picture; **Input priority** checkbox and **Left ◯ Right** switch; a rule; **Output priority** checkbox and **Left ◯ Right** switch, with the **Filter** slot on the right.
  - Circuit, Input only:
    - Set input side, with Left and Right conditions (their panel defaults I < 0 and I > 0 are shown, not written);
    - Set output side, Left and Right (O);
    - Set filter.
- Game screenshots: `transport-belt`, `splitter`.

### 5.5 Chests

- **Wooden, iron and steel chests:**
  - Main: picture; inventory with limit (§4.8).
  - Circuit, Output only: Read contents (ticked); Read empty slots, with an Output signal slot (E).
- **Requester chest:**
  - Main, top to bottom: picture; inventory with limit; the **Logistic requests** header; Trash unrequested; Request from buffer chests; sections (§4.7); "Add section"; **Trash slots** (two rows, still).
  - Circuit, Input: Enable if + condition; Set requests.
  - Circuit, Output: Read contents (ticked); Read empty slots, with its signal (E).
- **Buffer chest:** as the requester, without Request from buffer chests.
- **Storage chest:**
  - Main: picture; inventory with limit; one **filter** slot (item and quality; written as one section with one filter, checklist).
  - Circuit: as the requester, without Set requests.
- **Active and passive provider:** picture; inventory with limit. Circuit as the storage chest.
- Game screenshots: `iron-chest`, `requester-chest`.

### 5.6 Roboport

- **Main:** picture; robot slots and repair-pack slots (still); **Robot requests** sections (§4.7).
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
  - Rail placement is M5.
- Game screenshot: `train-stop`.

### 5.8 Space: cargo landing pad, platform hub, asteroid collector, silo

- **Landing pad and hub:** their own page, [m4-design-space.md](m4-design-space.md): columns, circuit panels, request sections and groups, the "Set orbital request" editor, and the hub's route plan (shown still in M4, edited in M5).
- **Asteroid collector:**
  - Main: picture; chunk filter slots (asteroid chunk picker); the result inventory (still).
  - Circuit: Enable if; Set filters; Read contents, with Include hands (ticked).
  - Logistic: Connect; Enable if.
- **Rocket silo:**
  - Main: picture; the silo's inventory slots (still); module slots; Automatic requests from space platforms.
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
  - Main: picture; module slots; resource filter slots with Whitelist ◯ Blacklist (on drills that take filters).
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
- **Wall beside a gate:** circuit only: Open gate + condition; Read sensor, with its signal (default §7, B4). How a wire reaches it is §7, B4.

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
- gates (checklist: none); plants; billboard-lab; tiles.

**Rolling stock** (locomotives and wagons: fuel, filters, schedules) is M5, with trains, as the M4 plan says.

## 6. Wiring

- **Red wire** and **Green wire** on the toolbar (as built):
  - Click a building, then another; the wire goes on from the second.
  - A click on a pair already joined removes that wire.
  - On a combinator, the half clicked picks its side.
  - Reach is the game's (`CircuitWiring`, checked against `can_wire_reach` and `get_max_circuit_wire_distance` for every building, with quality).
- A wire added by hand adds the fields the game adds once wired (Principle 6), in the same step of undo. Each type's fields are added when its panel is built (§9).
- Copper wire by hand (between poles, and a power switch's two sides) and wires drawn sagging with shadows stay in M4 plan step 9.

## 7. To confirm before building

**A. Asked of the user, one at a time** (all four answered 2026-12-20):

1. ~~The second slot of a condition: how the game sets a constant there.~~ Answered (user's screenshot `select-signal/selector-with-constant.png`): the signal picker with an "Or set a constant" panel at the bottom (§4.4).
2. ~~The signal picker's green check: what it confirms.~~ Answered by the user: it is the picker's OK button and accepts both choices, the signal and its quality (§4.2).
3. ~~A crafting machine's window with a recipe set (layout of recipe, modules).~~ Answered by the user with `machine-dialog.png`: the machine's own window, a gears button to reopen the recipe picker, and the Ghost cursor selection panel for modules (§4.9, §5.1).
4. ~~Whether the circuit and logistic panels can be open at the same time.~~ Answered by the user: they coexist, circuit always on top; closing it slides logistic to the top edge (§2).

**B. Checked by one unattended game run before step 2 of §9** (exports only, no screenshots):

1. `bar`: the value written after limiting a chest to N open slots.
2. Taking the last wire away: which `control_behavior` fields the game keeps.
3. The exact shape of `request_filters` and `sections` for requester, buffer, landing pad, hub, roboport and the constant combinator, with a count, a max, a group and a multiplier; and which types' section headers show a multiplier (`LuaGuiElement` reads of the open window, not screenshots).
4. A wall beside a gate: whether `can_wire_reach` lets a wire reach it, and the `output_signal` it writes once wired (G in the game's panel?).
5. A machine with modules whose recipe is changed to one they do not suit: whether the game removes them from the ghost's requests.
6. The landing pad and hub items: [m4-design-space.md](m4-design-space.md) §6 B1 to B3.

**C. Asked of the user when that type is built** (one screenshot each, only then):
- colour swatch and eyedropper (lamp);
- the request editor on the requester, buffer and roboport;
- labs' Set research;
- radar;
- the selector's other modes;
- the agricultural tower's conditions;
- the turret target picker's tabs;
- which ghost windows show Ghost cursor selection;
- the landing pad and hub items, [m4-design-space.md](m4-design-space.md) §6 C;
- how the game clears a ghost machine's recipe.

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

1. **Quality in the palette** (§3); quality out of the window. (Plan step 2, corrected.)
2. **The frame (§2), the shared controls (§4.1 to 4.6), the pickers (§4.3) and Ghost cursor selection (§4.9).** Shown on the inserter, belt, lamp, chest and assembler (§5.1, 5.3 to 5.5, lamp), each compared with its game screenshot, with their circuit and logistic panels and the fields added on wire. (Plan steps 3, 5 and 6 for these types.)
3. **Logistic sections (§4.7) and the inventory limit (§4.8):** requester, buffer, storage, roboport, landing pad, hub; the landing pad and hub as [m4-design-space.md](m4-design-space.md) §7 (their columns, the request editor, groups, the route plan shown still with its delete, copy, paste and fast-replace rules and their round-trip test). (Plan step 4.)
4. **The remaining main windows and circuit panels** (§5), each with its fields added on wire. (Plan steps 5 and 6.)
5. **Combinators, speaker and display panel** (§5.10). (Plan step 7.)
6. **Copy and paste settings; the Ratio combinator's page and window; the done check.** (Plan steps 8, 10 and 11.) Copper wire by hand and sagging wires (plan step 9) fit before the done check.
