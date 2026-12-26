# The upgrade planner's module settings and underground pairs (spec, draft 7, approved by the user 2026-12-26)

The parity audit's item 9, "Planner details" ([parity-audit.md](parity-audit.md) §C 9, row 38). Its first half, a From
at a set quality with a comparator, was done with filters and quality ([quality-filters.md](quality-filters.md)). What
is left:
- the three module settings of the game's upgrade planner, which the designer keeps for round trips but neither shows
  nor applies (toolbar-design §3, §6 step 5 "Not yet");
- an underground belt's other end, which the game upgrades with the end in the box and the designer leaves behind.

None of the user's 6 upgrade planners uses a module setting (a scan of the library, 2026-12-26), so this is parity, not
something the library needs. The underground pair is the part a user meets in ordinary use.

Sources: the runtime API (`UpgradeMapperSource`, `UpgradeMapperDestination`, `EntityIDFilter`,
`BlueprintItemIDAndQualityIDPair`, `LuaSurface.upgrade_area`, `LuaEntity.apply_upgrade`, `LuaEntity.insert_plan`), the
game's locale (`[gui-upgrade]`), the user's four screenshots (2026-12-26, in `game-reference\toolbar`), and an
unattended probe (`tools/planner-modules-probe`, §3; four runs on 2026-12-26; raw results in
`game-reference\toolbar\planner-modules-results.txt`).

## 1. The fields

| Field | Side | Mapper | Type | API description |
|---|---|---|---|---|
| `module_filter` | From | module (`type: "item"`) | `EntityIDFilter` `{name, quality?, comparator?}` | "When upgrading modules, this defines the specific entities to apply the upgrade to. `nil` applies it to all entities." |
| `module_limit` | To | module | `uint16` | "When upgrading modules, this defines the maximum number of this module to be installed in the destination entity. `0` or `nil` means no limit." |
| `module_slots` | To | building (`type: "entity"`) | array of `{name, quality?}`, `{}` for an empty slot | "When upgrading entities, this defines explicit modules to be installed in the destination entity. Lists empty slots as `{}`." |

The game's labels (`[gui-upgrade]`): "Module settings" and "Entity settings" (section headings), "Entity filter" ("The
machine type to upgrade the modules for."), "Count limit" ("The maximum number of modules of this type in one
machine."), "Module slots" ("Set the modules installed in the upgraded entity.").

**As the game writes them** (the probe's exports, set through `set_mapper`):
- `module_filter` comes after From's `name`, `quality` and `comparator`. It keeps the form it was given. Any quality is
  `{name}` (D). A set quality is `{name, quality, comparator}`, normal included (W:
  `{"name":"assembling-machine-3","quality":"normal","comparator":"="}`). The comparator is written as its symbol
  (`">="` came back `"≥"`, E). The game's own window writes normal in full too (the user's planner, §7), as
  quality-filters.md §4 does for every filter the designer edits.
- `module_limit` comes after To's `name` and `quality`. A limit of 0 is not written at all (N: its string is byte for byte A's).
- `module_slots` comes after To's `name` and `quality`. The game keeps the list as given, trailing `{}` included (G, L),
  and a normal module without `quality`.
- Mapper keys stay `from`, `to`, `index`.

`UpgradeSettings` (Format) reads none of the three today. `SetSide` keeps them after the keys it writes, so they
survive every edit (quality-filters.md §4). §4.7 says when an edit must drop them.

## 2. What the game's window shows (the user's screenshots)

- **A module pair's To** (`upgrade-module-to.png`, `upgrade-count-limit-tooltip.png`):
  - The picker is titled **Select upgrade**. Its grid lists the modules only, without group tabs, then the quality row.
  - Under it is a **Module settings** box: a checkbox **Count limit** with the info mark (the tooltip above), a slider
    with tick marks, a number box (8 at the slider's right end) and the green check.
  - The To slot then shows **≤8** at its lower right, over the module's icon and its quality mark.
- **A module pair's From** (`upgrade-module-from.png`):
  - The picker is **Set the filter**, as for every filter, with the comparator dropdown left of the quality row. Its
    grid lists the modules only.
  - Under it is **Module settings**: **Entity filter** (with the info mark), one slot holding a machine (an assembling
    machine 3 in the shot), and the green check.
  - The From slot then shows the machine's icon small at its top left, over the module's icon.
- **A building pair's From** (`upgrade-building-from.png`, the pair assembling machine 2 at epic "=" → assembling
  machine 3 at legendary): **Set the filter** lists only assembling machines 1, 2 and 3, with the comparator and quality
  row, and no settings box.
- **A building pair's To** (`upgrade-building-to.png`): **Select upgrade** lists what the From may become (assembling
  machines 1, 2 and 3 for assembling machine 2), then the quality row. Under it, an **Entity settings** box: a checkbox
  **Module slots** with the info mark, a row of slots, one per module slot of the To (four for assembling machine 3),
  an empty one showing the Empty module slot icon and a filled one its module with its quality mark, and the green
  check. Ticked, the list is written in full, every empty slot as `{}` (the user's planner, §7).
- **Empty module slot** (`upgrade-empty-module-slot.png`): both module grids end with a 13th entry, the hidden item
  `empty-module-slot` (subgroup `module`, order `z[meta]-a[empty-module-slot]`; its tooltip: "An empty module slot in a
  machine. Used in upgrade planners to install new modules or uninstall existing modules."). It takes a quality like any
  item (the shot shows it at legendary). As a To it uninstalls the From module; as a From it installs the To module in
  empty slots (cases AJ to AL, §3.1).
- **Count limit** starts at 8 when ticked, and 8 is its largest value (the user, 2026-12-26), the largest `module_slots`
  in the game data (the cryogenic plant's).
- **Entity filter** (`upgrade-entity-filter.png`, `upgrade-entity-filter-prod.png`): Set the filter with the comparator
  and quality row, over every building with module slots, in its group tabs (drills, furnaces, crafters, labs, the
  beacon and the rest). The list is the same for a productivity module, beacon included, though a beacon takes no
  productivity (the user, 2026-12-26).
- The window's left column is "Character" in `upgrade-planner.png` (opened from the inventory) and "Ghost cursor
  selection" in the four new shots (opened from the map view). The designer always shows Ghost cursor selection, as in
  every window (m4-design §4.9).

## 3. The probe (`tools/planner-modules-probe`, unattended)

The probe places assembling machines (AM1 to AM3, making iron gear wheels unless said), beacons, underground belts and
ghosts, with modules in them. For each case it:
1. makes an upgrade planner with `set_mapper`;
2. runs `LuaSurface.upgrade_area` over the case's box;
3. records each building: whether it is marked, its target, and its item request proxy's `insert_plan` and
   `removal_plan`. For a ghost it records the ghost itself, which the planner changes directly;
4. runs `apply_upgrade()` and records each building again.

It also writes each planner's export string, which settles the JSON form (§1). Slots are counted from 0 below, as the
plans count them.

| Case | Planner | Buildings | Asks |
|---|---|---|---|
| A | speed 1 → speed 2 | AM2 with 2 speed 1; AM3 with 4 | the plain module upgrade |
| B | speed 1 → speed 2, limit 2 | AM3 with 4 speed 1; AM3 with speed 1, efficiency 1, speed 1, efficiency 1 | how many change, and what the rest keep |
| C | the same | AM3 with speed 2, then 3 speed 1 | does the limit count speed 2 already there |
| D | speed 1 → speed 2, filter AM3 | AM2 and AM3 with speed 1 | the filter by name |
| E | the same, filter AM3 ≥ rare | AM3 normal, rare, legendary | the filter's quality and comparator |
| F | AM2 → AM3, slots speed 2, empty, prod 1, rare efficiency 1 | AM2 with 2 speed 1 | slots replace or add; the empty slot |
| G | AM3 → AM3 rare, slots 2 speed 2 and 2 empty | AM3 with 4 speed 1 | slots on a quality-only upgrade |
| H | AM2 → AM2, slots 2 speed 2 | AM2 with 2 speed 1; AM2 empty | slots with no change of building |
| I | AM2 → AM3, slots prod, prod, speed, empty | AM2 making wooden chests (no productivity) | a module the recipe refuses |
| J | AM1 → AM2, slots 4 speed 1 | AM1 (no module slots) | more slots listed than the building has |
| K | AM2 → AM3 and speed 1 → speed 2 | AM2 with 2 speed 1 | a building and a module mapper together |
| L | the same, the building's To with slots 2 efficiency 1 and 2 empty | AM2 with 2 speed 1 | which wins |
| M | speed 1 → rare speed 2, limit 3 | AM3 with 4 speed 1 | the limit with a To quality |
| N | speed 1 → speed 2, limit 0 | AM3 with 4 speed 1 | 0 as no limit, and its JSON |
| O | underground → fast underground | a paired input and output; the box over the input only | the other end |
| P | the same | the box over the output only | the same from the other end |
| Q | uncommon "=" speed 1 → speed 2 | AM3 with speed 1 normal, uncommon, rare, uncommon | a From module quality |
| R | "≥ rare" speed 1 → speed 2 | AM3 with speed 1 normal, rare, epic, legendary | a From comparator |
| S | speed 1 → speed 2, no To quality | AM3 with speed 1 rare, normal, legendary, empty | the quality a To with none gives |
| T | speed 1 → speed 2, limit 2 | AM3 with rare speed 2, then 3 speed 1; AM3 with speed 1 rare, normal, rare, normal | does another quality count; which slots go first |
| U | speed 1 → speed 3 limit 2, and speed 2 → speed 3 limit 2 | AM3 with speed 1, speed 2, speed 1, speed 2 | two module mappers onto one To |
| V | speed 1 → prod 1 | AM3 making wooden chests; a beacon; AM3 making gears, each with speed 1 | a To module the building refuses |
| W | speed 1 → speed 2, filter AM3 normal "=" | AM3 normal and rare | a normal filter's JSON and match |
| X | speed 1 → speed 2, filter beacon | a beacon and an AM3 | a beacon as the filter |
| Y | speed 1 → speed 2, limit 1 | an AM3 ghost planning 4 speed 1 | a module mapper on a ghost |
| Z | AM2 → AM3, slots efficiency 1, empty, speed 2 | an AM2 ghost planning 2 speed 1 | slots on a ghost |
| AA | AM2 → AM3, no To quality | a rare AM2 with 2 speed 1; a rare AM2 ghost | a building To with no quality |
| AB | AM2 with no To | a rare AM2 | the plain next upgrade's quality |
| AC | AM2 → AM3, and speed 1 → speed 2 filtered AM3 | AM2 with 2 speed 1 | does the filter match the old building or the new |
| AD | speed 1 → rare speed 2, limit 1 | AM3 with epic speed 1, normal speed 1 | which slot goes first when neither is at the To's quality |
| AE | speed 1 → speed 3 limit 2, speed 2 → speed 3 limit 4 | AM3 with speed 1, speed 2, speed 1, speed 2 | does a second module mapper act after the first |
| AF | speed 1 → speed 2, speed 2 → speed 3 | the same AM3 | a chain: does a slot change twice |
| AG | normal "=" underground → fast underground | a normal input paired with a rare output, the box over the input | does the partner have to match From |
| AH | AM3 → AM2 | AM3 with 4 modules | modules past the new building's slot count |
| AI | fast underground → underground | a fast pair 7 apart (basic reaches 5), the box over one end | a long pair downgraded |
| AJ | speed 1 → Empty module slot | AM3 with speed 1, speed 2, speed 1, empty; an AM3 ghost planning speed 1, speed 2 | uninstalling |
| AK | Empty module slot → speed 2, limit 2 | AM3 with speed 1 and 3 empty; AM3 with speed 2 and 3 empty; an empty AM3 ghost | installing in empty slots |
| AL | Empty module slot → prod 1 | an empty AM3 making wooden chests; an empty beacon | installing a refused module |

### 3.1 What the game did

- **A module mapper changes modules in place.** Each slot holding the From module at a matching quality gets the To
  module, in the same slot (A). The building isn't marked for upgrade; the change is an item request proxy that removes
  the old module and inserts the new one, slot by slot. On a ghost, the ghost's own insert plan changes directly (Y).
- **From quality:** a From at uncommon "=" took only the uncommon modules (Q, slots 1 and 3). A From at "≥ rare" took
  rare, epic and legendary (R).
- **To quality:** a To with no quality gives a **normal** module, whatever the old module's quality (S: rare, normal and
  legendary speed 1 all became normal speed 2). A To quality gives that quality (M). This contradicts what the designer
  does today for modules: it keeps the module's own quality (`UpgradeModule`: `m.ToQuality ?? quality`).
- **A From with no quality matches every quality** (S: rare, normal and legendary speed 1 all changed).
- **Which slots go first:** with one quality, slot order (B: slots 0 and 1, or 0 and 2 where 1 and 3 held efficiency
  modules). With mixed qualities under a limit, T changed the normal ones and kept the rare (speed 1 rare, normal, rare,
  normal with limit 2 changed slots 1 and 3). That fits "lowest quality first", but equally "modules already at the To's
  quality first", since T's To was normal; S's plan order (1, 0, 2) has no limit, so it shows only how the plan is
  listed. AD (below) settles it: lowest quality first.
- **Count limit counts the To module at the To's quality**, those already there included (C: one speed 2 present, limit
  2, only slot 1 changed). A To module of another quality doesn't count (T: a rare speed 2 present, limit 2 with a
  normal To, two more changed). A limit with a To quality works the same (M: limit 3 gave three rare speed 2). In U, the
  first mapper brought speed 3 to two and the second, also limit 2 onto speed 3, changed nothing. That fits "the count
  runs across mappers" and equally "only the first module mapper that applies acts on a building"; AE and AF (below)
  settle it: the count runs across mappers.
- **A To module the building refuses changes nothing** in that building (V: no change in the wooden chest maker, where
  productivity isn't allowed, nor in the beacon; the gear maker took productivity in all four slots).
- **Entity filter** limits the change to buildings matching it: by name (D, X: a beacon filter changed the beacon, not
  the machine), and by quality with the comparator (E: AM3 ≥ rare changed the rare and legendary machines; W: AM3
  normal "=" changed the normal one, not the rare).
- **Module slots replace every module.** All the old modules are removed and the listed ones inserted slot by slot,
  `{}` left empty (F; on a ghost too, Z).
  - They apply on a quality-only upgrade (G), and even when To is the From itself (H: the machine isn't marked for
    upgrade but still gets its modules, an empty machine too). So a pair AM2 → AM2 with slots re-modules machines.
  - A module the recipe refuses is left out and its slot stays empty (I: productivity for wooden chests). Only a recipe
    refusal was tried; a building's own refusal (a beacon's categories) is taken to work the same.
  - Slots past the building's count: on an AM1 (no module inventory) the proxy planned all four slots; after
    `apply_upgrade` made it an AM2, the plan was cut to slots 0 and 1 (J). A blueprint has no proxy stage, so the
    designer drops the extra entries straight away.
- **A building mapper and a module mapper together:** with no slots, the building changes and its modules are upgraded
  in their slots (K); with slots, the slots win and the module mapper does nothing to that building (L).
- **Underground pairs:** the box over either end marks both ends (O, P). `apply_upgrade` upgrades both and returns the
  other end.
- **A building To with no quality gives a normal building** (AA: a rare AM2 under AM2 → AM3 became a normal AM3, and
  a rare AM2 ghost a normal AM3 ghost), as for modules. **A pair with no To** (the plain next upgrade) keeps the
  building's quality (AB: a rare AM2 became a rare AM3). Today's `UpgradeSettings.Upgrade` keeps the building's own
  quality for a To with none (`m.ToQuality ?? quality`); that is wrong and changes (§5.2).
- **The Entity filter is not matched against the building after its upgrade** (AC: AM2 → AM3 with speed 1 → speed 2
  filtered AM3 left the modules alone; with no filter, K upgraded them). That it is matched against the building before
  (rather than "a filtered module mapper never acts on a building being upgraded") is the designer's reading, which the
  game check settles (§8).
- **Lowest quality first:** under a limit of 1 with a rare To, a normal speed 1 in slot 1 changed and an epic one in slot
  0 kept (AD). So candidates go by quality level, lowest first, then by slot.
- **Module mappers act in turn, each slot once:** a second mapper onto the same To with a higher limit acted after the
  first (AE: speed 1 → speed 3 limit 2 changed slots 0 and 2, then speed 2 → speed 3 limit 4 changed slots 1 and 3).
  In a chain, a slot the first mapper changed is not changed again (AF: speed 1 → speed 2 → speed 3 left slots 0 and 2
  at speed 2).
- **Fewer slots:** AM3 → AM2 removed the modules in slots 2 and 3 and kept slots 0 and 1 (AH).
- **An underground's partner changes only if a mapper takes it on its own:** a normal input under normal "="
  underground → fast went fast, and its rare partner stayed basic (AG), leaving the pair broken. **A long pair is
  downgraded anyway:** a fast pair 7 apart went basic at both ends (AI), though basic reaches only 5.
- **Empty module slot:** as a To it removes the From module (AJ: slots 0 and 2 emptied, speed 2 kept; on a ghost, its
  plan lost the speed 1). As a From it fills empty slots, in slot order, up to the limit and counting the To module
  already there (AK: speed 1 then 3 empty, limit 2, filled slots 1 and 2; speed 2 then 3 empty filled slot 1 only; an
  empty ghost got slots 0 and 1). A module the building refuses fills nothing (AL: productivity in a wooden chest maker
  and a beacon).
- **Order of entries:** the plans list modules in menu order, not slot order (F: speed 2, efficiency, productivity; Y:
  speed 1, then speed 2; Z: speed 2, then efficiency). That is the same rule as vehicles' `items` (vehicles.md §9.8);
  the game check will check it for a blueprint's `items`.

## 4. The window

Changes to the upgrade planner's window (`MainWindow.UpgradePlanner.cs`):

1. **The To picker is titled "Select upgrade"**, as the game's (today "Upgrade to"). A building To picked at normal is
   written with no quality and means normal (§5.2): its quality row's tooltip on normal says "normal", not "keeps its
   own quality" as today.
2. **The module pickers** (a module pair's From and To) list the twelve modules and then **Empty module slot**
   (`empty-module-slot`), as the game's; a pair's slots show its icon like any module's.
3. **A module pair's To** gets the **Module settings** box under the quality row:
   - the **Count limit** checkbox with its tooltip, a slider from 1 to the largest `module_slots` in the game data (8,
     the cryogenic plant's), at that largest value when first ticked (§2), a number box, and the check;
   - off writes no `module_limit`; on writes the number;
   - the To slot shows **≤N** at its lower right when a limit is set.
4. **A module pair's From** gets the **Module settings** box with the **Entity filter** slot:
   - a click on the slot opens Set the filter (comparator and quality row) over every building with module slots, in
     the game's groups, whatever the module (§2); a right click clears it;
   - set writes `module_filter` as in §1; cleared writes none;
   - the From slot shows the filter's building small at its top left.
5. **A building pair's To** gets the **Entity settings** box with **Module slots**:
   - a **Module slots** checkbox with its tooltip ("Set the modules installed in the upgraded entity."), then one slot
     for each of the To's `module_slots` (quality doesn't change the count in the game data), an empty one drawn with
     the Empty module slot icon;
   - each slot opens the module picker filtered by what the To takes (`MachineRules`, m4-design §5: the building's
     categories and effects; no recipe is known here), at a quality, with Empty module slot last to empty it; a right
     click also empties it;
   - ticked writes `module_slots` with one entry per slot, `{}` for each empty one, even all empty (the user's planner,
     §7: all empty means "take every module out", F and G); unticked writes none;
   - Module slots need a To: a pair with no To (the next upgrade) has no Entity settings, as the To picker is where
     they live;
   - laid out as `upgrade-building-to.png`.
6. **A From whose To is set** offers in its picker only what may map to that To (the game's shot: assembling machines 1
   to 3 for a To of assembling machine 3; the modules for a module To). An empty pair's From offers all, as today.
7. **What an edit drops** (since `SetSide` keeps extra keys):
   - a side changing between building and module drops that side's module keys: From loses `module_filter`, To loses
     `module_limit` or `module_slots`;
   - a To building with fewer slots trims `module_slots` to its count, and a slot whose module the new To refuses goes
     empty;
   - a new From module whose category the filter's building doesn't take drops `module_filter`.
8. **Taking:** with a settings box present, a double-click on an item still takes and closes, with the settings as the
   box shows them, as the check does. Closing without either changes nothing.

## 5. The box

What a drag does, building by building (settled by §3.1 unless marked as the designer's reading):

1. **Which building mapper takes it:** the first building mapper, by index, whose From matches the building, as today.
   A mapper with `module_slots` takes the building **even when its To changes nothing** (H). Today's
   `UpgradeSettings.Upgrade` skips such a mapper, and must not. Once a mapper takes the building, later building mappers
   don't.
2. **Its name and quality:** the mapper's To, at the To's quality, **normal when the To names none** (AA). A pair with
   no To takes the next upgrade at the building's own quality (AB). This changes today's code, which keeps the
   building's quality for a To with none; the To picker's tooltip on normal says "normal" rather than "keeps its own".
3. **Its modules,** in the module inventory (`AltIcons.ModuleInventory(type)`: crafters, drills, labs and beacons each
   have their own index):
   - **With Module slots:** exactly the listed modules. Entry k goes in slot k when the building has slot k and takes
     that module (`MachineRules`: the building's and its recipe's categories and effects); otherwise slot k is empty.
     The old modules are gone, and module mappers don't touch this building.
   - **Without:** the modules stay in their slots. Slots past the new building's count are dropped (AH). Then each
     module mapper applies, in index order:
     - only if the building matches its **Entity filter** (name, then quality by the comparator; no filter matches
       every building), matched against **the building as it was before its building mapper** (not the one after, AC;
       the one before is the designer's reading, §3.1);
     - only if the building (as it is after its building mapper) takes the To module; if not, the mapper does nothing
       here (V, AL);
     - the candidates are slots holding the From module at a matching quality (a From with no quality matches every
       quality, S) and not yet changed by an earlier mapper (AF), taken by quality level, lowest first, then by slot
       (T, AD);
     - each becomes the To module at the To's quality, **normal when the To names none** (S);
     - it stops when the building holds **Count limit** of the To module at the To's quality, counting those already
       there (C, T) and those earlier mappers made (U, AE).
   - **Empty module slot** in a module mapper: as a To, each matching slot is emptied (AJ; a limit has no meaning
     there and is ignored, the designer's reading); as a From, the candidates are the empty slots, in slot order, each
     getting the To module if the building takes it, up to the limit, counting the To module at the To's quality
     already there (AK, AL). Empty module slot's own quality is ignored in matching (the designer's reading).
   - **Two more cases** (the designer's reading): a module mapper with a From and no To does nothing (as today); a slot
     an Empty-module-slot To emptied is not filled again by a later Empty-module-slot From, as each slot changes once
     (AF). In Module slots, picking it
     writes `{}`.
4. **Modules in `items`:** each module is an entry `{id: {name, quality?}, items: {in_inventory: [{inventory,
   stack}]}}`. A change moves each slot's place from its old entry to its new one. Only places in the module inventory
   move; an entry with places in another inventory keeps those. Entries of one module and quality merge, and empty ones
   go. Entries are sorted in the game's menu order, then by quality (§3.1). A building with no `items` (H's empty
   machine) gets one. Today's `UpgradeEntities` renames a whole
   entry in place, which can leave two entries of one module and can't change part of one (a limit); this replaces it.
5. **A right drag** (downgrade, the planner's `reverse_select`; the designer bound it to Shift+drag until 2026-12-26, see §8)
   is the designer's reading, as no script can run the game's reverse select:
   - a building mapper goes back To → From: it takes a building that is the To at the To's quality (normal when the To
     names none, by AA; today's `Downgrade` takes any quality there, and changes), and gives the From at the From's
     quality when it names one with "=", else the building's own;
   - a module mapper goes back To → From, in buildings whose state before the reverse building mapper matches its
     Entity filter (as forward, AC), with no limit: it takes modules
     that are the To module at the To's quality (a To with no quality means normal, by S, so it takes normal ones only;
     today's `DowngradeModule` takes any quality, and changes), and gives the From at the From's quality when it names
     one with "=", else normal;
   - Module slots don't apply (the old modules aren't known), so the building alone goes back.
6. **Underground pairs:**
   - When the box takes one end of an underground belt, its partner (as the designer pairs them for drawing) is taken
     as if it were in the box too, in the same step of undo: the mappers judge it on its own, so a partner no mapper
     matches stays as it is and the pair is left broken, as the game leaves it (O, P, AG).
   - With both ends in the box, the pair changes once.
   - A partner outside the blueprint isn't there to change: the end in the box changes alone, as a single end does.
   - A change can re-pair weaved undergrounds (an inner pair of another tier becomes the outer pair's tier). The
     drawing then pairs them as the game would; the game check includes a weave.
   - A long pair changes at both ends even when the new belt can't reach that far (AI); the drawing then shows the two
     ends unpaired, as they are in the game.
7. **Ghosts and blueprints:** the probe's ghosts (Y, Z) followed the same rules as built machines, directly in their
   insert plans. The designer edits a blueprint, which is closest to ghosts, so these rules apply as they are.

**The preview and the message:** the box's marks (`UpdateCursorBoxes`) include buildings whose only change is their
modules, and the partner ends. The message counts each changed building once, partners included, and says "modules in
N buildings" when only modules change.

## 6. Code

- **Format, `UpgradePlanner.cs`:**
  - `UpgradeMapper` gains `ModuleFilter` (an `ItemFilter`-like name, quality, comparator), `ModuleLimit` (`int?`) and
    `ModuleSlots` (`IReadOnlyList<(string? Name, string? Quality)>?`); `Read` reads them.
  - `SetModuleFilter`, `SetModuleLimit` and `SetModuleSlots` write them in the game's key order (§1), and `SetSide`
    drops them as §4.7 says.
  - `Upgrade` returns the mapper that took the building (so its slots are known), and takes a building that a mapper
    with slots names unchanged (§5.1).
  - One `PlanModules(oldName, oldQuality, newName, newQuality, slotCount, IReadOnlyList<(string? Name, string Quality)>
    slots, IReadOnlyList<(string? Name, string? Quality)>? mapperSlots, bool reverse, takes, level)` replaces
    `UpgradeModule` and `DowngradeModule`. The Entity filter is matched against `oldName` and `oldQuality`; `takes` and
    `slotCount` are the new building's. With `mapperSlots` (the taking mapper's Module slots) it returns those, checked by `takes`
    and cut to `slotCount`; otherwise it cuts the slots to `slotCount` and applies the module mappers, forwards or, with
    `reverse`, backwards (§5.3, §5.5), and returns the new slots. `takes` (`Func<string module, bool>`, the building's
    and its recipe's rules) and the quality level come in as delegates, since the rules live in GameData.
- **Format, `UpgradeEntities`:** takes, per building, its new name, quality, module inventory index and new slots, and
  rewrites `items` as §5.4 says, merging entries and sorting by a menu-key delegate (as `EquipmentGrid.SettleItems`
  does).
- **App, `MainWindow.UpgradePlanner.cs`:** the settings boxes and badges (§4); the partner end, the preview and the
  message in `UpgradeChoice` and `UpgradeBox` (§5).
- **GameData:** the largest `module_slots`; the buildings with module slots (for the Entity filter picker); a building's slots as a list from its `items` (the module inventory by type).

## 7. Questions

**For the probe:** every case, A to AL, is answered (§3.1).

**From the user** (2026-12-26):
- The 13th module entry is Empty module slot (U2); Count limit starts at 8 and goes up to 8 (U3, U4); the Entity
  filter offers the beacon for a speed module and for a productivity module alike, so it lists every building with
  module slots (U5, U6).
- A building pair's To (U1): `upgrade-building-to.png`, §2.
- A planner the user made in the game's window (U7), its string decoded: Module slots ticked with every slot emptied
  is kept as `"module_slots": [{}, {}, {}, {}]`; the window writes `module_filter` at normal as `{name, quality:
  "normal", comparator: "="}` and a From at normal as `quality: "normal", comparator: "="`; a To building at normal has
  no `quality`; `module_limit: 8` is written when Count limit is ticked at 8; a pair in the third row has index 8.

## 8. Steps, tests and the check

1. The probe (done, §3.1); review the spec (up to 3 rounds); the user approves.
2. **Format, with tests** against the probe's results, each case's final slots made into an expected blueprint change
   (A to AL), and these rules the probe didn't settle:
   - a mapper with slots and an unchanged To stops later building mappers (§5.1);
   - a limit on Empty module slot as a To is ignored, and Empty module slot's own quality too (§5.3);
   - each downgrade rule (§5.5): these rest on unit tests alone, as no script can run the game's reverse select;
   - the edits that drop module keys (§4.7);
   - a module mapper with no To; an emptied slot not filled again (§5.3); the reverse filter on the building before
     (§5.5);
   - GameData: the Entity filter picker's list (every building with module slots, the beacon included for a
     productivity module) and Count limit's range (1 to the largest `module_slots`, 8);
   - underground partners: one end in the box, both ends, a partner outside the blueprint, a partner no mapper takes, a
     weave, a long pair (§5.6);
   - `items` merged, split and sorted (§5.4), and an untouched building left byte for byte.
3. **App:** the boxes and badges; screenshots against the user's shots.
4. **The game check, unattended:**
   - a blueprint made in the designer, with AM2s and AM3s holding modules of several qualities, beacons, an AM2 → AM2
     re-module pair, an AM3 → AM2 downgrade with four modules, AM2 → AM3 with a module pair filtered to AM2 (the From
     building, to settle §3.1's AC reading), a weave of
     underground pairs, a mixed-quality pair and a long pair (downgraded by a forward mapper), and a planner made in the
     designer;
   - the designer applies the planner to the blueprint;
   - the game builds the original, runs `upgrade_area` with the same planner, runs `apply_upgrade`, carries out each
     proxy's removal and insert plans by script, and exports;
   - the two are compared key for key, as for vehicles.
5. The user tries the window.

**The game check's findings (2026-12-26, `tools/planner-modules-check`, five runs, and probe cases AM to BF):** these
replace §3.1's AC reading and §5.3's filter rule, and add to §5.6.
- **A building being upgraded:** the module mappers are judged first against the building as it is (its name,
  quality, slots and what it takes). If they change nothing there, its modules stay, cut to the new building's slots.
  If they change something, the plan is made again, from the same modules, against the building after its upgrade:
  the Entity filter matched on the new building, the slots and what it takes the new building's. This one rule
  explains every case: AC, AM, AN, AP, AR and BA to BI (nothing matching the building before: no change), BJ and K (an
  unfiltered pair starts it, then a fill filtered to the new building applies too), and the check's regions 2, 3, 10
  and 11.
- **A building not upgraded:** one pass, as §5.3 says. The first mapper whose From matches doesn't decide (AO), and a
  To refused by the recipe fails only in its own slots (AS: the other pair still applied).
- **Weave:** a box over one end of a pair also takes the undergrounds between its two ends, each with its partner,
  each judged by the mappers on its own (an inner pair a mapper takes changes; one no mapper takes stays).
- **Keys** (the game's `upgrade-item` and its default controls, after the user pointed to the wiki): `select` (left
  drag) upgrades; `reverse_select` (right drag, "Activates downgrade mode with the upgrade planner") downgrades;
  `alt_select` (Shift+left drag) cancels upgrade orders, which a blueprint doesn't have, so it changes nothing and says
  so. Borders: green, yellow (246, 255, 0) and orange (239, 153, 34). The designer had downgrade on Shift+drag; fixed.
- With these, the check's 31 buildings match the game's with 0 differences; the designer's planner comes back from the
  game unchanged.

**Progress (2026-12-26):** steps 2 and 3 built. Format: `UpgradeSettings.Read` reads the module keys; `Upgrade` returns
the mapper and gives normal for a To with no quality; `PlanModules`; `SetModuleFilter`, `SetModuleLimit`,
`SetModuleSlots`; `UpgradeEntities` changes slot by slot and sorts `items` (tests A to AL and the readings in
`UpgradePlannerTests`). GameData: `Prototypes.ModuleSlots`, `WithModuleSlots`, `MostModuleSlots`; `UpgradeBox` (the box's
choice with underground partners, `UpgradeBoxTests`), which the window and the game check share. App: the To picker
"Select upgrade" with Count limit or Module slots, the From picker with Entity filter, Empty module slot last in the
module pickers, ≤N and the filter's building on the slots; a picker opened from a settings box opens over it and goes
back to it on close. Step 4's check is `tools/planner-modules-check` with the generator `UpgradeModulesGameCheck`.
