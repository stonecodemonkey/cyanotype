# M5: rails and trains

Draft 5, 2026-12-23: reviewed in five rounds until clean, and **approved by the user (2026-12-23)**. Research behind it: [m5-research.md](m5-research.md).

**Goal (proposal, M5 row):** all 2.0 rail types, signals, stops and elevated rails, and a rail planner that lays track with curves as the game's does.

**Done when** a rail blueprint from the library looks right and pastes, and track laid with the planner, curves included, builds in the game as drawn.

**The user's direction (2026-12-23):**
- M5 comes in stages, each built in an order that supports the next.
- Laying rails comes first, curves included: today no rail or train can be built in the designer, and trains need rails to stand on.
- Then trains, then the more complex work.
- No auto-router that plans track across the map. The planner is for simple layouts in the designer.

The user's rail blueprints are in the library's `Train Stuff` folder. Each stage's check names the ones it uses.

## 1. Stages

| Stage | What it adds | Why here |
|---|---|---|
| **A. Rails** | Ground rails from the game's own geometry, drawn as the game draws them, laid by hand with the planner, curves included | Everything else stands on track |
| **B. Trains** | Locomotives and wagons drawn and placed on ground track, their windows; a train's schedule kept and shown, read-only | Needs A's track |
| **C. Signals and stops** | Drawn, placed only where the game allows; gates across track; a locomotive snaps to a stop | Needs A's rail ends and signal spots, and B's trains for the snap |
| **D. Elevated** | Elevated rails, ramps, supports and elevated signals, drawn and laid by the planner across both layers; trains on ramps and elevated track | Extends A's planner and B's trains |
| **E. Schedules** | The game's schedule editor | Its own spec, written when it is reached (§8) |
| **F. Done check** | §9 | |

**Within B:**
- a stop's snap and the locomotive's "copy colour from train stop" come in C. In B the field round-trips and is set in the window;
- trains on ramps and elevated track come in D.

Each stage ends with the user's test, on the blueprints its check names, and a commit, as M4's steps did.

## 2. Principles

1. **Geometry comes only from the game.** It comes from the export run (§3): where each piece's ends are, which pieces join at an end, where signals sit, and where a vehicle stands along a piece. Nothing is guessed or worked out by hand. Tests check every rail blueprint in the user's library against it: every piece joins where the table says, with no unexplained open ends.
2. **Laying track works as the game's planner does**, as the game's own rail-building simulation drives it (`rail_building` in `data/base/prototypes/tips-and-tricks-simulations.lua`, read to learn the behaviour, nothing copied):
   - with rail in hand, hover a rail end and start planning;
   - move the cursor: the path from that end to the cursor is shown;
   - build: the path is laid, and planning carries on from its new end;
   - planning goes on until it is cancelled.
3. **The user's own track is a reference for the planner.** Every rail blueprint in `Train Stuff` was designed in the game (the user, 2026-12-23), so its curves are the game planner's own choices, and shapes the search must be able to make. They record pieces, not where a drag started or where the cursor was, so they don't show what the game would choose for a given drag: the drag session does (A4).
4. **No router.** A plan reaches from its start to the cursor, as the game's planner does by hand. There is no obstacle avoidance, no map view and no search across the map.
5. **Round trips stay sacred.** A train, its schedule and every rail field come back exactly as they were read, including fields the designer doesn't know.
6. **Ship no Wube files.** The geometry table holds numbers measured from the running game (positions and directions of ends, signal spots, vehicle positions), kept in code like the collision boxes the research already lists. It holds no sprite, dump text or locale. If the user would rather not keep measured engine data in the repo, the app can instead ask the game for it once and keep it in `%APPDATA%\BlueprintDesigner`, as it keeps learned fields. To decide before A1 (§10, item 1).

## 3. Game runs

### 3.1 The export run (`tools/m5-probe`), before stage A

One unattended run, as `tools/m4-probe` was: it starts the game on its own scenario, writes its results, and closes the game normally. It gathers what every stage needs from script. The user's planner drags (A4) and stage E's run are separate (§3.2).

1. **Geometry.** The 4 ground rail types (straight, half-diagonal, curved-a, curved-b) and their 4 elevated versions, each in every valid direction (research §1: 4 straight, 4 half-diagonal, 8 curved-a and 8 curved-b, 24 placements per layer), and the ramp in its 4. For every piece it writes:
   - `rail_length` and `bounding_box`;
   - for each end (front, back): `location` (position, 16-way direction, layer), the four signal spots (`in_signal_location`, `out_signal_location`, both alternatives) and `get_rail_extensions("rail")`;
   - `get_connected_rail` for left, straight and right.
2. **Vehicles along track.** On each piece and direction, a locomotive is created by script at sampled points (every 0.25 tiles along the piece's box). The run reads back the `position` and `orientation` it snapped to. If `create_entity` doesn't snap rolling stock, a locomotive driven slowly along a loop of every curve is sampled each tick instead. This gives stage B the centre line it snaps and spaces vehicles along.
3. **Endings:** whether rail endings are drawn on every open end, ghosts and pasted blueprints included (screenshots).
4. **Variations:** screenshots of a long straight, a diagonal and a curve run, to learn whether the ties and metals variation follows the position, and how.
5. **Signal pictures:** screenshots of rail and chain signals on straight, diagonal, curved and elevated track, to learn which of the 12 alignment slots a signal takes, and what a signal in a ghost or blueprint shows.
6. **Train stop layers:** a screenshot of a stop, to place its overlay and body among the render layers.
7. **Trains in a blueprint**, made by script, since none of the user's blueprints holds one:
   - a train of two locomotives, a cargo wagon, a fluid wagon and an artillery wagon, on straight, diagonal and curved track and on a ramp;
   - fuel and a colour on a locomotive; filters and a bar on the cargo wagon;
   - a schedule with several wait-condition types, an interrupt and a group;
   - exported as a blueprint and imported back. This confirms `orientation`, the shape of `stock_connections` and of `schedules`, and that the train pastes back as written;
   - the same blueprint turned and flipped, then exported again, to see how `orientation` and the vehicles' positions are written. A blueprint has no rotate call, and `build_blueprint` takes a direction but no flip. So the run puts the blueprint in a player's cursor, builds it with `LuaPlayer.build_from_cursor{direction, flip_horizontal, flip_vertical}`, and exports the built ghosts.
8. **Rolling stock windows:** each vehicle's window opened by script and screenshotted with the game's interface (as the 4a run did), for stage B's spec (§5).
9. **Overlaps,** by `can_place_entity` with both `build_check_type` `manual` (what the planner's red shows) and `blueprint_ghost` (what a paste does):
   - crossings;
   - a duplicate piece;
   - a near-parallel piece;
   - a ground piece under an elevated one;
   - a signal on a crossing;
   - a gate across straight track, and a gate on curved track.
10. **Stops:** whether a train stop can stand beside elevated or diagonal track (believed not).
11. **Supports:** how far elevated track may run from a support or ramp (along the track or in a straight line), by `can_place_entity` at growing distances.
12. **Legacy rails:** a 1.1 rail blueprint string, written with `blueprint.py` using 1.1 names, directions and version number, imported: what the game makes of it and what it exports.

Results go into this doc, in the stage that uses them. The geometry goes into code as a table, with tests.

### 3.2 Other runs

- **The user's drags (A4):** the user saves the drag cases as a blueprint in the game's library. Library ▸ Import from Factorio brings it in, with no new tool.
- **Stage E:** its own export run, in its own spec.

### 3.3 What the probe found (run 2026-12-23)

The results are in `C:\My\factorio\game-reference\rails\results.txt`, with its screenshots (game art, so never in the repo). The geometry is in code (`RailTable.cs`, made from the results by `tools/m5-probe/make_table.py`), and `RailsTests` checks it against every answer of the run and every join in `Train Stuff`.

- **Geometry:** all 52 pieces, ground and elevated, read. Elevated pieces have the ground pieces' shapes. Grid parity per shape and direction, lengths (straight 2, diagonal 2.828, half-diagonal 4.472, curved-a 5.132, curved-b 5.078, ramp 16.76) and each end's position, outward direction and signal spots are in the table. Extensions follow from the ends: a piece extends an end when one of its ends is at the same place facing back.
- **Overlaps** (`manual` / `blueprint_ghost`):

  | Case | By hand | As a ghost |
  |---|---|---|
  | crossing, diagonal crossing, curve over straight | yes | yes |
  | parallel at +2 and +4, next along | yes | yes |
  | a duplicate piece | no | no |
  | elevated over ground, elevated crossing ground | no (the reach rule: the piece had no support; §7 D3) | yes |
  | ground under elevated | yes | yes |
  | signal on a crossing | yes | yes |
  | gate across straight | yes | yes |
  | gate along straight, gate on a curve | no | no |
  | chest on rail | no | no |
  | pole beside rail | yes | yes |

- **Stops** fit beside straight track along the grid only: none beside diagonal, half-diagonal or elevated track.
- **Supports:** from a ramp, elevated pieces 1 to 4 (starting up to 6 tiles along, ending up to 8) are allowed by hand and refused from piece 5 (8 tiles along); as ghosts every piece is allowed. `can_place_entity` lets a rail support stand almost anywhere, so it does not test the rule for where supports go: that is stage D's to work out (§10, item 5).
- **Legacy rails:** a 1.1 blueprint imports as `legacy-straight-rail` (directions doubled to 16-way) and `legacy-curved-rail`.
- **Trains in a blueprint:** `stock_connections` and `schedules` are top-level arrays of the blueprint. Positions stay in world coordinates on export. A locomotive made by script on straight track snaps to the track's centre line and orientation, keeping its place along the track.
- **Windows:** the locomotive, cargo wagon and artillery wagon windows were shot; the fluid wagon's did not open by script (stage B's spec, by hand).
- **Still to learn:** the rule for ties and metals variations (from `long-straight.png`; the designer picks one by position for now) and what a signal shows in a ghost (stage C).

## 4. Stage A: rails

### A1. Rail data

- `Rails` in GameData, from the run's table:
  - each piece's ends, the pieces that extend from each end, and its signal spots;
  - its length, its grid parity, its valid directions, and its collision box (the engine's own; research §1);
  - the planner costs, per piece, as the dump gives them:

| Piece | `extra_planner_penalty` | `extra_planner_goal_penalty` |
|---|---|---|
| straight (ground, elevated) | 0 | −4 |
| half-diagonal (ground, elevated) | 0 | −4 |
| curved-a, curved-b | 0.5 | 0 |
| rail-ramp | 0.5 | 0 |

- `RenderLayers` grows to the game's full order, below `floor` and above `wires` (research §2). Every existing drawing is rechecked against a few of M3's screenshots.
- **Tests:** every rail blueprint in `Train Stuff` joins as the table says. The pieces' parity and directions match research §1.

### A2. Ground rails drawn

- The stone path, ties, backplates and metals, each on its own layer, with the game's variations and endings on open ends (from §3.1 items 3 and 4).
- Drawn the same in hand and as ghosts.
- **Checked** against game captures (`tools/game-capture`) of:
  - `MIN-RADIUS`: a 90° turn;
  - `Right Angle Junction`: every curve direction;
  - `1-1 x 6 Station`: half-diagonals;
  - `Off-Ramp`: half-diagonals in a lane change;
  - `Round-About 2`: a full circle;
  - `MinS`: a diagonal straight;
  - `Self Errecting`: long straights, for the variations.

### A3. Laying track

**In the palette:** Rail, in its group as in the game. Taking it puts the rail planner in hand.

**Before planning,** with rail in hand:
- one straight piece follows the cursor, on the 2-tile grid;
- a straight piece has 4 directions (0, 2, 4, 6: north–south, the two diagonals, east–west; research §0). R and Shift+R step through them;
- over a piece of track (any piece, joined or not), that piece shows an arrow on each end, the game's little yellow arrowhead (`indication_arrow`), and the piece in hand is not shown. The end nearer the cursor is lit; the other is dimmed.
- the piece under the cursor is the one whose selection box holds it. Track's box (the prototype's 3.4 by 1.6, its long side along the track) stands at the middle of the piece, turned to the track there, and is drawn turned: it is the box the right button removes by (the user, 2026-12-24).

**A click** (the user, 2026-12-24, from the game):
- on open ground lays one straight piece, as shown. It does not start planning;
- on an arrow starts planning from that end. The button is let go; planning stays on.

**A drag on open ground** (amendment, 2026-12-26, approved by the user; built (`DragRail`) and tested by the user; from `tools/rail-drag-session`, case `straight`, and the user: "this acts just like placing conveyors"):
- A drag that starts on open ground (not on an arrow, not while planning) lays the piece in hand again at every spot the cursor's piece lands on as it moves, as a building drag does: the same straight piece, at the direction it was turned to, on the 2-tile grid. No planning: nothing curves, and no planned track follows the cursor after the button is let go; the hand is one piece again.
- So the shape follows the hand's direction against the drag's (the game's log): dragged along its own direction, the pieces join end to end into straight track; dragged across it, they stand side by side; a diagonal piece dragged diagonally follows the cursor, a staircase of spots that joins into diagonal track while the hand is steady (the game: "a steady hand is required"). Unlike a belt drag, it isn't held to one row or column: it follows the cursor.
- Every spot the cursor passes is filled, however fast it moves: the path from the last spot to the cursor is walked in steps of at most one tile, and each new spot's piece is laid. A spot that already holds that piece, or where it can't go, is skipped quietly (as a building drag skips).
- The click and its drag are one step of undo, as every drag is. The first piece is the click's, as now.
- A drag while planning, or one that starts on an arrow, does nothing more than its click, as now (the path follows the cursor; m5-plan A3 above).
- The game's rail limit (22.5 tiles) is the planner's; a drag has none, as a belt drag has none.

**While planning:**
- the path from the start to the cursor is drawn as ghosts and redrawn as the cursor moves and as the view pans (W, A, S, D);
- where the path meets existing track piece for piece, it reuses that track, drawn as it is, not red;
- **joins** (the user, 2026-12-24): with the cursor over track, the path aims at the nearer end of the piece under it and arrives lined up with it, its last piece meeting that end exactly. An open end closes the gap; a joint in the middle of a run makes a switch onto it. The end it joins shows the lit arrow. When no path within reach lines up, the path ends near the cursor as usual;
- where it can't be built (a building in the way, or an overlap that `manual` placement refuses, §3.3), it is drawn red, as the game draws it;
- **a click** lays the path, as one step of undo, and planning carries on from its new end;
- **Esc or Q** stops planning (the user: planning ends only so);
- the right button still removes buildings, as it does in every tool.

**Length.** Without Shift, the path reaches as far as the game's hand does, `manual_length_limit` (22.5 tiles, about one full right-angle turn). With Shift held, it reaches as far as the view is panned: Shift+W, A, S, D pans while Shift lifts the limit (the user, 2026-12-24).

**Zoomed out.** Where the zoom no longer draws sprites, track is drawn as its centre line, as the game's map draws it, and planning goes on: the path, the arrows and the end mark are drawn at every zoom.

**Joins.** A path ending on an open end of existing track joins it. A path may cross existing track where the game allows crossings (§3.1 item 9).

**Already carried:** copy, paste on the 2-tile grid, flip, undo and delete already handle rails. A3 rechecks them with track laid by the planner.

- **Shift+R while planning** (found by the user, 2026-12-24; not yet built): in the game, Shift+R pressed while a plan shows (R alone does nothing there, the user found) turns the plan's end piece, and the planner works the path out again to end on that heading. The designer has the search for it (`RailPlanner.PlanTo`, an exact end), but the hand never asks for a heading. Which headings Shift+R steps through (16, 8, or only those the plan can reach) and whether a turn carries over to the next click are read in the session (`tools/m5-elevated -Case plan-rotate`); The first run (`game-reference\rails\elevated\plan-rotate-1`), each click from the last one's end: one press turned east (4) to 3, two to 2 (one 22.5° step anticlockwise each, reset per click), but three gave 11, and the plans looped round to reach the heading (one click laid 24 pieces). The turn lasts only while Shift is held: letting go snaps the end back, and a Shift+click places the whole plan as ghosts, support ghosts included (which answers D7's plan-ghost). The second run starts every count from an identical east-facing stub. The second run (`game-reference\rails\elevated\plan-rotate`), each from an east-facing stub 16 tiles short of its ring: 0 presses ended heading 4, 1 → 3, 2 → 2, 4 → 0, 8 → 12, all on the ring; 16 presses went round once (the user's count). **One press is one 22.5° step anticlockwise, 16 headings.** 3 presses (heading 1 expected) ended heading 0, 7 tiles south of the ring, as the first run's third click was off: the user saw the end step three times as expected, and says the odd paths come from targets this close (16 tiles), which no player plans in the game: the plan can't reach heading 1 that close and settles for a near end. Not a rule to copy. **For the designer** (approved by the user, 2026-12-24): while a plan shows, Shift+R turns the end one step anticlockwise and R one step clockwise (the game's R does nothing there; the designer goes further, as editing may). The turn lasts until the click or Esc, without holding Shift (in the game it lasts only while Shift is held, because a Shift+click makes ghosts; the designer has no ghosts). The plan is `RailPlanner.PlanTo` the cursor's end with that heading; where no plan reaches it, the end shows red and a click does nothing. The status bar shows the heading. Built with D8 step 4, on both layers.

### A4. The planner's choice of pieces

**What this means.** When you drag rail in the game, the game picks which straight, curved and half-diagonal pieces make the path from your start to the cursor, for example where a turn begins and whether it goes diagonal first. That choice is made inside the game's engine; no document describes it and no script in a normal save can run the planner.

The designer makes its own choice:
- it searches the exact join table from §3.1 for the cheapest chain from the start to a goal at the cursor;
- a chain's cost is its pieces' `rail_length` plus `extra_planner_penalty`, plus the last piece's `extra_planner_goal_penalty` (A1's table), which favours ending on a straight or half-diagonal;
- **the goal**, the end position and 16-way direction the search aims for at the cursor, is not documented. A first rule: the grid point nearest the cursor, with the direction from the start to the cursor rounded to the nearest of 16. The drag session confirms or corrects it (§10, item 6).

Any chain the designer lays builds in the game exactly as drawn, because the exported blueprint lists every piece. Matching the game's choice is about the planner *feeling* the same, not about the track being right.

**Reference shapes,** from the user's own track (principle 3):

| Blueprint | Shape | Pieces |
|---|---|---|
| `MIN-RADIUS (game)`, `MIN-RADIUS` | the tightest 90° turn | straight, A, B, B, A, straight |
| `MinS` | a 45° S-bend | A, B, diagonal straight, B, A |
| `Off-Ramp`, `On-Ramp` | a shallow lane change | A, half-diagonal, half-diagonal, A |

The search must find each of these from its two ends, as unit tests.

**Checked by the user's drags.** In the game and in the designer, the user lays the same ten cases. In each case one straight piece is already placed: the **start piece**. The user clicks the arrow on one of its ends, then clicks a marker, and the planner lays the track between them. The marker is at an offset from the start piece's centre, in tiles (x east, y south), on the centre of the straight piece the track should end on. The last column is what the track should come out as; the session shows what the game actually lays.

| Case | Start piece (already placed) | Click the arrow on its | Then click the marker at | The track should come out as |
|---|---|---|---|---|
| 1 | straight, running east–west | east end | (+14, −14) | a 90° turn left, ending heading north |
| 2 | the same | east end | (+14, +14) | a 90° turn right, ending heading south |
| 3 | the same | east end | (+20, −20) | a wider 90° turn left |
| 4 | the same | east end | (+16, −8) | a 45° turn left, ending diagonal |
| 5 | the same | east end | (+26, −10) | an S-bend 10 tiles across, ending heading east (`MinS`: A, B, diagonal straight, B, A) |
| 6 | the same | east end | (+22, −6) | a lane change 6 tiles across, ending heading east (`Off-Ramp`: A, half-diagonal, half-diagonal, A) |
| 7 | the same | east end | (+20, 0) | straight on |
| 8 | the same | east end | (−10, −6), behind the start | whatever the game does |
| 9 | straight, running diagonally south-west to north-east | north-east end | (+8, −20) | a turn from the diagonal to heading north |
| 10 | the same | north-east end | (+16, −16) | straight on along the diagonal |

**How the cases are recorded.** `tools/m5-drags` (run.ps1) starts the game on a sandbox scenario: everything researched, a character in power armour, infinity chests of rail stock at the spawn, and the ten cases in a row, 64 tiles apart, each with its start piece, a refined concrete marker (2 by 2) and a label. For each case the user clicks the arrow and then the marker, with a plain click (Shift only if the plain planner falls short; say which). Then one blueprint over all ten, with Tiles ticked so the markers come along, saved in the game's library.

The game's blueprint comes in through Library ▸ Import from Factorio (§3.2). The game moves coordinates on export, so each case is aligned on its start piece. The designer then replays the same drag, from the same start to the marker, and the two are compared piece for piece. Differences are tuned, or listed for the user to accept.

**The drag session's results (2026-12-24).** The user laid all ten cases in the game (`rail-case-test` in the library; Shift was needed for some, as the plain planner stops at 22.5 tiles). `DragSessionTests` compares them with the designer:
- **The pieces:** given the end the game reached, the designer's search chooses exactly the game's pieces in all ten cases, case 8's 17-piece loop included.
- **The goal (§10, item 6):** the game's end follows the cursor inside the marker: of the ends within reach of the cursor, the nearest wins. The designer now does the same, among paths costing at most 2.5 more than the cheapest (`RailPlanner.NearerSlack`); with the cursor in the ring on the side the game's end lay, all ten cases match piece for piece.
- **What the game lays:** cases 5 and 6 don't straighten out at the marker as the table guessed: the game ends on the half-diagonal (5: A, H, H, H, H, H; 6: S, S, A, H, H, H). The planner aims at a position, not a direction; the designer agrees.
- Cases 3 (A, B, D, D, B, H, H, 29.9 tiles), 5 (27.5) and 8 (71.3) are longer than the plain planner's 22.5 tiles: Shift.

### Stage A check

The user lays, with the planner:
- a 90° turn;
- both S-bends;
- a diagonal;
- a closed loop, compared with `Round About Juntion`.

They export it and paste it in the game, and it builds piece for piece as drawn (Claude decodes and compares both). The drag session above is the other half.

## 5. Stage B: trains

Draft 7 (2026-12-24): approved by the user as draft 6, then the session's answers folded in (B7, `train-test`). Measured facts are from the probe (§3.1, §3.3), the dump and the game's window shots in `game-reference\rails` (`window-1-locomotive.png`, `window-2-cargo-wagon.png`, `window-4-artillery-wagon.png`, `window-5-locomotive.png`).

### B1. What a train is in a blueprint (from the probe's exports)

- **Each vehicle** is an entity with `position` and `orientation` (0 to 1, clockwise from north; a train running east is 0.25), and no `direction`. Every exported vehicle has `enable_logistics_while_moving` (false in all exports): kept as read, never shown.
  - locomotive: `color` only when set (the default, the prototype's red, is not written); fuel as an insert plan in `items` (`in_inventory`, inventory 1, stack and count);
  - cargo wagon: `inventory` with `bar` and `filters` (index, name, quality, comparator), or `inventory: null` when it has neither (kept distinct from a missing `inventory`);
  - artillery wagon: `artillery_auto_targeting` (true in the exports, the prototype's default; `false` when turned off, from the session). Its shells: the session's wagon exported none, but it may have fired them all at the enemies first, so this is open; shells in `items` round-trip as read (B7, item 6);
  - fluid wagon: nothing of its own.
  - every vehicle may carry `color` and `copy_color_from_train_stop` (the API gives both to all rolling stock); the exports leave `copy_color_from_train_stop` out, which fits "written when it differs from the prototype's `default_copy_color_from_train_stop`" (true for the locomotive, false for wagons): confirmed by the session (B7, item 4): a locomotive with the toggle turned off writes `false`, a cargo wagon with it on writes `true`, and a wagon given a colour writes `color`.
- **`stock_connections`**, a top-level array: one record per vehicle, `{stock, front, back}` by entity number, `front`/`back` left out at a train's ends. **A lone vehicle has a record too** (`{stock: 14}` in train-diagonal, `{stock: 7}` in train-ramp). `front` is the neighbour the vehicle's `orientation` points at.
- **`schedules`**, a top-level array keyed on `locomotives`, as the hub's (M4 3b): `records` (station, wait conditions with `compare_type`), `group`, `interrupts` (name, conditions, targets, `inside_interrupt`).
- **Spacing:** vehicles stand 7 tiles apart along the track (`joint_distance` 4 plus `connection_distance` 3, for all four vehicles); a train of n vehicles is 7n − 1 tiles long by its selection boxes (7(n − 1) between the first and last vehicles plus one 6-tile box); it fits where its joints, 7n − 3 tiles apart end to end, have track under them (B4).
- **Turned and flipped** (the probe built the same blueprint turned and flipped): turning a quarter adds 0.25 to every `orientation`; a horizontal flip writes 1 − o, a vertical flip 0.5 − o (mod 1); positions turn and flip as any entity's. `stock_connections` is unchanged: each vehicle keeps its neighbours in the same `front`/`back` slots, as its orientation turns and mirrors with it (train-turned-east, train-flip-h, train-flip-v). A test holds the three exports to this; they are all east–west trains, so the flips of a diagonal train and of one on a curve are exported in the session (B7, item 12) before B5 is built.
- **What placing writes** (`PlacedDefaults`, as M4's): every vehicle `orientation` and `enable_logistics_while_moving: false`; a cargo wagon `inventory: null`; an artillery wagon `artillery_auto_targeting: true`; and a `{stock}` record in `stock_connections`.

### B2. How a vehicle stands on track

- Its two **joints** stand on the track's centre line, `joint_distance` (4) apart; the body is at their midpoint, its `orientation` the heading from the back joint to the front. On straight track this is the centre line itself; on a curve the body sits inside it.
- Checked against the probe's 16 snaps on curves (`RollingStockProbeTests`): the joints lie 0.05 to 0.16 tiles from the designer's centre line, the body 0.15 to 0.22. The rest is likely the designer's curve, a Bézier close to the game's. The session's trains placed by hand on curves agree: joints at most 0.144 off, bodies 0.209 (`InTheSessionEveryVehicleStandsOnTheTrack`). **Decision:** up to 0.25 tiles on curves is accepted for drawing and placing by hand (a vehicle read from a blueprint stands exactly where it was written). The session's trains on curves (B7, item 10) show whether it is visible; if it is, the curve is measured (a slow drive round a curve in a probe run) before C.
- Along straight track, a vehicle created by script keeps its exact position (15.25 stays 15.25) and only moves onto the line. Placed by hand, it stands where the cursor is along the track, moved onto the line and not put on any grid (the session: markers at 10.5, 30 and 50.3 gave 10.5, 29.94 and 50.31; B7, item 1).

### B3. Drawn

- **Body:** `pictures.rotated`, layers in order. Every rotated layer keeps `apply_projection` at its default, true, so the frame comes from the *projected* orientation: the heading (sin 2πo, −cos 2πo) seen through the game's 45° view (its y shortened), turned back into an orientation p. With N = `direction_count`, the frame is round(p × N) mod N; a layer with `back_equals_front` (the cargo, fluid and infinity cargo wagons, N = 128; the locomotive and the artillery wagon are N = 256 without it) covers half a turn: round((p mod 0.5) × 2N) mod N. The projection's exact factor is fitted to the probe's shots of trains on a diagonal and on curves (`loop-train.png`, `curves.png`; train-diagonal stands at o = 0.125) and held in a test. Frames run along `filenames` (`line_length` 4, `lines_per_file` 8). `sloped` pictures are for ramps (stage D).
- **Colour:** whichever layer has `apply_runtime_tint` is tinted by the vehicle's `color`, else the prototype's `color`. In the base game those are the locomotive's, the cargo wagon's and the (hidden) infinity cargo wagon's; the fluid and artillery wagons have none and show no colour.
- **Wheels:** `wheels` drawn at each joint, under the body. The joints are at the position ± `joint_distance`/2 along the orientation (exact, by B2); each wheel turns to the track's heading at its joint where there is track, else to the orientation.
- **Artillery wagon:** `cannon_base_pictures` and `cannon_barrel_pictures` over the body, parked along the wagon: their frame from the wagon's own orientation (projected as the body's), raised by `cannon_base_height` (1.672) and moved by `cannon_base_shift_when_vertical` / `_horizontal` by its heading; checked against `window-4` and `window-5`.
- **Shadows:** the `draw_as_shadow` layers, with the other shadows.
- **Selection box:** what the yellow hover box and the right button use, turned to `orientation` as rails' are (A3). The prototype's `selection_box` is off centre on the wagons (−2.703 to 3.297) and the API doesn't describe `vertical_selection_shift` (−0.5 locomotive, −0.797 wagons), so the box is taken from the game: the session's scenario reads `LuaEntity.selection_box` (and `secondary_selection_box`) of each vehicle at orientations 0, 0.125, 0.25 and 0.5 by script (B7, item 13), and tests hold the designer to those readings. Read (`game-reference\rails\train-session-results.txt`, `BOX`): every box is 2 by 6, turned to the orientation; its centre's offset from the position, in screen terms, is (0, 0) for the locomotive and (0, +0.297) for the wagons at 0 and 0.5, (0, −0.5) for all at 0.25, and (−0.25, −0.25) for the locomotive, (−0.398, −0.102) for the wagons at 0.125. No vehicle has a `secondary_selection_box`. Other orientations take the nearest reading's offset, x negated for 0.5 to 1; checked by hover when built.
- **Zoomed out,** where sprites aren't drawn: each vehicle's `minimap_representation` (the sprite the game's map draws trains with), turned to `orientation`, with joined vehicles linked in the chart's `vehicle_wagon_connection_color`; the collision box in `vehicle_inner_color` and `vehicle_outer_color` only if a vehicle has no representation (a mod's).
- Front lights and doors are not drawn (they show only when moving or at stops).

### B4. In the palette and in hand

- **In the palette:** locomotive, cargo wagon, fluid wagon, artillery wagon, in their group as in the game. The hidden infinity cargo wagon only round-trips.
- **In hand,** the vehicle snaps onto the ground track under the cursor: the nearest point of any centre line within 2 tiles; its joints 2 tiles either way along the track from there, following joined pieces through curves; drawn as B3.
- **Facing:** along the track, the way nearest the hand's facing; R (and Shift+R) turns it end for end. A locomotive's facing matters (it pulls forwards); a wagon's only for its picture.
- **R over a placed vehicle** (the session, B7, item 3): a lone vehicle turns end for end (`orientation` + 0.5, as the game did); a joined one is refused with the game's `cant-be-rotated`, "This cannot be rotated."; in hand, R turns it end for end before placing, as above; a vehicle never gets a `direction` (the placed-turn path, `PlacedTurn`, leaves rolling stock out).
- **Off track,** or where the track runs out before both joints: drawn red at the cursor, and a click is refused with the game's message `no-rail-for-train`, "__1__ must be built on rails" (the vehicle's name in `__1__`). A blueprint in hand pasting a vehicle off track shows `no-rail-for-ghost-train`, "Train ghosts must be built on rails", as the game words refusals for ghosts.
- **Surfaces:** every rolling stock has `surface_conditions` gravity ≥ 1, so M2's surface rule refuses it on a space platform, with the surface conditions' message.
- **Elevated track and ramps:** refused in B; stage D.
- **Overlaps:** a vehicle overlapping another vehicle is refused (their turned collision boxes); buildings beside the track don't block it. A gate's collision mask includes the `train` layer: a vehicle over a gate across track is refused, as in the session (B7, item 14).
- **A drag** places nothing more: one vehicle per click, as in the game.
- **Track under vehicles:** a blueprint is drawn as written, vehicles with or without track under them. Pasting a held blueprint places a vehicle only where track (pasted with it or already there) carries both its joints; the others are skipped and drawn red, as a paste skips what can't go. Removing a rail a vehicle stands on (the session, B7, item 8): the game's hover shows a red box, and holding the right button there removes the vehicle first; the rail goes only when nothing stands on it. The designer does the same: over a rail under a vehicle, the right button takes the vehicle. A blueprint holding a train with no track pasted on bare ground is refused with `no-rail-for-ghost-train`, as above (confirmed).

### B5. Joining a train

- When the vehicle in hand would stand within 0.5 tiles (along the track) of the spot where it joins a vehicle already there, it snaps to that spot, exactly 7 tiles from it along the track, facing as the hand does, and the ghost shows the join. The session (B7, item 2): placed 7 tiles away it joined; 8.03, 9, 10 and 11 tiles away it neither joined nor moved. So the game's snap is under 1 tile; 0.5 is the designer's until a finer check.
- A click then writes its own record and fills the joined ends in `stock_connections` (the new vehicle's `front` or `back`, as its facing puts the neighbour ahead or behind, and the neighbour's matching end), as one step of undo. A vehicle joining nothing gets a lone `{stock}` record.
- **Removing** a vehicle (right button, cut, the deconstruction planner) removes its record and the neighbours' references to it; a locomotive's number leaves `schedules`, as hubs' do; a schedule left with no locomotive is removed.
- **Bookkeeping, for round trips:** a blueprint left unedited keeps its records in their order. New records are appended. A blueprint with no `stock_connections` gets the array where the game writes it: after `schedules` if there is one, else right after `entities` (train-diagonal, train-ramp); among the others the game writes `entities`, `schedules`, `stock_connections`, `wires`, `tiles` (the session, B7, item 17). When the last vehicle goes, the array goes too, unless the blueprint was read with it empty. A vehicle joined without a record of its own (a blueprint written before the field, or edited by hand) gets one when it or a neighbour is edited.
- **Copy, cut and paste** (the user, 2026-12-24: the game's Ctrl+C over track never takes the locomotive and wagons on it; the designer takes them, an improvement kept on purpose) keep `stock_connections` among the vehicles copied, renumbered; a reference to a vehicle not copied is dropped, leaving that end open (a vehicle with no neighbours left keeps a lone `{stock}`). Schedules go with their locomotives, as `Schedules` already does for hubs.
- **Schedules as trains join and split.** A schedule's `locomotives` lists every locomotive of its train (train-straight lists both). From the session (B7, item 7): a locomotive joining a train with a schedule is added to its `locomotives` (7a: `[252, 356]`). A train split by removing a middle wagon: both halves keep the schedule, and the export lists it once with the locomotives of both halves (7c: `[198, 469]`, two trains), so an entry's `locomotives` may span several trains and the designer only removes the removed vehicle's number. Two trains with schedules joined: one schedule stays, now listing every locomotive of the joined train, and the other's entry goes. In 7b the one kept was the train's behind the new wagon (its `back` side); one case only, so the designer keeps the `back` side's until a train says otherwise.
- **Turning and flipping** a held blueprint changes `orientation` as B1 says; `Flipping.cs` gains rolling stock.
- **Fast replace:** the changelog says rolling stock can be fast-replaced by hand, with a fix for "different prototypes", but the session found it refused between kinds: a cargo wagon on a locomotive and a locomotive on a cargo wagon are both refused (B7, item 16). So the designer allows it only within one type (a locomotive on a locomotive of another prototype or quality, a wagon on a wagon of its own type), keeping position, orientation, connections, schedule and settings, and refuses it between types as an overlap. Within one type it is unchecked in game; the base game has one prototype per type, so it arises only through quality and mods.
- **Upgrade planner and super-forced build:** the game lets rolling stock be marked for upgrade and overbuilt by super-forced build (changelog). The base game gives rolling stock no `next_upgrade`, so `UpgradeRules` has no rule for it and the planner changes nothing; a mod's `next_upgrade` on rolling stock is followed as for any building, replacing in place as fast replace does. Ctrl+Shift+click over vehicles replaces one vehicle of the same type as fast replace does, and is refused over another type, as in the session.

### B6. Windows (from the game's shots)

The game's window layout in MonolithTheme, as M4's windows: the title, the vehicle's picture in a preview, a status line shown still as its shot shows it ("Normal" with a green dot; the artillery wagon "No ammo" with a red dot when it holds no shells), then its settings. Live parts (Drive remotely, Automatic/Manual) keep their place, shown still, as M4 settled.

- **Locomotive** (`window-1-locomotive.png`):
  - header: the train's group name with its pencil (still in B: groups are stage E); then, left to right as in the shot, the eyedropper (pick a colour from another vehicle or stop: in B, still), the colour swatch, which opens the lamp's colour flyout (M4) and writes `color`, and the "copy colour from train stop" toggle, writing `copy_color_from_train_stop` when it differs from the prototype's default (B1; checked in the session, B7, item 4);
  - tabs **Schedule** and **Fuel**. Schedule, read-only until stage E: "Train is in a group" (a bare label, its ⓘ as in the shot) when the schedule has a `group`, whose name stands in the header with the pencil; each station in order with its wait conditions in words and the and/or between them (`Full cargo inventory`, `10 s passed`, `Empty cargo inventory`, `5 s of inactivity`, `Circuit: A > 0`, as the shot words them), then Interrupts by name. A train with no `group` (`window-locomotive-no-group.png`, B7, item 15): the header reads "[No group assigned]" with the pencil, there is no "Train is in a group" label, and stations the map doesn't have are written in red; the status reads "No fuel" (red dot) when it has none, as the designer's locomotives have unless fuel is set. Fuel: the locomotive's 3 fuel slots, set as M4 sets a building's insert plan (an item picker of fuels and a count), written to `items`.
- **Cargo wagon** (`window-2-cargo-wagon.png`): its slots (40 at normal quality; since the prototype sets `quality_affects_inventory_size`, at higher quality times the quality's `cargo_wagon_inventory_size_multiplier`: 50, 60, 70 and 100 for uncommon to legendary); a slot's filter set from the item picker (a click on an empty slot) and cleared with the right button, written to `inventory.filters` as `{index, name, quality, comparator: "="}` (quality "normal" unless the picker's quality is set), as train-straight writes them; the red-X bar as the chests' limit (M4), written to `inventory.bar`. With no filter and no bar left, `inventory` goes back to `null`. Wagons' `color` round-trips and is drawn on the cargo wagon, but is not set in B (the shot shows no swatch).
- **Fluid wagon:** its window didn't open by script. In B, the preview and "Holds 50,000 fluid" at normal quality: the prototype's `capacity` times the quality's `fluid_wagon_capacity_multiplier` (which defaults to its `default_multiplier`, 1 + 0.3 × level) where the prototype sets `quality_affects_capacity`. The quality mod sets it on the base fluid wagon, so on this install 50,000, 65,000, 80,000, 95,000 and 125,000 from normal to legendary; without it, 50,000 at every quality. Both are read from the game data. But the game opens no window for a fluid wagon (the session, B7, item 5), so the designer opens none either: a click on one with an empty hand does nothing; its capacity shows in its tooltip.
- **Artillery wagon** (`window-4-artillery-wagon.png`): "Auto targeting", writing `artillery_auto_targeting` (the game's exports write it even when true; one with it off is exported in the session, B7, item 6), written `false` when turned off (the session, B7, item 6). Its ammo slot shows the shells in `items` if a blueprint has them, and is not settable in B: whether the game blueprints an artillery wagon's shells is open (the session's wagon may have fired its shells before the export; to check by script in the next game run). The status reads "No ammo" when it holds none.
- **Copy and paste of settings** (M4 6a's `SettingsPaste`): between cargo wagons, filters and bar; colour between locomotives. Schedules pasted from locomotive to locomotive wait for stage E. From the session (B7, item 9): cargo wagon to cargo wagon pastes the filters and the bar; locomotive to locomotive the colour; a train stop to a locomotive pastes the stop's colour and turns `copy_color_from_train_stop` off (written `false`).

### B7. The session, in a prepared scenario (`tools/m5-trains`)

A scenario sets everything up, as the drag session's did: research, a kitted character, infinity chests of rolling stock, fuel and shells, and labelled cases on lab tiles. The user does each case and saves one blueprint; the designer imports it. It answers:
1. where a vehicle placed by hand stands along straight and curved track (does it snap along the track, and to what);
2. how near an existing vehicle a new one snaps to join it;
3. what R does to a vehicle in hand, over a placed lone vehicle, and over a joined one;
4. `copy_color_from_train_stop`: its name and when it is written (one locomotive with it turned off by the user; one cargo wagon with it turned on and one given a colour, both set by script, since a wagon's window has neither; the script leaves them standing in the export area, so the user's one blueprint captures them);
5. the fluid wagon's window (a screenshot);
6. an artillery wagon with Auto targeting off, and one holding shells, exported;
7. schedules as trains change, each exported: a locomotive added to a train with a schedule; two trains with schedules joined; a scheduled train split by removing a middle wagon;
8. removing a rail a vehicle stands on (the game's message), and a blueprint holding a train pasted where there is no track;
9. Shift+right and Shift+left between two cargo wagons, two locomotives, and a train stop and a locomotive: what is pasted;
10. trains placed on curves, to compare their positions with the designer's (B2's decision);
11. a train placed on each of `1-1 Station` to `1-4 Station`, as the stage B check below, to compare with the designer's;
12. a diagonal train and a train on a curve, each flipped both ways and exported (by script, as the probe flipped its trains);
13. by script: each vehicle's `selection_box` and `secondary_selection_box` at orientations 0, 0.125, 0.25 and 0.5;
14. a vehicle placed over a gate across track;
15. a locomotive with a schedule but no group (a screenshot of its window);
16. a cargo wagon with filters dropped on a placed locomotive with a schedule, and a locomotive on a cargo wagon: what each keeps, and whether it takes the old vehicle's facing or the hand's;
17. one blueprint holding a train, a wired pair of poles and some tiles: where `stock_connections` stands among `wires` and `tiles`.

Items 12 and 13, and item 4's wagons, are done by script when the scenario starts (written to `script-output`, or set up for the user to export); the rest are the user's, labelled on the map as the drag session's cases were.

**Done 2026-12-24** (`tools/m5-trains`; the user's blueprint `train-test` in the library; the script's results in `game-reference\rails\train-session-results.txt`). The answers are folded into B1 to B6 above; in short:
- 1: placed by hand, a vehicle stands where the cursor is along the track, on no grid. 10: on curves the joints lie within 0.144 of the designer's centre line, the body within 0.209.
- 2: 7 tiles joins; 8 and more neither joins nor moves (snap under 1 tile; 0.5 used).
- 3: R in hand turns end for end; over a lone placed vehicle the same; over a joined one "This cannot be rotated."
- 4: `copy_color_from_train_stop` written when it differs from the prototype's default.
- 5: the fluid wagon has no window. 15: `window-locomotive-no-group.png`.
- 6: auto targeting off writes `false`; whether shells are blueprinted is open (the wagon may have fired them).
- 7: a locomotive joining is added; a split leaves one entry spanning both halves; a join keeps one schedule.
- 8: the right button over a rail under a vehicle takes the vehicle first; a train pasted with no track: "Train ghosts must be built on rails".
- 9: filters and bar; colour; the stop's colour, turning copy colour off.
- 12: the flips of a diagonal and a curved train follow B1 (0.125 gives 0.875 and 0.375; 0.3487 gives 0.6513 and 0.1513), connections kept.
- 13: the boxes, in B3.
- 11: the stations were read by the user's convention, 1-N meaning one locomotive and N wagons, as this spec means them; each station got one vehicle fewer (likely the scenario's labels misread against the stations) than its full train (1-1 a locomotive, up to 1-4 four vehicles). All were placed without refusal and all stand on the track; the full trains are left to the stage B check (each placed in the designer, then pasted in the game).
- 14: a vehicle over a gate is refused.
- 16: fast replace between a locomotive and a cargo wagon is refused both ways.
- 17: the game writes `entities`, `schedules`, `stock_connections`, `wires`, `tiles`.
- Setup lessons for the next scenario: the scenario must clear enemies (the artillery wagon with shells drew an attack), and the 8b blueprint never reached its chest (the user made their own).

### Stage B check

- **`1-1 Station`, `1-2 Station`, `1-3 Station`, `1-4 Station`:** the user places a 1-N train by hand on each (B7, item 11), from one end of the track (the stop snap comes in C). It fits the track as in the game (B1): n vehicles take 7n − 1 tiles by their selection boxes, which gives 13, 20, 27 and 34 against tracks of 14, 20, 28 and 34; the check is that each joint has track under it.
- **`RailCartLoader`, `RailCartUnloader`:** they hold no rails, so the user lays a straight track beside them first. The wagons then line up with the inserters.
- **`1-1 Tank Station Loader`, `Unloader`:** the fluid wagon lines up with the pumps (`pump_*_rail_targets`).
- **The game:** exported and pasted, each train stands where it was drawn.

## 6. Stage C: signals and stops

Draft 5 (2026-12-24): draft 1 with four reviews' points folded in (13, 14, 6 and 8); **approved by the user (2026-12-24)**. The facts come from:
- the dump: `ground_picture_set`, the train stop's pictures and the gate's rail pictures;
- the game's own lua: `data/base/graphics/entity/rail-signal/rail-signal-ground.lua`, whose comments name the 192 picture slots;
- the API's prototype and runtime docs (`doc-html`), for defaults the dump leaves out;
- the probe (§3.3; `STOP` and `OVL` in `results.txt`, and the shots `signals-close.png`, `stop-close.png`, `block-view.png`, `ghosts.png` and `gates.png`);
- every signal and stop in the user's library;
- the B session's `train-test` blueprint, for the locomotive snap.

What none of them settles goes to a session (C8) before the part that needs it is built.

### C1. What signals and stops are in a blueprint (from the library)

- **Signals** (`rail-signal`, `rail-chain-signal`) have:
  - `position` and a 16-way `direction`, left out when 0;
  - `rail_layer: "elevated"` only on elevated track. Ground signals leave it out: all 95 ground signals in the library do, and all 13 elevated ones (in `Raised Round-about`) write it;
  - the circuit fields M4 4a already edits.
- **Every ground signal with track stands on a signal spot.** The 90 ground signals in blueprints with track all stand exactly on an `in_signal` or `out_signal` spot of an end of a piece in the same blueprint (`RailTable`), matching position and direction: 29 on straight rail, 53 on curved-a, 5 on a spot a straight and a curved-a share, 3 on half-diagonal. None stands on an alternative spot.
  - Alternative spots exist only at ends whose direction is odd: both ends of a half-diagonal, a curved-a's back and a curved-b's front. When the game uses them is to confirm (C8, item 2).
  - The other 5 are in blueprints with no track (`01 Every 4a type`, `Safe Crossing`, `Upgrade demo`). A blueprint is drawn as written, so they stay where they are, drawn without their plate on the rail (C2).
- **Train stops:**
  - `position` on odd coordinates (x mod 2 = 1, y mod 2 = 1);
  - `direction` 0, 4, 8 or 12, left out when 0;
  - `station`, `color`, `manual_trains_limit` and the rest, as M4 4a.
- **Every stop beside track in the library stands 2 tiles to the right of its direction of travel**, beside straight track along the grid. In `Train Stuff`: facing east (4) at the rail's y + 2 (12 stops), facing west (12) at y − 2 (3), facing north (0) at x + 2 (3), facing south (8) at x − 2 (2); the rest of the library (`Science Lab`, `train-test`) keeps the same rule. The probe agrees:
  - for an east–west rail at (141, 221), `can_place_entity` accepted dy −3, −2, +1 and +2, dx −1 and 0, with directions 12/14 and 4/6; the engine snaps position to the odd grid and direction to 4 ways, so the answers reduce to two spots: y 223 facing east and y 219 facing west;
  - none fits beside diagonal, half-diagonal or elevated track.
- **A stop with no track** (`01 Every 4a type` has one at (40, 0), on even coordinates, in a game export) is drawn as written, as signals with no track are, without its rail overlay. Where such a stop lands when pasted (the game moves a held blueprint on the 2-tile grid when it holds 2-grid entities, so an even stop can never reach an odd, beside-track spot unless the game offsets it) is learned in the session (C8, item 6), and the paste follows it.
- **What placing writes.** The game gives every stop it builds a name of its own, picked from its backer list (four of `train-test`'s stops, as the game named them, are "Smarty", "einboeserZwilling", "Will forney", "Northern Performance"; the fifth, "Case 9 green", was named in the session). The designer doesn't pick one. But every one of the library's 27 stops writes `station`, 14 of them as `""`, so no export shows a stop without the field. Until the session says which the game takes and what it builds from each (C8, item 14), a stop placed in the designer writes no `station`; its window shows the name empty. A signal placed writes only `position` and `direction`. Both are confirmed by an export in the session (C8, item 14), and `PlacedDefaults` gains whatever it shows the game writes.

### C2. Signals drawn

From `ground_picture_set`. `elevated_picture_set` is stage D: until then, a signal with `rail_layer: "elevated"` (the 13 in `Raised Round-about`) keeps today's drawing, and C2's code leaves it alone.

- **Structure** (the post and its lamps), on `structure_render_layer` (floor-mechanics). Its frame comes from two things:
  - the **direction**: the slot's entry in `structure_align_to_animation_index`. In the base game that is the signal's direction for all 12 slots of a direction;
  - the **colour**: `signal_color_to_structure_frame_index`. The rail signal has green 0, yellow 1, red 2. The chain signal has none 0, red 0, yellow 1, green 2, blue 3.
  - The structure's second layer (`rail-signal-lights`, additive, `draw_as_light`) takes the same frame, drawn as the designer draws other `draw_as_light` layers. The picture set's `lights` (one per colour, with a shift) is emitted light, not a sprite, and is not drawn, as the designer draws no other building's light.
- **The colour shown.** No trains run in the designer (§11), so a placed signal shows what the game shows on empty track. That is not always green: `signals-close.png` shows rail signals green on a plain straight, but `block-view.png` (the curve run and junction, empty) shows some red or orange beside green ones, so the colour depends on the layout (a block with no exit, a lone signal, signals facing each other; the chain signal by the signals beyond it). The rule is fitted first to `block-view.png` and `curves.png` (C11, step 2), then confirmed and corrected by the session (C11, step 4) (C8, item 1, with those layouts for both kinds; §10, item 7), with what a ghost shows. Until the rule is fitted, both kinds show green.
- **The plate on the rail** (`rail_piece`), on the render layer `rail-chain-signal-metal`. Its frame is `align_to_frame_index[slot]`, where slot = direction × 12 + turn × 4 + parity. The game's lua names them:
  - **turn** is "Left turn", "Straight/Multi" or "Right turn": the rail at the signal's end goes left, straight, or right (or several ways at once, "Multi");
  - **parity** is X0Y0, X1Y0, X0Y1 or X1Y1. Whose x and y (the signal's tile, or the end's position) and which rail counts as "turn" (the piece the spot belongs to, or the one beyond the end) are fitted to the probe's shots first: `signals-close.png`, `curves.png`, `diagonal.png` and `long-straight.png` together show signals of many directions, turns and parities. A test then holds the rule to them. Whatever the shots leave open goes to the session (C8, item 1).
  - **Fitted (2026-12-24, `tools/m5-plates`):** an unattended run placed one rail signal at a time on every spot of the 72 cells and shot each with and without it; each signal's frame was matched on the difference among the frames its direction's row allows (each candidate drawn over the shot without the signal, compared with the shot with it). The "plate" is the cable bundle from the signal to the rail. The rule, which matches 371 of the 388 confident readings (the misses are alternative spots, nearly all ones the game refuses): **parity** from the signal's own tile, floor(x) mod 2 and floor(y) mod 2 (X1 is an odd tile column, Y1 an odd row); **turn** Straight, except at an odd-direction end of a curve, where it is Left or Right as the curve bends for a train travelling from that end into the piece (the neighbouring piece doesn't matter: left, straight and right extensions gave the same frames). For even directions the three turn columns are equal in both signals' tables, so only parity counts there (144 of 144). The spot's piece is the one whose end's in, out or alternative spot is the signal's position and direction.
  - With `hide_if_not_connected_to_rails` (true by default), a signal with no rail at its spot draws no plate, as in `Safe Crossing`.
- **Circuit connector:** `ground_picture_set.circuit_connector` has 16 entries, one per direction: the connector's sprites and its red and green wire points. A signal draws `circuit_connector[direction]`, and its wires end at those points (M2's wires and M4's red and green by hand). The app reads only a prototype's top-level `circuit_connector` today, so signals have none; `Safe Crossing` (in the check) and `01 Every 4a type` have wired signals.
- **Selection box:** the prototype's, moved by `selection_box_shift[slot]`. The shifts are not zero: the rail signal's direction 1 is (−0.12, 0), direction 2 (0.2, 0.2), direction 4 (0, 0.25), and the chain signal has its own. The lua notes it is game state, so hover and the right button use it. A test holds a few slots of each kind.
- **Zoomed out,** where sprites aren't drawn, a signal is drawn as other small buildings are.

### C3. Signals in hand

- **Snap.** The hand takes the signal spot nearest the cursor among every ground piece's ends: in, out, and the alternatives once C8, item 2 says when they count. The signal faces as the spot says, and takes `rail_layer` from the piece (ground in C). How near the cursor must be is learned in the session (C8, item 3). Until then the designer uses 2 tiles, the vehicles' reach (B4). The cursor alone picks the spot, and so the side; the hand's facing and R play no part until the session says otherwise (C8, item 5).
- **Refusals,** with the game's messages:
  - no spot within reach: `rail-signals-must-be-built-next-to-rail`, "Rail signals must be built next to rails";
  - a spot too near another signal: `too-close-to-existing-rail-signal`, "Too close to existing rail signal";
  - a spot the game won't take: `invalid-rail-signal-position`, "Invalid rail signal position".

  Which spots give the last two (how near is too near; which spots are invalid, such as one inside a crossing, where the probe's `OVL` found a signal allowed) is learned by script in the session (C8, item 4): `can_place_entity` at every spot of a test layout, with and without a signal beside it.
- **Surfaces:** signals have `surface_conditions` gravity ≥ 1, refused on a platform by M2's rule.
- **Overlaps:** the signal's collision box (0.4 by 0.4) against other buildings by collision mask, as any building's: its mask (floor, item, rail, water_tile) shares `item` with chests and the like, refused with `entity-in-the-way`, "__1__ is in the way". **Rails never block a signal:** their masks share floor, item and rail with it, and a spot at a crossing lies inside the other piece's box (the N–S piece at (9, 9) has its in spot at (7.5, 8.5), inside the E–W piece at (7, 9)), yet the probe's `OVL` allows a signal there by hand and as a ghost. So the mask test skips rails for signals, beside the gate's exception in `CheckPlacement`, and the spot, too-close and invalid rules stand in for it.
- **R and drag** in the game are learned in the session (C8, item 5): whether R moves the hand to the other side's spot, and whether a drag places one signal per spot passed.
- **Fast replace:** the rail signal and the chain signal share `fast_replaceable_group` `rail-signal`, so one dropped on the other replaces it, keeping its position and direction. The two kinds' circuit fields differ (the chain signal has a blue output signal), so what the replacement keeps is learned in the session (C8, item 15) and the designer keeps exactly that; until then it keeps the fields both kinds have and drops the rest.
- **Paste:** a held blueprint's signals paste as written. A signal pasted where no track (already there or pasted with it, as B4 says for vehicles) gives it a spot is refused as the game refuses a ghost; the session confirms the message (C8, item 6). The too-close and invalid rules apply to pasted signals as the game applies them to ghosts (C8, item 4, with `blueprint_ghost`); a signal pasted onto the same signal already there, the same way round, is left be. Whether it takes the blueprint's settings waits on the session (C8, item 15): `SettingsPaste` has no signal row today (m4-design-step6 §2.2), so nothing pastes between signals.
- **Track under signals and stops.** Stage B settled a rail with a vehicle on it (B4); a rail with a signal on its spot, or a stop beside it, is not settled. The session (C8, item 16) answers what the game does when such a rail is removed (right button, cut, the deconstruction planner, super-forced build), and whether new track may be laid through a signal, since the signal's default collision mask includes the `rail` layer and the planner's overlap check skips signals today (`MainWindow.Rails.cs`). Until then, the rail goes and the signal or stop stays where it was, drawn without its plate or overlay, as a blueprint with no track draws them.

- **Built (2026-12-24, `SignalPlacement`, `MainWindow.Signals.cs`), with the session's answers.** The hand takes the tile under the cursor and no other: a signal there takes the spot's facing (the first spot the rules allow), and R does nothing. The rules, fitted to the session's readings and held to every one of them by `SignalPlacementTests`:
  - **invalid alone:** another piece not meeting at the spot's joint passes within 1 tile of the joint (a switch's pieces, a crossing's run), but not exactly through it (a crossing at the joint); or the signal would stand within 0.8 tiles of any track's centre line (alternative spots of half-diagonal ends and curved-a backs, spots in a crossing). All 152 `ALONE` readings and the 24 `ALT` ones;
  - **too close:** facing the same way, under 1.9 tiles apart or at the same joint; facing about the other way (7 to 9 sixteenths round), at the same joint unless they are its in and out spots (directly across the track), or within 4.3 tiles with their joints one or two pieces apart along the same track; two on one tile, whichever way. 1,929 of the 1,930 `CLOSE` pairs whose spots are valid alone: the one left the game answers differently each way round (a curve's signal at (565.5, 19.5) against the straight's at (562.5, 22.5)), and the designer refuses it. A signal the script stood on a spot the game refuses guards nothing, and is left out;
  - a drag places one on every free spot along its line; a signal on the very spot of another is a fast replace (or nothing). Placing writes `position` and `direction` only.

  Rail no longer passes through a signal: the planner reports "Rail signal is in the way", and Ctrl+Shift lays it, removing the signal (C8 item 16). Removing track leaves its signals and stops. Fast replace and settings paste between and within the two kinds keep what they share and the wires; `SettingsPaste.FitSignalKind` adds or drops the blue output.

### C4. Train stops drawn

Today the body (`animations`) and the top (`top_animations`) are drawn. Stage C adds:

- **The rail overlay** (`rail_overlay_animations`, by direction): the platform drawn across the rail. It has no `apply_runtime_tint` and `tint_as_overlay` false, so any tint in `stop-close.png` is the art's own. Its place among the render layers (above the rails, below vehicles, it seems) is set against that shot.
- **The colour:**
  - the only layer with `apply_runtime_tint` is the top's mask (`top_animations`, its second layer, `train-stop-top-mask`), which also has `tint_as_overlay`. It is drawn as an overlay tint, as the locomotive's mask is (`RollingStock`, `Overlay`), in the stop's `color`, else the prototype's (0.95, 0, 0). Today `SpriteCache` multiplies it by the player's colour, which is wrong;
  - `light1` and `light2` each have a `picture` and a `red_picture` (`draw_as_glow`); a stop with no train and no signal draws `picture`, checked against `stop-close.png`;
  - their `light` is emitted light, not drawn, as for signals.
- **The name:** the game shows a stop's name over it on the map and in alt mode. Whether alt mode shows it in the world, and how, is confirmed in the session (C8, item 7) before M4's alt mode gains it.
- **Build grid:** stops are placed and pasted on the 2-tile grid. The API says `build_grid_size` is "internally forced to be 2" for a train stop (and for a rail support and a cargo bay), which is why the dump leaves it out; `PrototypeInfo` reads a missing `build_grid_size` as 1, so `BuildGrid` is 1 today and `PasteGrid` 1 for the stop and the cargo bay (a rail support gets `PasteGrid` 2 only because its type name holds "rail", and its hand grid is still 1). The fix forces `BuildGrid` to 2 for the train stop and the cargo bay, whatever the dump says, so the hand (which snaps by `BuildGrid`) and the paste both follow; the cargo bay is fixed with it (458 of the library's 459 stand on even coordinates, as a 4-tile building on the 2-tile grid does). Not the rail support (built: the library's 58 supports stand on mixed parities, so a 3-tile footprint on grid 2 would put them on half tiles): it already pastes on 2, and in hand it snaps to support spots, stage D.
- **The hand's footprint:** the hand centres a building on its collision box, which for a stop is 1 by 1, so with grid 2 it would give x = 2k + 0.5. The game puts stops on odd integers. So for a train stop the footprint comes from its `tile_width` and `tile_height` (2 by 2), which with grid 2 gives odd integers. A test holds the hand to the library's stops. **Corrected 2026-12-30:** this was limited to the train stop, on the belief that the others that set them already landed right. They didn't: the offshore pump stood between two tiles, and the railgun turret and the landing pad's unloading bay were off too. Every building's position now follows `tile_width` and `tile_height`, as the API says, else its collision box rounded up, and never shifts by an off-centre box (`Placement.Snap`).

### C5. Train stops in hand

- **Snap.** Beside straight ground track along the grid, the stop takes the nearest stop spot: on the odd grid, 2 tiles to the right of a direction of travel, facing that way. Each straight piece gives two spots, one on each side, facing opposite ways.
  - The direction follows the side (C1). R in hand turns the stop, which moves it across to the other side of the track: to confirm in the session (C8, item 8).
  - How near the cursor must be is learned there too. Until then, 2 tiles, and the cursor alone picks the spot (and so the side); R plays no part until the session says otherwise.
- **Refusals,** with the game's messages:
  - no straight track beside: `entity-must-be-built-next-to-rail`, "__1__ must be built next to rails";
  - a spot the game won't take: `invalid-train-stop-position`, "Invalid train stop position";
  - track that branches at the spot: `cant-build-train-stop-in-intersection`, "Cannot build train stop in intersection".

  Which layouts give the last two is learned by script in the session (C8, item 9): `can_place_entity` beside a switch, a crossing and the end of a track.
- **Surfaces:** gravity ≥ 1, as signals.
- **Overlaps:** the stop's collision box (1 by 1) against buildings, as any building's.
- **Paste:** a held blueprint's stops paste as written. A stop pasted with no straight track (already there or pasted with it) beside its spot, or beside a switch, is refused as the game refuses its ghost; the session gives the messages (C8, item 6).

- **Built (2026-12-24, `MainWindow.Signals.cs`):** the stop goes at the cursor's point on the 2-tile grid, facing the way that puts straight ground track 2 tiles to its left (both ways open: the hand's facing first); none beside: "Train stop must be built next to rails". A rail in its box refuses it as any building in the way (the intersection case). R does nothing; placing writes no `station`.
- **Corrected (2026-12-24, step 5, against the session's `STOPFIT` readings; `SignalPlacementTests.StopsBesideTheRunAreAsTheGameSays`):** the intersection refusal is on both sides of the track, not only the side the branch leaves (item 9's note was read off the marks, where the south side hides for another reason): a stop is refused, "Cannot build train stop in intersection", when another piece runs alongside the piece it serves (`Rails.RunsAlongside`: within 0.9 tiles of its middle, heading within 30 degrees; a crossing doesn't count). A rail's body against any building follows its centre line, within half its collision box's width (`Rails.CollisionHits`; 0.05 short, as the Bézier is close to the game's curve, not exact), instead of the upright box round it: a stop just past the branch's curve now goes, as in the game.

### C6. Gates across track drawn

Placement is done (stage B: `GateCrosses`, tested by the user). Stage C draws what the game draws for a gate across straight track, in place of its plain pictures:
- a gate across east–west track (a vertical gate) draws `vertical_rail_base` under the rail and `vertical_rail_animation_left` or `_right` over it;
- a gate across north–south track draws the horizontal ones.

The base goes under the rails and the animation over them; their exact render layers are set against the session's close-up. Each gate takes frame 0, closed, as gates are drawn today. Which tile takes `_left` and which `_right` (likely the gate tile on each side of the track's centre line, since straight track is 2 tiles wide) is settled by the session's close-up (C8, item 10): `gates.png` is too far out to tell. So the gates' rail pictures are built after the session. `Safe Crossing` gets track laid under its gates for the check.

- **Built (2026-12-24, `GateArt.OnRail`, `RailBase`), against `gates-ew.png` and `gates-ns.png`:** the tile on the track's west or north half takes `_left` and draws the base once, centred on the track; the other `_right`. The base lies under the rails; an upright gate's pieces stand over them, a lying gate's lie under them. A gate in hand still draws its plain picture over track.

### C7. A locomotive near a stop

- **Snap.** A locomotive in hand within `max_snap_to_train_stop_distance` of a stop's spot snaps to it. The distance is 3 by the API's default; the dump leaves it out, so 3 is used, read from the dump if a mod sets it. The spot is the stop's position less 2 tiles to the right and 3 tiles back along its direction, facing the stop's way, so the locomotive's front edge is level with the stop.
  - All four snapped locomotives in the B session's `train-test` stand so. For example, the stop at (47, 303) facing east has its locomotive at (44, 301), orientation 0.25.
  - Whether "within 3" is measured from that spot or from the stop is confirmed in the session (C8, item 11).
- **Copy colour.** The game's tooltip (`use-train-stop-color-tooltip`): "The train will copy its color from the destination train stop, updated each time the train leaves a station." So the colour comes from the next destination, not the stop a train stands at, and only once a train runs. The designer draws a locomotive in its own `color` (else the prototype's), copy colour or not, and writes nothing for it. Whether placing a locomotive at a stop writes `color` all the same is confirmed in the session (C8, item 12); if it does, placing writes it as the game does.
- **Which snap wins.** When a locomotive in hand could both snap to a stop and join a vehicle (B5), the join wins, since a train is built from its end; a locomotive facing against the stop does not snap to it. Both are interim, confirmed in the session (C8, item 11).

- **Built (2026-12-24, `StopSnap`):** with no join near, a locomotive in hand facing within a quarter turn of a stop's way snaps to its spot when the cursor's point on the track is under 3 tiles from it. Checked in the app: snapped from 1.6 tiles behind, stayed from 3.1.

### C8. The session, in a prepared scenario (`tools/m5-signals`)

As the B session: research done, a kitted character, no fog of war, no enemies (the enemy force destroyed and enemy bases turned off), infinity chests of signals, stops, rail, gates and locomotives, and labelled cases on lab tiles. Items marked "script" run when the scenario starts and are written to `script-output`; the rest are the user's, saved in one blueprint. It answers:

1. what a signal shows when placed on empty track, as a ghost and pasted from a blueprint, for both kinds, on a plain straight, a block with no exit, a lone signal and signals facing each other (screenshots); and the plate's frame for the turn and parity cases the probe's shots left open (script: signals created on each case, then screenshotted);
2. when the game puts a signal on an alternative spot (by hand at an odd-direction end, and by script with `can_place_entity` at the alternative spots);
3. how near the cursor a signal and a stop snap (the user moves away from the track until the hand goes red);
4. script: `can_place_entity` for a signal at every spot of a test layout (straight, curve, switch, crossing), alone and with a signal on a spot nearby, with both `build_check_type`s: which spots are too close, which invalid;
5. R with a signal in hand, and a drag along the track;
6. a blueprint with a signal and a stop and no track pasted on bare ground, and one with a stop pasted beside a switch: the messages; and `01 Every 4a type` (a stop at even coordinates, no rails) pasted beside track: where its stop lands;
7. a stop's name in alt mode (a screenshot);
8. R with a stop in hand;
9. script: `can_place_entity` for a stop beside a switch, a crossing and a track's end;
10. gates across track in both directions, close up (a screenshot), for `_left` and `_right`;
11. a locomotive moved slowly towards a stop's spot: from where it snaps; facing against the stop; and where it could also join a vehicle already there: which wins; then a close-up of the locomotive standing at the stop (a screenshot), for the overlay's layer against vehicles (C4);
12. a locomotive with copy colour on, placed at a coloured stop: its exported `color`;
13. block colours (C9): with a signal in hand, and again with a stop in hand, over the case layout (with a crossing, a junction and a stop), a screenshot, which ending frame goes where, and by script the rails grouped into blocks with `LuaEntity.is_rail_in_same_rail_block_as` (the API gives no block id) and into segments with `get_rail_segment_rails`, to learn whether colours go by block or by segment and how they are dealt;
14. a stop and a signal placed by hand, exported: what placing writes; and a blueprint holding one stop with no `station` and one with `station: ""`, pasted, built and exported: what the game makes of each (C1);
15. a wired rail signal fast-replaced by a chain signal and back, and Shift+right/left between the two kinds, between two rail signals and between two chain signals, exported: what each keeps and what pastes (C3, C10);
16. the right button, the deconstruction planner and super-forced build over a rail with a signal on its spot and over one beside a stop, and new track laid through a signal: what goes, and the messages (C3).

The script parts of items 1, 2, 4, 9 and 13 run when the scenario starts; the rest are the user's.

**Run 2026-12-24** (`tools/m5-signals`; the user's blueprint `the-whole-blueprint` in the library, the user's notes, and the script's results and 82 screenshots in `game-reference\signals`, with the user's `block-colours-signal-in-hand.png` and `stop-in-hand.png`). The answers below override the interim rules above where they differ; they are folded into C1 to C9 when each part is built.
- **1, colour:** on empty track every signal is open, in all four layouts and in all 72 crowded cells: rail signals `signal_state` open, chain signals `chain_signal_state` all_open. So both kinds are drawn green (chain signal frame 2); the reds in the probe's `block-view.png` were not the layout. The plate's frames are fitted from the cells' shots (`cell-0.png` to `cell-71.png`, logged as `CELL`) in C11 step 2. The ghosts' look is in `colour-*-e.png`.
- **2, alternative spots:** the game refuses the alternative spots of half-diagonal ends and curved-a backs (they lie on the track: the user's red rings there took nothing). It accepts the alternative spot of a curved-b front when that end's other spot on the same side is free, and refuses it once that spot is taken (`ALT`). By hand, the user's two signals landed on curved-b front alternative spots. So the hand's candidates are the in, out and alternative spots, each kept only where the placement rules below allow it.
- **3, reach:** a stop with the cursor 0.5 tiles beyond its spot snapped to it (`3t 0.5`). The rest of case 3 left nothing in the blueprint: see the open points below.
- **4, too close and invalid** (`ALONE`, `CLOSE`, both build checks): two signals facing the same way 1 to 1.41 tiles apart (and two on curves at 2.24) are refused; 2 tiles apart is allowed. Signals facing opposite ways across a straight are allowed directly opposite each other (3 apart) and refused by hand, but allowed as ghosts, when offset 1 to 3 tiles along it (3.16, 3.61, 4.24 apart). Spots within a switch's diverging pieces and around a crossing are refused alone (the list is in `ALONE`). The rule is fitted to these readings, with a test holding the designer to every one.
- **5:** R does nothing with a signal in hand beside track. A drag places a signal at every free spot it passes, which with the too-close rule is one every 2 tiles (the user's 18 at y 55.5).
- **6:** a blueprint holding a signal and a stop and no track pastes, and builds, on bare ground. So does a stop beside a switch. As ghosts, `can_place_entity` accepts signals and stops anywhere (`STOPFIT`, `ALONE`). So a paste does not refuse signals or stops for want of track; C3's and C5's paste refusals go. 6c was not done (the paste covered the cases south of it).
- **7:** alt mode shows nothing for a stop: nothing to add.
- **8:** not done (open).
- **9, stops:** by hand, a stop fits beside every straight piece along the grid, at a switch and at a crossing too, except where another rail takes its place (beside the switch, on the side the branch leaves). "In an intersection" is that collision. The stop in hand shows its direction of travel with yellow arrows along the track it serves, and the free stop spots on both sides (`stop-in-hand.png`).
- **10, 11:** `gates-ew.png`, `gates-ns.png` and `loco-at-stop.png` taken. 11f: a locomotive facing against a stop does not snap to it. The blueprint holds no locomotives, so 11a to 11e and 11g are open.
- **12:** placing a locomotive at a coloured stop: the game said nothing; its colour is open (no locomotive in the blueprint).
- **13, blocks:** five blocks, coloured cyan, magenta, cyan, magenta, cyan: the first two of `rail_segment_colors`, neighbours always different, the crossing's two runs one block in one colour. So colours go by block. Segments split at branches, signals and stops (a stop splits a segment, not a block): nine segments, with their ends marked. With a signal in hand the game also marks every free signal spot (green) and the spots the too-close rule closes (white).
- **14:** a stop placed by hand is named by the game ("gunsmoke162"); a blueprint stop with no `station` or with `station: ""` is named by the game when built (`STOP`). The designer writes no `station`. A signal placed by hand writes only `position` and `direction`.
- **15:** fast replace and settings paste between and within the two kinds keep every field the kinds share, and the wires: `circuit_close_signal`, `circuit_read_signal`, the red, orange and green outputs and the condition. A chain signal made from a rail signal gets its default blue output (`signal-blue`); a rail signal made from a chain signal drops the blue. `SettingsPaste` gains a signal row.
- **16:** removing a rail (right button) under a signal or beside a stop removes the rail only: the signal stays and cycles its three lights (no rail), the stop stays with a flashing warning icon. The deconstruction planner with a Rail filter marks only rails. Super-forced building rail over a signal marks the signal for deconstruction (the designer removes it, as its super-forced build removes what is in the way). Laying rail through a signal by hand is refused: "Rail signal is in the way" (`entity-in-the-way`), and `THRU` agrees: a rail piece whose box covers the signal is refused by hand and as a ghost. So the planner's overlap check stops skipping signals.

**The rest, answered 2026-12-24 by focused checks** (`tools/m5-focus`, one question per scenario, each placement recorded by script to `script-output\bpd-m5-focus`):
- **Reach (items 3; `signal-reach`, `stop-reach`):** a signal and a stop each land on their spot with the cursor 0.5 tiles beyond it, and nothing is built from 1 tile on. The hand does not reach for a nearby spot: the game rounds the cursor to the building's own grid (a signal to the tile under the cursor, a stop to the 2-tile grid) and builds only where that is a valid spot, the direction coming from the spot. So C3's and C5's "nearest spot within 2 tiles" becomes: the spot at the cursor's rounded position, else red.
- **R with a stop (item 8; `stop-r`):** R does nothing. The side sets the facing: a stop south of an east–west track faces east, north of it west.
- **Locomotive snap (item 11; `loco-snap`):** it snaps from 0.5 to 2.5 tiles behind the stop's spot and stays where clicked from 3 on: within `max_snap_to_train_stop_distance` (3), exclusive, measured from the spot (the locomotive's centre 3 tiles back from the stop, on the track), not from the stop. Facing against the stop it does not snap (11f).
- **Join or stop (item 11; `loco-join-or-stop`):** the join wins every time, even with the cursor on the stop's spot 0.8 tiles from the join spot, as C7's interim rule says.
- **Colour (item 12; `loco-stop-colour`):** a locomotive placed at a blue stop keeps the default colour (no `color`), with copy colour on, as on a track with no stop. Placing writes nothing, as C7 says.

Every C8 item is answered.

### C9. Rail block colours

With a signal (or a stop) in hand, the game colours the track by block: each block (track between signals) takes one of `utility-constants.rail_segment_colors` (7 colours), drawn with the rails' `segment_visualisation_middle` and `_endings` (`RailPieceLayers`; `_endings` has 6 frames in 16 directions, and which frame an ending takes is learned in the session). The probe's `block-view.png` shows no colours (its cursor didn't bring them up), so the session's item 13 is the only source. The API defines a segment as "a continuous section of rail with no branches, signals, nor train stops": segments split at branches, signals and stops, and found from the track's joins (`RailTable`) and the signals' and stops' spots. Blocks join segments that cross or overlap. The designer finds that with its own geometric test (pieces whose centre lines cross), held to the session's `is_rail_in_same_rail_block_as` readings. Whether the colours go by block or by segment (the sprites' name says segment) is settled by the session (C8, item 13).

How the game deals the 7 colours out is engine behaviour no doc gives. The session's item 13 shows it against block ids. If no simple rule fits, the designer deals them so that blocks that touch differ, in the game's colour order; that is a choice to put to the user, not a match to claim. This part is built last in C, after the session.

- **Built (2026-12-24, step 5; `RailBlocks`, `MainWindow.Signals.cs` `TrackOverlay`; RailBlocksTests against the session's `RAIL`/`BLOCK` readings):**
  - Blocks: pieces meeting at a joint without a signal are one block; at a signal each side is its own; pieces whose centre lines cross are one. Colours go by block, the first of `rail_segment_colors` no block beside it across a signal has, blocks taken from the top left: matches the shot (cyan, magenta, cyan, magenta, cyan; the crossing one block). A choice, not the game's rule, which no doc gives.
  - Drawn with a signal in hand only (`stop-in-hand.png` shows none with a stop). The middle sprite stops half a tile short of each end; each end takes an ending: at a signal an arrow on the side trains leave by (pointing their way) and a funnel on the side they enter; a T at an open end; a short line everywhere else (plain joints, switches, stops), which carries the middle on. A joint with a signal each way draws a diamond: not seen in the session, a guess.
  - Free spots, from the shot: a signal spot is marked green, grey straight across the track from a signal at the same joint, and not at all where a signal facing the same way is too close, where it is invalid, or where it faces against the way the block's signals send trains (a block they only let trains through one way: `RailBlocks.Agrees`; this hides the branch's far side and the eastbound side west of the junction). The marks are looser than placing: spots the opposite-facing rules close show green. Stop spots (`train_stop_placement_indicator`) follow the same one-way rule (the shot's south side shows only the two-way block). Marks reach a square box round the hand, 17 tiles for signals and 15 for stops, read off the two shots. A stop in hand shows six yellow arrows over the 4 tiles of track up to it, pointing its way; the shot's white brackets are left out.

### C10. Windows and settings paste

The rail signal, chain signal and train stop windows exist (M4 4a). Settings paste between stops, and from a stop to a locomotive (B6), is done. Between signals, of the same kind or not, settings paste by what the session finds (C8, item 15): M4 6a's table has no signal row today, and `SettingsPaste` gains one if the game pastes anything. Nothing else new is planned here unless the session shows otherwise.

### C11. Order of building

1. The build grid fix and the stop's footprint in hand (C4), with tests.
2. Signals drawn (C2): structure, its light layer, plate and circuit connector, the colours on empty track as far as the probe's shots fit them, the selection box with its shifts (with a test) and the zoomed-out drawing, with the rules fitted to the probe's shots. The overlap exception for signals over rails (C3). Then the stop's overlay and colour, with the mask drawn as an overlay tint (C4).
3. The session (C8).
4. The gates' rail pictures (C6). The signals' colours on empty track, the plate's frames and the stop overlay's layer, corrected by C8 items 1 and 11 (C2, C4). Signals and stops in hand (C3, C5), with what placing writes, fast replace and settings paste between kinds (C10), and track under them; the locomotive snap (C7); the stop's name in alt mode if the session shows it (C4); all with what the session found.
5. Block colours (C9).
6. The stage C check.

### Stage C check

- `Right Angle Junction`;
- `Minimum Spur`: a chain and a rail signal;
- `Block-Spur 1-1`: 26 signals, 5 in odd directions, and 6 stops;
- `Round About Juntion`, `Round-About 2`, `Round-About3`;
- `Self Errecting`: signals on a long straight, with poles and wires over rail;
- `Safe Crossing` with track laid under its gates (east–west, as its gates face 0) and north–south track beside its signal (at x −13, which gives its spot at (−11.5, 728.5) facing 8), so the signal has a spot and its plate.

Each looks right next to the game's screenshot and pastes. Signals and a stop placed by hand land where the game puts them.

**Run 2026-12-24 (`tools/m5-check-c`: `make.py`, `run.ps1`, `shots.py`; the shots in `game-reference\signals\check-c`, the game's beside the designer's `d-` ones, 42 views at 32 px a tile).** The game built all 639 entities at their own positions (plus an even offset). Track, switches, curves, diagonals, signals (posts, lights, plates, cables, chain signals), stops, gates across track with their rail bases, roboports and tiles match piece for piece. Two differences, neither in stage C:
- Poles: the tool's script-made poles wire copper to every pole in reach (create_entity), which a blueprint doesn't hold; the designer draws only the blueprint's wires, and with no copper wire a big pole's picture turns, so its red and green wires slant. The tool's artefact, not a fault; the poles of Self Errecting, whose blueprint holds its copper, match.
- A wired wall had no circuit connector: the wall's picture replaced it. Fixed (`Scene.Layout`); its light shows live state, which a still drawing leaves out.
Placing by hand is held to the session's readings (`SignalPlacementTests`: ALONE, ALT, CLOSE, STOPFIT). **Stage C done** (the user, 2026-12-24).

## 7. Stage D: elevated

Draft 9 of the stage's spec (2026-12-24; review rounds 1 to 8 folded in), **approved by the user (2026-12-24)**, from the dump, the API docs, the probe (§3.3), the probe's shots (`game-reference\rails`: `elevated-run.png`, `geo-elevated.png`, `geo-ramps.png`, `supports.png`, `ramp-train.png`) and the user's raised blueprints. What these leave open goes to a session of focused checks (D7), one question per scenario, as stage C's were.

### D1. What is in a blueprint (from the library)

- **Elevated pieces** are the four `elevated-*` types, in the ground pieces' directions and on their grid (§3.3: the same shapes, on their own layer). No extra fields.
- **Ramps** (`rail-ramp`): directions 0, 4, 8 and 12; the end in the ramp's own direction is elevated (as `Rails` already has it). `Ramp` holds two, each with an elevated straight at its top.
- **Supports** (`rail-support`):
  - 56 of the library's 58 stand on a joint of the elevated track above them (a point where two pieces meet, or a piece's end), facing along the track: direction 0 under north–south track, 4 under east–west, 2 and 6 under the diagonals (`Raised 90`, `Raised Round-about`), so the track's direction mod 8.
  - The other two, (927, 528) and (935, 536) in `Raised 90`, stand one tile off the curve-A/curve-B joints at (928, 527) and (936, 535), which head in directions 1 and 9, and face 0. Supports follow their direction's grid parity: direction 0 at (odd, even), 4 at (even, odd), 2 and 6 at (odd, odd). A heading-1 joint at (928, 527) has no direction-0 spot of that parity, which would explain (927, 528). This is the working hypothesis; D7 item 2 settles it, with these two as known answers.
  - The prototype is `building-direction-16-way`; its picture has 8 directions with `back_equals_front`.
- **Elevated signals**: `rail_layer: "elevated"` (§6 C1).
- **Spacing** in the user's planner-made runs (the table below): supports every 20 tiles along straight track (`Unnamed blueprint`: −922, −902, −882, −862 on track from −924 to −860; `Raise Section`: −192 and −172). `Raised 90` is less regular around its curves (8 to 18 tiles). Every elevated piece in the library has its farther end at most 10 tiles along the track from the nearest support. The blueprints are cuts of longer track, so they show the spacing but not where a plan starts counting.

  | Blueprint | Elevated straight | Elevated curved (A + B) | Supports |
  |---|---|---|---|
  | `Raise Section` | 20 | 0 | 4 |
  | `Unnamed blueprint` | 64 | 0 | 8 |
  | `Raised 90` | 60 | 8 | 14 |
  | `Raised Round-about` | 140 | 32 | 32 |

### D2. Drawn

- **Elevated pieces**: their own `pictures` (a `RailPictureSet` like the ground's, read by `RailArt`). The height is in the data: the track layers' `shift` is (0, −3), the shadows' (3.87, −0.25), and the endings' (0, −2.92) with shadow (4.45, 0.23). Parts go on the `elevated-rail-*` render layers that `render_layers` names. Endings (`rail_endings`) are drawn at open ends, as on the ground.
- **Fences**: `fence_pictures`, sides A and B, each with `fence` and `fence_upper` by picture direction, and `ends` and `ends_upper`, each a set of four direction sets. `segment_count` is 2 for straight, 4 for the others. `RailFenceGraphicsSet` splits the back fence (`back_fence_render_layer`, default `elevated-lower-object`) from the front fence (`front_fence_render_layer`, default `elevated-higher-object`, over trains on the elevated track). Which side and which part (`fence` or `fence_upper`) counts as front is not documented and is fitted to the shots (D7 item 4). Which segments and which of the four end sets show is not documented; the rule is fitted to the shots (D7 item 4). The first guess: both sides' fence on every piece, an end where a side's fence stops (an open end, or a joint where the other piece turns away).
- **Ramps**: `pictures` in north, east, south and west. The ramp is drawn in two parts, split where `slice_origin` says (north (−10, −8), east (−9, −1.75), west (9, −1.75); east and west mirror each other). South is not given and is fitted to a shot (D7 item 4 shoots all four directions). The part toward the ground end goes on the ramp's `render_layers`; the part toward the elevated end on `secondary_render_layers`, above ground trains. (`dice`/`dice_y` only say how the game packs the sheet, and are ignored.) `fog_mask`, `shadow_mask`, `shadow_subtract_mask`, the reflection and the underwater picture are lighting and water effects the designer leaves out. Fences: `fence_pictures` with `segment_count` 2 (`forced_fence_segment_count` is only on the dummy ramp), on the four layers the prototype names: back `lower-object-above-shadow`, front `object`, and for the secondary part back `elevated-lower-object`, front `elevated-higher-object`. Endings: the ramp has no `rail_endings`, but `back_rail_endings` (the elevated sheet, shift (0, −2.92)) at its elevated end and `front_rail_endings` (the ground sheet) at its ground end, drawn where no track continues. Checked against `geo-ramps.png`.
- **Supports**: `graphics_set.structure`, 8 frames over half a turn (`back_equals_front`), so the frame is the 16-way direction mod 8. `elevated_selection_boxes` is indexed the same way. The underwater structure and reflection are only drawn over water (not in M5).
- **Elevated signals**: `elevated_picture_set`, read as C2 reads the ground set (the same slot tables, the elevated piece's slots), and written with `rail_layer: "elevated"`. The chain signal's elevated set has one more part, `upper_rail_piece`, on `elevated-rail-screw`.
- **Signals on ramps**: a ramp has signal spots at both ends (`RailTable`). A signal at the ramp's ground end is a ground signal, and one at its elevated end an elevated one: the spot's layer decides the picture set and `rail_layer`. Confirmed by D7 item 4.
- **Trains on elevated track**: drawn 3 tiles up. The shadow moves by `utility-constants.train_on_elevated_rail_shadow_shift_multiplier` (1.414, 1) times the height. Fitted to D7 item 5's shots (the probe has none of a train on elevated track).
- **Trains on a ramp**: the `sloped` pictures (`slope_angle_between_frames` 1.25): 160 frames for the locomotive and the artillery wagon; 80 with `slope_back_equals_front` for the cargo and fluid wagons. How the frame is chosen from heading and slope, and how high the vehicle stands along the ramp, are fitted to `ramp-train.png` (one train) and confirmed by D7 item 5.
- **Zoomed out**: elevated track is drawn as its centre line, like the ground's (`Scene.RailLines`), in a lighter shade so the two layers can be told apart. This is the designer's own choice; the game's map shows both alike.
- **Order**: ground rails, then ground objects (supports among them, on `object`, the `RailSupportGraphicsSet` default) and ground trains, then elevated track, its back fence, trains on elevated track, then the front fence, as the render layers say. A ground train under a bridge is hidden by the deck, as in the game.

- **Shot (2026-12-24, D7 item 4, `-Case pictures`, `game-reference\rails\elevated\pictures`, with `views.json` for each shot's centre and scale):** lone pieces (straight both ways, both diagonals, half-diagonal, curves A and B), a short run, an open end, a run meeting a curve, a switch, the four ramps (south too) with trains on them, ramp signals, elevated signals, supports alone in all 16 directions (8 to 15 come out as 0 to 7, direction mod 8) and supports under track. The fences, endings, the south slice and the train's shadow are fitted to these shots during drawing (D8 step 2).
- **Drawn (2026-12-24, D8 step 2), compared with those shots:**
  - Supports: `structure`, frame = direction mod 8 (`RailSupportArt`). Match.
  - Fences (`RailArt.Railings`, `RailArt.Section`), fitted: each picture direction is a row of variations. Curves, half-diagonals and ramps draw `fence` and `fence_upper`, every variation, both sides. Straights draw `ends[1]` and `ends_upper[1]` (an arch with its bar) on both sides, and only when the piece's back end (direction + 8) joins another piece, so a lone straight has none. Straight runs match. Known differences: curves lack the small posts the game draws at their joints; a lone half-diagonal's railing runs a little long; railing shadows show more than the game's. Which side is the front fence (over trains) is a guess (`FrontSide = "side_B"`), fitted with trains in step 5.
  - Ramps: `RailArt` reads them as any rail; picture and railings match. Not done: the `slice_origin` split into two layers (it only matters with a train under the raised part, step 5).
  - Elevated signals: `elevated_picture_set` raised 3 tiles (pictures, selection, wire points), the chain signal's `upper_rail_piece` included. Spots are keyed by layer, a ramp's by its end's layer. Match.
  - Zoomed out: elevated centre lines in a lighter shade (`#C8B49A`) over the ground's (`#8A745C`).

### D3. Placement rules

- **Support reach** ("Too far from ramp or rail support"): an elevated piece can be built by hand only when it is within reach, measured along the track, of a support or a ramp. The reach is the holder's `support_range`: 11 tiles from the joint a support stands on, 9 from a ramp's elevated end. "Along" here means to the piece's farther end. Three readings fit what is known; D7 item 1 decides between them:
  - (a) **one holder**: some one support or ramp reaches the piece's farther end. With supports 22 apart, the middle piece (10 to 12) would end 12 from one and 12 from the other, so (a) explains the user's 20-tile spacing;
  - (b) **any holder**: each end is reached by a support or a ramp, not necessarily the same one. At 22 tiles the middle piece passes (each end 10 from its support), so (b) leaves the 20-tile spacing a choice of the planner's.
  - (c) **the centre, strictly**: the piece's centre (the midpoint along the track, not the entity's position, which on a curve is off the centre line) is less than the reach from some holder. On straight track it gives (a)'s answers (centres are odd distances), so only curves, where piece lengths aren't even, tell it from (a). ("Centre at most the reach" is out: the probe's piece 5 had its centre 9 from the ramp's end and was refused.)

  All three fit the probe's ramp readings (pieces ending 2 to 8 tiles from the ramp allowed, 10 refused); the probe's 2-tile steps place the ramp's reach origin only to within a tile of its elevated end, which D7 item 1's pieces off a ramp narrow somewhat. The probe's "from support" readings were all refused with the support off a joint and off its direction's parity (x 21; direction 4 needs even x), which suggests a support off a spot holds nothing.
- **Settled (2026-12-24, D7 item 1, `tools/m5-elevated -Case reach`, `game-reference\rails\elevated\reach`): reading (a).** A piece goes by hand only when one holder reaches its farther end along the track: far end at most 11 from a support's joint, 9 from a ramp's elevated end. (c) is out: on a diagonal a piece with its centre 9.90 and far end 11.31 from the support is refused, and off a ramp one with its centre 7.37 and far end 9.60. (b) is out: between supports 22 apart, the middle piece (each end 10 from one support, 12 from the other) is refused. At 20 apart every piece goes. At 24 apart the two middle pieces are refused. On the diagonal, supports 19.80 apart leave the middle piece (11.31 from each) refused. Every grow run agrees: straight (10 allowed, 12 refused), diagonal (8.49, 11.31), curves (10.21, 15.29; 9.13, 14.21; 6, 11.13), and off a ramp (8, 10; 5.13, 9.60; 4, 9.13; 6, 11.13; 8, 13.13). These place the origin at the joint, within (−0.13, +0.79] for a support and (−0.13, +1] for a ramp: the designer counts from the joint and from the ramp's elevated end. Track beside a support, 4 tiles across, is never held: side by side and not joined, or joined only by a long way round (95 tiles along). Reach is along the track, not straight-line. A supported elevated piece over ground track (along or across), a chest or an assembler goes, and each of those goes under it. Over a ramp, elevated pieces inside its box collide with it, also as ghosts. Ghosts ignore reach everywhere. Off-joint supports: a direction-0 support at (25, 348), one tile off a heading-1 joint at (26, 349) and on its parity, held nothing, not even the first curve from that joint (far end 5.13). So did a direction-4 one beside a heading-3 joint. The script didn't apply D4's rule to choose the spot: (25, 348) is not the spot that rule gives, so the working rule (count from the nearest joint) is neither confirmed nor refuted. D7 item 2 (support-spots, by the user) settles it. Signals on a ramp's spots: `can_place_entity` takes no rail layer and refused all eight; `create_entity` with the spot's layer made all eight. Still open, for D7 item 6.
- **Supports off a joint**: the two `Raised 90` supports beside the curve-A/curve-B joints (D1) stand on no joint, but on their direction's parity. The working rule: a support off a joint but on its direction's parity counts its reach from the nearest joint above it; one off parity holds nothing (the probe's x 21 support, which had joints a tile away). D7 item 1 tests one on parity.
- **Measured along the track**: through joints and switches, on the elevated layer. On straight track along and straight-line are the same; D7 item 1's side track tells them apart.
- **As ghosts** the game allows elevated pieces anywhere (§3.3). The designer refuses by hand, as the game does, and pastes anything. Whether unsupported pieces are marked after a paste is the user's call (§10, item 10).
- **Supports**: `RailSupportPrototype.not_buildable_if_no_rails` defaults to false and the support doesn't set it, so a support alone on open ground is probably allowed (the probe saw it "stand almost anywhere"). The message "__1__ must be built on a designated position under bridge" probably applies when elevated track is above but the support is off a spot. Both are left open until D7 item 2.
- **Collisions between layers**: elevated pieces carry only the `elevated_rail` layer, so they do not collide with ground buildings or ground track. §3.3's "elevated over ground: refused by hand" was the reach rule (the probe's piece had no support), not a collision: as a ghost it was allowed. D7 item 1 checks a supported piece over ground track. A support has the default `rail-support` collision mask, `object`, `rail` and `rail_support` only (no `water_tile`, so it stands on water): it collides with ground track, with ramps, with other supports and with ground buildings. Deep oil ocean (`collision_mask_allow_on_deep_oil_ocean`, the technology modifier `rail-support-on-deep-oil-ocean`) is not in M5: the default masks are used.
- **Ramps**: the collision box is the engine's 3.2 × 15.2 (`RailRampPrototype::collision_box` in the API docs; m5-research §1, as for A1), not the dump's. Its mask holds `rail` and `elevated_rail`: elevated pieces over a ramp collide with it, except the one joined at its top. Its mask also holds `rail_support` and `object`, so supports and ground buildings collide with it; the ground piece joined at its foot is exempt as the elevated one at its top is. Signals at a ramp's ends stand inside its box (the spots are at ±1.5 across); whether the game exempts them is checked in D7 item 1, and until then signals on a ramp's spots are not refused by the ramp. Their `tile_buildability_rules` (a 3.6 × 3.6 area at the ground end must be ground tiles, not water) are already checked (M2 step 4). Against rails, `Rails.CollisionHits` as for other buildings.

### D4. In hand

- **Rail** (the planner): **G** toggles the rail layer while rail is in hand. The status bar shows "Rail layer switched." (the game's own message) when it changes, and shows the set layer ("Rail layer: elevated") the whole time rail is in hand (the user, 2026-12-24: the game shows it nowhere, so a stray G made plans seem to pick a layer at random). The layer decides where a plan ends: on the ground or elevated.
  - A lone click on open ground lays one ground piece, whatever the layer (D7 item 6: G changes only where a plan ends).
  - Over track on both layers, the elevated piece wins: its `selection_priority` is 55, the ground's 45. The same holds for the arrowheads, the right button and Q.
  - Planning from an end of the other layer: the plan starts on the end's layer and ends on the set layer, with a ramp in the path where the two differ (D5).
  - What the game does in each of these is confirmed in D7 item 6.
- **Rail ramp**: the item is a `rail-planner` (it lists every rail type in `rails` and names `support: "rail-support"`), so in the game it may plan like rail. M5 places it as a building: R turns it to 0, 4, 8 and 12; it snaps to the 2-tile grid. Near an end of track lined up with it (the same position and facing, as `Rails.Extensions` finds them, within 1 tile of the cursor), it snaps onto that end. D7 item 6 asks what the game does with a ramp in hand over track.
- **Rail support** (amended 2026-12-24 from D7 item 2, approved by the user): it snaps onto the nearest joint within `snap_to_spots_distance` (3) of the cursor, of any kind (straight, diagonal, half-diagonal, curve, switch), facing the joint's direction mod 8, odd directions included. On open ground it stays where clicked. (Superseded: an odd-heading rule that put it one tile off the joint, facing an even direction, from `Raised 90`'s two supports; those are kept as found.) A test holds the hand to the session's readings.
- **Read (2026-12-24, D7 item 2, `support-spots`, by the user; `game-reference\rails\elevated\support-spots`), approved by the user (2026-12-24) as the rule above:** a support in hand lands **on the nearest joint** within reach of the cursor, **facing the joint's direction mod 8, odd directions included**. Readings: straight joints facing 4 (a click 0.92 off went onto the joint; one under a straight piece's middle went to a joint 1 away); half-diagonal joints facing 3 ((45, −2), and (53, −6) from under a half-diagonal piece's middle); curve-A/curve-B joints facing 3 ((71, −8)) and 1 ((90, −27)); the curve-to-diagonal joint and a diagonal piece's middle facing 2; a curve-B/curve-B joint facing 2 (from a ring 2 off); a half-diagonal/half-diagonal joint facing 3 (from 1 off); a switch's joint facing 4 (from 2 off, and again after a branch piece was removed). On open ground it stays where clicked. So D4's odd-heading rule (an even facing, one tile off the joint) is not what the hand does, and the parity in D1 is only what even directions give. `Raised 90`'s two off-joint supports facing 0 were not made this way by hand; they are kept as found (round trips), and whether the planner lays them so is left to D7 item 3. Not tried: the S-bend's curve-A/curve-A joint.
- **Read (2026-12-24, D7 item 6, `two-layers`, by the user; `game-reference\rails\elevated\two-layers`):** over a crossing, rail in hand shows its arrowheads on the elevated track, before and after one G (Q1, Q2): the elevated piece wins, as above. A lone click on open ground after one G built a **ground** piece (Q3): G changes only where a plan ends, so a lone click lays ground track whatever the layer. A signal near the crossing shows its marks on both layers (Q4); the click built an elevated signal at (−0.5, 3.5), an elevated spot. A rail ramp in hand (Q5, answered "plans like rail", the nearest choice): the user explains that it must be turned with R until its ground side meets the track's end, and then it snaps in place. That is the spec's rule below, unchanged. Selection (Q6 to Q9, read from the hover log): with the cursor on the ring 3 tiles above an elevated piece, that piece is highlighted; on its real position, the pieces drawn over that spot are, so **an elevated piece is picked where it is drawn, 3 tiles up**. A support is picked at its foot; 3 tiles above it, the elevated piece over it wins. Step 8's right button marked the pieces for deconstruction (the user was in map view, with no bots), which the script doesn't log; the right button acts on what is highlighted, so the selection readings stand for it. No note said what showed G was pressed.
- **Elevated signals**: a signal in hand over elevated track takes the elevated spots, and writes `rail_layer: "elevated"`. When the cursor is near both layers, the elevated spots are offered first (by the same priority), unless D7 item 6 shows otherwise.
- **The right button**: an elevated piece is picked by its own selection box, which stands 3 tiles up (as drawn). A support's `elevated_selection_boxes` (8, by direction mod 8) work the same way; each carries an orientation, so they are turned boxes (index 4 is the plain east box); turned about their own centre is the working reading, not documented, and D7 item 6 checks it. A support's `selection_priority` is the default 50, between the elevated pieces' 55 and the ground's 45. Where the elevated piece's box stands is checked in D7 item 6.

### D5. The planner across layers

- **Ramps in the search**: `Rails.Extensions` already offers a ramp where one fits. The search allows a ramp only when the plan's start and goal are on different layers. Its cost is its length plus `extra_planner_penalty` (0.5). Elevated pieces carry the ground pieces' penalties and the goal penalty (−4 for elevated straight and half-diagonal, as on the ground).
- **Supports with the plan**: when a plan lays elevated pieces, it adds supports of the type the rail item names (`support: "rail-support"`), so that every new piece is within reach (D3). They are laid with the plan as one undo step. Where the game puts them is not documented and no script can run the planner. The first guess, from D1: walking out from the start, the next support goes on the farthest joint that keeps every piece in reach, which gives one every 20 tiles on straight track. D7 item 3 settles it.
- **Read (2026-12-24, D7 item 3, `plan-ramp`, by the user; `game-reference\rails\elevated\plan-ramp`):** from a ramp's top at x 8, three clicks laid 31 pieces east (the path shifted from y 1 to y 5 by curve A, half-diagonal, curve A) and three supports: (23, 2) facing 5 at the curve-A/half-diagonal joint, (42, 5) and (62, 5) facing 4. This is the first guess, made exact: walking out from the holder behind, the next support goes on the farthest joint that keeps every piece in reach of one holder by D3's rule (the far end measured from each holder, so a piece held from ahead counts from its back end). The piece 16 to 18 is past the ramp's 9; the farthest joint within 11 of its back end, 16, is the curve's end (7.13 from 16; the half-diagonal's end at 11.6 is too far). From there the straight piece ending 11.6 along needs the next support within 11 of its back end (9.6), and the farthest joint is 19.6 along, (42, 5). Then 20 on, (62, 5); the last piece ends 6 past it. Supports on odd joints face the joint's odd direction, as by hand (D4). The plan's supports were laid with its clicks, none as ghosts. The user's note: "G did nothing that I witnessed". Planning from the ramp's top needed no G; G is checked again in D7 item 6.
- **Read (2026-12-24, D7 item 3, `plan-end`, by the user):** from the end of supported elevated track (support at (18, 1)), three clicks laid 26 pieces and three supports: (35, 2) facing 5, (52, 5) and (72, 3) facing 4. The same rule gives exactly these, counting from the existing support: (35, 2) is the farthest joint within 11 of the back end (28) of the first piece past the old support's reach; (52, 5) is the straight's last joint before an S-bend (the S-bend's ends are too far); (72, 3) is 10 past the S-bend's end. **The plan aims 3 tiles south of the cursor on elevated track:** in both runs the user clicked the rings on row 1 and the plan curved off to rows 3 to 5. Elevated track is drawn 3 tiles up, so a cursor on a ground ring stands over elevated track drawn there, whose real position is 3 tiles south. The designer aims an elevated plan at the cursor plus (0, 3), so the drawn path stays under the cursor; checked in D7 item 6. The user, on G: "Oh, I see now what G does."
- **Read (2026-12-24, D7 item 3, `plan-turn`, by the user):** two clicks from the supported end at (18, 1): the first laid straights to 30 and a support at (30, 1), the plan's own end (the piece 28 to 30 ends 12 from the old support; the farthest joint within 11 of its back end, among the joints this click laid, is its end). The second laid curve A, curve B, curve B and a half-diagonal (the turn not yet finished) and a support facing 1 at the half-diagonal's far end, (44, −11), again the plan's end (9.55 from the back end, 10.21, of the piece the support at 30 can't reach). So the rule holds **per click, among the joints that click lays**: the planner doesn't place a support on track laid by a later click. A click whose pieces are all in reach adds none (plan-ramp's third). (The panel showed no result for the plan cases' rings, so the user saw nothing recorded; the builds were logged. The panel now counts what each ring's click built.)
- **Read (2026-12-24, D7 item 3, `plan-diagonal`, by the user):** east, turning north-east, then diagonal. Click 1 (curve A, B, B, half-diagonal) put its support at the half-diagonal's end, (32, −11) facing 1, as plan-turn did. On the diagonal, supports at (43, −25) and (55, −37) facing 2, six diagonal pieces (16.97) apart: the same rule (the farthest joint within 11 of the back end of the first piece out of reach). No new rule: D5's walk holds on straight, curved, S-bend and diagonal track. The game has no status line (the user, full screen); the cases' steps that relied on one were reworded to go by the planned path.
- **Read (2026-12-24, D7 item 3, `plan-down`, by the user):** click 1 stayed elevated to x 38 with a support at its end (the rule above). Click 2, at a ground ring at x 58, after the user pressed G there (the path came down only then), laid two elevated pieces to 42 and a ramp from 42 down to 58, **its foot exactly at the click**, and no support (the one at 38 reaches the ramp's top). Click 3 laid ground track to 78, no supports. D5's costs would have put the ramp first (ramp at 38, then two ground straights ending on the straight's goal penalty: 16.5 against 20.5). The game put it last. **Working rule: where a plan changes layer, the ramp is the plan's last piece, its far end at the goal**; the search runs on the start's layer to the ramp's near end. Checked again in stage F's done check.
- **Existing supports** count: a plan beside or across supported track adds none where the old ones already reach.

### D6. Trains

- A vehicle on elevated track stands on its centre line as on the ground (`TrainTrack` with the elevated pieces). The hand's snap takes the layer of the piece under the cursor (elevated first, by priority). Placing a vehicle on a ramp is allowed, as in the game (`ramp-train.png`).
- **Collisions**: a vehicle's layer is `train` on the ground and `elevated_train` on elevated track. On a ramp it takes the `transition` mask, which holds both layers, so it collides with ground and elevated vehicles alike: there is no third layer. A ground vehicle under an elevated one is allowed. Two vehicles overlapping on one ramp collide. Confirmed by D7 item 5.
- A train that runs from the ground over a ramp onto elevated track is one train (`stock_connections`), as in the probe's train on a ramp.
- **Which layer a vehicle is on (2026-12-24):** a blueprint stores none, only position and orientation; the game's exports of a ground locomotive under an elevated one show two identical entries, in build order either way. The designer's rule: a vehicle stands on the track running its way under it (track crossing at an angle doesn't count), a ramp first, then elevated track, then the ground; where two vehicles stand at one place, the first takes the elevated track and the next the ground. So a lone vehicle on ground track under elevated track running the same way is drawn on the elevated track: the format can't tell them apart.

- **Read (2026-12-24, D7 item 5, `-Case trains`, `game-reference\rails\elevated\trains`):** `draw_data` gives height 3 and slope 0 on elevated straight, diagonal and curved track; drawn 3 up as above. A ground locomotive goes under an elevated one at the same position, and an elevated one over a ground one (both by hand). Two locomotives on elevated track: 4 apart allowed, 2 refused. On a ramp the height (`draw_data.height`) by the vehicle's offset from the ramp's centre, the same for locomotive and cargo wagon and both ways: −8 0.019, −6 0.160, −4 0.425, −2 0.892, 0 1.5, 2 2.108, 4 2.575, 6 2.840, 8 2.981 (symmetric about 1.5). Slope ±0.0094, 0.080, 0.192, 0.271, 0.297. The created vehicle's position also creeps along the ramp (−6.012 for −6, −4.043 for −4, −2.039 for −2), and `draw_data.position` y is the position less the height. The ramp-two readings (a second vehicle 2 apart on a ramp allowed by `can_place_entity`) are not trusted: a vehicle created 8 ahead was moved to 6.45 ahead, so `can_place_entity` checks a snapped spot. Overlap on a ramp is left as D6 says and checked by hand in D7 item 6.

### D7. The session (`tools/m5-elevated`), focused checks

Built like `tools/m5-focus`: one question per scenario, with a panel stating what is tested, the steps and what to expect. The results are recorded by script. Items 1, 4 and 5 run unattended (scripts and screenshots); items 2, 3 and 6 need the user.

1. **Support reach, by script** (`can_place_entity`, `build_check_type` manual). Every piece between a holder and the tested piece is built as a real entity (`create_entity`), not a ghost, and supports stand on joints taken from `RailTable` (the probe's x 21 is why). Cases:
   - one support, pieces at growing distances along straight, diagonal and curved track;
   - two supports 20, 22 and 24 tiles apart, testing the middle pieces: decides D3's (a) or (b);
   - a support beside a curve-A/curve-B joint, off the joint but on its direction's parity as in `Raised 90`, and pieces at growing distances from it: where an off-joint support counts from;
   - curved pieces at growing distances from a support, each recorded with its centre's and its farther end's distance along the track: (a) against (c);
   - a second elevated track 4 tiles beside the supported one, built as real entities and joined to it only far away (or not at all), testing the piece beside the support: along or straight-line (a U-turn can't, its smallest one returns about 26 tiles away);
   - a ramp, as the probe did, to confirm 9; then, run after the support cases have settled (a), (b) or (c), pieces off the ramp's top whose distances fall near 9, to place the ramp's reach origin to within about a tile: ramp, curve-A, half-diagonal (end 9.60, centre 7.37); ramp, curve-A, curve-B (end 10.21, centre 7.67); ramp, k straights, curve-A (end 2k + 5.13, centre 2k + 2.57) for k = 1 to 4;
   - a supported elevated piece over ground track, and over a ground building: collisions between layers;
   - an elevated piece over a ramp, not joined to it: the ramp's `elevated_rail` layer;
   - rail and chain signals at both ends of a ramp: whether the ramp's box lets them stand.
2. **Supports by hand, by the user**: with a Rail support in hand, click where the panel says. The script records where each support landed and its direction, or that nothing was built (the game raises no event for a refused build); the user notes the message shown with a button on the panel. Spots: open ground with no track; under a bridge on a joint, near a joint, and under a piece's middle; under the diagonal; at the curve-A/curve-B joint (the `Raised 90` pair); under elevated half-diagonal track, at a joint and at a middle (the library has none); at an S-bend's curve-A/curve-A joint, a curve-B/curve-B joint, a half-diagonal/half-diagonal joint, and a switch.
3. **Supports from the planner, by the user**: press G (elevated) first. The player is given rail, rail ramps and rail supports, and the script records how many supports each drag used, so "no supports" can't be confused with "none in the inventory". Each drag is its own scenario, made by clicks in steps within the planner's reach (`manual_length_limit` 22.5), as a player lays a long run:
   - 60 tiles straight from a ramp;
   - 60 tiles straight from the end of elevated track;
   - a 90° turn;
   - a diagonal run;
   - a run that ends on the ground (G back, with a ramp down);
   - the first straight run again with Shift (ghosts), to see whether a ghost plan gets supports.
   The script exports what each built, in the order built.
4. **Pictures, by script**: screenshots of a lone piece of each shape, a short run, a run meeting a curve, a switch, an open end, ramps in all four directions, each with a locomotive placed to overlap on screen the ramp's raised part (so the split between its two render layers shows): for north and south ramps, on ground track crossing just beyond the elevated end, under the elevated straight joined there; for east and west ramps, on parallel ground track 4 tiles to the north (screen-up) side (at 2 tiles the ground rail's box would overlap the ramp's), supports in each direction, and signals at both ends of a ramp and on elevated track.
5. **Trains, by script**: shots of a locomotive and a wagon at several points along a ramp (up and down), and on elevated straight, diagonal and curve; and `can_place_entity` for a ground vehicle under an elevated one, and for two vehicles on one ramp.
6. **Two layers in hand, by the user**: where elevated track crosses ground track, with rail in hand (which track's arrowheads show; G on and off; a lone click on open ground with G on), with a signal in hand (which layer's marks show, where a click puts it), and with a Rail ramp in hand over the end of ground track (does it plan, or place alone). Also where an elevated piece's and a diagonal support's selection boxes stand (the right button over the deck and over its foot, and around a support turned to 2).

### D8. Order of building

1. The session's script checks (D7 items 1, 4 and 5), then the user's items (2, 3 and 6) in one sitting. **Done (2026-12-24):** reach, pictures, trains, support-spots, plan-ramp, plan-end, plan-turn, plan-diagonal, plan-down, plan-rotate (added for Shift+R) and two-layers; plan-ghost was answered by plan-rotate (a Shift+click plan lays support ghosts). Results under each section above.
2. Drawing: elevated pieces with fences, supports, ramps, elevated and ramp signals (D2). **Built (2026-12-24)**; fence front side and ramp slicing wait for step 5.
3. Placement rules and the items in hand: reach, supports, the ramp and support items, G (D3, D4). **Built (2026-12-24):** `RailReach` (holders, reach along the track, the support's spot; tests held to D7's readings); G switches the layer, shown in the status bar while rail is in hand; a lone click lays ground; elevated track is picked, arrowed and aimed 3 tiles up, by `selection_priority` (55 elevated, 50 default, 45 ground); by hand an elevated plan out of reach is refused ("Too far from ramp or rail support."), Shift lays it; elevated track passes over ground buildings and supports, ground track is blocked by a support; supports snap onto joints; the ramp turns by 4, takes the engine's 3.2 × 15.2 box (the pieces joined at its ends exempt) and snaps onto a lined-up open end within 1.5; signals take elevated spots first (the cursor over the drawn spot), with marks on both layers. Left for later: the planner's supports and plans across layers (step 4, so until then a long elevated plan needs Shift); block colours on elevated track; signals on a ramp's spots by hand; zoomed out, an elevated ghost's line is at its real position.
4. The planner across layers, with supports (D5). **Built (2026-12-24):** `RailReach.PlanSupports` (per click, the farthest joint keeping every new piece held; 20 apart on straights, six pieces on diagonals, none for a held click; laid with the plan, Shift too); `RailPlanner.PlanAcross` (where the plan ends on the other layer, the ramp goes last with its far end at the cursor, cheapest of its four directions, its 16.76 counted in the 22.5 limit; where none fits, the plan stays on its layer); `RailPlanner.PlanHeading` with R (clockwise) and Shift+R (anticlockwise) turning the end, shown in the status bar, red where no plan reaches, Esc or the click ending the turn. Working rule added: planning from an end sets the rail layer to that end's layer (plan-ramp needed no G, plan-down needed one to come down). Dev: `--key G|R|ShiftR` between `--click`s.
5. Trains on elevated track and ramps (D2, D6). **Built (2026-12-24):** `TrainTrack` holds both layers and ramps (ends joined by layer, the ramp's height and slope by the D7 table, `PointUnder`, `NearestOn`); vehicles drawn raised in `elevated-object`, their shadows on the ground moved east by 1.414 × the height; on a ramp the `sloped` pictures (frame 40 × heading + 20 ∓ k, k = atan(rise × √2) / 1.25°, fitted to the ramp shots; a wagon's two headings), the vehicle in the object layer sorted by where it is drawn, and an east or west ramp's picture cut into half-tile strips each sorted at its own row (`slice_origin`), so the ramp's front draws over it; the wheels sort a tile earlier (hidden behind the ramp's rails), and a vehicle with a wheel on elevated track draws over it; all matched to `game-reference\rails\elevated\trains`. The hand snaps to elevated track and ramps where they are drawn, joins and stop snaps on its own layer, and collides by layer. Left: north and south ramps are not sliced (no shots of trains on them); the fence's front side is still the guess.
5b. A timing pass (the user, 2026-12-24): extend `--ghost-bench` to time an edit, a paste, an undo, a belt drag and opening a blueprint on the user's starships (4,695 entities); whatever takes over a frame (16 ms) on the UI thread is made cheaper, by rebuilding only what changed or by a background thread with cancellation, as each case suits. No game runs. **Done (2026-12-24), dev switch `--time-edits FILE`:** on Aquilo Class Mk3a (4,695 entities, 19,179 tiles) an edit took 77 ms: the scene laid out again (26 ms) and the status bar's counts (33 ms, every edit re-read all the tiles, walked the foundation and checked every building against the surface). The tiles are now read again only after an edit that laid or took tiles, the foundation walked again only when the tiles, the surface or a hub moved, and each building's surface check kept while it stays put: the counts take 3 ms and an edit 25 ms (placing, a drag step, undo, delete alike). The view draws in 6 ms, the hand's ghost in under 1 ms, a paste in 6 ms; a copy box 26 ms and opening the blueprint 130 to 165 ms, once each. Left over a frame: the scene laid out again on every edit (layout 13 ms, lookups 5, connections 6). Laying it out in parallel is unsafe (the entities' JSON fills in lazily); laying out again only what an edit touched, with its neighbours, is the remedy, in the backlog.
6. The stage D check. **Done (2026-12-24):** see the Stage D check below.

### Stage D check

`Ramp`, `Raise Section`, `Unnamed blueprint`, `Raised 90` and `Raised Round-about` (with its elevated signals) look right next to the game's screenshots and paste. Raised track laid with the planner puts its supports where the game's do.

**Run (2026-12-24), `tools/m5-check-d`:** the game built all five whole (4, 24, 72, 82 and 217 pieces) and took 31 screenshots, with the designer's at the same views beside them (`game-reference\rails\elevated\check-d`, `d-` the designer's). Pieces, ramps, supports, fences on curves and diagonals, shadows and the Round-about's elevated signals match. One difference: on straight elevated track the game draws the fence's arches in some stretches and a plain railing in others, at random by place (Unnamed blueprint: 8 pieces with arches, 7 plain, 5, 7, 5; the Round-about's two tracks differ at the same x); the designer always draws the arches. Left as it is (the user, 2026-12-24: no need to match the game pixel for pixel). Pasting: a new test round-trips every blueprint in the user's library through the model unchanged (`TheWholeLibraryComesBackUnchanged`), so what the designer exports of them is what the game exported. The planner's supports were matched in D7 (plan-ramp, plan-end, plan-turn, plan-diagonal, plan-down) and are held by tests.

## 8. Stage E: schedules

The game's schedule editor (records, wait conditions, interrupts, train groups) is as large as any M4 window. It gets its own spec when stage E is reached, from the game's screenshots and its own export run, reviewed and approved before it is built. Until then, schedules are kept and shown read-only (§5).

## 9. Done check

**Rails:** a rail blueprint from the library (for example `Right Angle Junction`, with its signals) looks right next to the game's screenshot and pastes.

**Planner:** track laid with the planner, curves and elevated included, with a stop, signals and a train with a schedule on it. It builds in the game exactly as drawn, compared piece for piece, and the train stands where it was drawn.

**Done (2026-12-25), M5 done.** Rails: the stage C check (`tools/m5-check-c`) built `Right Angle Junction` with its signals and matched the game's shots. Planner (`tools/m5-check-f`: `run.ps1`, `control.lua`, `compare.py`): the user laid `Stage F check` (the TESTS book) in the designer: ground and elevated curves, a diagonal run, two ramps with the planner's supports, rail and chain signals on both layers, a stop, a locomotive and wagon with a schedule and an interrupt. The game pasted it (`build_blueprint`, normal mode) and built it: 145 of 146 pieces at the same positions and directions with every field the same, the train where drawn, its schedule the same key for key; the user found everything matched in the game's windows. The 146th, a straight laid by accident across a ramp's top end, got a ghost the game dropped once the ramp was built. Two fixes followed: track across a ramp is refused (`RampHits`: ramps are wider than track and solid, their mask holding rail, object and elevated_rail; pieces joined at a ramp's ends still meet), and a ramp under the cursor is found where it is drawn, rising to the elevated end (`DrawnDistance`; the game's selection box is a small square in its middle, and an east-west ramp's top end was out of reach).

## 10. To confirm

1. ~~**Before A1, the user:** keep the measured geometry table in the repo's code, or in `%APPDATA%`.~~ Answered (2026-12-23): in the repo's code.
2. **A3, the user's session:**
   - what R does with rail in hand;
   - on open ground, which end of the first piece planning starts from;
   - whether one Q both stops planning and empties the hand.
3. **A3, the user's session:** what the normal planner and the ghost planner do with a cursor beyond their reach.
4. ~~**Stage D:** the default key of Toggle rail layer.~~ Answered (2026-12-24): G, from the game's `config.ini` (`; toggle-rail-layer=G`, the default left commented).
5. **Stage D:** where the planner puts supports: a first guess from the user's raised blueprints (§7 D1, D5), fitted to the drags of D7 item 3.
6. ~~**A4, the drag session:** the goal's position and direction at the cursor.~~ Answered (2026-12-24): the end nearest the cursor, among those within reach; no direction (§4 A4, the drag session's results).
7. **Stage C:** what a signal shows in a blueprint or as a ghost (§3.1 item 5), and how the rail block colours are chosen. To the stage C session (§6 C8, items 1 and 13).
8. ~~**Stage B:** the shapes of `stock_connections` and `schedules` for trains, and how turning and flipping write `orientation` (§3.1 item 7).~~ Answered 2026-12-24 by the probe (§5 B1); the flips of a diagonal and a curved train wait for B7, item 12.
9. ~~**The user, before A4:** whether the curves in `Train Stuff` were laid with the game's planner.~~ Answered (2026-12-23): every rail blueprint there was designed in the game.
10. **Stage D, the user:** after a paste, mark elevated pieces no support or ramp reaches (the game takes them as ghosts, but robots cannot build them)? (D3)

## 11. Not in M5

- A router that plans track across the map, obstacle avoidance, and the map view.
- Trains running: no simulation of moving trains, and no signal states under traffic.
- Legacy 1.1 rails beyond round-tripping (§3.1 item 12 shows what the game does with them).
