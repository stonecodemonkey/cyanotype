# Backlog

Wishes noted along the way, not yet scheduled. Each gets a spec before it is built.

## Open

- **A pipe's network under the cursor** (the user, 2026-12-29; spec started, [pipe-network.md](pipe-network.md)): hovering over a pipe shows the pipe network it belongs to: every pipe, pipe to ground (its underground run too) and tank joined to it, and the machine connections on it. Most of the rules are there: `FluidPort.Opens` says which connections a recipe opens, `RecipeFluids.FluidFor` which fluid each takes. What prompted it: a supercapacitor plant's second input, open for the same electrolyte, touched the holmium solution pipe and joined the two lines, which nothing on the canvas showed. To settle in the spec: how the game shows it, whether to name the fluid, and whether to mark a network that two fluids meet in.
- **Mark an overextended pipeline** (found 2026-12-29 while measuring for [pipe-network.md](pipe-network.md)): the game draws a pipeline past 320 tiles as a red line with crosses, always, hovered or not and with alt mode off.
- **Looks and alt mode** (the user, 2026-12-26: the parity audit's cosmetic items were to go in the release after 1.0.0; 1.0.1, 1.0.2 and 1.1.0 went out without them; [parity-audit.md](parity-audit.md), gaps 11 and 12 and "Still to check"): the looks of gap 11 (agricultural tower's crane, asteroid collector's arms, display panel's icon and text, fusion reactor's links, roboport base patch, pump glass and fluid, loaders' and linked belts' structure); alt mode's pump and fluid arrows, blacklist mark, alt mode on a blueprint in hand, multi-layer icons, train stop names, loader, wagon and lane-splitter filters; the combinator operator symbols at rest; the rocket silo's arms at rest on an idle or ghost building; when the big drill uses `wet_mining_graphics_set`; the lane splitter's look; rich text in library labels.
- **Vehicles, what's left** (the user, 2026-12-26, after V3; [vehicles.md](vehicles.md) §5 "Then" and §9.7): settings paste between vehicles of a type (filters, requests, grid); the upgrade planner for vehicles (whether the game treats car to tank as an upgrade is unchecked); the spidertron's leg shadows; the grid window's statistics lines (shield, energy, which depend on each piece's quality multipliers); equipment in settings paste and the upgrade planner; grids on a mod's rolling stock, once a mod is seen using one.
- **The deconstruction planner's window** (the user, 2026-12-25: "very confusing to have entities that are then blocked by a tiles setting"): Tile selection, on the Tiles tab, decides whether the Entities tab's filters count at all (Only takes no buildings; Trees/rocks only takes no tiles). The agreed note on the Entities tab is in. Still to choose: (1) the note with a Use Normal button; (2) a Takes dropdown above the tabs in plain words (Buildings, or tiles when there are none; Buildings and tiles; Buildings only; Tiles only), the tab that is off greyed with a line saying why (proposed); (3) one page, no tabs, both sections greyed when off. All write the same `tile_selection_mode`.
- **Lay out only what an edit touched** (m5-plan D8 step 5b, 2026-12-24): every edit lays the whole scene out again, 25 ms on a 4,695-entity platform (`--time-edits` measures it). Keep the last scene's items and lay out again only the edited buildings and their neighbours (belts' bends, pipes', walls' and heat pipes' joins, rail ends and signal spots, poles' facings, wires), checked against a full layout in tests.

## Releasing

From [release-plan.md](release-plan.md) §6, none scheduled: a GitHub Actions workflow that builds the zip on a version tag; winget; code signing, if SmartScreen puts players off; an opt-in update check; issue templates.

## Done

- Library search ([library-search.md](library-search.md)), 2026-12-24.
- Hide the library, close the blueprint ([library-panel.md](library-panel.md)), 2026-12-26.
- Drag to lay track (m5-plan §4 A3, "A drag on open ground"), 2026-12-26.
- Names from your world: stations, train groups, interrupts and logistic groups from the save ([world-export.md](world-export.md)), 2026-12-29; released in 1.1.0, with the World export mod 1.0.0.
- A beacon's area of effect, and poles' areas under the buildings ([beacon-area.md](beacon-area.md)), 2026-12-29; released in 1.1.0.
