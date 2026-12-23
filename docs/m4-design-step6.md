# M4 design, step 6: paste settings, copper wire, sagging wires, the Ratio window

**Status:** approved by the user, 2026-12-23 (draft 5, after review rounds 1 to 3 and run 2). Part 1 (6a), copy and paste settings, built 2026-12-23 (`SettingsPaste` in GameData with its tests from both runs; `MainWindow.SettingsPaste.cs`; the canvas's Shift paths), tested by the user, committed `c2213ef`. Part 2 (6b), copper wire by hand, built 2026-12-23 (`CopperWiring` in GameData with its tests; the power switch's `left_wire_connection_point` and `right_wire_connection_point` read as connectors 5 and 6; the Copper wire button; Shift+click on a pole), tested by the user, committed `8e8308c`. Part 3 (6c), sagging wires, built 2026-12-23 (`WireSag`, `PoleFacing`, `Scene.AddWire`: the wire a quadratic, its shadow one exact cubic); the designer matches the game's shots 3, 4 and 5 at 64 px a tile; tested by the user (sag right); the star and cross poles' facing still to check in game. It completes [m4-design.md](m4-design.md) §9 step 6 (M4 plan steps 8 to 11).

**Facts come from:**
- the game's docs;
- the Ratio mod's source;
- the step 6 run (`tools/m4-probe-6`, 2026-12-23):
  - **The paste matrix.** 38 set-up sources were each pasted onto 68 kinds of building, onto a fresh built target and onto a fresh ghost, and exported. The paste was `LuaEntity.copy_settings` with no player. That runs the engine's paste alone: the docs say `on_entity_settings_pasted`, and so a mod's handler, fires only with `by_player`. Every target was blank, so the run shows what a paste adds, not what it replaces.
  - **17 wire screenshots** at 64 px a tile by day, in `C:\My\factorio\game-reference\wires`.
  - **The Ratio window** opened on a ghost: `game-reference\windows\probe-6\ratio-ghost.png`.

**Run 2** (`tools/m4-probe-6b`, the same day) did four things:
- pasted onto targets already set and wired;
- set every field run 1 left untested;
- pasted the Ratio pairs with `by_player`;
- added 12 wire shots (`game-reference\wires\run2`).

Its answers are written in below; §8 lists what it settled.

The principles of m4-design §1 hold throughout: the game is the bar, and every change is one step of undo.

## 1. Order of work

1. Review round 2, then the user's approval.
2. **6a, copy and paste settings** (§2).
3. **6b, copper wire by hand** (§3).
4. **6c, sagging wires and their shadows** (§4).
5. **6d, the Ratio window** (§5), for the Ratio combinator and the three Ratio billboards.
6. **6e, the done check** (§6).

The user tests each part before the next. 6a to 6c are vanilla. 6d, and §2.4, are the only parts that know a mod.

## 2. Copy and paste settings

### 2.1 Controls, as the game's

- **Shift+right click** on a building, with an empty hand, copies its settings. With anything in hand, it does what it does today.
  - It never starts the hold-to-delete: with Shift down, the right button copies on press and does nothing while held.
  - The cursor then carries a small picture of the source, as the game's does, until Q or Escape empties it. Picking anything else from the palette or the toolbar also empties it.
  - While the cursor holds settings, a plain click selects and opens windows as with an empty hand. Only Shift+left click pastes.
- **Shift+left click** on a building pastes onto it.
  - Holding Shift+left and dragging pastes onto every building the cursor passes over, each once.
  - A click, or one drag, is one step of undo.
  - Pasting onto the source itself does nothing.
- **A target that takes nothing from this source** is left alone. The game shows "can't paste" flying text; the designer flashes the target's selection box red for half a second.
- **With nothing copied,** Shift+left click does what it does today (§3 for poles).
- **What is copied** is the source at the moment of the copy. Later edits to the source don't follow. Copying from a building inside a held blueprint isn't possible: the hand isn't empty.
- **Never pasted:** turning, flipping, position, wires and quality. A building's quality changes only by fast replace (m4-design §1.2).
- **Ghost tiles** take nothing; only buildings paste.
- **A blueprint in hand placed over the same building** (same name, position and facing) pastes its settings onto it, by the same rules, in the same step of undo as the rest it places (the user, 2026-12-23: set up the first of a row, Ctrl+C it, and click it onto the others). A different facing or tier stays "in the way", as before (the user's call). Unlike Shift+click, the blueprint's modules come too, in place of the building's (checked by the user in game, 2026-12-23).

### 2.2 What pastes onto what

From runs 1 and 2. **The designer gives the built result.** Built and ghost targets agreed for every pair in run 1. Run 2 compared each ghost against the built target's starting state, which it didn't share: the API has no module slots on a ghost, so the ghost assembler never had modules, and the ghost lamp's colour may not have been set. Its ghost differences in `items` and `color` are the probe's, not the paste's.

**A paste replaces; it doesn't merge.** Each setting the pair shares is written to match the source, and cleared where the source has none:
- an assembler with no recipe clears the target's recipe;
- an empty requester leaves the target one empty section, `[{index: 1}]`, in place of two;
- an inserter with no filters clears the target's filters and `use_filters`.

Settings the pair doesn't share are left alone. A requester keeps its sections when a belt's condition is pasted onto it.

**One exception: a source with no `control_behavior` leaves the target's untouched.** An inserter with no settings cleared the target's filters but not its condition. A display panel with no messages left the target's messages.

**The circuit condition pastes across types, onto a target that already has a `control_behavior`.** That means a building that is wired, or has circuit settings left from an earlier wire.
- Run 1's targets had none and took no condition from another type (a belt onto a lamp or an inserter: nothing). Run 2's targets were wired and all took it.
- Same-type pastes create the `control_behavior` when the source has one (run 1).

**Types run 2 saw take and give it:** belts, inserters, lamps, train stops, power switches, gun and laser turrets, mining drills, pumps, assembling machines, and requester chests (where the flag is `circuit_condition_enabled`).

**Every other type whose circuit panel has an enable condition** follows the same rule. These are the API's generic on/off control behaviours: furnaces, agricultural towers, artillery and the other turrets, asteroid collectors, boilers, loaders, offshore pumps, and the rest m4-design §5 gives an "Enable/disable" row. That's by the API's class, not run. The user's test checks one of them.

**What the target gets:**
- `circuit_condition`, and the enable flag (`circuit_enabled`, or `circuit_condition_enabled` on a requester) as the source has it. A power switch onto a belt gives the condition with the flag off.
- A power switch has no enable flag of its own. Pasted from one, the target's flag is cleared (left out, so false). Pasted onto one, it takes the condition and `circuit_enabled` from the source, as run 2's belt onto a switch did.
- Every run 2 source had its flag on. That a source with the flag off pastes it off is inferred from the power switch case.
- Only a source with a `circuit_condition` gives one. A source whose `control_behavior` has none (a belt that only reads) leaves the target's condition and flag as they are.
- The programmable speaker's condition neither takes nor gives across types (run 2, with a wired speaker).
- Nothing else about the circuit panel crosses types: read modes, output signals and the speaker's settings stay with their own type.

| Source | Target | What the target gets (besides the condition above) |
|---|---|---|
| Crafting machine (assembler, chemical plant, refinery, foundry, centrifuge, biochamber, ...) | Any crafting machine that can craft the source's recipe | `recipe` and `recipe_quality`, or neither when the source has none. Gears onto an electromagnetic plant: nothing. Circuits onto one: the recipe. Plastic onto a cryogenic plant: the recipe. A rocket silo onto an assembler clears the assembler's recipe. Modules the new recipe can't use are taken out in the same step: an iron chest recipe took out two productivity modules (`copy_settings` returned them as removed). Modules themselves aren't pasted. |
| Crafting machine; rocket silo (its rocket part) | Requester chest, buffer chest | One request section in place of all the chest's: each **item** ingredient, `quality` normal, `comparator "="`, `count` (§2.3), `import_from` the surface's planet. Fluids are left out. |
| Crafting machine; rocket silo | Every inserter | `use_filters: true` and `filters`: each item ingredient in recipe order, `comparator "="`, as many as the inserter's filter slots (`filter_count`) take. |
| Any container (wooden, iron, steel, every logistic chest) | Any container | `bar` only. |
| Requester, buffer | Requester, buffer | `request_filters` (replaced whole); also `request_from_buffers`, onto a requester only. |
| Storage chest | Storage chest | Its filter, written as the game writes it: a one-slot `request_filters` with `count 0` and `import_from`. |
| Inserter (any) | Inserter (any) | `filters`, `use_filters`, `filter_mode`, `spoil_priority`, `override_stack_size`, `control_behavior`. |
| Belt (any tier) | Belt (any tier) | `control_behavior` (with its read mode). |
| Splitter | Splitter | `input_priority`, `output_priority`, `filter`. |
| Mining drill, pump, offshore pump, roboport | The same type | `control_behavior`. |
| Power switch | Power switch | `switch_state`, `control_behavior`. |
| Storage tank, pipe, pipe to ground | Storage tank, pipe, pipe to ground, infinity pipe | `control_behavior` (read temperature). |
| Constant, arithmetic, decider, selector combinator | The same type | `control_behavior`, `player_description`. |
| Programmable speaker | Programmable speaker | `parameters`, `alert_parameters`, `control_behavior`. |
| Display panel | Display panel | `always_show`, `show_in_chart`. `text` and `icon` arrive only on a target with no messages (run 1's blank target took them; run 2's target with messages took neither and kept its messages). A wired source's messages weren't tried: the designer pastes them as `control_behavior`, by the same-type rule. |
| Lamp | Lamp | `color`, `always_on`, `control_behavior`. |
| Train stop | Train stop | `station`, `manual_trains_limit`, `color`, `control_behavior`. |
| Gun, laser, flamethrower, rocket turret | Any of these four | `priority-list`, `ignore-unprioritised`, `control_behavior`. |
| Artillery turret | Artillery turret | `artillery_auto_targeting`. |
| Rocket silo | Rocket silo | `launch_to_orbit_automatically`. |

**Take and give nothing of their own:**
- radars and electric poles, wired or not (run 2);
- furnaces, labs and agricultural towers have nothing to paste but the enable condition above.

Accumulators are untested: run 2's source and target held the same setting. The designer pastes an accumulator's `control_behavior` onto an accumulator, by the same-type rule.

**Infinity chests** also took pastes in run 1: from crafting machines, the silo, labs (science packs) and turrets (ammunition). The infinity chest is an editor-only building, not in the palette, so these are left out.

**Other mods' buildings** follow their prototype type's row. A pair allowed only by a mod's `additional_pastable_entities` pastes nothing: the mod's script does that work, and the designer can't run it. The only exception is Ratio (§2.4).

### 2.3 The requester count

For each item ingredient, `amount × requester_paste_multiplier × speed ÷ energy_required`:
- the multiplier defaults to 30 and `energy_required` to 0.5;
- computed in doubles in that order, then rounded down, and at least `amount`;
- speed is the **source's** crafting speed: its prototype's `crafting_speed` × its quality's speed multiplier × (1 + the sum of its modules' `speed` effects).

Run 1 agrees exactly:
- electronic circuits in an assembler 3 (speed 1.25): iron 75, cables 225;
- plastic in a chemical plant: coal 30;
- the silo's rocket part (amount 1, energy 3): 10;
- gears in an assembler 2 with two speed modules: 2 × 30 × (0.75 × 1.4) ÷ 0.5 = 125.99999999999997 in doubles, rounded down to **125**.

And run 2:
- the same gears in a **rare** assembler 2, without modules: 2 × 30 × (0.75 × 1.6) ÷ 0.5 = **144** (run 2), so quality's crafting-speed multiplier counts.

Beacons don't count, since a blueprint holds no beacon effects for a paste.

### 2.4 Ratio buildings (the mod's code, confirmed by run 2 with `by_player`)

The engine's paste is only half of a Ratio paste; the mod's `on_entity_settings_pasted` handler finishes it. Run 2 saw both halves. The designer gives the **built** result, which is what a pasted blueprint becomes in game:
- **Ratio combinator or billboard onto a Ratio combinator or billboard:** only the tags; the type rows of §2.2 (arithmetic combinator, lamp) don't apply between Ratio buildings, since the mod owns their settings. `tags.ratio_source` is copied. `tags.ratio_game_alerts` is copied when true and removed when false. A source with no program writes `ratio_source: ""` (the mod's `source_of` returns an empty string). Run 2's ghosts took both tags. A built Ratio keeps its tags in the mod's storage, so a script's export can't show them.
- **A vanilla arithmetic combinator onto a Ratio combinator:** nothing. Built: the conditions went back to the placed default. Ghost: the conditions stayed. That's the mod bug, and the designer doesn't copy it.
- **A lamp onto a billboard:** `color`, `always_on` (run 1) and the condition, with the enable flag off. Built: `circuit_enabled` left out, so false. Ghost: it stayed true, the same ghost-path gap.
- **Any other building with a condition onto a billboard:** the condition, with the enable flag off (run 2: a belt).
- **The wagon reader** takes and gives nothing (`allow_copy_paste` is false on its parts; its window is the mod's own and read-only).

## 3. Copper wire by hand

- **A toolbar toggle** beside the Red wire and Green wire buttons (`MainWindow.xaml`), with the same behaviour.
- **Click a pole, then another,** to wire them. Clicks chain as red and green do: the wire carries on from the second pole.
  - The second pole must be within reach: the shorter of the two poles' `maximum_wire_distance`, each with its quality's `electric_pole_wire_reach_bonus`, as the copper the designer already lays by itself.
  - Clicking a pair already wired takes the wire away.
  - The ghost wire follows the cursor, at full reach as today.
- **A power switch** has two copper sides. In `wires`, connector 5 is its left side and 6 its right; a pole's copper is 5. A wire goes to the side nearer the cursor, as in the game.
  - Reach from a switch is its `wire_max_distance` (10), against the pole's.
  - A switch wires to another switch, one side to the other (run 2).
- **Limits:** poles have no wire-count limit in the prototype docs (only `auto_connect_up_to_n_wires`, for auto-wiring). The designer sets none.
- **Each wire is one step of undo.** Written in the `wires` array as copper is today.
- **Shift+left click on a pole with nothing copied** takes all of that pole's copper wires away, as in the game (checked by the user, 2026-12-23). One step of undo.

## 4. Sagging wires and their shadows

The game draws every wire as hanging in 3D and projects it onto the screen:
- **The wire** runs from one `wire` connection point to the other. It hangs below the straight line by `4 × S × t × (1 − t)` (t from 0 to 1 along it), drawn as a drop on screen.
  - A wire running down the screen hangs straight, since the drop is along it (shot 4).
  - A wire running across bows down (shot 3).
- **The shadow** runs between the two `shadow` points. Mid-span it is offset sideways, back towards the wire (to the left: a lower point casts a shorter shadow; shot 4 bows left), by the sag times the shadow's slant: on the small pole the shadow point sits 3.08 tiles right of a 2.58-tile height, a slant of about 1.2.
  - A shadow across stays straight (shot 3).
  - A shadow down the screen bows (shot 4: about 0.85 of a tile, against the predicted 0.67 × 1.2 = 0.80).

**The sag S, in tiles:** the drop at mid-span against the mean of the points at 0.1 and 0.9 of the span, ÷ 0.64. Each wire has its own height at each end: the chest's green point is lower than its red one.

| Ends (height of the wire points) | Span (tiles) | Sag |
|---|---|---|
| Small poles (2.66) | 2 / 4 / 7 | 0.43 / 0.67 / 0.67 |
| Medium poles (2.9) | 9 | 0.66 |
| Substations (2.9) | 18 | 0.66 |
| Big poles (3.3) | 30 | about 0.64 |
| Iron chests, red (0.34) | 5 / 7 / 9 | 0.28 / 0.28 / 0.28 |
| Iron chests, green (0.125) | 9 | 0.09 (run 1) |
| Constant combinators (0.36) | 5 / 9 | 0.29 / 0.29 |

A point's height is its `shadow` y less its `wire` y in the dump, for that wire's colour (copper, red or green) at that end. The shadow's slant (its x offset ÷ height) is per point too: about 1.2 on the small pole's copper, about 2.1 on the chest's green. Along a wire, the slant is interpolated linearly from one end's to the other's with t, and the shadow's offset at t is the sag there times the slant there.

**The rule to build:** `S = min(0.215 × span, 0.66, 0.82 × h)`, where h is the lower of the two ends' heights for the wire's own colour.
- The first term is the short-span rise, from the 2-tile pole.
- The second is the cap on high ends.
- The third is the cap on low ends: 0.82 × 0.34 = 0.28 (chest, red), 0.82 × 0.36 = 0.30 (combinator, red), 0.82 × 0.125 = 0.10 (chest, green; measured 0.09).

Shots too short to measure (1, 2 and 3 tiles at chests and poles) are checked by eye. If any shot is off by more than the pass mark, the rule is refitted and this section amended. It replaces `Scene.WireSag = 0.02` (`Scene.cs`).

**Poles' facing** (found in 6c's side-by-side, approved by the user 2026-12-23): a pole has four pictures (`direction_count: 4`), each with its own `connection_points`, and the game turns its crossbar square to its copper wires; a blueprint doesn't keep it. From run 1's single-wire shots: wires down the screen show picture 0, up-right 1, across 2, down-right 3 (`PoleFacing`). With wires several ways the designer takes their mean direction as a line's (a row of poles faces along it); a pole with no copper wire, or whose wires cancel out (a cross), shows picture 0. Both rules for several wires are to check in game. The picture moves the pole's wire points and shadows; the pole in hand shows picture 0.

**Done when,** side by side at 64 px a tile, every shot's wire and shadow is within 3 px of the game's at a quarter, a half and three quarters of the span. Thickness, colours and the shadow's darkness stay as today (m1-results). The hand's ghost wires sag the same way.

## 5. The Ratio window (m4-design §5, Mods' buildings)

It is shown for `ratio-combinator` and the three billboards, which open the same editor in the game. It follows the mod's window as its ghost shows it (`ratio-ghost.png`), with what needs the running game left out. Every field is in the entity's `tags`, and all wording comes from the mod's own locale files (`locale/<language>/*.cfg`), read at run time as the game's are.

- **Title:** `ratio-gui.title` ("Ratio combinator #N") or, for billboards, `ratio-gui.board-title`. N is the blueprint's `entity_number`; the blueprint has no unit number.
- **Left frame:**
  - **Toolbar:** Apply, Revert, the signal button, "Load script…" (`ratio-gui.examples`), Reference, ☐ Game alerts. Each has the mod's tooltip.
  - **The program box:** 560 × 440, no word wrap, the game's proportional font.
  - **Under it:** `ratio-gui.ghost-note` ("This is a ghost. Apply saves the program to it, and it starts running once the combinator is built."), which is true of everything in a blueprint.
  - **Apply** writes the box's text to `tags.ratio_source`, with LF line ends only, as the mod strips `\r`. It is written always, even empty, as the mod writes it. One step of undo.
  - **Revert** puts back the last applied text.
  - **Closing the window with unapplied text** asks Apply or Discard. The mod keeps a draft per player instead; the designer has one user and nowhere to keep it.
  - **The signal button** opens the signal picker (m4-design §4.2).
    - The picked signal's Ratio literal is inserted **at the caret**. That is a deliberate difference: the mod appends at the end only because the game's text box can't report its caret (`ratio-gui.pick-tooltip` says so).
    - The literal follows the mod's rule (`gui.lua` `literal`, `resolver.lua`):
      - `#name`, with `@quality` when not normal;
      - for a letter signal, `#A` when `A` resolves back to `signal-A`;
      - otherwise `#kind:name`, where a name is looked up in the order item, fluid, virtual, recipe, entity, space location, asteroid chunk, and the kind words are `item`, `fluid`, `virtual`, `recipe`, `entity`, `location`, `asteroid`, `quality`.
  - **Load script…** lists the mod's library: the 13 entries of `ratio/library.lua`, read from the mod's folder or zip, each with its `title` and `source = [==[...]==]`.
    - Picking one replaces the box's text, not yet applied. The mod notes this with `ratio-gui.example-loaded`.
    - If the file doesn't read that way, the dropdown is left out.
  - **Game alerts** takes effect at once: `tags.ratio_game_alerts: true`, removed when cleared. One step of undo.
- **Right frame:**
  - **Values view:** the title `ratio-gui.values` ("Live values") and the line `ratio-gui.no-values`, as the ghost shows.
  - **Reference** switches the frame to `ratio-gui.reference`, built from `ratio/builtins.lua`:
    - `M.GROUPS` gives the groups' order;
    - each single-line `add(G, kind, name, sig, m, desc, example)` is an entry, its group the last `G = "..."` above it (73 entries);
    - an entry with `m > M.CURRENT` is shown greyed, as `ratio-gui.ref-later`;
    - `ratio-gui.ref-example` is each entry's tooltip.
  - The "this script" part of the mod's reference (its functions, from the compiler) is left out. If the file doesn't read that way, Reference is greyed.
- **Footer:** `ratio-status.ghost` ("Ghost: not built yet"), as the ghost shows.
- **Not offered:** compile errors (the compiler is the mod's Lua), live values, stuck trains.
- **The wagon reader** keeps the fallback window (m4-design §5.12).

The library, reference and wording are the mod's own files, read from the user's install as the game's locale is. Nothing of the mod is copied into the designer or the repo.

## 6. The done check (M4 plan step 11)

The proposal's goal is "a wired Ratio setup made in the app works in game". It is the README's builder, made in the designer from an empty blueprint:
- a supply chest, an inserter, an assembler 2 making Ratio combinators, an inserter and an output chest;
- poles wired by hand with copper wire;
- a Ratio combinator with the README's builder script, typed or pasted in (it isn't in the library);
- a red wire from the **output chest** to the combinator's input (`input chest = red_in`);
- a red wire from the combinator's output to the **assembler**, whose enable condition is `ratio-combinator > 0`, as the README has it ("It starts the assembler below 10 and stops it at 50"). Setting the assembler's condition needs it wired first: it then has a `control_behavior` (§2.2);
- at least one Shift paste, for example the input inserter's settings onto the output inserter.

The user exports it and opens a fresh save with the Ratio mod enabled. The Ratio combinator recipe must be researched (in the save, or `/c game.player.force.technologies["ratio-combinator"].researched = true`). They paste and build it, then fill the supply chest. It works as the README shows: the combinator's alt-mode lines read "In chest" and "Building", the assembler runs below 10, and it stops at about 50. What is in the inserter's hand or the assembler's output slot can carry it a little over. The step 6 tests (paste rules, copper wire, wire shots side by side) come first.

## 7. For the user to check in game

These can't be scripted:
1. ~~Shift+left click with an empty hand on a pole~~: it takes all its copper wires away (the user, 2026-12-23; §3).
2. ~~Do modules come with a paste?~~ No: a Shift paste doesn't carry modules, onto a ghost or a building (the user, 2026-12-23). The designer pastes none.

## 8. Run 2: what it settled

- **Replace, not merge** (§2.2).
- **The circuit condition crosses types** onto targets that already have a `control_behavior` (§2.2), including assembling machines and requester chests.
- **A source without a `control_behavior`** leaves the target's alone (§2.2).
- **The untested fields** all paste within their own type:
  - the inserter's filter mode, spoil priority and stack size;
  - the conditions of the speaker, lamp, train stop and power switch;
  - the display panel's two checkboxes;
  - turrets' `ignore-unprioritised` and condition;
  - combinators' descriptions;
  - the silo's automatic launch.
- **Radars and poles** take and give nothing; accumulators weren't settled. Pipes paste their read setting among themselves (§2.2).
- **Modules the new recipe can't use** come out (§2.2).
- **Quality counts** in the requester count (§2.3).
- **Copper between two power switches** works (§3).
- **The Ratio pairs** (§2.4).
- **Sag on low ends** (§4).

Not tried, and left to the general rule:
- a recipe with more item ingredients than an inserter's filter slots: the slots take the first ones;
- a wired display panel as a source.
