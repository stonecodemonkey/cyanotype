# Small functions: the version stamp, a pasted planner, two checks

> **Changed 2026-12-28:** [sorted-library.md](sorted-library.md): a pasted planner in hand is saved by a click on a book or folder, not an empty slot (§2).

Draft 1 (2026-12-26). The parity audit's gap 14, the items the user said yes to (2026-12-26): the version new blueprints are stamped with, a planner string pasted on the canvas, and two settings to test in the game first (the hub's `request_from`, the asteroid collector's `result-inventory`). **Approved by the user, 2026-12-26**; a review round was running at approval, and its fixes are folded in as amendments.

## 1. The version stamp

**Now:** a blueprint, book or planner the designer makes new is stamped `2L << 48`, version 2.0.0.0 (`Blueprint.DefaultVersion`: `CreateFile` for New blueprint and New space platform, `MainWindow.Planners.cs` for new planners). A copy keeps its source's version (`HeldBlueprint.Version`), and so does the blueprint tool's new blueprint.

**The game:** every string it exports carries its own version, as four 16-bit parts (major, minor, patch, build). On this machine every export is 2.1.28.4 (5,900 strings under `script-output`, all the same). The first three are the install's (`data/base/info.json`, `"version": "2.1.28"`); the fourth is the game's map build, which the install's files don't hold. Its log says it when a map loads ("Map version 2.1.28-4" in `factorio-current.log`).

**The rule:**
- **What the designer makes new is stamped with the install's version:** New blueprint, New space platform, New book, new deconstruction and upgrade planners, the blueprint tool's Create (it was the open blueprint's), and a canvas copy saved into the library by a library Ctrl+V.
- **The version** is major.minor.patch from `data/base/info.json` (`GameCheck` already reads it), and the build from `factorio-current.log`'s "Map version X.Y.Z-N" line when its X.Y.Z is the install's; else build 0. A string from 2.1.28.0 imports into 2.1.28.4, as the game takes any version up to its own.
- **Read once at start**, with the game data; with no install found, `DefaultVersion` as now.
- **A blueprint that exists keeps its version,** edited or not: round trips are sacred, and the game's own import doesn't care. A copy pasted into a blueprint takes nothing of its source's version (the target keeps its own); a copy in hand still carries its source's for the clipboard, as now.

## 2. A planner string pasted on the canvas

**Now:** Ctrl+V over the canvas refuses a planner string: "That string has no blueprint in it (a planner, or an empty book)". A planner is taken in hand only from the library (its file) or the bar's buttons.

**The game:** importing a planner string (the shortcut bar's Import string, or Ctrl+V) puts the planner in the cursor. It can be used at once and put into the inventory or library; Q loses it.

**The rule, as the new blueprint from the blueprint tool (blueprint-tool §5):**
- **Ctrl+V of a deconstruction or upgrade planner string** puts that planner in hand, unsaved: a drag uses it as a library planner is used (a box; for the upgrade planner a right drag downgrades). A book whose active item is a planner gives that planner, as a book's active blueprint is given now.
- **Saving it:** while it is in hand, the library shows empty slots and right-clicks open books and folders, as for an unsaved blueprint (blueprint-tool §5, §5.1). A click on an empty slot saves it there, the hand empties. The Planners folder takes it too: while an unsaved planner is in hand, the Planners folder shows one empty slot at its end (the only time it does).
- **No window while unsaved:** a right click on the canvas does nothing new; its window opens once it is saved (a right click on its library row, as now). The game opens a planner's window only from an inventory slot too.
- **Lost without saving** by the same things as an unsaved blueprint (Q, Esc, another tool, Ctrl+V, closing the app), with the same message, "The unsaved planner was thrown away."
- **The message on paste:** ""Belts to red" in hand, not saved yet: drag a box to use it; click an empty slot in the library to keep it (a right click opens a book or folder). Q or Esc throws it away."
- **An empty planner string, or a planner the game data can't read** (a mod's filter not installed), is taken as it is; its unknown names are kept and do nothing, as a library planner's are.

## 3. Two settings to test in the game

Both are in the API's `BlueprintEntity`; the designer keeps them but neither shows nor writes them. One unattended run (`tools/small-functions-check`, as the earlier checks) answers both, with only documented API:

1. **The hub's `control_behavior.request_from`** ("From which sources the requests set by the circuit network are requested", `LuaSpacePlatformHubControlBehavior.request_from`, a `RequestFromLocation`). The run builds a hub, sets `set_requests` and each value of `request_from` in turn, and exports each, to learn the key's values and default as written. It also opens the hub with its circuit panel for a screenshot (a script can open a window for the player, `tools/m4-probe-4a`), to see whether the panel shows a control for it, and where. If it does, the spec for it is a short amendment to m4-design-space §3 (the hub's circuit panel); if not, the designer keeps it untouched, as now.
2. **The asteroid collector's `result-inventory`** (not optional in `BlueprintEntity`; the game writes it, the designer's placed collector has none). The run imports a blueprint of a designer-placed collector without the key, builds it, and exports it again: does it build, and what does the game write back? If it builds and the game writes only the defaults back, nothing to do. If it refuses or misbuilds, the designer writes the game's default `result-inventory` on placing (`PlacedDefaults`).

The results go into this spec, §3.

**Results (2026-12-26, `tools/small-functions-check`, unattended part):**

1. **`request_from`:**
   - The values are `"planet"`, `"platforms"` and `"all"`. Anything else is refused ("Invalid request_from value").
   - A new hub reads `"all"`, the API's documented default.
   - The game writes the key only when it isn't `"all"`, and writes it whether or not Set requests is ticked: an unticked hub set to planet exports `control_behavior: {"request_from": "planet"}`.
   - A hub blueprint built over a hub applies both keys: a hub set to planet and unticked read `set_requests=true, request_from=platforms` after the platforms export was pasted over it.
   - The designer already keeps the key through a round trip and a paste.
   - **The circuit panel shows it** (`hub-set-requests.png`, filed in `game-reference\windows`): three radios, Planet / Platforms / All, across under Set requests. m4-design-space §2 gets the amendment, for the user's approval.
2. **`result-inventory`:** an empty collector placed by the game exports with **no** `result-inventory` at all (`{"name":"asteroid-collector","position":…,"direction":8}`). So the API's "not optional" doesn't match what the game writes. The designer's placed collector, also without it, is the same as the game's own export, and there is nothing to do.
   - The run's second build of that string made no ghost, whatever the cause. It no longer matters: the string it built is exactly the game's own export.
3. **Every export is stamped `562954250223620`,** which is 2.1.28.4, as §1 expects.

## 3a. Amendments from the review (2026-12-26, after approval; for the user to confirm before steps 2 and 3)

**The version stamp (§1):**
- **A new book** gets the install's version in its `book.json` at creation (`LibraryOperations.NewBook` writes none today; a book's version comes from its children on export, `Library.AddVersion`). A plain folder exported as a book is not new: `AddVersion` as now.
- **A canvas copy saved by a library Ctrl+V is dropped from the list:** its string can't be told from a game string, so it keeps its source's version, as now.
- **The blueprint tool's Create** takes the install's version; blueprint-tool §5's "the version is the open blueprint's" is amended to match, and `HeldBlueprint.Version` gets a setter.
- **The build number when the log has none** (the game last opened only to its menu, or the log was rotated): `factorio-previous.log`'s "Map version" line next, then the last build seen, kept in `settings.json` with its X.Y.Z. So the stamp doesn't flip between .4 and .0 from one run to the next.
- **Planners that exist keep their version,** the bar's planners in `settings.json` included; the first-time bar planner (`FreshPlanner`) is new and takes the install's.

**The pasted planner (§2):**
- **Its own flag,** `PlannerView.Unsaved`: `Path == null` already means a bar planner (its edits go to `settings.json`), which an unsaved planner must not be.
- **Where it can be saved: anywhere a blueprint can,** every folder and book (the game lets a planner go in any book or the library), and the Planners folder, which shows one empty slot while an unsaved planner is in hand. With no Planners folder, the other slots still take it.
- **Every gate that knows "an unsaved blueprint" learns "or an unsaved planner":** `UnsavedInHand`, `SyncUnsavedHand` (it refreshes when the kind in hand changes, not only the boolean, so the Planners slot comes and goes), `DrillRow`, `PutIntoSlot`, the library's Enter on a slot, `RefreshLibraryAsync`'s Planners-slot removal, the save (`PutHeldBlueprintAsync` becomes a save of what is in hand), and `NoteUnsavedDropped`, which also hears `SetTool` clearing `_heldPlanner`.
- **Its window while unsaved:** a right click on the bar's planner button (`BarRightClicked`, which opens the planner in hand) says "Save the planner in the library first (click an empty slot), then right-click it there for its window." `UsePlanner`'s message for it is §2's paste message.
- **A book string whose active item is a planner** gives that planner, nested books by their active items; a book whose active item is a blueprint gives the blueprint, as now.
- **With no blueprint open,** a pasted planner still comes into the hand and can be saved; a drag needs a blueprint, and says so.
- **The file name** of a planner with no label: "Unnamed deconstruction planner.txt" or "Unnamed upgrade planner.txt", then (2) and so on (`Library.UniquePath`).

**The run (§3):**
- **The hub needs a space platform** (`create_space_platform` with the starter pack, then `apply_starter_pack`), as `tools/m5-check-e` makes one; the collector is built on the same platform.
- **The circuit panel can't be opened by a script** (`tools/m4-probe-4a`): the run ends with one prepared step for the user, on a panel in the game: go to the platform (a button), open the hub, open its circuit panel, tick Set requests, screenshot it into the inbox as `hub-set-requests.png`, close the game.
- **Two different keys:** the hub's `control_behavior.request_from` (requests set by the circuit network) is not the per-request `request_from` of its logistic sections (`Requests`, m4-design-space §3).

## 4. Code and order of work

1. **The run** (§3), with its results written here.
2. **The version stamp:** `GameCheck` gains the build from the log; a `GameVersion` (the four parts and the packed number) passed where `DefaultVersion` is used for new things; tests for the packing and the log line.
3. **The pasted planner:** `PasteIntoHand` takes a planner string; the held planner view without a file (`Unsaved`); the library's unsaved-hand rules widened from "an unsaved blueprint" to "an unsaved blueprint or planner"; saving it with `LibraryOperations.Save`.
4. **What §3 asks for**, if anything.

**Built and tested by the user (2026-12-26); done:** `GameVersion` in Format and `GameCheck.NewBlueprintVersion` (with `LastGameVersion` in settings.json) stamp New blueprint, New space platform, New book, new planners and the blueprint tool's Create; Ctrl+V of a planner string or a book whose active item is a planner gives an unsaved planner (`PlannerView.Unsaved`, `TakeUnsavedPlanner`, `PutHeldPlannerAsync`), saved by a click on any empty slot, the Planners folder's included; the hub's Planet / Platforms / All radios and the Set requests warning on the hub and the requester and buffer chests. 843 tests pass.

**The check:** a blueprint and a planner made new in the designer show 2.1.28.4 in their strings (`blueprint.py`); a planner string exported from the game, pasted, used on a box and saved, matches the game's own string key for key and works the same (the planner check's boxes, `tools/planner-modules-check`).

## 5. Not here

Cycling a book in hand (no, the user, 2026-12-26); the upgrade planner on a stored blueprint or book (no; a later release if asked); the editor-only types (a future release); a blueprint book string pasted on the canvas stays as now (its active blueprint).
