# Mod support: spec

**Status:** draft 9, 2026-12-23. Draft 5 took in review rounds 1 (18 issues, 4 major), 2 (5, 3 major), 3 (5, 1 major) and 4 (2, 1 major); round 5 found no major issues, and its one wording fix is in. **Approved by the user, 2026-12-23.** Drafts 6 to 8 are the user's amendments of the same day: a mod's building opens on Fields, and has no other view; its type's window, which the mod may not use, isn't offered (§6.1). A configured building comes from the game; the Mods folder is information only (§4); a mod's building opens an editor for every field learned for it, in one scroll, with a text editor big enough for a program and Fill screen (§6.1, §6.3). Draft 8's setups and Take are struck.

## 1. Decided with the user (2026-12-23)

- **Generic, or not at all.** The designer does for a mod only what it can do for every mod, from what an installed mod leaves on the user's disk and from the user's own library.
  - Nothing is written by hand for one mod. The hand-made Ratio window was built, then reverted (`1c3ca50`): it worked only because the mod's source was read, which no user has.
  - What is still written by hand for Ratio is removed (§8, step 0).
- **Explicit:** a **Mods** folder in the library tree (§4).
- **Learning from the library is sound:** the whole library, not only the folder being edited (§5).
- **No helpers in the game for mod support:** nothing of mod support runs in Factorio. (Library import, [library-import.md](library-import.md), launches its own export scenario. It is a separate feature, and the user asked for it.)
- **No declaration file:** a file the mod's author has to write limits users to the mods whose authors write one.
- **The adaptive editor:** any building's JSON as a tree of fields, each with a control chosen by its kind (§6). It is not a raw JSON editor. Fields the designer knows are read-only in it. A click on a mod's building opens it (§6.1).
- **Configured in the game** (the user, 2026-12-23): Fields edits the values a building has; it doesn't add or remove fields. A mod's fields are set up in the game, brought back as a blueprint (pasted into the library, or by [library-import.md](library-import.md)) and learned (§5); then every building of that name gets an editor for them (§6.3).
- **No about page** for a mod: no settings values, no changelog.

## 2. What an installed mod gives the designer

Read at run time from the user's own install, as the game's files are, and never copied into the repo.

| Source | What's in it | Used for |
|---|---|---|
| `%APPDATA%\Factorio\mods\mod-list.json` | Each mod's name, whether it's enabled, and a pinned version when there is one | Which mods are read. A disabled mod is skipped: its buildings aren't in the game data either |
| The mod's folder or zip in `mods\` | `info.json`: name, title, version, dependencies | The mod's entry in the tree (§4); load order (§3.2) |
| | `thumbnail.png` | Its icon in the tree, when it has one |
| | `locale\<language>\*.cfg` | Which buildings are the mod's (§3); labels for fields (§6.4) |
| The game's own locale (`data\*\locale`) | The game's names for its buildings | Which buildings are the game's (§3.1) |
| The game's dump (`data-raw-dump.json`) | Every prototype as the game ends up with it, the mod's startup settings applied | Buildings, sizes, pictures, placement rules, their game type, what pastes onto what. The designer reads it now |
| The user's library | Every blueprint the user has: the buildings, their fields, `tags` included | What the editor learns (§5) |

**Finding a mod:** a mod is a folder or a zip in `mods\`, named by its `info.json`, not by the folder's name.
- A folder counts whatever its name, with or without a version (`ratio-combinator`, as the user's own mods are), and a link is followed to its target.
- A zip holds one top folder (`name_version/`), as the game packs it.
- When several versions of a mod are there, the one read is the version `mod-list.json` pins, and otherwise the newest, as the game does.

**Language:** the designer's own language setting, which is English today, as everywhere else in the designer; English when a mod has no file in that language.

**Not used:** the mod's code (`control.lua`, `data.lua`, `settings.lua`), which is neither run nor read for meaning; `mod-settings.dat`; `changelog.txt`.

**What nothing on disk tells:**
- how a mod uses its fields;
- what it does when settings are pasted;
- where it refuses a building after it is built;
- what it draws while the game runs (text on a billboard);
- whether it replaces its building's window with its own.

The designer says so (§6.5) rather than guess.

## 3. Which buildings are a mod's

The dump doesn't record which mod defined a prototype, so it is worked out.

### 3.1 The game's buildings

A name in an `[entity-name]` section of the game's own locale (`data\core`, `base`, `space-age`, `quality`, `elevated-rails`, `recycler`) is the game's. It stays the game's whatever a mod's locale says: a mod that renames a base building doesn't own it.

### 3.2 A mod's buildings

For every other placeable prototype (§3.3), the owner is the first rule that names one:
1. **Its name in a mod's locale:** the name is a key in an `[entity-name]` section of the mod's locale files. Or the item that places it is a key in an `[item-name]` section, for a mod that names only the item. This is the rule that finds the Ratio combinator, whose icon is the base game's arithmetic combinator, tinted.
2. **Its art:** the first `__<mod>__/` path in its `icon` or `icons`, when that names an enabled mod that isn't one of the game's.
3. **Otherwise,** it is listed under **Other mods** (§4).

When several mods name one building, the one loaded last wins, as the game's locale does. The game loads mods by their dependencies (a mod after those it needs), then by name. A name a mod gives in its prototype's `localised_name` instead of its locale isn't followed; the building is then found by rule 2 or 3.

### 3.3 Placeable

A prototype is placeable when:
- an item places it:
  - it is the item's `place_result`;
  - or it is named in a rail planner's `rails` (curved and elevated rails have no `place_result`);
  - or the entity's `placeable_by` names the item;

  and that item isn't `hidden`;
- the entity isn't `hidden`;
- the entity has the `player-creation` flag (which, says the API, is what makes an entity blueprintable);
- the entity doesn't have `not-blueprintable`.

A mod's hidden helpers stay out, as they stay out of blueprints in the game. A mod with no placeable buildings, one that only changes recipes or the game's own buildings, has no entry: there is nothing to place or learn.

**Checked against the user's install (2026-12-23):**
- `ratio-combinator` gives five placeable buildings: the combinator, three billboards (lamps to the game), and the wagon reader (a constant combinator to the game, refused off a rail's centre line, which the designer can't know).
- Its `ratio-output-red` and `-green` are hidden and not blueprintable, so they stay out.

## 4. The Mods folder

- **Where:** at the top of the library tree, above Planners (toolbar-design §3) and above the folders sorted by name. toolbar-design §3, which says Planners is "always first", is updated to say "first after Mods".
- **What it is:** a virtual folder, nothing on disk, drawn with its own glyph. It can't be renamed, deleted, dragged or dropped into.
  - A real folder named "Mods" in the library is a plain folder like any other, among the folders sorted by name.
  - It is shown only when the game data has at least one mod building, or the library holds a building the game data doesn't.
- **Its entries:** one per enabled mod with placeable buildings, in load order (§3.2). Each shows:
  - the mod's thumbnail, or a plain mod glyph;
  - its title and version, from `info.json`.

  Then **Other mods** (§3.2), when it has any.

  Each mod entry holds:
  - **its buildings:** each with its icon and name from the game data;
  - **a click on a building opens its window (below), with what the library shows of it.**
- **Not installed:** an entry for the names the library uses that the game data lacks.
  - Each name shows how many buildings and how many blueprints use it.
  - Nothing there can be taken: the designer can't draw or place a building it has no data for.
  - A click opens its window, as for a building.

  This is what a beta tester without a mod sees, rather than only grey boxes.
- **Using them** (draft 9, the user: "it should just show you what is available"): the Mods folder is information. It tells users that the designer found their mods installed and what it knows of them; nothing is taken from it. Buildings are placed from the palette, as the game's are.
  - **A click** on a mod (or on Mods, Other mods, Not installed) opens and closes it, as on a folder. **A click** on a building or a Not installed name, **Enter** on any of them, or **About this mod** on a mod's right-click menu, opens its window in the building window's frame (m4-design §2: centred, dragged by its title, closed by Esc, E or ×; clicks on the canvas do nothing while it's open). Moving the selection with the arrow keys opens nothing.
  - **A mod's window:** installed and enabled, its name and version, where it is (Reveal in File Explorer), what it needs, and its buildings, each with how many the library holds and how many fields are learned for it.
  - **A building's window:** its mod, how many the library holds and in how many blueprints, and **Fields in your blueprints**: each field learned under `tags` (§5.2), with its kinds in words and "seen in N of M", the values seen in its tooltip. These are the fields the mod writes into blueprint strings for this building, as far as the library shows them. When nothing is learned, how to teach the designer: "Set one up in the game, copy it into a blueprint, and paste the string into the library (Ctrl+V)", or import the game's library ([library-import.md](library-import.md)).
  - A Not installed name opens the same building window.
  - (Draft 8 had setups with Take, and Take without settings, here: struck.)
- **Its right-click menu:** on a mod, **Reveal in File Explorer** opens the mod's folder at its path in `mods\` (a link as the link), or selects its zip.

## 5. Learning from the library

### 5.1 What is read

Every blueprint and book in the library folder is read in the background, test folders included:
- when the library opens;
- again for a file when it changes, which includes the designer's own auto-save.

The index is kept in `%APPDATA%\BlueprintDesigner\learned.json`, so a library is read in full only once. It holds:
- **a format number.** An index of another format is thrown away and rebuilt.
- **for each file:** its path and last write time, then:
  - every entity name with how many it holds of each;
  - every entity with `tags`, its name and its `tags` in full.

It stays current this way:
- **At open,** each file's write time is compared with the index, which catches changes made while the designer was closed. A file read again replaces its entry.
- **Deleted files** lose their entry.
- **A file moved or renamed** in the tree is a new path: its old entry goes, and it is read again.

What is learned (§5.2, §5.3) is worked out from the index, not kept in it.

Nothing outside `tags` is learned. Every other field is the game's, and the designer already knows it (§6.2). Checked on the user's library (2026-12-23): no building of the game's has `tags`, so learning is about mods in practice. The game's buildings are still read, because a mod can write tags on them.

### 5.2 What is learned, per building name and field

A field is a path under `tags`, such as `tags.ratio_source`, or `tags.a.b` in a nested object. For each one:
- **Kinds seen:** text, text with line breaks, true/false, number, object, list, or nothing (`null`).
  - A number is kept as **whole** only when every value seen is a whole number and it has been seen at least 3 times. The game writes 5.0 as `5`, so a field seen once as `5` may still take decimals.
- **How often:** in how many buildings the field appears, out of how many of that name.
- **Values:**
  - for numbers, the smallest and largest;
  - for text and numbers, up to five distinct values, the most common first, each cut to 200 characters for the hint;
  - the most common value in full.

### 5.3 Setups

Struck in draft 9 (the user: the Mods folder only shows what is available). A building gets its settings in its editor (§6.3), from the fields learned.

## 6. The Fields view

### 6.1 Where it shows

Fields is a view of the building's window (m4-design §2): the same frame, title bar, place and closing, showing all of the entity's JSON as a tree, read-only outside `tags` (§6.2). The window shows either its type's view or Fields, never both at once, so no value is ever shown twice to be kept in step. (Draft 5 had a Fields section under the type's window and a separate Fields window; the user amended it, 2026-12-23.)

- **A mod's building** (§3: a mod's, or under Other mods) **has only Fields.** Nothing on disk says whether a mod uses its type's window or replaces it with its own, and the type ("arithmetic combinator") means nothing to someone using the mod, so its type's window isn't offered (the user, 2026-12-23). The Ratio combinator opens on its fields; its `tags` are edited there, and the game's fields (its `control_behavior`, set by the mod's script) are shown read-only.
- **The game's buildings** open on their type's view, as today. A **`{ }`** toggle in the title bar switches the window to Fields and back: it is the way to see everything a building holds.
- **A building the game data lacks** opens on Fields, with no picture, because there is no data for one. Before, the click only showed a message.
- **Fields shows**, from the top: the building's picture, when the game data has it; for a mod's building, the line of §6.5; the tree. A building without `tags` says so under the tree.
- **It is the building's window in every respect:** clicks on the canvas do nothing while it is open; Esc or E close it; undo and redo, or an edit from elsewhere, rebuild it (§6.3); it closes when the building is gone (undone, mined). The circuit and logistic panels belong to the type's view and are hidden in Fields.
- Switching keeps the window where it is. A window reopened opens on its building's view (above), not the one last shown.

### 6.2 What is read-only

- **Every field outside `tags`** is a field of the game's blueprint format: `name`, `position`, `direction`, `quality`, `items`, `wires`, the type's settings (`recipe`, `control_behavior`, …) and the rest. A mod can add new keys only under `tags`. The values of the game's fields may still come from a mod's script, which can set a recipe or a circuit condition like a player.
- These are shown read-only, in the form a person reads:
  - `position` as X and Y;
  - `direction` as an arrow;
  - signals as their icons;
  - `quality` as its icon and name;
  - `recipe` as its icon and name;
  - module slots as the modules.
  - A field the designer has no form for is shown as its JSON value, on one line, cut with "…".
- Each one is set where it is set today: on the canvas, or in the type's window.
- **`tags`** is editable (§6.3).

### 6.3 Editing `tags`

Each field is a row: its label (§6.4), then a control for its kind. Objects and lists are branches that open and close, open to start with.

| Kind | Control | Written as |
|---|---|---|
| Text without line breaks | A one-line box | Text |
| Text with line breaks, or a field learned as such | A box of several lines, no wrapping, growing to 12 lines then scrolling | Text, with LF line ends only |
| True/false | A checkbox | `true` or `false` |
| Number, learned as whole (§5.2) | A number box that refuses a decimal point | A whole number |
| Number, otherwise | A number box | A number |
| `null` | "empty", read-only | Unchanged |
| Object | A branch | An object |
| List | A branch, its items numbered from 1 | A list; an emptied list stays `[]` |

**The control follows the value:**
- a field's own value decides its control, whatever kinds other buildings show;
- learning only decides whether a number takes decimals, and whether one-line text gets the several-line box.

**Commit:**
- A box commits when the focus leaves it, or on Enter in a one-line box. Esc puts back the value it had.
- A checkbox commits on the click.
- Each commit is one step of undo, as the building windows' edits are.

**Commits don't rebuild the view:**
- A Fields commit is an edit whose control already shows it: the view isn't rebuilt (the window's `_keepWindow`), so the box just clicked keeps the focus.
- When the view must be rebuilt, after undo, redo or an edit from elsewhere, it keeps by each field's path:
  - which branches are open;
  - its scroll position;
  - which field had the focus.
- A box holding an edit not yet committed when another edit changes that field loses the uncommitted text and shows the new value.

**The editor** (draft 9, the user, 2026-12-23): a click on a mod's building in a blueprint opens "a designer that shows the learned fields and has an editor for each".
- **Settings** lists every field learned for this building's name (§5.2) at each level of `tags`, in the order first seen, then any other field this building has. Each has its editor, set or not: a field this building lacks shows "not set", and its first edit sets it, making `tags` and the objects on the way (`FieldEdits.SetCreating`). A field is never added or removed otherwise: the fields come from the game (§1).
- **One scroll** holds the whole view: the picture, the mod's line, Settings, and the game's fields, read-only, in a section at the bottom, closed to start with on a mod's building ("Fields the game keeps").
- **Text that needs a text editor** (learned or seen with line breaks: a program) gets one the column's full width, 260 pixels tall, in a fixed font, without wrapping, its label above.
- **Fill screen**, a toggle in the title bar, spreads the window over the canvas and makes the text editor taller; it is remembered while the app runs.
- A building with no field learned and no `tags` shows how to teach the designer (§4).

**Nothing else changes:**
- An edit never changes a field's kind.
- A value written back unedited comes out byte for byte as it came in.
- An edit changes only the field edited.

**Hints:**
- a muted "seen in N of M" at the end of each row;
- the learned values in its tooltip, with the field's path (`tags.ratio_source`).

### 6.4 Labels

A field under `tags` is labelled from the owning mod's locale only on an exact match. Its key, as written or with `_` changed to `-`, must be a key in the mod's `[mod-setting-name]` section, or in a section whose name ends in `gui`.

A match is refused when its text holds a parameter (`__1__`) or rich text (`[color=…]`, `[item=…]`); such text is a message, not a name. This stops labels like "Ratio combinator #__1__".

Otherwise, the key is made readable, the way `Pretty` shows names: `ratio_source` becomes "Ratio source". The field's path is always in the tooltip.

### 6.5 Saying what the designer can't know

A muted line heads Fields on a mod's building: "*Mod title* keeps its own settings for this building. The designer shows and edits them as stored and can't check them. In the game, the mod may show its own window, and may ignore or clear settings this window offers." Under Other mods, "A mod" stands for the title.

## 7. What stays as it is

- **Settings paste** (m4-design-step6 §2) follows the game's engine and copies no `tags`. It also honours `allow_copy_paste: false` from the game data, for every prototype: such a building neither gives nor takes settings, as in the game. Apart from the crash site's wrecks, the user's data has one such building a blueprint can hold: Ratio's wagon reader. (Ratio's `ratio-output-red` and `-green` have it too, but are hidden helpers, left out by §3.3.) In the game, a mod copies its tags in its own script, which the designer can't know. Reuse goes through copying and pasting buildings, which keeps `tags` as the game's blueprints do.
- **Round trips** are unchanged: a blueprint opened and exported without edits comes back with the same JSON.
- **Drawing:** a mod's buildings are drawn by their sprites, as today. What a mod draws while the game runs isn't drawn.

## 8. Build order

**0. Remove what was written by hand for Ratio, and amend the specs.**
- Code:
  - `WindowKind.Ratio`, and `WindowCoverage.Names` with its rows. It held only Ratio's exceptions, so it is removed, with the words in `WindowCoverage`'s summary that cite them. The Ratio combinator and billboards take their type's window, the arithmetic combinator's and the lamp's.
  - The wagon reader moves from the fallback window to the constant combinator's. The mod's own window for it is read-only (m4-design §5), so the designer offers signals the mod never sets. That is the price of "generic or not at all", and §6.5's line says so on the window. The user sees it named here, and approves it with this spec. (Superseded by draft 7: like every mod's building, it now opens on Fields only, §6.1, so no signals the mod never sets are offered.)
  - the Ratio rules in `SettingsPaste` (`IsRatio`, `Ratio`, m4-design-step6 §2.4), replaced by the generic `allow_copy_paste: false` rule (§7), read into the game data. Without it the wagon reader, which `IsRatio` kept out, would start taking pastes;
  - their tests in `WindowCoverageTests` and `SettingsPasteTests`.
- Specs:
  - **m4-design:**
    - §5, "Mods' buildings": the rule "a mod building whose window the mod replaces never gets its type's window" is struck, with its two Ratio bullets, the combinator and billboards, and the wagon reader "taking the fallback window". A mod's building opens on Fields only (this spec, §6.1).
    - The §5.12 rows that name Ratio buildings, and its test bullet "rows can name a prototype as well as a type".
    - §9 step 6 ("the Ratio window's page and window").
  - **m4-design-step6:**
    - §1, its order of work, item 5 (6d, the Ratio window): struck;
    - §2.2 ("the only exception is Ratio"), §2.4 and §5: struck, pointing here;
    - §6, the done check: M4's check becomes a vanilla circuit build, as the user agreed (2026-12-23). The Ratio build moves to this spec's §8 step 6.
  - **m4-plan:** its goal line ("Done when a wired Ratio setup…") and step 11, the done check, become the vanilla check; step 10 points here.
  - **proposal.md:** the feature row "Ratio scripts" becomes generic mod support, pointing here; the M4 row's "A wired Ratio setup made in the app works in game" becomes the vanilla check, and the Ratio setup moves to mod support.
  - **settings-checklist.md:** the Ratio rows (the combinator, the billboards, the wagon reader) open on Fields only.
  - **m4-design-step6:** its title, its sources and §8's "The Ratio pairs (§2.4)" stop pointing at the struck sections.
  - **And every other mention of the Ratio window** in the docs, found by a search for "ratio" that ignores case (the wagon reader is often named only `ratio-wagon-reader`) before step 0 is closed.
  - **toolbar-design §3:** Planners is first after Mods.

  These amend specs the user approved, and need the user's approval with this one.
- Tests:
  - the Ratio buildings get their type's window, the wagon reader the constant combinator's (`WindowCoverageTests`);
  - a paste between Ratio combinators follows the arithmetic combinator's rule;
  - a constant combinator pasted onto the wagon reader, and the reverse, leave both unchanged (`allow_copy_paste: false`).

**1. Ownership and the Mods folder** (§3, §4): mod-list, info.json (with zips and several versions), thumbnails, the game's set, the locale and art rules, load order, placeable, the virtual folder, Other mods, Not installed. Tests:
- a base name renamed in a mod's locale stays the game's;
- `[item-name]` only;
- art only;
- two mods naming one building;
- hidden and not-blueprintable helpers left out;
- the user's install gives Ratio five buildings, from its unversioned, linked folder;
- a mod's rails placed through a rail planner or `placeable_by` are listed.

**2. The library index** (§5): the background scan, `learned.json` with its format number, kinds; Not installed in the Mods folder (left from step 1); the hints (§6.3). Built 2026-12-23. Tests:
- kinds, with whole numbers needing 3 values;
- a changed file read again;
- a deleted file and a moved file;
- a changed format number.

**3. Fields, read-only** (§6.1, §6.2): the view, the `{ }` toggle for the game's buildings, which view a click opens on, its refresh, a building the game data lacks. Tests: Fields on every building in `samples\`, and nothing changes; a Ratio building opens on Fields only, a game building on its type's view. Built 2026-12-23, before step 2, with step 4's editing of values.

**4. Fields, editing `tags`** (§6.3 to §6.5). Tests:
- each kind's control and commit;
- an edit changes only its field, byte for byte elsewhere;
- a no-edit round trip;
- add and remove, nested and in lists;
- undo;
- focus kept across a commit, and open branches across a rebuild;
- on a game building with `tags`, an edit in Fields shows in the type's view after switching, and the other way round;
- Fields, for a building the game data lacks, refreshes on undo and closes when the building is gone;
- labels matched, and refused for parameters and rich text.

**5. Setups:** struck in draft 9. The editor (§6.3) and the Mods folder's information windows (§4) built 2026-12-23.

**6. The check:** done (2026-12-23); **mod support is done.**
- **The user's own Ratio blueprints:** a new Ratio combinator gets its program in its editor, is exported, and runs in the game.
  - **Passed (the user, 2026-12-23):** a Ratio combinator placed in a new blueprint, its `ratio_source` typed in Fields, copied and pasted into the game: the script came through. The first try lost the typing: a Fields box committed only when it lost focus, and the window's close button takes none. Fixed: typing not yet committed is committed when the window closes, and when the app closes.
- **The tester's case:** the designer run against a dump without the Ratio mod. Ratio buildings are listed under Not installed, open in the Fields window, and come back unchanged on export.
  - **Passed (2026-12-23),** run by Claude through UI Automation on the user's dump with the 26 Ratio prototypes taken out (a local copy, never in the repo), the user's settings restored afterwards:
    - the Mods folder holds only Not installed (the Ratio mod has no buildings in that game data), which lists `ratio-combinator` (8 in 4 blueprints), `ratio-billboard-medium` (3 in 3), `-large` (1 in 1) and `-xl` (1 in 1); the wagon reader isn't listed because no blueprint uses it, as §4 intends;
    - Starships ▸ Carbon-Miner opens with "3,563 entities (4 unknown)"; a Ratio combinator opens on Fields alone, with the line that it isn't in the game data and comes back as it is, and its program in the Ratio source editor ("seen in 4 of 8");
    - its string, copied from the library, is the file's text exactly, all four programs in it; the file was not rewritten.

## 9. To confirm

1. Whether a mod's `thumbnail.png` can be any size. The game shows it at 144 × 144; the tree draws it at the icon size.
2. ~~How large `learned.json` grows~~ Measured on the user's library (2026-12-23): 237 files read in full, app start included, in under 3 s; `learned.json` is 60 KB.
3. **The limit of learning, measured on the user's library (2026-12-23):**
   - The library has 237 blueprint files and 57,886 entities. `tags` appears on 4 Ratio combinators and 1 billboard, all `ratio_source`. One of them, in `Step 6 tests`, was written by the reverted Ratio window.
   - `ratio_game_alerts` is never seen, so it can't be learned until a building that has it comes back from the game.
   - Decided by the user, 2026-12-23: that is the way, not fields typed in the designer (§1, "Configured in the game").
   - Library import ([library-import.md](library-import.md)) brings in the game's library, which may hold more.
