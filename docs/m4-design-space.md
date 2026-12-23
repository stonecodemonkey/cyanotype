# M4 design: cargo landing pad and space platform hub

A per-type page of [m4-design.md](m4-design.md). It replaces that spec's §5.8 entries for the landing pad and the hub. The rest of the spec (frame, shared controls, principles) applies here unless this page says otherwise.

Sources:
- the user's screenshots `landing-pad.png`, `space-platform-hub.png` and `orbital-request.png` (in `C:\My\factorio\game-reference\windows`, never in the repo);
- the user's platform book `samples/starships.txt`: 29 blueprints, 16 hubs, 13 blueprints with `schedules`;
- the runtime API's `BlueprintLogisticFilter`, `LogisticSection` and `LogisticSections`.

Decided with the user, 2026-12-20:
- **Request groups are per blueprint** (below).
- **The hub's route plan is shown in M4 and edited in M5.** This was Claude's call, at the user's request. Trains use the same schedule format with more wait conditions, so one editor is built once, in M5. Until then the plan is shown still and comes back unchanged on export.

## 1. Cargo landing pad

Four columns, left to right, as `landing-pad.png`:

1. **Ghost cursor selection** (m4-design §4.9), as the game's ghost pad shows it. Here it fills nothing yet: the pad has no module slots.
2. **Inventory column:**
   - the picture;
   - the inventory with its limit (m4-design §4.8). It is large, so the column scrolls.
3. **Requests column:**
   - **Trash unrequested** (`trash_not_requested`);
   - the sections (§3 here);
   - "Add section";
   - **Trash slots**, two rows, still.
4. **Circuit connection** side panel:
   - Input: Set requests.
   - Output: Read contents (ticked); Read empty slots, with its Output signal slot (E).
   - The pad has no Enable if and no logistic panel.

## 2. Space platform hub

Four columns, left to right, as `space-platform-hub.png`:

1. **Inventory column:**
   - the picture;
   - **Provide materials to other platforms** (`providing_to_other_platforms`);
   - the inventory with its limit (size per m4-design §4.8).
2. **Requests column:**
   - **Auto request missing construction materials.** (`request_missing_construction_materials`, ticked by default);
   - **Requests for construction**: one row of slots, still (what the platform lacks; not in a blueprint);
   - the sections (§3) and "Add section";
   - **Orbital drop slots**, one row, still.
3. **Route plan column**, shown still (§4).
4. **Circuit connection** side panel:
   - Input: Set requests; Send to platform (ticked).
   - Output:
     - Read contents (ticked);
     - Read empty slots, signal (E);
     - Read moving from; Read moving to;
     - Read speed, signal (V);
     - Read damage taken, signal (D).

The hub is not in the palette; the designer makes one only through New space platform. That writes the hub as the game's starter pack does (§6 B3; today `MainWindow.Library.cs` writes only its number, name and position, and is changed to match). A hub with the game's two sections, the second inactive, draws both, the second with its active box unticked.

**Title bar:** the hub has two more buttons than other buildings, between circuit and close. What they do is §6 C1.

## 3. Request sections on the pad and the hub

These follow m4-design §4.7. This section adds what the pad and the hub need.

- **Section header:**
  - the active checkbox;
  - the group name, or "[No group assigned]", with its pencil;
  - the red delete button;
  - the multiplier, as m4-design §4.7: "N × name" when it is not 1 (no section in the user's book has `multiplier`).
- **Slots:** ten to a row. Each shows the item with its quality mark and the count in the game's style ("1.0k").
- **What a blueprint stores per filter** (`BlueprintLogisticFilter`; every field is seen in the user's book or named by the API):
  - `index`: the slot, from 1, so empty slots between filters are kept;
  - `name`, `type`;
  - `quality` and `comparator`: both absent means any quality;
  - `count`, the minimum;
  - `max_count`, absent for no maximum;
  - `minimum_delivery_count`, 0 by default;
  - `import_from`, a planet;
  - `request_from`: planet, platforms or all; planet by default.
- **Per section:** `index`, `active` (true by default), `group`, `multiplier` (1 by default), `filters`.
- **Beside the sections:** `trash_not_requested` (the pad's checkbox) and `request_from_buffers`, which has no control on the pad or the hub; the game writes it on (checklist), and the designer writes it as the game does.
- **Round trip:** a section's fields are kept as they came, and the designer writes only what it changes. Your hubs' sections show this: some have no filters (`{"index": 1}`), and some are named but inactive.

### Request groups

In the game a group is shared across the save: editing it changes every section with that name.

**In the designer, a group is shared within one blueprint:**
- Editing a grouped section's filters (adding, changing or clearing a slot) writes the same change to every section in the same blueprint with that group name, as one step of undo.
- Other blueprints in the library are not touched.
- **Renaming a group** with the pencil to a new name renames that section only.
- **Choosing an existing group:** the pencil's box lists the group names already in the blueprint. Choosing one, or typing its exact name, copies that group's filters into the section, as the game does.
- **One set of names:** request sections and the constant combinator's sections share the names, as the game's logistic groups do.
- **Different contents under one name:** a blueprint can come in with two sections of the same name holding different filters (copied from different saves). The designer shows each as it is. The first edit to either one makes them the same.

### The request editor ("Set orbital request")

Clicking a request slot on the hub opens the game's **Set orbital request** window (`orbital-request.png`). The pad opens the same window; which of its rows the pad shows is §6 C2, and until then it shows them all (every filter in the user's book carries `import_from`, so the fields are not hub-only). From top to bottom:

- **Title** "Set orbital request", with search only, as the game's; it closes with Esc or a click outside.
- **Item tabs and grid**, as in the item picker (m4-design §4.3).
- **The quality row**, with a **quality comparator dropdown** on its left. It shows a rainbow icon for any quality; its other entries are the comparators `=`, `>`, `<`, `≥`, `≤`, `≠`, applied to the chosen quality. They write `comparator` and `quality`; any quality writes neither. While the count is above 0 only "=" and any quality are offered: the API says a non-zero minimum allows no quality range (`LogisticFilter.min`). C4 confirms the entries.
- **Count row:** a minimum box, one slider with two handles (minimum and maximum, `orbital-request.png`), then a maximum box. They write `count` and `max_count`. An empty maximum means none.
- **Custom minimum payload:** a checkbox, with a slider and a box under it. They write `minimum_delivery_count`, and only when the box is ticked.
- **Import from:** a planet slot (`import_from`) and the radios **Planet / Platforms / All** (`request_from`).
- **The green check** at the bottom right writes everything, then closes the window. It is one step of undo. Esc or a click outside leaves the filter as it was.
- **Opening on a full slot** shows that filter's values, its quality and comparator included: editing a request shows what it holds, unlike choosing something new, where every quality row starts at normal ([m4-design.md](m4-design.md) §3). On an empty slot the comparator shows "=" with normal pressed. (The user, 2026-12-22: it starts at the request's own quality. The "=" and normal on an empty slot follow the rule for new choices.)
- **Right click on a full slot** in the section clears it, without opening the window.
- **Slider ends:** as in m4-design §4.6. The slider covers the game's everyday range; the boxes take any value the field holds (`count` int32; `max_count` and `minimum_delivery_count` ItemCountType).

## 4. The route plan (hub, shown still)

A blueprint stores the plan in its top-level `schedules`. Each entry has:
- `locomotives`: entity numbers; on a platform, the hub's;
- `schedule`, holding `records` (stations with `wait_conditions`) and `interrupts`.

**Display**, as the game's third column:
- the plan's name (`schedule.group`; with none, the game's empty-name text, which none of the user's schedules has: C3), with its pencil and red delete button (greyed);
- the **Automatic ◯ Paused thrust** switch, drawn at Automatic and greyed: it is the platform's state, not in `BlueprintSchedule` (which holds only `group`, `records`, `interrupts`);
- then one block per station:
  - the play button, the planet's icon and name, its pencil, **Unload** with its checkbox (`allows_unloading`, ticked when absent, as the screenshot shows for records that do not carry it), and the row's × and drag handle (greyed);
  - its wait conditions, one per row, each in the game's wording: "All requests satisfied", "60 s passed", "Inactivity 5 s", circuit and item-count conditions with their signals;
  - rows after the first, joined by AND or OR (`compare_type`);
- "+ Add station";
- **Interrupts**: one line per interrupt, with its name;
- "+ Add interrupt".

Everything is drawn greyed: no control changes the plan in M4. Wording for condition types not seen in the user's book is §6 C3.

**Kept correct while editing.** Today the code handles none of these. They are part of this page's work:

- **Deleting a hub** removes its number from every `locomotives` list. A schedule whose list becomes empty is removed. Undo puts both back.
- **Copy and cut** of a hub carry its schedule into the held blueprint, with the number remapped as entity numbers already are. **Paste** writes the schedule into the target blueprint, under the pasted hub's new number.
- **Fast replace** gives the new building a new entity number and remaps its wires (`MainWindow.Editing.cs`); it remaps `schedules.locomotives` the same way.
- **Otherwise entity numbers are never renumbered on edit**, so a plan stays tied to its hub. Renumbering happens only on copy and paste and on fast replace, which the rules above cover.
- **A round trip with no edits** returns `schedules` byte for byte. A test covers this using the user's book.

## 5. Corrections to m4-design.md and the checklist

- **m4-design §5.8:**
  - the landing pad and hub entries are replaced by this page;
  - "The platform's schedule is left out" is wrong;
  - the pad has Ghost cursor selection and two building columns; the hub has three building columns;
  - m4-design §2 "Columns" names both.
- **m4-design §4.7:**
  - the count editor of the pad and the hub is the request editor here;
  - the requester, buffer and roboport editors are §6 C2;
  - group behaviour is as above.
- **settings-checklist.md:**
  - the hub's "schedule belongs to the platform, not to a blueprint" is wrong: a blueprint stores it in `schedules`;
  - the landing pad has no Enable if;
  - the filter fields are the API's list above.

## 6. To confirm

**B, in the unattended export run** (m4-design §7 B):

1. A hub's plan after the hub is copied into a new blueprint by the game: confirm `locomotives` uses the new number.
2. A request with each `request_from` value, a custom minimum payload and a maximum: what the game writes.
3. The game's starter pack hub (from `space-platform-starter-pack`'s blueprint, as New space platform reads it): which sections and fields it has.

**Results of the unattended run, 2026-12-22** (m4-design §7 B):

1. **`locomotives` follows the hub's number in each blueprint.** The same hub was blueprinted twice. With a combinator before it, the hub was entity 2 and the plan wrote `locomotives: [2]`; alone, it was entity 1 and wrote `locomotives: [1]`. The plan is written at the top level, as `schedules: [{ locomotives, schedule: { records } }]`.
2. **`request_from`:** "planet" is the default and isn't written; "platforms" and "all" are. `minimum_delivery_count`, `import_from` and `max_count` are written as set. The landing pad and hub also write `request_from_buffers: true` at the level of their sections.
3. **The starter pack's hub** writes:
   - two sections, `[{ index: 1 }, { index: 2, active: false }]`;
   - `request_from_buffers: true`;
   - `request_missing_construction_materials: true`;
   - `providing_to_other_platforms: false`.

   New space platform writes the hub this way.
   - Sections a script added to the hub came out `active: false`. The cause is unknown: it may be how the starter pack sets the hub up, or how scripts add sections. The editor writes `active` as the user sets it, and this is checked again when the hub is built (C2).

**C, asked of the user when this page is built** (one screenshot or a sentence each):

1. The hub's two extra title-bar buttons.
2. The request editor on a landing pad, and on a requester chest: which rows of "Set orbital request" they have.
3. Any wait condition or interrupt the user uses that is not in their book, and what a plan with no name shows.
4. The quality comparator dropdown open, to confirm its entries.

## 7. Order

This page is built in m4-design §9 step 3 (logistic sections), after the requester chest:

1. the hub's and pad's columns;
2. the request editor;
3. groups;
4. the route plan shown still, with the delete, copy, paste and fast-replace rules and their tests.
