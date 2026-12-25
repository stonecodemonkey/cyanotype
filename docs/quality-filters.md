# Filters and quality

Draft 4 (2026-12-25: review rounds 2 and 3, the game session `tools/quality-filters-session`, the user's shots). The first item of the parity audit's order ([parity-audit.md](parity-audit.md), gaps 1 and 2): item filters that take a quality comparator, as the game's do, read and written as the game writes them. Section 1 lists the sources; sections 2 to 7 are the spec. *Italic* marks what is still to confirm (§8).

## 1. Sources

- **The API** (`runtime-api.json`, 2.1.28):
  - `ItemFilter`: a table `{name, quality, comparator}`, **every key optional**; `comparator` "defaults to `=`"; `quality` "defaults to empty, so any quality items will match the filter". As a bare string, quality is normal and the comparator `=`.
  - `BlueprintItemFilter`: `{index, name, quality, comparator}`, all but `index` optional: the shape of an inserter's `filters` and of a wagon's `inventory.filters`.
  - `ComparatorString`: `=`, `>`, `<`, `≥`, `≤`, `≠`, and the ASCII forms `>=`, `<=`, `!=`.
- **The user's library** (2026-12-25, every string decoded; counted again by review round 2):

  | Filters | As written | Count |
  |---|---|---|
  | Inserters' `filters` | an item, `quality` and `comparator`: normal `=` 1,469, others 13 | 1,482 |
  | | **no item**, a quality and a comparator (`{index, quality: "uncommon", comparator: "≥"}`); 72 of them with `=` | 151 |
  | | an item, neither quality nor comparator (any quality) | 1 |
  | Splitters' `filter` | an item, both: normal `=` 171, normal `≥` 15, normal `>` 9, others `=` 7 | 202 |
  | | **no item**, both: normal `>` 4; uncommon, rare and epic each 2 `>` and 2 `=` | 16 |
  | Cargo wagons' `inventory.filters` | an item, normal `=` | 5 |
  | Deconstruction planners' `entity_filters` | `{name, index}`, in that order | 4 |
  | Upgrade planners' mappers | `from`: no quality (56); `to`: no quality (48), `quality: "legendary"` without a comparator (8) | |
  | `parameter-0` as the item | inserters 8, splitters 14 | |

- **The game's Set request** (`quality-comparator.png`; m4-design §4.7): the comparator dropdown left of the quality row: Any quality (the multi-coloured quality icon), `>`, `<`, `=`, `≥`, `≤`, `≠`. The designer's Set request and Set orbital request have it (`MainWindow.Logistics.cs`), with the words "Any quality" where the game shows the icon; at Any quality they keep a quality pressed.
- **The user's shots** (2026-12-25, in `game-reference\windows`):
  - `filter-picker-inserter.png`: the bulk inserter's picker, titled "Set the filter", with the comparator dropdown open left of the quality row, in Set request's order; the green check at the right.
  - `filter-picker-splitter.png`: the splitter's picker, `>` and rare chosen **and no item selected**, the check green; the splitter's Filter slot behind it shows `>` and the rare mark with no item: a quality-only filter.
  - `filter-picker-wagon.png`: the cargo wagon's slot filter picker, opened on an empty slot at Any quality with no quality pressed (the row not greyed), the check greyed.
  - `filter-picker-deconstruction.png`, `filter-picker-upgrade-from.png`: the deconstruction planner's and the upgrade planner's From pickers ("Set the filter"), each with a quality row and the same dropdown, opened on an empty slot at Any quality, the check greyed. The deconstruction picker's tabs include trees and rocks and a "?" tab, and the upgrade From picker's open tab shows items such as wood, coal and rocket fuel; the designer offers buildings (and, in From, modules) only. Noted for the audit's planner item, not changed here.
  - `filter-picker-storage-chest.png`: the storage chest's logistic filter picker ("Set the filter"): the quality row only, **no dropdown**.
  - `filter-picker-empty-slot.png`: the bulk inserter's picker opened on an empty slot: Any quality, no quality pressed, the check greyed.
  - `filter-picker-after-item.png`: the same picker after a click on an item: the dropdown switched to `=` and normal pressed.
  - `inserter-filter-slots-normal.png`: an `=` normal filter's slot shows the item alone; a `≥` normal filter's shows `≥` and normal's mark, a small grey dot (`__base__/graphics/icons/quality-normal.png`).
  - `filter-slots-quality-only.png`: five quality-only filters, `≥` normal to `≥` legendary: each slot empty but for the comparator and the quality's mark at its bottom left, normal's grey dot included.
  - `inserter-filter-slots.png`: `≤` with a normal filter (the grey dot hard to see on the green circuit), `≤` and the uncommon mark; an Any quality filter shows the multi-coloured quality mark alone.
  - `alt-inserter-filter.png` and `alt-filters\*.png` (by `take_screenshot` at zoom 4 in the session): alt mode draws the item at icon size and, at its bottom left, the quality mark small with the comparator just to its left at the mark's height. `alt-eq-normal.png`: nothing beside the item. `alt-gt-normal.png`: `>` and the grey dot. `alt-quality-only-ge-rare.png` and `alt-quality-only-all.png`: a quality-only filter draws the mark at icon size in the item's place, the comparator to its left.
- **The game session** (`tools/quality-filters-session`, 2026-12-25):
  - With no item selected, choosing a comparator and a quality enables the check; the game wrote `{quality: "uncommon", comparator: "≥"}`.
  - The picker has no deselect: once an item is selected, only another item replaces it.
  - A wagon slot filter must have an item.
  - Every empty slot, the inserter's included, opens at Any quality; a click on an item there switches to `=` and presses normal.
- **The approved alt-mode rule** (m4-plan §1 step 1; `AltMarks.FilterQuality`): each filter is drawn with its quality's mark, or the any-quality mark when it names none.
- **The parity audit and review** (verified in the code):
  - the inserter's `SetFilter` (`MainWindow.BuildingTypes.cs`) writes a normal pick as a bare `{index, name}`, which the API reads as any quality;
  - the item picker (`OpenItemPicker` → `OpenPicker`, `MainWindow.Picker.cs`) has a quality row but no comparator, and takes nothing when item and quality are unchanged, so a comparator alone could never be changed;
  - every filter writer rebuilds the object and drops the keys it doesn't know: the inserter's `SetFilter`, the splitter's (`MainWindow.OtherTypes.cs`), `Vehicles.SetFilter` (`Format/Trains.cs`), `DeconstructionSettings.SetFilter` (`Planners.cs`);
  - every filter reader skips filters with no item, so quality-only filters are invisible and can't be edited: `ReadFilters` (inserter), `Vehicles.Filters` (which also reads a missing quality as normal), the splitter's slot, `AltMarks.AddFilters` and `AddSplitter`;
  - the deconstruction planner's filters are names only (`DeconstructionSettings.EntityFilters`), and `TakesEntity` ignores quality;
  - the planners' pickers are `OpenPicker` with no quality row (`OpenFilterPicker`, the upgrade planner's From), taking on a single click;
  - `AltMark` (`AltMarks.cs`) draws icons and sprites only, no text.

## 2. What changes

| Where | Field | Comparator | Quality only (no item) | An empty slot opens at |
|---|---|---|---|---|
| Inserter filters (m4-design §5.3) | `filters[]` | yes | yes (library 151; session) | Any quality (session) |
| Splitter filter (m4-design §5.4) | `filter` | yes | yes (library 16; shot) | Any quality |
| Cargo wagon slot filters (m5-plan §5) | `inventory.filters[]` | yes | no (session) | Any quality (shot) |
| Deconstruction planner filters (toolbar-design) | `settings.entity_filters[]` | yes | no (a building) | Any quality (shot) |
| Upgrade planner From (toolbar-design) | `settings.mappers[].from` | yes | no (a building or module) | Any quality (shot) |
| Upgrade planner To | `settings.mappers[].to` | no: a quality only (library) | no | as today |
| Storage chest's logistic filter (m4-design §5.5) | `request_filters.sections[0].filters[0]` | no (shot) | no | normal, as today |

The deconstruction planner's **tile** filters stay as they are (no quality). This table replaces m5-plan §5's wagon filter rule (`comparator: "="`, normal unless the picker's quality is set): a wagon filter now takes any comparator and Any quality.

**Not here**, kept as they come and not edited by this work (`ItemFilters.Read` will serve them later):

- logistic requests: Set request and Set orbital request keep their own comparator rules (m4-design §4.7: while the minimum is above 0, only Any quality and `=`, the API's `LogisticFilter.min`; the dropdown's tooltip says so). Changed after the user's test (2026-12-25), as the controls fought: the dropdown is the shared control (§6); at Any quality no quality is pressed, and pressing one chooses `=` with it, as in "Set the filter" (§3); a request's slot draws its marks by §5's rule (the any-quality mark at Any quality);
- the selector combinator's `quality_filter` (its own comparator, `MainWindow.Combinators.cs`); signals in circuit conditions and combinators (a signal has a quality, never a comparator); recipe quality; modules;
- other item filters no window of the designer edits: `burner_fuel_inventory` filters, cars' and spidertrons' trunk and ammo filters (vehicles are parity item 3), the infinity cargo wagon's inventory, loaders' filters, the lane splitter's filter, containers' and logistic containers' inventory filters.

**Moved to the blueprint setup spec** (parity order item 2): a copy dropping the blueprint's `parameters` (audit gap 3). What a paste does with a parametrised blueprint's parameters (the game asks for their values on paste, and a parameter's number belongs to its blueprint) is that spec's question; a fix here alone would carry parameter lists into blueprints that can't edit them.

## 3. The filter picker

`OpenPicker` takes a new option, *comparator*, and every picker of §2 uses it as the table says:

- **Title:** "Set the filter", as the game's, for every picker of §2 (today "Select an item", "Select an entity", "Upgrade from"). The upgrade planner's To picker and the deconstruction planner's tile picker keep their titles and take on one click, as today.
- **The quality row** is shown in every picker of §2: the planners' pickers gain it (the deconstruction planner's and the upgrade planner's From, today without one).
- **The comparator dropdown**, where §2 says yes, left of the quality row: Any quality (the multi-coloured quality icon), `>`, `<`, `=`, `≥`, `≤`, `≠`.
- **Select, then take,** as the game's: a click selects an item, a double-click on an item or the check takes. The planners' pickers, which take on one click today, change to this. A click or double-click on a quality only presses it.
- **Opening on an empty slot:** Any quality, no quality pressed, nothing selected, the check greyed (the storage chest's and the To picker: as today).
- **Opening on a set slot:** its item selected (none for a quality-only filter), its quality pressed and its comparator chosen; a filter with no quality opens at Any quality, no quality pressed. An item the picker doesn't offer (a `parameter-N`, a mod's item not in the game data) shows no selection in the grid but stays the selected item: taking with only the quality or comparator changed keeps its name.
- **A click on an item** selects it. If the dropdown is at Any quality, it switches to `=` and normal is pressed (`filter-picker-after-item.png`); otherwise the comparator and quality stay as chosen.
- **No deselect:** once an item is selected, only another item replaces it, as the game's. A quality-only filter is made from an empty slot (or edited from one); to turn an item filter into one, clear the slot first (right click on the slot, as today).
- **Any quality** releases the quality row: no quality pressed, the row still usable. Pressing a quality while at Any quality sets the comparator to `=`. Choosing a comparator while no quality is pressed presses normal. (`PickerGrid` gains this "no quality pressed" state; today its quality is never empty.)
- **The check** is enabled when an item is selected, or, where §2 allows a quality-only filter, when the dropdown is not at Any quality (the session: `≥` uncommon with no item wrote a filter). With no item and Any quality it stays greyed.
- **Taking** writes the filter (§4), one step of undo. **Unchanged** means the same item (or none), the same quality (or Any) and the same comparator; taking an unchanged filter closes and writes nothing.
- Pickers outside §2's comparator column (the storage chest's, the upgrade planner's To) keep today's row: a quality, no dropdown, no Any quality.

## 4. Reading and writing

**Reading** (one reader, `ItemFilters.Read(JsonNode?)`, for every filter of §2 but the To side):

- a bare string: that item, normal, `=`;
- no `quality`: Any quality, whatever `comparator` says;
- `quality` and no `comparator`: `=`;
- no `name`: a quality-only filter;
- ASCII comparators (`>=`, `<=`, `!=`) shown as `≥`, `≤`, `≠`.

**A filter with no item where §2 allows none** (a wagon's or a planner's, which the designer never writes; the library has none): kept as it came and shown on its slot as a quality-only filter (§5). A click opens the picker on it, with no item selected and its quality and comparator; there the check needs an item, so taking replaces it with an item filter. Right click clears it, as any filter. The deconstruction planner's `TakesEntity` ignores such a filter *(what the game does with one is unconfirmed; low impact, §8)*.

**Writing:**

- **Only edits write.** A filter not edited keeps every key as it came, a bare string or ASCII comparator included, as requests do (m4-design §4.7).
- **An edited filter** is written as an object: `name` (left out for a quality-only filter), then `quality` and `comparator` **always, normal and `=` included**; **Any quality writes neither**. The keys the filter held that the designer doesn't set (`type`, unknown keys) are kept, in place.
  - Inserters: `filters[]` `{index, name, quality, comparator}`, in index order, as today; quality only `{index, quality, comparator}` (the library's form).
  - Splitter: `filter` `{name, quality, comparator}`; quality only `{quality, comparator}`.
  - Wagon slot filters: `inventory.filters[]` `{index, name, quality, comparator}`.
  - Deconstruction planner: `entity_filters[]` `{name, index}` at Any quality (the library's order); with a quality `{name, quality, comparator, index}` (the game's export in the check, §7 step 4). The settings reader keeps quality and comparator, and **the planner honours them**: `TakesEntity` gets the building's quality and matches it with `UpgradeSettings.QualityMatches`, in whitelist and blacklist alike.
  - Upgrade planner From: `{type, name, quality, comparator}`, Any quality `{type, name}` (the library's 56), through `UpgradeSettings.SetSide`, which writes type, name, quality and comparator first and keeps the side's other keys after them (`UpgradePlanner.cs`): other keys move to the end rather than stay in place, accepted here, as From's only other key in the library, `module_filter`, comes last already. To stays as `SetSide` writes it today: `quality` only when not normal, never a comparator. (To with no quality keeps the building's own quality, `UpgradePlanner.cs`: picking normal in To keeps it, as today; noted, not changed.)
  - Storage chest: as today.
- **Settings paste** (`SettingsPaste.cs`): a recipe pasted onto an inserter writes `{index, name, quality: "normal", comparator: "="}` already, the shared writer's shape; it keeps its own line, as `Blueprint.GameData` doesn't reference `Blueprint.Format`. Inserter to inserter, splitter to splitter and wagon to wagon copy the filter objects whole, so comparators and quality-only filters carry over unchanged.
- **Filters the designer wrote before this fix** as a bare `{index, name}` meant normal but read as any quality, and can't be told apart from a real any-quality filter: they show as Any quality, which is what the game does with them. The user re-picks those that should be normal.

## 5. The slot, tooltips and alt mode

**The mark rule**, for slots and alt mode alike: the comparator is drawn when it is not `=`; the quality's mark is drawn when the quality is not normal, when the comparator is drawn, or when the filter has no item (normal's mark is its grey dot); Any quality draws the multi-coloured mark alone, never a comparator. So:

| Filter | Beside the item |
|---|---|
| `=` normal | nothing |
| `=` rare | the rare mark |
| `≥` normal | `≥` and the grey dot |
| `≥` rare | `≥` and the rare mark |
| Any quality | the any-quality mark |
| quality only, `=` normal | the grey dot (no item) |
| quality only, `≥` rare | `≥` and the rare mark (no item) |

Normal's mark is new to the code: `Prototypes.QualityIcon` returns null for normal by design (`Prototypes.cs`), and the App's `QualityIcon` and `AltMarks.AddQuality` go through it. A separate accessor for normal's icon (`__base__/graphics/icons/quality-normal.png`, from the dump's `quality.normal.icon`) is added and used only where §5's rule asks for it; `QualityIcon` and its callers stay as they are.

- **A set filter slot** shows the item and, at its bottom left, the comparator then the mark, as the rule says (`inserter-filter-slots-normal.png`). A quality-only filter shows the comparator and the mark with no item (`filter-slots-quality-only.png`). `=` is never drawn.
- **Tooltips**, on the inserter's, splitter's and wagon's slots, the planners' filter slots and the upgrade From slot: "Iron plate", "Iron plate (≥ rare)", "Iron plate (any quality)", and for a quality-only filter "Any item (≥ rare)". `=` normal is the bare name; `=` rare is "Iron plate (rare)".
- **Alt mode** (`alt-filters\*.png`): a filter's item at icon size, as today, with the rule's marks small at its bottom left, the comparator just left of the mark at the mark's height. A quality-only filter draws its quality's mark at icon size in the item's place, the comparator to its left. The comparator is drawn upright in the app's font, as the game draws it (the user, in game; the odd `≥` in `alt-quality-only-ge-rare.png` is an artefact of the script's screenshot). `AltMark` gains a text field for the comparator, drawn by the scene renderer and in `--screenshot`.

## 6. Code

- `Blueprint.Format`, `ItemFilters`:
  - `Read(JsonNode?) → (string? Name, string? Quality, string? Comparator)` per §4's rules, the bare string included;
  - `Set(JsonObject filter, string? name, string? quality, string? comparator, string[] order)` (null name: quality only; null quality: Any quality, writing neither), keeping the filter's other keys in place;
  - `Marks(hasItem, quality, comparator) → (string? Comparator, string? Quality)`: §5's mark rule as a pure function, used by the slots, the tooltips and `AltMarks`;
  - `Unchanged(before, after)`: §3's unchanged rule (item, quality and comparator) as a pure function, used by `OpenPicker`;
  - used by the inserter, splitter, wagon and deconstruction planner readers and writers; the upgrade planner keeps `SetSide` and uses `Read` for From.
- `OpenPicker`: the comparator option, the quality row for the planners, select-then-take, the item click rule, the check rule and the unchanged rule of §3; `PickerGrid`'s "no quality pressed" state; a selected item the grid doesn't offer. The dropdown is one control shared with Set request and Set orbital request, showing the any-quality icon in place of the words; their own rules (§2, Not here) stay.
- The readers that skip filters with no item (`ReadFilters`, `Vehicles.Filters`, the splitter's slot, `AltMarks.AddFilters`, `AltMarks.AddSplitter`) moved onto `ItemFilters.Read`.
- `AltMark`: a text field (the comparator), drawn by the scene renderer.
- `DeconstructionSettings`: filters with quality and comparator (`EntityFilters` returns them); `TakesEntity` with the building's quality. The ripple: the quality-level function `QualityMatches` needs, `Choose`'s describe in `Planners.cs` (it returns name and type, now quality too), the `List` summary in `Planners.cs` and `FilterIcon`.
- Tests:
  - `Blueprint.Format.Tests`: `ItemFilters.Read` (bare string, no item, no quality means any, no comparator means `=`, ASCII forms); `Set` for each kind's shape, quality only, Any quality, other keys kept in place, an unedited filter unchanged; `Marks` for each row of §5's table; `TakesEntity` with quality, whitelist and blacklist (beside `PlannerTests.cs`); the upgrade From with a quality (`UpgradePlannerTests.cs`).
  - `Blueprint.GameData.Tests`: `SettingsPaste`'s inserter filters, comparators and quality-only filters carried whole.
  - `ItemFilters.Unchanged` in `Blueprint.Format.Tests` (no test project references the App). `Prototypes`' normal-mark accessor in `Blueprint.GameData.Tests`. `AltMarks` is internal to `Blueprint.Render`, which no test project references, so its drawing is checked by `--screenshot` against the session's shots; its marks come from the tested `Marks`.

## 7. Order of work

**Done (2026-12-25):** steps 1 to 4. The check (`tools/quality-filters-check`, unattended): the blueprint built by the game came back with every filter the same, value and key order, and the API read each as intended (normal, `≥` rare, Any quality, quality only); both planners came back the same key for key once the deconstruction filter's `index` went last.

1. This spec reviewed; the user's approval.
2. `ItemFilters` and its tests; the readers and writers moved onto it (fixes the normal-as-any bug and the dropped keys, and makes quality-only filters visible); the deconstruction planner's quality.
3. The filter picker (§3), the shared dropdown, and the slots, tooltips and alt mode (§5), checked by `--screenshot` against the session's shots.
4. The check, made in the designer and kept in the user's TESTS book:
   - a blueprint with an inserter (`= normal`, `≥ rare`, Any quality, quality-only `≥ uncommon`), a splitter (quality-only `> normal`) and a wagon (`≥ rare`), built by the game and exported, compared exactly as `tools/m5-check-f` compares;
   - a deconstruction planner with a filter at a quality and an upgrade planner with a From at a quality, imported into the game's library as strings and exported back through `LuaPlayer.blueprints` (as `tools/library-export` does), compared key for key; this settles §4's planner key order.

## 8. Still to confirm

- ~~The deconstruction planner's key order with quality (§4)~~: settled by the check, `{name, quality, comparator, index}`.
- What the game does with a deconstruction filter that names no building (§4): the designer never writes one and the library has none, so it is left as kept and ignored.
