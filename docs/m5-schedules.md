# M5 stage E: the schedule editor (draft 3, approved by the user 2026-12-25)

The locomotive window's Schedule tab and the space platform hub's route plan, edited as the game edits them. Both write a blueprint's top-level `schedules` (m5-plan §5, m4-design-space §4). Section 1 is what the spec is written from: the API, the user's library, and the user's 23 game shots and two exported strings (2026-12-25, `C:\My\factorio\game-reference\schedules`). The spec follows from section 2.

## 1. What is known

- **The format**, from the runtime API (`ScheduleRecord`, `WaitCondition`, `ScheduleInterrupt`, `LuaSchedule`, local `doc-html/runtime-api.json`):
  - a record in a blueprint (`BlueprintScheduleRecord`): `station`, `wait_conditions`, `temporary`, `created_by_interrupt`, `allows_unloading` (platforms only). The runtime record's `rail` and `rail_direction` (a rail target) have no place in a blueprint;
  - a wait condition: `type`, `compare_type` (`and` or `or` with the one before), and by type `ticks` (time, inactivity), `condition` (a circuit condition for item count, circuit, fluid count, fuel item count all/any; an item and quality for request satisfied/not satisfied), `station` (specific destination full/not full, at/not at station), `planet` (any planet import zero), `damage` (damage taken);
  - 26 types: time, full, empty, not_empty, item_count, circuit, inactivity, robots_inactive, fluid_count, passenger_present, passenger_not_present, fuel_item_count_all, fuel_item_count_any, fuel_full, destination_full_or_no_path, request_satisfied, request_not_satisfied, all_requests_satisfied, any_request_not_satisfied, any_request_zero, any_planet_import_zero, specific_destination_full, specific_destination_not_full, at_station, not_at_station, damage_taken;
  - an interrupt: `name`, `conditions`, `targets` (records), `inside_interrupt`;
  - a schedule's `group` (trains; a group shares one schedule).
- **The user's library** (2026-12-24): 20 schedules, 13 of them platforms'. Platforms use all_requests_satisfied, circuit, inactivity, item_count, passenger_present and time, with interrupts (item_count and circuit conditions, targets with `allows_unloading`). Trains use full and empty. The keys seen are only those above.
- **The game's windows**: `game-reference\rails\window-1-locomotive.png` (the Schedule tab: group header, records with their conditions, the and/or button, the time field, a circuit condition, + Add wait condition, + Add station, Interrupts), `window-locomotive-no-group.png`, `game-reference\windows\space-platform-hub.png` (the route plan: planets, Unload with its ⓘ, the conditions, + Add station, Interrupts, + Add interrupt).

- **The user's train shots** (2026-12-25, `game-reference\schedules`):
  - `train-add-station.png`: **+ Add station** opens "Add station", a searchable list of every station name on the map, sorted case-insensitively, with a count where several stops share a name.
  - `train-wait-list.png`: a train's **+ Add wait condition** offers 15 types, alphabetical by label: Circuit condition, Empty cargo, Fluid count, Fuel (all locomotives), Fuel (any locomotive), Full cargo, Full fuel, Has cargo, Inactivity, Item count, Passenger not present, Passenger present, Station is full, Station is not full, Time passed. A station record has no at/not at station, no destination full or no path, no damage taken.
  - `interrupt-condition-list.png`: an interrupt's **+ Add interrupt condition** adds At specified station, Destination full or no path and Not at specified station, and drops Inactivity and Time passed (16 in all).
  - `train-conditions-1.png`, `-2.png`: each condition is a row with its own × and a grip. The and/or buttons stand in a column to the left of the rows from the second one on; a bracket joins the rows an OR separates. Labels in a row: "Circuit [signal] [= ▾] [0]", "Empty cargo inventory", "Fluid / Fuel (all) / Fuel (any) / Cargo [slot] [< ▾] [0]", "Full cargo inventory", "All locomotives fully fueled", "Has cargo in inventory", "[5 s] of inactivity", "[30 s] passed", "Passenger (not) present", "✎ NAME is full / is not full" (the pencil picks the station). A record's header: ▶ (go to it), the station name, a pencil (Change station), a grip, ×.
  - `time-editor.png`: a click on the time opens a slider, a number field and a green check under the row.
  - `train-add-interrupt.png`: **+ Add interrupt** opens "Add interrupt": a name field with a rich-text icon button and Enter, above the list of the interrupts already on the force (picking one shares it).
  - `interrupt-edit.png`: "Edit interrupt": the name with a pencil, "Allow interrupting other interrupts" (`inside_interrupt`) with ⓘ, Conditions with + Add interrupt condition, Targets (records with their wait conditions) with + Add interrupt station, Save interrupt.
  - `train-group.png`: the pencil by "[No group assigned]" opens "Change train group": a search, a name field with Enter, the groups with their train counts.
  - `train-temporary.png`: a temporary stop is a rail target shown as "Temporary: [137, 217]" with a 5 s passed condition; the current record's ▶ turns to a highlighted ■. The window shows Interrupts (ⓘ), each with ▶, name, pencil, ×, and + Add interrupt.
  - `train-heading.png`: the record being travelled to shows the highlighted ■.

- **The user's platform shots** (2026-12-25):
  - `platform-wait-list.png`: a platform's **+ Add wait condition** offers 12 types, alphabetical: All requests satisfied, Any request not satisfied, Any request zero, Circuit condition, Damage taken, Inactivity, Item count, Passenger not present, Passenger present, Request not satisfied, Request satisfied, Time passed. Any planet import zero is not among them.
  - `platform-request-satisfied.png`, `-empty.png`, `-aquilo.png`: Request satisfied's slot opens "Set the filter" ("Shift + Left-click to fast-add wait conditions"), listing only the items the hub requests with Import from set to that stop's planet; "Nothing found" when none do. No quality picker. Confirmed by the user: a platform importing from Aquilo lists its Aquilo imports there. Request not satisfied picks the same way (`platform-request-not-satisfied.png`, Fulgora).

  - `platform-add-station.png`: **+ Add station** on a platform lists the planets with their icons (Nauvis, Vulcanus, Gleba, Fulgora, Aquilo), with search, no counts (the user has not yet reached the solar system edge or the shattered planet).
- **The user's strings** (`game-reference\schedules\schedule-strings.txt`, decoded):
  - A train's schedule names its locomotives by entity number (`"locomotives": [1]`); a hub's names the hub the same way.
  - A record with no conditions has no `wait_conditions` key (`{"station": "LOZEN"}`).
  - The temporary stop on the map was not exported: blueprints leave out temporary records.
  - Every condition carries `compare_type`, `and` included. A time is `ticks` (30 s = 1800). A circuit condition with nothing on its right writes `"constant": 0` and the comparator.
  - A specific destination condition writes `station`; the interrupt writes `name`, `conditions`, `targets`, `inside_interrupt: false`.
  - A platform's record names the planet in lower case (`"station": "aquilo"`); with Unload ticked there is no `allows_unloading` key (the API: defaults to true), so only `false` is written.
- **More platform shots**: `platform-schedule.png` (the hub's schedule: Automatic / Paused thrust, a met condition green, an item slot badged with the hub's count), `platform-add-interrupt.png` (interrupts already in this schedule greyed at the list's end), `platform-interrupt-edit.png` (targets carry Unload), `platform-interrupt-condition-list.png`: 11 types, the station list less Inactivity and Time passed, plus **Any planet import zero**. A train's interrupt list (`interrupt-condition-list.png`) likewise has no Inactivity or Time passed: interrupt conditions never wait on time.
- **The game's locale** (`data/core/locale/en/core.cfg`, read at run time as the app reads other names): `[gui-train]` holds every list label (`add-<type>-condition`, the type's name with `-` for `_`: `add-not-empty-condition=Has cargo`, `add-fuel-full-condition=Full fuel`), the row words (`cargo-condition=Cargo`, `fuel-condition-all=Fuel (all)`, `fluid=Fluid`, `circuit=Circuit`, `passed`, `of-inactivity`), `temporary=Temporary: __1__`, `add-station-title=Add station`, `change-station-title=Change station`, `empty-train-group=[No group assigned]`, `train-group-note` and its tooltip ("applied to all trains in the train group (ignoring any temporary stops)"), `no-station-specified=(Not specified)`, `cant-set-request-condition-not-requested`. `[gui-train-wait-condition-description]` holds each row's text (`full-condition=Full cargo inventory`, `fuel-full=All locomotives fully fueled`, `specific-destination-full=__1__ is full`, `at-station=At __1__`, `not-at-station=Not at __1__`, `damage-taken=Damage taken`, `robots-inactive-condition=No robots are deployed`, `and`, `or`). `[gui-interrupts]` holds the interrupt windows' words and refusals: `name-cant-be-empty`, `name-too-long`, `name-already-used=Interrupt names must be unique.`, `already-used=This interrupt is already present in the schedule.`, and the header tooltip: interrupts are "shared globally between all trains or space platforms". `[gui-rename]` `perform-train-change`: holding a key while submitting a group name renames the entire group.
- **The prototypes:** platforms fly to `planet` prototypes (nauvis a, vulcanus b, gleba c, fulgora d, aquilo e) and to `space-location` prototypes (solar-system-edge f, shattered-planet g; `space-location-unknown` is hidden).
- **The API on the two open questions**: `any_planet_import_zero` writes `planet` ("only present when a planet is configured"); it is offered only in a platform interrupt's conditions. Its row is "Any planet import zero [planet]"; the slot opens "Set the filter" with the five planets only (`platform-planet-import-zero.png`, `-picker.png`).

The shot list of draft 0 is done (2026-12-25): 23 shots and both strings are filed under `game-reference\schedules`. Request satisfied and not satisfied write `condition` as a `BlueprintItemIDAndQualityIDPair` (an item and a quality, the quality taken from the request picked).

## 2. Scope

**In:**
- the locomotive window's **Schedule** tab (m5-plan §5), editable;
- the hub window's **route plan** column (m4-design-space §4), editable;
- the dialogs they open: Add station, the wait condition lists, the condition editors, the time editor, Add interrupt, Edit interrupt, Change train group;
- what each edit writes to `schedules`, with undo;
- copy and paste of settings from locomotive to locomotive and from hub to hub (m5-plan §5 left this for stage E).

**Out, kept as they are:**
- **Live state**, shown still or left out, as M4's rule for live parts (m4-design, opening): the ▶ "go now" buttons, the current record's ■, Drive remotely, Automatic/Manual, Automatic/Paused thrust, a met condition's green, the hub's count badged on an item slot. A blueprint holds none of them.
- **Temporary stops.** The game leaves them out of blueprints (§1, the strings), so the designer adds none. A record a blueprint does carry with `temporary: true` (made by hand or by a mod) is shown as the game words it, "Temporary: NAME", or "Temporary: (Not specified)" with no `station` (`train-temporary.png` shows the game's rail form, which a blueprint cannot hold). Its header has no pencil, as in the shot; its conditions are editable and its × works; it is kept as it came.
- **`created_by_interrupt`**: shown as an ordinary record when present, kept as it came.
- Types no list offers: `robots_inactive` is drawn with the locale's text ("No robots are deployed"), any type the designer doesn't know by its name; each in a plain row with its ×, kept as it came, never offered.

## 3. One editor, two kinds

One control, `ScheduleEditor` (`MainWindow.Schedules.cs`), draws and edits a schedule. The locomotive window and the hub window each host it. It is told its **kind**, train or platform, which decides:

| | Train | Platform |
|---|---|---|
| Where | the Schedule tab | the third column |
| Header | the group: "[No group assigned]" or its name followed by its train count in the accent colour ("Carbon Recycling [5]", `group-rename-tooltip.png`; the blueprint's trains in the group, §8), with the pencil (§8) | the platform's name, drawn empty with its pencil and the red delete greyed, as today (m4-design-space §4) |
| A record's place | a station name, in red when the blueprint has no stop of that name (as today) | a planet: icon and name |
| Record header | ▶, name, pencil (Change station; none on a temporary record), grip, × | ▶, planet icon and name, pencil, **Unload** with ⓘ, grip, × |
| + Add station | Add station: station names (§5.1) | Add station: planets and space locations (§5.2) |
| Station conditions | 15 types (§6.1) | 12 types (§6.1) |
| Interrupt conditions | 16 types (§6.1) | 11 types (§6.1) |
| Interrupt targets | stations | planets and space locations, with Unload |

### 3.1 Which entry

**A hub's** schedule is the entry whose `locomotives` holds its number, as `Schedules.Of` finds it today.

**A train is the unit**, as in the game: every locomotive of a train shows the same schedule. `locomotives` may not match trains: a split train exports as one entry spanning both halves (m5-plan §5, B7 item 7c), and a blueprint edited by hand may give a train's locomotives to several entries, or one locomotive to two.
- **Shown:** the train's locomotives (as `Trains` finds them) are taken in number order; the first entry, in `schedules`' order, holding the first of them that has one is the train's schedule.
- **On the first edit**, if the entry shown holds locomotives of other trains, the train gets its own entry: a copy of the schedule shown, with `locomotives` this train's locomotives in number order (as `Trains.Join` writes them), added at the end of `schedules`. Otherwise the entry shown stays in place and gains any of this train's locomotives it lacks, its `locomotives` rewritten in number order (as `Trains.Join` sorts them). Either way this train's numbers are taken out of every other entry, and an entry left with none is removed. The same step of undo holds the edit.
- Nothing changes until an edit: a blueprint opened and exported unedited keeps its entries as read.

## 4. The schedule's layout

As `window-1-locomotive.png`, `train-conditions-1.png`, `train-temporary.png` and `platform-schedule.png` show it, drawn with the theme as M4's windows are:

1. **Records**, in order, each a block:
   - **the header bar** (§3's table). ▶ is drawn greyed (live). The **pencil** changes the record's place: it opens the same list as + Add station, titled "Change station", and the place picked replaces the record's `station`, keeping its conditions. **Unload** (platforms) writes `allows_unloading: false` when cleared and removes the key when ticked (§1: the game writes only `false`). **×** removes the record with its conditions. The **grip** drags the record to another place in the list.
   - **its wait conditions**, one row each (§6.2), each with its own grip and ×;
   - **the and/or column** to the left of the rows, two columns wide (`train-conditions-1.png`): no button by the first row; by each later row a button reading **AND** (in the inner column) or **OR** (in the outer column, one step further left), from `compare_type`, words from the locale; a click swaps it. A white bracket in the inner column joins the rows of each OR group (from one OR, or the first row, to the row before the next OR), as the shot draws it;
   - **+ Add wait condition** under the rows: opens the list for the kind (§6.1). The type picked is added at the end, with `compare_type: "and"` and its defaults (§6.3).
   - **A station the blueprint has no stop for** is written in red, as today; the game also draws ⊗ for ▶ when a station has no path, which is live and not drawn (§10).
2. **+ Add station**: opens Add station (§5); the place picked is added at the end with no conditions (`{"station": "LOZEN"}`, §1: a new record carries no `wait_conditions` key).
3. **Interrupts** ⓘ: a header, then one row per interrupt: ▶ greyed, its name (rich text drawn), the pencil, a grip and ×. The **pencil** opens Edit interrupt (§7.2). **×** removes the interrupt from this schedule (and its group's, §8), not from other schedules that share the name.
4. **+ Add interrupt**: opens Add interrupt (§7.1).

**Dragging** a grip moves the row within its own list (records among records, conditions within their record, interrupts among interrupts), with an insertion line showing where it will drop, as the palette's quickbar drags do. A condition dropped first keeps its `compare_type` in the JSON, as the game keeps it (every condition carries one, §1), and shows no button.

**A train or hub with no schedule** shows the editor empty: the header, + Add station, Interrupts, + Add interrupt. The first edit makes its entry (§9.2).

## 5. Add station

### 5.1 Trains (`train-add-station.png`)

A floating window "Add station", over the canvas, dragged by its title bar, with search and close, as M4's pickers (m4-design §4.2): one row per station name, sorted case-insensitively, with a count at the right where several stops share the name. A click on a name adds it (or, from a record's pencil, replaces it) and closes.

**Which names.** The game lists the stops on the map; a blueprint holds only its own. The designer lists:
- the stops in this blueprint, with their counts, first;
- then the stations of the user's save, under a line naming it, with the World export mod ([world-export.md](world-export.md) §2, 2026-12-29);
- then the station names in the rest of the user's library, in the same sort, without counts, under a thin rule. This is new work for the library index: `LibraryIndex` learns today only fields per prototype, and will also learn every train stop's `station` (§11, step 5).

**Difference from the game:** a name field along the top, as Add interrupt has (`train-add-interrupt.png`), with Enter, for a station in none of them. It also filters the list as the search does. A name typed is added as typed, rich text included.

### 5.2 Platforms (`platform-add-station.png`)

"Add station": each place with its icon, with search and close and no count. The list is the game data's `planet` prototypes and its `space-location` prototypes that are not hidden, together sorted by `order` (Nauvis, Vulcanus, Gleba, Fulgora, Aquilo, Solar system edge, Shattered planet), so mods' places join it; without Space Age, only Nauvis. The game offers only the places the force has reached; the designer offers them all (§10). A click writes the prototype's name as `station` (lower case, §1).

A record naming a place the game data lacks (a mod not installed) shows its raw name in red with no icon, and is kept as it came.

## 6. Wait conditions

### 6.1 The lists

The dropdown under **+ Add wait condition** (or **+ Add interrupt condition**): one row per type, alphabetical by its label, as the shots show (`train-wait-list.png`, `interrupt-condition-list.png`, `platform-wait-list.png`, `platform-interrupt-condition-list.png`). A click adds the type and closes; Esc or a click outside closes it.

| Label (in the list) | Type | Train station | Train interrupt | Platform station | Platform interrupt |
|---|---|---|---|---|---|
| All requests satisfied | `all_requests_satisfied` | | | ✓ | ✓ |
| Any planet import zero | `any_planet_import_zero` | | | | ✓ |
| Any request not satisfied | `any_request_not_satisfied` | | | ✓ | ✓ |
| Any request zero | `any_request_zero` | | | ✓ | ✓ |
| At specified station | `at_station` | | ✓ | | |
| Circuit condition | `circuit` | ✓ | ✓ | ✓ | ✓ |
| Damage taken | `damage_taken` | | | ✓ | ✓ |
| Destination full or no path | `destination_full_or_no_path` | | ✓ | | |
| Empty cargo | `empty` | ✓ | ✓ | | |
| Fluid count | `fluid_count` | ✓ | ✓ | | |
| Fuel (all locomotives) | `fuel_item_count_all` | ✓ | ✓ | | |
| Fuel (any locomotive) | `fuel_item_count_any` | ✓ | ✓ | | |
| Full cargo | `full` | ✓ | ✓ | | |
| Full fuel | `fuel_full` | ✓ | ✓ | | |
| Has cargo | `not_empty` | ✓ | ✓ | | |
| Inactivity | `inactivity` | ✓ | | ✓ | |
| Item count | `item_count` | ✓ | ✓ | ✓ | ✓ |
| Not at specified station | `not_at_station` | | ✓ | | |
| Passenger not present | `passenger_not_present` | ✓ | ✓ | ✓ | ✓ |
| Passenger present | `passenger_present` | ✓ | ✓ | ✓ | ✓ |
| Request not satisfied | `request_not_satisfied` | | | ✓ | ✓ |
| Request satisfied | `request_satisfied` | | | ✓ | ✓ |
| Station is full | `specific_destination_full` | ✓ | ✓ | | |
| Station is not full | `specific_destination_not_full` | ✓ | ✓ | | |
| Time passed | `time` | ✓ | | ✓ | |
| **Count** | | 15 | 16 | 12 | 11 |

The labels are the shots', and the locale names each by its type (`add-<type>-condition`, §1), so every pair is certain. The designer reads the labels and row words from the install's locale at run time, as it reads other names, falling back to the table's English. The list is sorted by the label as read. A target's conditions inside an interrupt (Edit interrupt's Targets) use the station list.

### 6.2 The rows

Each row as the shots draw it (`train-conditions-1.png`, `-2.png`, `platform-schedule.png`, `platform-planet-import-zero.png`). Slots are M4's slot (m4-design §4.1): a left click opens the picker, a right click clears it.

| Type | Row | Fields it edits |
|---|---|---|
| `time` | **[30 s]** passed | `ticks`, by the time editor (§6.4) |
| `inactivity` | **[5 s]** of inactivity | `ticks`, by the time editor |
| `circuit` | Circuit [signal] [comparator ▾] [constant or signal] | `condition`: M4's condition (m4-design §4.4), with no wildcards in either slot (E2: `circuit-first-slot.png`, `circuit-second-slot.png`, whose signals tab starts with the digits where the wildcards' row would be); the second slot's picker has "Or set a constant" |
| `item_count` | Cargo [item] [▾] [constant or signal] | `condition`; the first slot takes items only |
| `fluid_count` | Fluid [fluid] [▾] [constant or signal] | `condition`; the first slot takes fluids only |
| `fuel_item_count_all` | Fuel (all) [fuel] [▾] [constant or signal] | `condition`; the first slot takes items that are fuel (have a `fuel_value`) |
| `fuel_item_count_any` | Fuel (any) [fuel] [▾] [constant or signal] | the same |
| `full` | Full cargo inventory | none |
| `empty` | Empty cargo inventory | none |
| `not_empty` | Has cargo in inventory | none |
| `fuel_full` | All locomotives fully fueled | none |
| `passenger_present` / `_not_present` | Passenger present / Passenger not present | none |
| `specific_destination_full` / `_not_full` | ✎ NAME is full / ✎ NAME is not full; with no station, "(Not specified)" for NAME | `station`: the pencil opens Add station (§5.1) |
| `at_station` / `not_at_station` | ✎ At NAME / ✎ Not at NAME (the locale's `at-station`, `not-at-station`) | `station`, the same |
| `destination_full_or_no_path` | Destination full or no path | none |
| `all_requests_satisfied`, `any_request_not_satisfied`, `any_request_zero` | the label | none |
| `request_satisfied` / `_not_satisfied` | Request satisfied [item] / Request not satisfied [item] | `condition` as `{name, quality}` (a `BlueprintItemIDAndQualityIDPair`): the filter, §6.5 |
| `any_planet_import_zero` | Any planet import zero [planet] | `planet`, written as `{"name": "gleba"}` (E1): a picker of the planets only (`platform-planet-import-zero-picker.png`) |
| `damage_taken` | **[1000]** Damage taken | `damage`, by the same strip as the time editor (§6.4): a slider, a number box and the check (`damage-taken-editor.png`); the box takes any uint32 |

A row's fields write at once, one step of undo each, as M4's controls do. An empty slot writes nothing for the condition (M4's `Condition` rule: no signal, no `condition`).

### 6.3 Defaults of a condition added

From E1 (`LuaSchedule.add_wait_condition`, the same for trains and platforms, in a station record and in an interrupt target): a condition added fresh is its `type` and `compare_type: "and"`, plus `ticks: 1800` for `time`, `ticks: 300` for `inactivity` and `damage: 1000` for `damage_taken`; every other type carries nothing more (no `condition`, `station` or `planet` until one is picked). Interrupt conditions take the same defaults. (The "0 s passed" in the user's platform targets is the user's own setting: a target's new Time passed is 30 s.)

A record and an interrupt target added fresh have no conditions (`{"station": "Bare"}`), confirming §4.

### 6.4 The time editor (`time-editor.png`)

A click on the time button opens, under the row, a strip: a slider, a number box in seconds and a green check. Dragging moves the number; the check, or Enter in the box, writes `ticks` = seconds × 60 (one step of undo) and closes the strip; Esc or a click elsewhere closes it unchanged. The box takes whole and decimal seconds down to one tick (written as whole ticks, rounded); the slider runs from 0 s to 120 s (`time-slider-min.png`, `-max.png`), and a typed value beyond it leaves the slider at its end, as M4's sliders do. Damage taken's strip works the same way; its slider runs from 0 to 1,000 (`damage-taken-editor.png` shows 1000 at the right-hand end; the exact end is unconfirmed and harmless, since the box takes any value).

### 6.5 Request satisfied's filter (`platform-request-satisfied*.png`, `platform-request-not-satisfied.png`)

The slot opens "Set the filter": a grid of the items **this hub requests whose Import from is the record's planet** (the hub's logistic sections, `Requests`, M4 3a), each with its quality badge; "Nothing found" in red when there are none. Requests with no Import from are not listed (E2: `request-satisfied-no-import.png`, "Nothing found"). A condition a blueprint already holds naming an item not requested there is drawn normally and kept; the game refuses to set one ("Items which are not requested cannot be set"), so the designer only refuses it in the filter. No quality row: an item's quality is the request's. A click writes `{name, quality}` and closes. **Shift+click** adds another condition of the same type for that item (with AND) and leaves the window open, as its hint says ("Shift + Left-click to fast-add wait conditions").

In an **interrupt target**, the target's planet decides, as a record's does (E2: `request-satisfied-in-target.png`, a Nauvis target listing the Nauvis import). In an interrupt's **conditions**, which have no planet, the filter offers every item the hub requests, whatever its Import from (a guess, unconfirmed: low stakes, since a blueprint's condition is kept whatever it names).

## 7. Interrupts

### 7.1 Add interrupt (`train-add-interrupt.png`, `platform-add-interrupt.png`)

A floating window "Add interrupt" with search and close: a name field (with the rich-text icon button, as M4's text fields have it, and a green Enter), and under it the interrupts known, by name, sorted case-insensitively as the shots show. Interrupts already in this schedule are listed last, greyed, and cannot be picked (`platform-add-interrupt.png`); a click on one says "This interrupt is already present in the schedule." With none known, the list reads "No interrupts found."

- **Picking a name** adds that interrupt, with its conditions, targets and `inside_interrupt`, to the end of this schedule's `interrupts`, and closes.
- **Enter with a new name** adds an interrupt of that name with no conditions or targets, `inside_interrupt: false`, and opens Edit interrupt on it (E2: the user, the game opens it). An empty name is refused ("Interrupt name cannot be empty."), and so is the name of an interrupt in this blueprint's schedules of the same kind ("Interrupt names must be unique."), as the game refuses a name on the force and as the API's `add_interrupt` adds only a name not yet used; the message shows under the field. A name found only in the library is taken as a pick of the library's copy (§10).

**Which interrupts are known.** In the game, interrupts belong to the force and are shared by name: every train with "Refuel" runs the same one. A blueprint carries a copy in each schedule. The designer knows:
- the interrupts in this blueprint's schedules of the same kind (trains with trains, platforms with platforms), first;
- then, for trains, the user's save's ([world-export.md](world-export.md) §2);
- then those in the rest of the user's library, of the same kind (new work for the library index, §11 step 5), under a thin rule.

**One name, two definitions** (blueprints edited by hand, or copies that drifted): the list offers the first found, in `schedules`' order within this blueprint and in the library tree's order outside it; each schedule shows its own copy; Save (§7.2) makes them all the saved one.

### 7.2 Edit interrupt (`interrupt-edit.png`, `platform-interrupt-edit.png`)

A floating window "Edit interrupt", with close:
- the name with its pencil ("Edit interrupt name"; a single-line text, rich text allowed; Enter or the check "Save new interrupt name" commits it to the draft); a rename to an empty name, or to the name of another interrupt in this blueprint's schedules of the same kind, is refused with the messages of §7.1 (a name only in the library is allowed);
- **Allow interrupting other interrupts** ⓘ (`inside_interrupt`);
- **Conditions** ⓘ: rows as §6.2 with the and/or column, then **+ Add interrupt condition** (the interrupt list for the kind, §6.1);
- **Targets** ⓘ: each target a header and its conditions. The header, as the shots draw it, holds only the place's name (on platforms, its icon and **Unload** ⓘ), a grip and ×: no ▶ and no pencil, so a target's place is not changed, only removed and added again. Its conditions are rows as §6.2, with the and/or column and + Add wait condition (the station list). Then **+ Add interrupt station** (Add station, §5);
- **Save interrupt**, green, at the bottom right.

Edits in the window change a draft; **Save interrupt** writes the draft as one step of undo. Close or Esc with unsaved edits asks first, as the game does (`interrupt-unsaved-confirm.png`): a "Confirmation" box, "There are unconfirmed changes.", with **Back** and a red **Discard changes**; with no edits it closes at once.

**Shared by name.** Saving writes the interrupt into every schedule of this blueprint, of the same kind, that has an interrupt of that name, as the game's interrupts are "shared globally between all trains or space platforms" (its tooltip). A rename renames it in each. (The user's other blueprints are not touched.)

## 8. Train groups (`train-group.png`)

The pencil by the header's group name opens "Change train group", floating, with search and close: a name field with Enter, then "[No group assigned]" and the groups, each with its count of trains, as the shot shows.

- **Which groups:** those named by this blueprint's schedules, each counted in trains (§3.1: a train counts once, in the group of the schedule it shows); "[No group assigned]" first, counting this blueprint's trains with no group, those with no schedule included; then the user's save's, without counts ([world-export.md](world-export.md) §2; a pick brings the group's schedule and interrupts); then the groups in the rest of the library, without counts, under a thin rule (new work for the library index). Typing filters the list.
- **Picking a group** sets this schedule's `group`. If another schedule in this blueprint has that group, this schedule takes the first such schedule's records and interrupts (in `schedules`' order), as a train joining a group takes the group's schedule in the game, by the copy rule below, so its own temporary records stay. A group known only from the library has no schedule here to take: picking it sets the name only (§10). **"[No group assigned]"** removes `group` and keeps the records and interrupts.
- **Enter with a new name** sets `group` to it, keeping the records; Enter with the name of a group listed picks that group. **Ctrl+Enter** (the game's "Hold Control while submitting to rename the entire group", `group-rename-tooltip.png`) renames the group in every schedule of this blueprint that has it.
- **Two schedules with one group but different contents** (drifted copies): each shows its own until one of them is edited; that edit is then written to all of them, making them the edited one.
- **Shared by group.** While a schedule has a group, every edit to it is written to every schedule in this blueprint with the same group, as the game shares one schedule across the group, except temporary records, which each keeps as its own (the locale's tooltip: "ignoring any temporary stops").
- **The copy rule.** Sharing never replays an edit by index: after the edit, the edited schedule's records that are not temporary, and its interrupts, are copied into each other schedule of the group, replacing theirs. Each schedule's temporary records keep their indices, clamped to its new length.
- With a group, the tab shows "Train is in a group" ⓘ above the records, as today (m5-plan §5).

Platforms have no groups in the game's window: a hub's `schedule.group`, if a blueprint has one, is kept and not shown (m4-design-space §4).

## 9. What is written

### 9.1 Rules

- **Every change is one step of undo**, through one edit, `SetSchedules`, which snapshots the whole `schedules` array before and after, with its place among the blueprint's keys, as `SetTrains` already does with `setSchedules`. One snapshot covers an entry made or removed (§9.2), a train split off (§3.1), and every schedule a shared interrupt or group rewrites. Undo puts it back exactly.
- **Only what changed is touched.** An edit changes the nodes it edits inside the existing JSON, so keys the designer doesn't know, and the order of keys, stay as read. A blueprint opened and exported unedited keeps `schedules` byte for byte (as today's test).
- **As the game writes it** (§1, the strings): every condition carries `compare_type`; times are `ticks`; a record with no conditions has no `wait_conditions` key (removed when the last is deleted); `allows_unloading` only when `false`; a condition's `condition` written as M4's `Condition` writes it; an interrupt writes `name`, `conditions`, `targets`, `inside_interrupt` (always, `false` included, §1); keys in the game's order (a schedule's `records`, `group`, `interrupts`, E1; a record's `station`, `wait_conditions`, `allows_unloading`; a condition's `type`, `compare_type`, then the type's fields; a target with no conditions has no `wait_conditions`).
- **The game merges identical schedules on export:** two trains with the same schedule (and no group) export as one entry listing both trains' locomotives (E1, paste-onto-empty). The designer does not merge; the game reads either form.

### 9.2 Making and removing an entry

- **The first edit** of a train or hub with no schedule adds an entry at the end of `schedules` (making the array where `SetTrains` makes it today, m5-plan §5): `{"locomotives": [...], "schedule": {...}}`. A train's `locomotives` lists every locomotive of its train in number order, as `Trains.Join` writes it; a hub's, the hub.
- **An entry left empty** (no records, no interrupts, no group) is removed, and the array with it if the blueprint was read without one: E1 found the game writes no entry for a schedule emptied of everything, and an entry holding only a group (`{"group": "Lonely group"}`) for a train in a group with nothing else.

### 9.3 Copy and paste of settings

As M4 6a's `SettingsPaste` (m4-design-step6), extended with what E1 found (`copy_settings`; the B7 session's locomotives had no schedule, so its colour-only answer did not cover this):

- **A locomotive onto a locomotive** gives the target's train the source's schedule whole: records, interrupts and group. A target with a schedule has it replaced, interrupts included (not merged). A target in a group leaves it, taking the source's group or none; the rest of its old group keep theirs. A source with no schedule clears the target's.
- **A hub onto a hub** replaces the target's route plan with the source's.
- The target's own entry is split off first as §3.1. `SettingsPaste` works on one entity's JSON, so the paste is one undo group of its entity edit (the colour) and a `SetSchedules`.

## 10. Differences from the game

- Add station lists the blueprint's stops, then the user's save's ([world-export.md](world-export.md)), then the library's names, and has a name field (§5.1): a blueprint is not a map.
- Interrupts and groups known are the blueprint's, then the user's save's, then the library's (§7.1, §8).
- Shared interrupts and groups are kept in step inside one blueprint only.
- Live state is shown still (§2); a station with no path is not marked ⊗, only a station with no stop in the blueprint is written in red (§4).
- A platform's Add station offers every place in the game data, reached or not (§5.2).
- A group known only from the library sets its name with no schedule to take (§8).
- An interrupt name known only from the user's save or the library is not refused: Enter with it takes that copy, the save's first (§7.1); the game, knowing only the force's interrupts, would make a new one.
- Drifted copies of a group or an interrupt are made one again by the next edit or save (§7.1, §8).

## 11. To confirm, and order of work

**E1, the export run** (`tools/m5-probe-e`, done 2026-12-25, two runs): conditions added fresh to records and targets of a train and a platform, and written to interrupts; a schedule emptied, and a group with nothing else; two trains in a group; `copy_settings` onto a train with none, with another, in a group, from none, from a grouped source, and hub onto hub; wildcards in a circuit condition; the planet set three ways. Results in §6.3, §9.1 to §9.3 and §6.2 (`planet` is `{"name": ...}`; the API drops it when given as a string). The API accepts every wildcard in a circuit condition, so it says nothing of what the game's picker offers: E2 asks.

**E2, the user's checks** (done 2026-12-25, nine shots filed under `game-reference\schedules`): Control renames the whole group; a schedule's circuit condition takes no wildcards; Damage taken's editor; the time slider's ends (0 to 120 s); Enter with a new name opens Edit interrupt; closing it unsaved asks first; Request satisfied lists no request without Import from, and a target uses its own planet. Results in §3, §6.2, §6.4, §6.5, §7 and §8.

**Then build**, each step tested by the user:
1. `Blueprint.Format`: `ScheduleEdits` (add, remove, move, set a field, add a condition with defaults, interrupts by name, groups, a train split off its shared entry) and `SetSchedules`, with tests, the round trip among them. **Built** (2026-12-25): `ScheduleDraft`, `SetSchedules`, `ScheduleEdits` in `ScheduleEdits.cs`; 11 tests in `ScheduleEditsTests`, one rebuilding E1's exported group schedule edit by edit to the same JSON; 658 tests pass.
2. `ScheduleEditor` in the locomotive window: records, conditions, the and/or column, the time editor, Add station, dragging. **Built and tested by the user** (2026-12-25): `MainWindow.Schedules.cs`; labels from the game's locale (`GameLocale`).
3. Interrupts: Add interrupt, Edit interrupt, sharing by name; train groups. **Built and tested by the user** (2026-12-25): `MainWindow.Interrupts.cs`; Edit interrupt is a column beside the window (the signal picker floats over it); closing the whole window drops an unsaved draft without asking.
4. The hub: the editor in the route plan, Unload, the platform lists, Request satisfied's filter, Any planet import zero. **Built and tested by the user** (2026-12-25): `MainWindow.PlatformSchedule.cs` (the place picker, Request satisfied's filter from the hub's requests by Import from); the route plan in `MainWindow.Platform.cs` hosts `ScheduleEditor`.
5. Settings paste of schedules (as E1 found); the library index learns station names, interrupts and groups. **Built and tested by the user** (2026-12-25): `PasteSchedule` in `MainWindow.SettingsPaste.cs` (one undo group with the colour); `LibraryIndex` format 3 learns stops' `station`, train groups and interrupts by kind (a hub's schedule is a platform's), listed under a thin rule; tested on the TESTS book in the user's library.
6. **The stage E check:** a train with a schedule (several condition types, an interrupt, a group) and a hub with a route plan (Request satisfied, an interrupt with Any planet import zero), made in the designer, pasted into the game: every record, condition and interrupt reads in the game's windows as the designer drew it. **Done (2026-12-25)**, `tools/m5-check-e`: the user made both in the designer (the TESTS book's "Stage E check" blueprints); the scenario built them (the trains' ghosts revived; the hub blueprint built over a platform's hub applies its plan, though it makes no ghost), read the schedules back and exported them; `compare.py` found the trains the same key for key, and the hub the same but for Request satisfied's item, which the game writes without `"quality": "normal"` (the designer now leaves it out too). In the game's windows every record, condition and interrupt read as drawn, Damage taken's 564 included (the user). Found while making them: Damage taken showed 0 after a value was set (written as a long the reader did not take; fixed).
