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
  | elevated over ground, elevated crossing ground | no | yes |
  | ground under elevated | yes | yes |
  | signal on a crossing | yes | yes |
  | gate across straight | yes | yes |
  | gate along straight, gate on a curve | no | no |
  | chest on rail | no | no |
  | pole beside rail | yes | yes |

- **Stops** fit beside straight track along the grid only: none beside diagonal, half-diagonal or elevated track.
- **Supports:** from a ramp, elevated pieces 1 to 4 (6 tiles along) are allowed by hand and refused from piece 5 (8 tiles along); as ghosts every piece is allowed. `can_place_entity` lets a rail support stand almost anywhere, so it does not test the rule for where supports go: that is stage D's to work out (§10, item 5).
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

- **Drawn:**
  - each vehicle from its `orientation`, with the right one of its rotated frames;
  - wheels at its two joints;
  - the colour mask tinted by `color`;
  - the artillery wagon's cannon and the shadows.
- **In the palette:** locomotive, cargo wagon, fluid wagon, artillery wagon (the hidden infinity wagon only round-trips).
- **In hand:**
  - a vehicle snaps onto the ground rail under the cursor, along the track, curves included, from §3.1 item 2;
  - R turns it end for end;
  - off the rails it is refused with the game's message ("__1__ must be built on rails").
- **Next to a vehicle:** it joins as the game joins them, at the game's spacing along the track, and writes `stock_connections` in the shape §3.1 item 7 shows.
- **Turning and flipping** a held blueprint with vehicles in it changes their `orientation` and positions as the game writes them (§3.1 item 7). `Flipping.cs` gains rolling stock.
- **Windows:** the locomotive (colour, copy colour from the stop, fuel), the cargo wagon (filters, bar), the fluid wagon and the artillery wagon (automatic targeting). Their spec is written into this doc from §3.1 item 8's screenshots, reviewed and approved before stage B is built, as M4's windows were.
- **A train's schedule, read-only,** in the locomotive's window: its stations in order, each with its wait conditions in words, and its interrupts by name, with the train group. Nothing is editable until stage E.
- **Schedules** go with their trains on copy, paste, delete and fast replace, as `Schedules` already does for hubs (keyed on `locomotives`).

### Stage B check

- **`1-1 Station`, `1-2 Station`, `1-3 Station`, `1-4 Station`:** the user places a 1-N train by hand on each, from one end of the track (the stop snap comes in C). It fits the track as in the game: n vehicles take 7n − 1 tiles, which gives 13, 20, 27 and 34 against tracks of 14, 20, 28 and 34.
- **`RailCartLoader`, `RailCartUnloader`:** they hold no rails, so the user lays a straight track beside them first. The wagons then line up with the inserters.
- **`1-1 Tank Station Loader`, `Unloader`:** the fluid wagon lines up with the pumps (`pump_*_rail_targets`).
- **The game:** exported and pasted, each train stands where it was drawn.

## 6. Stage C: signals and stops

- **Drawn:** a signal's structure, its alignment slot and the rail piece under it, as §3.1 item 5 shows. The stop's overlay, body, top and colour, on the layers from item 6.
- **A signal in hand** snaps to the nearest signal spot (§3.1 item 1) within reach of the cursor, takes `rail_layer` from the rail there, and faces as the spot says. Away from any spot it is refused with the game's messages: "Rail signals must be built next to rails", "Too close to existing rail signal", "Invalid rail signal position".
- **A stop in hand** snaps beside straight track, 2 tiles to the right of the direction of travel; elsewhere it is refused with "__1__ must be built next to rails".
- **Paste grid:** train stops paste on the 2-tile grid. The prototype docs force it to 2, but the dump gives `train-stop` no `build_grid_size`, so `PrototypeInfo.PasteGrid` gives 1 today. A fix.
- **Gates across track:** a gate built across straight track draws its rail pictures (`horizontal_rail_animation_*`, `vertical_rail_*`, `*_rail_base`), where §3.1 item 9 allows it. `Safe Crossing` has gates and a signal without rails; the check adds track under it.
- **A locomotive near a stop** snaps to it (`max_snap_to_train_stop_distance` 3), and "copy colour from train stop" takes the stop's colour.
- **Rail block colours:** with a signal in hand, the track's blocks are coloured, from the segment pictures and `rail_segment_colors`. Which colour each block takes and when they show is engine behaviour: to confirm against a game screenshot (§10, item 7).
- **Windows:** the rail signal, chain signal and train stop windows already exist (M4 step 4a).

### Stage C check

- `Right Angle Junction`;
- `Minimum Spur`: a chain and a rail signal;
- `Block-Spur 1-1`: 26 signals in odd directions, and 6 stops;
- `Round About Juntion`, `Round-About 2`, `Round-About3`;
- `Self Errecting`: signals on a long straight, with poles and wires over rail;
- `Safe Crossing` with track laid under its gates.

Each looks right next to the game's screenshot and pastes. Signals and a stop placed by hand land where the game puts them.

## 7. Stage D: elevated

- **Drawn:** elevated rails 3 tiles up, with their deck, shadow and fences; ramps in two halves; supports; elevated signals; trains on ramps (`sloped`) and on elevated track.
- **The planner across layers:**
  - the game's Toggle rail layer control ("When a rail planner is used, changes if the rails should end on ground or elevated") makes a plan end elevated or on the ground, with ramps placed in the path, and the ramp's `extra_planner_penalty` (0.5) in the search;
  - its key is confirmed in the user's Controls (§10, item 4);
  - **supports:** where the game's planner puts supports is not documented and no script can run the planner. The reference is the user's own planner-made raised track (table below). The rule is worked out from it and confirmed by a drag (§10, item 5).
- **The Rail ramp item** places ramps on their own.
- **The Rail support item** places a support on its own, snapping to a support spot under elevated track within `snap_to_spots_distance` (3) (flag `snap-to-rail-support-spot`). Elsewhere it is refused with "__1__ must be built on a designated position under bridge".
- **Placement:** elevated track only within reach of a support or ramp (§3.1 item 11), refused with "Too far from ramp or rail support"; and the ramp's ground rule (already checked by M2 step 4).

| Blueprint | Elevated straight | Elevated curved (A + B) | Supports |
|---|---|---|---|
| `Raise Section` | 20 | 0 | 4 |
| `Unnamed blueprint` | 64 | 0 | 8 |
| `Raised 90` | 60 | 8 | 14 |
| `Raised Round-about` | 140 | 32 | 32 |

### Stage D check

`Ramp`, `Raise Section`, `Unnamed blueprint`, `Raised 90` and `Raised Round-about` (with its elevated signals) look right next to the game's screenshots and paste. Raised track laid with the planner puts its supports where the game's do.

## 8. Stage E: schedules

The game's schedule editor (records, wait conditions, interrupts, train groups) is as large as any M4 window. It gets its own spec when stage E is reached, from the game's screenshots and its own export run, reviewed and approved before it is built. Until then, schedules are kept and shown read-only (§5).

## 9. Done check

**Rails:** a rail blueprint from the library (for example `Right Angle Junction`, with its signals) looks right next to the game's screenshot and pastes.

**Planner:** track laid with the planner, curves and elevated included, with a stop, signals and a train with a schedule on it. It builds in the game exactly as drawn, compared piece for piece, and the train stands where it was drawn.

## 10. To confirm

1. ~~**Before A1, the user:** keep the measured geometry table in the repo's code, or in `%APPDATA%`.~~ Answered (2026-12-23): in the repo's code.
2. **A3, the user's session:**
   - what R does with rail in hand;
   - on open ground, which end of the first piece planning starts from;
   - whether one Q both stops planning and empties the hand.
3. **A3, the user's session:** what the normal planner and the ghost planner do with a cursor beyond their reach.
4. **Stage D:** the default key of Toggle rail layer.
5. **Stage D:** where the planner puts supports, worked out from the table in §7 and checked by one drag.
6. ~~**A4, the drag session:** the goal's position and direction at the cursor.~~ Answered (2026-12-24): the end nearest the cursor, among those within reach; no direction (§4 A4, the drag session's results).
7. **Stage C:** what a signal shows in a blueprint or as a ghost (§3.1 item 5), and how the rail block colours are chosen.
8. **Stage B:** the shapes of `stock_connections` and `schedules` for trains, and how turning and flipping write `orientation` (§3.1 item 7).
9. ~~**The user, before A4:** whether the curves in `Train Stuff` were laid with the game's planner.~~ Answered (2026-12-23): every rail blueprint there was designed in the game.

## 11. Not in M5

- A router that plans track across the map, obstacle avoidance, and the map view.
- Trains running: no simulation of moving trains, and no signal states under traffic.
- Legacy 1.1 rails beyond round-tripping (§3.1 item 12 shows what the game does with them).
