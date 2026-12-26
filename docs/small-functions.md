# Small functions: the version stamp, a pasted planner, two checks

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

## 4. Code and order of work

1. **The run** (§3), with its results written here.
2. **The version stamp:** `GameCheck` gains the build from the log; a `GameVersion` (the four parts and the packed number) passed where `DefaultVersion` is used for new things; tests for the packing and the log line.
3. **The pasted planner:** `PasteIntoHand` takes a planner string; the held planner view without a file (`Unsaved`); the library's unsaved-hand rules widened from "an unsaved blueprint" to "an unsaved blueprint or planner"; saving it with `LibraryOperations.Save`.
4. **What §3 asks for**, if anything.

**The check:** a blueprint and a planner made new in the designer show 2.1.28.4 in their strings (`blueprint.py`); a planner string exported from the game, pasted, used on a box and saved, matches the game's own string key for key and works the same (the planner check's boxes, `tools/planner-modules-check`).

## 5. Not here

Cycling a book in hand (no, the user, 2026-12-26); the upgrade planner on a stored blueprint or book (no; a later release if asked); the editor-only types (a future release); a blueprint book string pasted on the canvas stays as now (its active blueprint).
