# Names from your world

Draft 3 (2026-12-29): D1 to D3 are decided (§1), the game check is done (§6), and two rounds of agent review are worked in. **Approved by the user (2026-12-29).** From the backlog's "Companion mod: what the user's world knows" (the user, 2026-12-25).

**Goal:** when you name a station, pick a train group, add an interrupt or choose a logistic group, Cyanotype offers the ones in your save, so you no longer type them by hand.

**The mod exists:** World export (`C:\My\factorio\mods\world-export`). Its toolbar button writes `script-output\world-export\<save>.json`. The mod's `docs/export-format.md` describes the file. Released as 1.0.0 on 2026-12-29: [mod portal](https://mods.factorio.com/mod/world-export), [source](https://github.com/stonecodemonkey/factorio-world-export).

**Why it is worth it,** from the user's Main base export and blueprint library:

| | In the library | In Main base | In both |
| --- | --- | --- | --- |
| Station names | 7 | 132 | 1 |
| Train groups | 0 | 6 | 0 |
| Interrupts | 6, all platforms' | 5, all trains' | 0 |
| Logistic groups | 12 (not offered today) | 64 | 11 |

The 7 station names in the library look like the random ones the game gives a new stop, not names the user chose.

## 1. Decided

By the user, 2026-12-29.

| # | Question | Answer |
| --- | --- | --- |
| D1 | Which comes first in the lists, your world or your library? The backlog says the library. | **Your world.** The blueprint goes into that save. When both have a name, only the first copy is offered, and the world's is the one in use there. |
| D2 | Which save, when there are several files? | **The one exported last,** with a menu to choose another or none (§3). |
| D3 | Mark what the save hasn't unlocked in the palette and the recipe picker? | **No** (the user, 2026-12-29; first answered "later", §8). The names are useful without it. |

## 2. What you see

Each list keeps this blueprint's names first. Then comes a small line, "Main base, exported 2 days ago", and your world's names under it. Then the thin rule and your library's names, as now. A name shows once, in the first part that has it. The mod is optional: with no export file, or with None chosen, every list looks as it does today, and the train stop's pencil lists this blueprint's and the library's station names.

| Where | Today | With the world |
| --- | --- | --- |
| **Train stop's name** | A text box. The pencil beside it is only a picture. | The pencil becomes a button that opens the Add station list, titled "Station name". A pick names the stop. Typing works as before. |
| **Add station** and **Change station** (trains), in a schedule and in an interrupt's targets, and a condition's station | This blueprint's stops, then the library's | Plus the world's stations |
| **Add interrupt** (trains) | This blueprint's, then the library's | Plus the world's. A pick brings its conditions and targets. |
| **Change train group** | This blueprint's, then the library's; a library pick sets only the name | Plus the world's. A pick also brings the group's schedule and interrupts, as joining a group does in the game. |
| **Change logistic group**: requester and buffer chests, landing pad, hub, constant combinator, vehicles, roboport | This blueprint's only | Plus the world's. A pick also brings the group's requests. |

- **A blueprint's own copy wins.** If this blueprint already has the group or interrupt, picking it works as today and takes the blueprint's copy.
- **A world train group's interrupts** follow the same rule, one by one. If this blueprint has an interrupt of that name, the group gets this blueprint's copy. Otherwise it gets the world's first version. An interrupt the file names in the group but doesn't describe is left out. The file doesn't say which version a group has, so a name with several versions may bring another one than the group's own; the save's own is used after pasting.
- **Typing a listed name and pressing Enter is a pick** (m5-schedules §7.1 and §8), taken from the first that has it. For train groups: this blueprint, the world, the library. For logistic groups: this blueprint, the world. For interrupts: the world, the library; a name already in this blueprint is refused, as today ("Interrupt names must be unique"). A name none of them has works as today, and Ctrl+Enter still only renames.
- **Picking an empty group** (two in Main base) clears the section's requests, as joining an empty group in this blueprint does today.
- **World rows** show the name only: no count and no delete button.
- **Changing it here doesn't change your save.** The file is only read. When the blueprint is pasted, the save's own group or interrupt of that name is used and the blueprint's content for it is ignored (§6), so an edit made here to a picked group or interrupt has no effect in that save. The line's tooltip says so.
- **The line's tooltip** gives the date and time of the export, and says to press the mod's button again for newer names.
- **Long lists:** Add station and Add interrupt already filter as you type. Change train group and Change logistic group don't, and with 64 groups they need to. Their name box starts with the current name, so filtering starts only once you type in it. "[No group assigned]" always stays.
- **No train limit is copied** with a station's name. The name is what has to match; the limit belongs to the stop you are building.

Platforms' **schedules** get nothing new. Their places already come from the game data, and the mod doesn't export platforms' interrupts.

## 3. Choosing the save

**Library ▸ Your world** opens a submenu:
- **Last exported** (the default), with its name: the newest file that can be used (§4);
- one row per file: its name and when it was exported;
- **None**.

A file with no save name shows as "Unnamed" with its ID, and a tooltip says where to set the name: the "Save name" map setting. With no files, the submenu holds one greyed line: "Nothing exported yet. The World export mod writes this from your save."

The choice is kept in `settings.json` as one of three: last exported, none, or one save by its `id` and `name`, as the format document says. If that save's file is gone, Cyanotype uses the last exported.

## 4. Reading the file

- **Where:** `script-output\world-export\*.json` under the install's `UserDataPath`, which `GameCheck.UserDataOf` finds. Two places in `MainWindow.xaml.cs` (`--install` and the folder dialog) make the install without it and so always look in `%APPDATA%`; step 1 makes them pass it. With no install there is no file.
- **When:** each time one of the lists or the submenu opens. A file is parsed again only if its write time or size changed. Main base's file is 88 kB. This needs no folder watcher, and a new export shows the next time a list opens.
- **Nothing is copied** into Cyanotype's own folder or into the library.
- **Export time** is the file's write time; the file itself holds only the game's tick.

| Problem | What happens |
| --- | --- |
| Not JSON, or `format` isn't `world-export` | Skipped. If it was read before, the last good copy stays in use, because the game may be writing it. |
| `format_version` above 1 | Not used. Its row in the submenu is greyed: "Needs a newer Cyanotype". |
| Unknown keys | Ignored, as the format document asks |
| A part missing or of the wrong type | That entry is left out, the rest is used |
| File locked or unreadable | As not JSON |

None of these shows an error window: the lists work without the file.

## 5. Turning it into blueprint JSON

The file's layout is not a blueprint's, so nothing can be copied across as it is. Checked against the user's own blueprints, `ScheduleEdits` and the game's API file (2.1.28):

| Export | Blueprint |
| --- | --- |
| Interrupt `versions` | The first version, the one most trains have |
| Condition `planet: "gleba"` | `planet: {"name": "gleba"}` |
| Condition `item` | `condition` with `name`, and `quality` unless normal |
| Signal `type: "item"` and `quality: "normal"` | Left out |
| Empty `wait_conditions`, `conditions` or `targets` | Key left out |
| Record with `station: null` (a rail, not a station) | Left out: a blueprint has no form for it |
| Group's `records`, and its `interrupts` by name | A schedule's `records` and `interrupts` |
| Logistic item `min`, `max` | `count`, `max_count`. A blueprint must have `count`, so a missing `min` is written as 0. |
| Logistic item's place in the list | `index`, from 1. The file leaves empty slots out, so gaps close up. |
| Logistic item `type: "item"` | Left out; other types are kept |
| Logistic item `quality`, `comparator` | Kept as they are, **`"normal"` included** (m4-design §4.7), unlike a condition's. Missing ones stay missing: any quality. |
| Logistic item `minimum_delivery_count`, `import_from` | Kept as they are |
| Logistic item `request_from` | `"all"` and `"platforms"` are kept (56 of Main base's 442 items); `"planet"` is left out, as the designer does |
| `kind: "roboport"` | Offered on a roboport only; `"with_trash"` everywhere else |

- **One group, one content.** The logistic keys above are written the same on every building, combinators included, as joining a group inside a blueprint already copies them. After pasting, the save's own requests are used anyway (§6).
- **The two kinds stay apart.** The game keeps roboports' groups and all others in separate lists, so a name can be in both. Cyanotype mixes them today: `Requests.Groups` and `InGroup` go by name alone, so an edit to a chest's group also changes a roboport's group of that name. Step 4 makes them go by kind and name, which fixes this too. `Requests` sees only a building's JSON, so the caller gives it the buildings of one kind, told by the prototype's type and never by the name `roboport`, because mods have roboports too. The callers are `ChangeSection` and, in `OpenGroupWindow`, the list, the join and the delete.
- Keys are written in the orders `ScheduleEdits` and `Requests` already use.
- **Round trips stay safe:** only a pick writes, as one step of undo.
- A name or item the game data lacks (a mod not in the dump) is kept as it is and drawn as such names are today.

## 6. Checked in the game: the save's content wins

**The question:** what does the game do when a pasted blueprint has a group or interrupt that the save also has, with different content?

**The answer** (2.1.28, 2026-12-29, `tools/world-names-check`, unattended): the save's content stays, and the new building or train takes it. The blueprint's content for that name is ignored. Every case was built twice, by script and from the player's cursor, with the same result.

| The blueprint has | The save has | After building |
| --- | --- | --- |
| A train group with other records and interrupts | The group, with a train in it | Both trains have the save's records and interrupts |
| A train group's name only | The same | The same: the new train takes the save's schedule |
| An interrupt with other conditions and targets, on a train in no group | The interrupt, on another train in no group | Both have the save's interrupt. The new train keeps the blueprint's own records. |
| An interrupt's name only | The same | The same |
| A logistic group with other requests (requester chest, constant combinator, roboport) | The group | Both have the save's requests |
| A logistic group's name only (requester chest) | The same | The same |
| A requester chest with the group, built over a chest without it | The group | The chest already there joins the group, with the save's requests |
| A train group and its interrupt | Neither in use: their only train was removed | The blueprint's content is used |

So §2 stands as written:
- Old content in a blueprint does no harm to a save that has the name, and the line above a list can stay small.
- A pick still brings the content rather than the name alone, so the blueprint reads correctly here and works in a save that lacks the name.
- The same holds for the library's interrupts, which are already copied today.

Not tested: a name that is in the save with several versions (the export's `versions`), and a logistic group no building uses any more.

## 7. Steps

Each step ends with the tests passing, and with a "your turn" list where there is something to see.

| # | Work | Done when |
| --- | --- | --- |
| 0 | The game check of §6 | **Done** (2026-12-29) |
| 1 | `WorldExport.cs` in `Blueprint.GameData`: find, read and check the files (§4), and turn them into blueprint JSON (§5) | **Done** (2026-12-29): tests on made-up files cover §4 and §5, and one checks any export on this machine is read whole, by counts only |
| 2 | Station names: the shared list part with its line, Add station, a condition's station, the train stop's pencil; Library ▸ Your world | **Done** (2026-12-29, `MainWindow.World.cs`). You name a stop from Main base. Two things to handle: the name box saves when it loses focus, which may rebuild the window before the pencil's click lands, and `OpenStationPicker` needs a schedule's owner, which a stop hasn't. |
| 3 | Interrupts and train groups | **Done** (2026-12-29). You add `Ore-Shunt` to a train, and put a train in `Iron-Loop`, which brings its schedule |
| 4 | Logistic groups, and the two kinds kept apart (§5) | **Done** (2026-12-29, `LogisticGroups.cs`, `Requests.JoinFilters`). You pick `FUEL-SUPPLY` and see its 2,000 rocket fuel, imported from Vulcanus. A test shows a chest's and a roboport's group of one name don't touch each other. |
| 5 | The done check, and the older specs brought up to date: m5-schedules §5.1, §7.1, §8, §10; m4-design §4.7; m4-design-space §3 | **Done** (2026-12-29, `tools/world-names-done-check`, unattended, on a copy of the save that is never saved). Every name of the export, not one of each, built into a copy of Main base: 132 stations, 6 train groups, 5 interrupts and 64 logistic groups all joined the save's own, whose content stayed as it was. The game's own export of the result is the designer's JSON key for key, but for the closed gaps of §5 (9 groups). Not covered: roboport groups, which the save has none of. |

**Tests use made-up names.** The user's export is never copied into the repo: it holds the names of their save.

**Files:** new `Blueprint.GameData/WorldExport.cs` and `Blueprint.App/MainWindow.World.cs`; changed `MainWindow.Schedules.cs`, `.Interrupts.cs`, `.Logistics.cs`, `.OtherTypes.cs`, `.xaml`, `.xaml.cs`, `Settings.cs`, and in `Blueprint.Format` `ScheduleEdits.cs` and `Requests.cs`.

**The mod needs no change** for steps 0 to 5.

## 8. Not in this plan

- **Marking what the save hasn't unlocked** (recipes, buildings, qualities): dropped by the user, 2026-12-29. It is not what the designer is for: it designs freely, whatever a save has unlocked.
- **Learning logistic groups from the library.** The window offers only this blueprint's today, and the world covers the need.
- **Planets and platform names.** Add station already offers every place, and nothing in a blueprint names a platform.
- **Platforms' interrupts.** The mod would have to export them first.

**Order of release:** the mod first, or at the same time (done: both on 2026-12-29, Cyanotype as 1.1.0). Until it is out, other people have no file for Cyanotype to read, and the menu line would point them to a mod they can't get.
