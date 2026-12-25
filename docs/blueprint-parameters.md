# Blueprint parameters (stage C)

Draft 4, 2026-12-25 (review round 1: 10 major and 13 minor points; round 2: 4 major and 12 minor; round 3: 1 major and 4 minor; all taken in). Stage C of [blueprint-setup.md](blueprint-setup.md), whose §7 outlined it from research. This spec turns that outline into a design. Questions only the game can answer are in §9; a game session settles them before the build (§8), and where the design depends on one, it says what it does until then.

## 1. Sources

- **The outline,** blueprint-setup §7: what parameters are, the string, the window, the build, from FFF #392, the wiki's Blueprint page, forum strings and the library.
- **The game's locale** (`core.cfg`):
  - `[gui-blueprint-parametrisation]`: the title "Blueprint parametrisation"; "Parameters are evaluated top to bottom." with the tooltip "Dependencies can only target parameters above them. You can drag the parameters to change the order."; Name, Value, Parameter, Variable ("Optional, when specified, this variable can be used in formulas below."), Formula ("Can contain math expression with all the variables specified above.");
  - the dependency dropdown: Independent, Ingredient of, Product of, Item ingredient of, Fluid ingredient of, Item product of, Fluid product of, and `#__1__` for the row it depends on (`#` while none is chosen);
  - Available variables: "Number from above", "Crafting time of parameter N", "Item count of ingredient __1__ of parameter N.", "Stack size of parameter N", "Rocket capacity of parameter N";
  - messages: "Nothing to parametrise", "Source of dependency isn't above."; elsewhere in the file, "__1__ is used, but it is not available at this position. (You can always use only parameters above)" (`used-before-available`), "__1__ is set to be ingredient of itself." (`cant-depend-on-itself`) and "__1__ parameters cannot be used here." (`parameter-signal-not-allowed`);
  - `[collector-context]`, where a value was found, shown in the Value's tooltip: Description __1__, Filter, in __1__, in circuit condition __1__, Recipe, Signal __1__×__2__, Request __1__×__2__, Filter __1__, Name __1__, Inventory filter, Output, in formula __1__, wait conditions (ticks, damage amount, station name, item), in train, in train __1__, Schedule entry __1__, Train group __1__, Train stop limit, Train stop priority. This is the game's own list of the kinds of place values come from (§4).
  - `parametrise-build`: "Parametrised build"; the shortcut's tooltip "Parametrise/reconfigure the blueprint."; the setting `show-parameters-in-selection-lists`.
- **The runtime API** has no access to a blueprint's parameters (only `defines.input_action.parametrise_blueprint`): scripts see them only in exported strings. So the session (§8) needs a tester for the window and the prompt; a script records the results by exporting the cursor. `MathExpression` documents the formula grammar (§6.3).
- **The dump:**
  - `parameter-0` … `parameter-9` as item, recipe, fluid, asteroid chunk and simple entity, each with `parameter: true`, subgroup `parameters`, and an icon (`__base__/graphics/icons/parameter/parameter-N.png`);
  - 179 items carry an explicit `weight`; the rest get a weight the game works out from recipes. `utility-constants` has `default_rocket_lift_weight` 1,000,000 (§6.3);
  - recipes, their ingredients, amounts, products and `energy_required`; items' `stack_size`.
- **The shots** in `game-reference\windows\blueprint-setup\`: `parametrise.png` (a fresh window: an item, a number, a recipe), `parametrise-set.png`, `parametrise-named.png` (three ticked and named rows, then an unticked item and number; number rows have a checkbox before Formula), `parametrised-build.png`, `parametrised-build-named.png`, `parametrised-build-filled.png` (the prompt beside the ghosts: two item slots and the check).
- **The library's 8 parametrised blueprints** use id rows only, in splitter `filter`, inserter `filters[]`, requester `request_filters.sections[].filters[]` and crusher `recipe`. Their rows: `{"type":"id","name":…,"id":"parameter-N","quality-condition":{"quality":"normal","comparator":"="}}`, and one unticked `{"type":"id","name":"Output","id":"electronic-circuit","parameter":false}`. Basic Crusher Right stores parameter-2, -1, -0: the stored order is the window's, whatever the numbers. Unnamed blueprint (9) holds `parameter-0` at all five qualities; Fulgora's Item Filter uses comparators.
- **The designer's code:** recipes with ingredients, amounts, products and crafting time (`MachineSettings`), stack sizes (`ItemFacts`), the field models (`Requests`, `Condition`, `Arithmetic`, `DeciderCondition`, `DeciderOutput`, `ScheduleEdits`), the signal and recipe pickers, which skip `parameter` prototypes (`Signals.cs`, `MachineSettings.RecipesFor`), and `RichTag` (private in `MainWindow.Logistics.cs`).

## 2. What the designer does, in four parts

1. **C1: the model.** `parameters` read and written row by row, keeping every key a row has; placeholders drawn as the game draws them and kept by every edit.
2. **C2: the Parametrise window.** A button in the "Blueprint item" panel opens "Blueprint parametrisation": one row per distinct value the blueprint holds. Ticking Parameter makes a placeholder; changing a Value without ticking replaces it everywhere (the global replace, FFF #392), which is worth having in the designer on its own. Confirm applies it all as one step of undo.
3. **C3: the parametrised build.** A parametrised blueprint string pasted into hand (Ctrl+V) asks for its values, then places with them, the dependent rows and formulas worked out.
4. **C4: copies.** A copy made on the canvas keeps its placeholders and the rows they need (audit gap 3).

Out of scope: picking `parameter-N` in the ordinary pickers (the game hides them too unless a setting is on; the window is the way to make them), and parameters in books.

## 3. C1: the model

### 3.1 The rows

`blueprint.parameters` is a list of rows in the window's order. Each row is kept as its own JSON object: the designer reads the keys it knows and leaves every other key, and the key order, alone.

- **An id row** (`"type":"id"`):
  - `id`: the value, `parameter-N` when ticked, else the real name (no type is stored);
  - `name`: optional;
  - `quality-condition`: `{quality, comparator}`, optional;
  - `parameter: false`: unticked (a ticked row leaves the key out);
  - a dependency: `"ingredient-of": "parameter-N"` (the source's own placeholder, not a row position), and the other five kinds under keys to confirm (§9 Q1). Until then the designer reads and keeps any such key but offers only Independent and Ingredient of.
- **A number row** (`"type":"number"`):
  - `number`: a string holding the value;
  - `name`, `variable`, `formula`: optional;
  - `dependent: true`: the formula is on;
  - `not-parametrised: true`: unticked.
- A new row is written only when it is ticked, named, has a variable or a formula (blueprint-setup §7.2). A stored row is kept as it is, whatever it holds, until the user changes it.
- New rows are written with keys in this order, the order the library and forum strings mostly show: id rows `type, name, id, quality-condition, parameter, <dependency>`; number rows `type, number, name, variable, formula, dependent, not-parametrised`. An existing row edited keeps its order; a new key goes after its nearest predecessor in that list (`BlueprintSetup.Put`).
- `parameters` goes in its place in the blueprint's key order (after `tiles`, before `item`, `BlueprintSetup.BlueprintOrder`), and is removed when no row is left.

### 3.2 Placeholders in the blueprint

A ticked id row's `parameter-N` stands in the buildings wherever the value stood (§4). Number rows put nothing in the buildings: their sites keep the number, and the row says which number is the parameter. Nothing resolves or drops a placeholder except Confirm in C2 and the build in C3.

- **Drawn:** `parameter-N` shows its own icon in alt mode, in the tree and in the building windows' slots. The icons are looked up by prototype, not through the pickers' entries (which skip parameters); C1 checks each place and fixes any that goes through the entries. A machine whose recipe is a placeholder shows the placeholder as its recipe icon; *which fluid connections it draws* is a §9 Q9 shot, and until then it draws those of no recipe.
- **Kept:** settings paste, copy, fast replace and the upgrade planner keep placeholders as they keep any value. The settings window shows them in their slots; changing such a slot swaps it for a real value, as in the game.
- **A placeholder recipe is makeable by every machine that picks a recipe.** The parameter recipes have the category `parameters`, which no machine crafts, so today `MachineSettings.Makes` refuses them and settings paste (`SettingsPaste`) silently leaves the target's recipe alone. C1 makes `Makes` accept a `parameter` recipe for any machine with a recipe choice, with a test that settings paste carries it. *§9 Q9 checks the game agrees (a placeholder in a chemical plant and a centrifuge).*

## 4. Sites: where values are found

C2's rows and C3's replacements both work on **sites**: each place in a building, schedule or text that holds an id or a number. Sites are collected once, from the blueprint as it stands, by `ParameterSites.Collect(blueprint)` in Format. Each site has an owner (a building or a schedule), its JSON path, its kind, its context words, its value and, for a number, its range.

### 4.1 Id sites

| Context (game's words) | JSON | Shape |
|---|---|---|
| Recipe | `recipe` (with `recipe_quality`) | recipe name |
| Filter | a splitter's `filter` | item `{name, quality, comparator}` |
| Filter __1__ | `filters[]` (inserters, loaders), `chunk-filter[]` (the asteroid collector), each with `index` | item or chunk |
| Inventory filter | `inventory.filters[]` (cargo wagons) | item |
| Request __1__×__2__ | `request_filters.sections[].filters[]` and a logistic section's `filters[]` (the requests' owners in `Requests.cs`: storage, requester and buffer chests, the roboport, the landing pad, the hub) | item or signal |
| Signal __1__×__2__ | a constant combinator's `control_behavior.sections.sections[].filters[]` | signal |
| in circuit condition __1__ | every `circuit_condition` and `logistic_condition`, and a display panel's `control_behavior.parameters[].condition`: `first_signal`, `second_signal` | signal |
| in __1__ | the arithmetic combinator's `arithmetic_conditions` (`first_signal`, `second_signal`, `output_signal`); the decider's `decider_conditions.conditions[]` (`first_signal`, `second_signal`) | signal |
| Output | the decider's `outputs[]` and `else_outputs[]` (`signal`) | signal |
| Output (the selector) | the selector combinator's `index_signal`, `count_signal`, `quality_source_signal`, `quality_destination_signal`, `select_quality_from_signal` | signal |
| Signal (reader and output signals) | `control_behavior` keys the designer's windows set, by building: the inserter's `stack_control_input_signal`; machines' `working_signal`, `recipe_finished_signal`; the roboport's four `*_output_signal`s and `roboport_count_output_signal`; the train stop's `train_stopped_signal`, `trains_count_signal`, `trains_limit_signal`, `priority_signal`; rail signals' `red/orange/green/blue_output_signal` (their `circuit_close_signal` and `circuit_read_signal` are switches, not signals); the lamp's `red_signal`, `green_signal`, `blue_signal`, `rgb_signal`; the accumulator's `output_signal`; the reactor's `temperature_signal`; the cargo wagon's and hub's `empty_slots_signal`; the hub's `damage_taken_signal`, `speed_signal`; the silo's `launched_signal`; the lab's `technology_level_signal`; the constant clock signals of the selector (`game_tick_signal`, `day_tick_signal`, `day_length_signal`); the speaker's `parameters.volume_signal_id` and `alert_parameters.icon_signal_id` (on the entity, not under `control_behavior`); a display panel's `icon` and `control_behavior.parameters[].icon` | signal |
| Description __1__, Name __1__ | rich-text tags in `player_description` (combinators), display panel `text` and `parameters[].text`, a train stop's `station`, logistic sections' `group` | tag |
| Schedule entry __1__, wait conditions, Train group __1__ | `schedules[]`: records' `station` (tags), wait conditions' item and fluid signals; train groups' names and interrupts (tags, signals) | tag, signal |

- **Only the game's own buildings.** Keys are collected only as listed, for the building types the designer has a window for (`WindowCoverage`). A mod building's fields are learned, not known (mod-support), and are never collected or rewritten.
- **Special signals** (`signal-each`, `signal-anything`, `signal-everything`) are not rows: they stand for many signals, and the game has `special-signal-not-allowed`. *§9 Q5 confirms.*
- **Formulas elsewhere:** the game's "in formula __1__" context has no field the designer models (an arithmetic combinator holds no formula string). *§9 Q5 asks where it appears.*
- **One row per name.** A row stores only a name, so rows group sites by name alone: an `iron-gear-wheel` recipe and an `iron-gear-wheel` filter are one row, as `parameter-N` is one placeholder across item, recipe, fluid and asteroid chunk. *§9 Q5 confirms this.*
- **Qualities.** One name at several qualities is one row (blueprint-setup §7.3). A replace changes only the name; each site keeps its quality and comparator.
- **Writing a site takes the new value's shape:**
  - **a placeholder keeps each site's type:** ticking writes `parameter-N` into every site with the type that site already had (`{"type":"fluid","name":"parameter-0"}` in a fluid signal, no type in an item signal, a recipe name in `recipe`); only a C3 value retypes it. A row with any signal site of a type that has no parameter prototype (virtual signal, space location, quality, and entity until §9 Q6) can't be ticked (§5.3);
  - a real value takes its own type: `type` left out for an item, written for a fluid, virtual signal, recipe, entity, space location, asteroid chunk or quality, in the signal's own key order (`SignalId.ToJson`);
  - an item-only site (a filter, an inventory filter, a request in a chest) refuses a value that isn't an item, and a recipe site one that isn't a recipe (§5.3, §6.2);
  - a tag keeps its `,quality=` part and changes its tag name with the type (`[item=` to `[fluid=`). Tag names map to signal types as the game writes them: `item`, `fluid`, `recipe`, `entity`, `virtual-signal` for `virtual`, `space-location` (and `planet`, read only) for `space-location`, `quality`, `asteroid-chunk`. `RichTag` moves to Format and gains `asteroid-chunk` and the quality part.
- Not collected: modules (`items[]`), the blueprint's own description and icons. *§9 Q5 asks whether the game collects them, and the table grows to match.*

### 4.2 Number sites

| Context | JSON | Range |
|---|---|---|
| Request __1__×__2__ | requests' `count`, `max_count` | 0 to 2³¹−1; count ≤ max_count, checked per request after the whole pass |
| Signal __1__×__2__ | a constant combinator's filters' `count` | int32 |
| in circuit condition __1__ | `constant` of circuit and logistic conditions and of a display panel's message conditions (written by the game, 0 too, unless there is a second signal) | int32 |
| in __1__ | `first_constant`, `second_constant` (arithmetic); conditions' `constant` (decider, left out at 0) | int32 |
| Output | the decider's outputs' `constant` | int32 |
| Wait conditions | `ticks`, `damage`, item and fluid conditions' `condition.constant` | ≥ 0 / int32 |
| Train stop limit, priority | `manual_trains_limit`, `priority` | 0 to 2³¹−1; 0 to 255 |
| (the designer's) | an inserter's `override_stack_size` | 1 to its maximum (`Inserters.MaxHandSize`) |

- **Only keys present are sites.** A field left out at its default (a decider output's constant 1, a decider condition's constant 0, a train stop's priority 50, a request with no maximum) is not a site. *§9 Q5 asks whether the game lists such defaults; the designer follows.*
- **Written through the field's own model** (`Requests`, `Condition`, `DeciderOutput`, …), so a value that equals the field's default is written as the game writes it (left out where the game leaves it out).
- **Numbers are whole numbers.** Float fields (a speaker's volume, a lamp's colour, a section's multiplier) are not sites. *§9 Q2 checks decimals.*
- **Grouped by value:** two places holding 100 are one row.
- **Ranges come from the game data:** Format collects sites with their kind; the App attaches each site's range from GameData (the inserter's maximum) before C2 or C3 checks it.

### 4.3 Replacing

C2's Confirm and C3's build both replace in **one pass**: every site is bound to its row by its value as collected (two stored rows of the same value: the first binds), then each site is written once from its row's new value. So a swap (iron plate to copper and copper to iron) or a chain (100 to 200 and 200 to 400) comes out as meant. A value outside a site's range is refused in C2 and clamped in C3; either way one status message says how many sites and names the first ("3 left as they were: priority 300 is more than 255, Train stop"). *What the game does with an out-of-range value is §9 Q2.*

## 5. C2: the Parametrise window

### 5.1 Opening

- A **Parametrise…** button at the bottom of the "Blueprint item" panel (blueprints only). Tooltip: the game's "Parametrise/reconfigure the blueprint."
- It opens "Blueprint parametrisation" as its own overlay, centred over the canvas, dragged by its title bar. Confirm applies. × and Esc close it: they discard until §9 Q10 says otherwise. While it is open, clicks on the canvas do nothing, as with a building's window.
- With no sites and no rows it says "Nothing to parametrise", as the game.

### 5.2 The rows

As in `parametrise-named.png`, one row per value, top to bottom:

- **Order:** the stored rows first, in their order; then the values found with no row, in the order the sites were found (buildings in their order, then schedules). *The game's order on a fresh blueprint is §9 Q6.*
- **An id row:** Name (a text box), Value (the value's icon; a ticked row shows the purple numbered placeholder), Parameter (a checkbox), and the dependency dropdown (enabled only when ticked).
- **A number row:** Name, Value (a number box), Parameter, Variable (a short box), and a checkbox and box for Formula.
- **A stored row no site uses any more** (its buildings removed since): shown as stored, its Value tooltip "Not found in the blueprint" (the designer's words). Confirm keeps it.
- **A placeholder with no row** (`parameter-N` in a site, left by a copy or an unfilled build): shown as a ticked, unnamed, Independent id row. It counts as a change: Confirm writes it as a row, so the blueprint stays consistent.
- **The grip** on the right drags a row up or down, as the game's tooltip says. A row left depending on one below it, or using a variable defined below, shows the game's message under it ("Source of dependency isn't above.", `used-before-available`), and Confirm is disabled until it is fixed.
- **The Value's tooltip** lists where the value was found, one line per site in the game's context words with the building's name ("Filter 1, Bulk inserter", "Request 200×Iron plate, Requester chest", "Recipe, Assembling machine 2").
- The footer has the check (Confirm) at the right, as the game's.

### 5.3 What each control does

- **Parameter on an id row:** the row takes `parameter-N`, the lowest N held by no row and by no site. When all ten are taken the checkbox is disabled, with the designer's tooltip "All ten parameters are used." *(the game's behaviour is §9 Q6).* On Confirm every site of the row's value takes `parameter-N`, keeping its quality, and the row is written `id: parameter-N` with `quality-condition`: `{"quality":"normal","comparator":"="}` (the library's every row; *for a value held only at another quality, §9 Q6*).
- **Ticking a row with a signal site of a type that has no parameter prototype** (virtual signal, space location, quality; entity until §9 Q6) is refused with the game's `parameter-signal-not-allowed` ("Virtual signal parameters cannot be used here.", with the type's name). *§9 Q6 confirms.*
- **Parameter off on an id row:** the row's Value goes back to the value it had when the window opened. A row stored ticked has no other value: it keeps `parameter-N` as its Value, faint, until a value is picked, and Confirm is disabled until then (*the game's behaviour is §9 Q8*).
- **A row's own value follows a global replace:** an unticked stored id row's `id` and a stored number row's `number` take the new value.
- **Changing a Value without ticking** (the global replace): an id row's Value opens the picker of the kinds its sites take (recipes for a recipe site, items with quality for item-only sites, Select a signal where every site is a signal); a number row's Value takes a whole number. On Confirm every site of the old value takes the new one (§4.3). A recipe a machine can't make, or a value a site can't hold (§4.1), is refused per site, the status bar saying how many were left as they were.
- **Name, Variable:** written as typed. A Variable typed or changed in this window must be a name `MathExpression` reads as an identifier (letters, digits and `_`, not starting with a digit), unique, case-sensitive, and none of the built-in names (§6.3). Stored rows are not checked unless edited. *§9 Q2 checks the game's rule.*
- **The dependency** (a ticked id row): Independent, or a kind and then `#n`, where n is the source's parameter number, chosen among the ticked id rows above. A row can't depend on itself (`cant-depend-on-itself`). The row's sites take its own `parameter-N`, which C3 fills from the source.
- **Formula:** ticking it marks the row dependent; the box takes an expression checked as typed (§6.3), its errors under the row. An ⓘ by Formula shows the game's "Available variables" list for that row: "Number from above" for each Variable above, and for each ticked id row above its `pN_s`, `pN_t`, `pN_iK` and `pN_r` with the game's words. Confirm doesn't evaluate formulas: the sites keep the stored number, and only C3 works them out. *§9 Q2 checks the game's Confirm.* A dependent row is never asked for in C3.

### 5.4 Confirm

Confirm checks every edited row (values picked, variables used only below their definition, formulas valid, dependencies above), then applies, as one step of undo:

- the site replacements (§4.3), as one `ChangeEntities` over the buildings touched and a `SetSchedules` where schedules change;
- the new `parameters` (a `SetKeys`), or its removal when no row is left. Rows the user didn't touch keep their JSON objects as they were.
- The three go in one `CombinedEdit`, applied once, so undo takes them back together.

Confirm with nothing changed makes no edit and no undo step. The panel's Components and the canvas refresh as after any edit.

## 6. C3: the parametrised build

### 6.1 When it asks

- **Ctrl+V** of a blueprint string whose `parameters` has independent ticked rows (id rows Independent, number rows ticked without a formula) puts the blueprint in hand and opens "Parametrised build" over the canvas, as `parametrised-build-filled.png` shows: one slot per such row, labelled by its name or "parameter-N", and the check. Canvas clicks don't place while the panel is open.
- **A canvas copy (Ctrl+C, Ctrl+X) never asks:** it keeps its placeholders (§7).
- **The slots:** an id row's slot opens the picker of the kinds its sites take (as in §5.3; a recipe slot offers only recipes every machine of its sites can make); a number row's slot is a number box holding the blueprint's value. Unticked rows are not asked; an unticked number row with a Variable feeds formulas with its stored number.
- **The preview is live:** each pick redraws the blueprint in hand (alt mode shows the chosen icons), as FFF #392's GIF shows. A slot still empty shows its placeholder. *The game places its panel beside the cursor; the designer opens it centred, and it drags.*
- **The check** closes the panel; the hand then places as usual, every click with the chosen values, until the blueprint is put away. **×** puts the blueprint away (*the game's Cancel and whether each placement asks again are §9 Q3*).
- A row left unchosen keeps `parameter-N` in the buildings placed, as the game's ghosts do. Placed into a blueprint, the unresolved rows, and the rows they depend on or take a variable from, stay with what is placed and go through the same merging as a copy (§7), so a placeholder never lands on the target's own parameter of that number.
- A blueprint with no independent rows goes straight into hand, its formulas worked out.

### 6.2 Resolving

Top to bottom, as the game evaluates:

1. Each independent row takes its chosen value.
2. **Ingredient of `#n`:** the source's recipe: the value itself when it is a recipe; for an item, its default recipe, which is taken as the recipe of the same name, else the only recipe making it that isn't recycling, else none (*solid fuel, uranium and asteroid ores are §9 Q1*). Rows depending on the same source take its ingredients in their order: the first such row ingredient 1, the next ingredient 2. Item ingredient of counts only item ingredients, Fluid ingredient of only fluids (*whether the counters are shared, and whether plain Ingredient of skips fluids, are §9 Q1*). No such ingredient: the row resolves to nothing, and its sites keep `parameter-N`.
3. **Number rows:** an independent ticked row takes its typed number; a formula row its formula's value, with the variables of the rows above (§6.3), rounded as §9 Q2 finds (until then, to the nearest whole number, halves away from zero).
4. **Replacing** (§4.3) in a copy of the held blueprint: every site of a resolved id row takes its value, keeping its own quality, except that sites at normal take the quality picked in the slot (*for a name held at several qualities, §9 Q4*); every number site holding a row's stored number takes the row's new number, clamped to its range. `parameters` is dropped from what is placed, except the rows of unchosen slots (§6.1): ghosts carry real values, formulas live only in the blueprint.

### 6.3 Formulas

`MathExpression`, a parser and evaluator written from scratch in Format, to the API's grammar:

- numbers: decimal with an optional fraction and exponent (`3.2`, `.6`, `4.2e-5`) and hexadecimal (`0x2a5f`);
- `+ - * / ^` and brackets, by the usual precedence; a leading minus as in `-x` (*§9 Q2 confirms*);
- functions `abs`, `log2`, `sign`, and `max`, `min` with 2 to 255 arguments separated by commas;
- variables: each number row's Variable above, and for each ticked id row above holding `parameter-N`:
  - `pN_s`, its stack size;
  - `pN_t`, its recipe's crafting time in seconds (the default recipe for an item, as in §6.2);
  - `pN_iK`, the amount of ingredient K of that recipe, K counting from 1;
  - `pN_r`, rocket capacity: `floor(default_rocket_lift_weight / weight)`, both read from the dump, for an item of any item class (item, ammo, capsule, module, armor, rail planner, …) with an explicit `weight`; never an entity's `weight`, which is mass. For any other item the designer can't work it out: the row keeps its stored number and the status bar says so.
- A variable that can't be worked out (an unfilled parameter, a fluid's stack size, a missing ingredient) makes its row keep its stored number, with a status message. A result outside int32 is clamped.

## 7. C4: copies

- **Ctrl+C and Ctrl+X on the canvas** of a parametrised blueprint take, with the buildings, the rows they need: the id rows whose `parameter-N` the copied buildings or their schedules hold, the number rows whose number some copied site holds and that are ticked or have a formula, and every row those depend on or take a variable from, in their order. `HeldBlueprint` gains `Parameters`, and `Encode` writes them, so the clipboard string pasted into the game is parametrised too.
- **Placing that copy on the canvas** places it as it is, placeholders kept, never through C3: moving a section within a parametrised blueprint must not resolve it.
  - **Merging rows into the target,** whatever blueprint the copy came from (the target's rows may have changed since the copy, so rows are always compared):
    - **Id rows:** an incoming `parameter-N` whose row is the same JSON as the target's row of that number is kept as it is. Every other incoming `parameter-N` is renumbered to a number free in the target by rows and sites (§5.3), and its row is added at the end of the target's `parameters`.
    - **The mapping is built first,** old number to new for every incoming parameter, avoiding the target's numbers and every number already handed out, then the copy's sites, dependency keys and formulas are rewritten in one pass, so a renumber never lands on another of the copy's own numbers.
    - **Number rows:** a copied number row is added unless the target has the same row JSON; its formula's `pN_s`, `pN_t`, `pN_iK` and `pN_r` follow the mapping. A copied Variable whose name the target already uses for another row is renamed with a suffix (`X` to `X_2`, in that row and every formula of the copy that uses it).
    - All of it happens in the placing step. Placing is refused if more than ten parameters would be needed: "The blueprint would need more than ten parameters." (the designer's words). *What the game does when one parametrised blueprint is pasted into another is §9 Q7.*
- **The clipboard string,** pasted back with Ctrl+V, is a parametrised blueprint like any other and goes through C3.

## 8. Order of work

1. **The session,** `tools/parameters-check`: a prepared scenario with a panel per question, the tester working the window and the prompt, a script exporting the cursor after each step (results to `script-output`). Shots only where an export can't answer.
2. **C1** with tests: rows round-trip key for key; placeholders survive settings paste, copy and fast replace; the sites list on the library's 8 blueprints and on built examples of every table row.
3. **C2,** with tests for a swap and a chain (100 to 200 and 200 to 400) in one pass; then the user tests: tick, name, reorder, global replace of an item, a recipe and a number, a swap, a dependency, a formula; undo.
4. **C3,** then the user tests: the crushers placed with chosen values; a formula row; an ingredient-of row.
5. **C4.**
6. **The check, in the game:** blueprints parametrised in the designer, pasted into the game and built through its prompt, the result read back; and the game's parametrised blueprints placed in the designer, compared with the game's placement of the same values.

## 9. To learn in the game (§8 step 1)

1. **Dependencies:** the keys written for Product of and the Item and Fluid variants; whether plain Ingredient of skips fluids; whether rows of different kinds on one source share a counter; the default recipe of an item with no recipe of its name (solid fuel, uranium-235, an asteroid-crushed ore).
2. **Numbers:** whether `number` holds a decimal; how a fractional formula result is rounded; whether `-x` parses; the game's rule for a Variable's name; what happens to an out-of-range result (a priority of 300); whether the window's Confirm evaluates formulas into the sites.
3. **The prompt:** what Cancel (×) does; whether each placement asks again or the values stay; whether unnamed ticked number rows are asked for.
4. **The slots:** which picker an id parameter offers when its sites mix kinds (an item filter and a recipe); for a name held at several qualities, which sites the picked quality goes to.
5. **Sites:** which of §4's fields the game collects (build one of each, open the window, record the rows and their tooltips); whether an item and a recipe of the same name are one row; whether modules, the blueprint's own description and icons, and omitted defaults (a decider output's constant 1) appear as rows; whether special signals (each, anything, everything) appear; where "in formula __1__" appears.
6. **Rows:** the order on a fresh blueprint; whether a row's parameter number can be chosen; what ticking a virtual, space location, quality or entity signal does; what an eleventh tick does; the `quality-condition` written for a value held only at rare.
7. **Copies:** whether a copy keeps `parameters`; what pasting a parametrised blueprint into another blueprint does with its rows.
8. **Unticking** a row stored ticked: what Value it shows.
9. **A placeholder recipe:** the fluid connections a machine draws with a `parameter-N` recipe (a shot); whether a chemical plant and a centrifuge take one.
10. **The window's ×:** whether it discards or applies.
