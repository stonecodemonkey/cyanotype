# M4: settings

Goal (from the proposal): recipes, modules, quality, circuit wires, with copy and paste of settings (Shift+right click, Shift+left click) and alt mode (Alt: recipe and setting icons on buildings). **Done when** a wired circuit setup made in the app works in game ([m4-done-check.md](m4-done-check.md)). **Done, 2026-12-23.**

As in M3, each piece is worked out from the game first: what it shows, what a blueprint holds for it (the game's own export of a build set up by script), and what the game allows, before the designer copies it.

## Steps (revised 2026-12-20)

The first draft went straight from the settings window to copy and paste. The user stopped development there: every palette building's settings had to be known first, with the circuit and logistic panels, so that nothing is left out. That research is [settings-checklist.md](settings-checklist.md): each type's fields, the game's defaults, its panels as the game lays them out, and their status. The steps below follow its order, and each step ticks off its lines there.

1. **Alt mode** (done).
2. **Settings window** (done): quality, recipe, recipe quality, modules. Quality moves to the palette and the window is rebuilt to [m4-design.md](m4-design.md), approved 2026-12-20; its §9 gives the order of work from here, mapped to these steps.
3. **Shared controls:** the signal picker, the condition editor (signal, comparator, signal or constant), red and green network choice, enable/disable, the logistic condition. Every later step uses them.
4. **Logistic requests:** logistic sections (requester, buffer, storage chest's filter, cargo landing pad, hub, roboport, the constant combinator's sections), the inventory bar, trash unrequested, request from buffer chests, the silo's automatic requests.
5. **Window settings** that aren't circuit: inserter filters and hand size, splitter priorities and filter, drill and pump filters, turret priorities, train stop, lamp, speaker, display panel, power switch, asteroid collector, silo and hub switches.
6. **Circuit panels,** type by type, laid out as the game's: an Input part and an Output part, each with its red and green checkboxes, greyed out until a wire is attached; and the logistic panel (Connect, Enable if). Until step 9 they are tried on wired blueprints from the library.
7. **Combinators:** arithmetic, decider, selector, constant (these have no side panel; their whole window is circuit settings).
8. **Copy and paste settings.** Shift+right click copies, Shift+left click pastes, with the game's rules for what goes onto what.
9. **Wires by hand.** Red and green wire in the palette, within reach of both ends; the game's rule for taking a wire away. Attaching a wire adds the fields the game adds (the checklist's "Defaults" section), so a building wired in the designer exports as one wired in the game. Wires drawn as the game draws them: sagging, with long shadows. (Red and green by hand are built, `8b5fe1b`; adding the game's fields on wire moves into each type's panel; copper by hand and sagging wires stay here.)
10. ~~**Ratio scripts.**~~ Moved to [mod-support.md](mod-support.md) (mod-support.md §8 step 0, approved 2026-12-23): a mod's settings are edited generically, with no window written by hand for one mod.
11. **Done check.** Passed, 2026-12-23 ([m4-done-check.md](m4-done-check.md)). The user added a requester chest, with a request and a red wire, to the Ratio check blueprint, and it worked in game. The step tests already covered the other parts of M4.

Rolling stock, train schedules and the rail planner go with M5.

## Step 1: alt mode (done)

Worked out from the game's own screenshots with `show_entity_info` of two builds set up by script (machines with recipes, qualities and modules; filtered inserters; splitters with filters and priorities; chemical plants, refineries and an assembler with fluids, turned; a drill and a lab), and the game's export of each. Every size and place below was fitted to the screenshots; the designer's render of both builds matches the game's icon for icon.

- **A recipe's icon:** 0.9 of a tile times the building's `icon_draw_specification.scale`, at its `shift` from the centre (0, −0.3 on assemblers and chemical plants; a refinery's scale is 2). The shift doesn't turn with the building. The recipe's quality: half the icon's side, on its lower left quarter.
- **The halo:** every icon (not the arrows) has a dark halo that follows its shape: black, nearly opaque within 3 of a 64 px icon's pixels, gone by 30 (the game's `icon_shadow_*`). Neighbours' halos merge (an inserter's four filters share one).
- **Modules:** half a tile, 0.55 apart, in rows placed by `icons_positioning` (default: shift 0, 0.7, every slot in one row). Each slot keeps its place: one module in an assembling machine 3 sits at the left of a row of four. A beacon shows none (`module_icons_suppressed`: its modules are in its picture).
- **Fluids:** at each open connection of a machine with a recipe, `fluid_indication_arrow` (0.75 tiles) on the building's edge, pointing in for an input and out for an output, and the fluid's icon (0.45) on the connection's tile. Which fluid: the one naming the box (`fluidbox_index`), else by the box's place among the recipe's fluids, starting over when boxes outnumber fluids (plastic shows petroleum gas on both of a chemical plant's inputs).
- **Filters:** an inserter with `use_filters` shows up to four filters (one in the middle, two side by side, three or four in a square), 0.9 × its scale (0.45), 0.5 apart; each with its quality's mark, or `any_quality`'s when it names none.
- **Splitters:** a priority is `indication_arrow` at 0.655 of a tile, on that lane's side (half a tile out), on the back half (input, 0.25 back) or the front half (output, 0.25 ahead), pointing the way the belt runs. A filter replaces the output arrow with its icon (0.45, 0.1 ahead).
- **A mining drill:** `indication_arrow` at full size where it drops (`vector_to_place_result`), 0.3 back towards the drill.
- **Building quality:** the badge shows only in alt mode (the designer drew it always): half a tile in the lower left corner of the tiles the building stands on, a quarter on a building of one tile.
- **Nothing shown:** chests (a requester's requests too), furnaces, a building with no recipe.
- **In the app:** Alt turns alt mode on and off when let go on its own (so Alt+Tab and Alt+F4 leave it be; the game toggles on the press), and the toolbar's **Alt mode** button; it is remembered, as the game remembers it.
- **Not yet:** alt mode on what's in hand (the game shows it on a blueprint in hand), pumps' and other fluid buildings' arrows, a filter's blacklist mark, icons of several layers (mods'; the base game's recipes have one).
- **Seen on the way, not alt mode:** a splitter on its own shows the yellow chevrons of its belt where the game's show dark ones (from M2's splitters).

## Step 2: settings window (done)

Worked out from the game: a script built every crafting machine, drill, lab and beacon (base game and Space Age) and asked `set_recipe` for every recipe and `can_insert` for every module, with no recipe and with a few; the designer's rules agree with all 421 answers.

- **Recipes:** a machine makes a recipe when they share a category (2.1's recipes may name several, `categories`; none means "crafting"). The window leaves out hidden recipes (the game's `set_recipe` takes them, its window doesn't) and blueprint parameters. Tabs and rows follow the game's item groups and subgroups, a recipe going by its own subgroup and order or else its product's. A rocket silo's recipe is fixed; a furnace picks its own.
- **Modules:** a machine takes a module when each of the module's good effects (above zero) is allowed by the machine (`allowed_effects`) and by the recipe (`allow_productivity`, off unless the recipe says so; the rest on), and its category where either names categories. So a speed module goes in a beacon though it costs a little quality. With none named, a lab allows all but quality and a drill every effect. Setting a recipe that refuses a module takes it out, as the game does (productivity out of an assembler set to iron chests).
- **What it writes:** as the game's export: `recipe` with `recipe_quality` ("normal" too), `quality` after the position and direction, modules as `items` entries per module and quality with their slots in order; an emptied entry goes, and `items` with the last.
- **In the app:** a click on a building with an empty hand opens its window over the canvas (a drag still pans); a click on empty ground, Esc or E closes it. Quality, recipe (by tabs, the current one checked; a click on it again clears it) and its quality, modules (a click on a slot lists what it takes, with "Fill every slot" and "Empty"), and the quality new modules go in at. Each change is one step of undo, and the window follows undo.
- **Not yet:** the game's names for things (the designer shows prototype names as words), recipes a surface forbids marked.

## Decided (with the user)

- 2026-12-20: the steps in the revised order above, from the settings checklist. Combinators and circuit conditions are now part of M4 (the first draft left them for later).
- A building's settings open in a window over the canvas, as the game opens a building's window, closed with Esc or E.
