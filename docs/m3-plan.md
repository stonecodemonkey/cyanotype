# M3: connections

Goal (from the proposal): pipes and pipes to ground, heat pipes, walls and gates, inserters, drawn as the game draws them among their neighbours, in hand too. **Done when** a smelter column and an overgrowth row look as they do in game.

Each kind is worked out from the game first, as belts were in M2: a test layout built in the game by a scenario (`create_entity`), its screenshots at 64 pixels a tile, and what the game itself says joins what (2.1's `LuaEntity.fluidbox_neighbours`, `wall_neighbours`, `heat_neighbours`; 2.1 has no `fluidbox` or `neighbours`). The designer then draws the same layout and the two are compared piece by piece. The screenshots are game art and stay out of the repo.

## Steps

1. Pipes, pipes to ground, infinity pipes; which connections a crafting machine's recipe opens.
2. Heat pipes.
3. Walls and gates.
4. Inserters.
5. Done check: a smelter column and an overgrowth row against the game.

## The game's build modes

Checked in the game (2.1, 2026-12-19) with `build_from_cursor` and `build_blueprint` in each `defines.build_mode`, over water, a tree, a rock, a pipe, a wall, chests, a belt, and off a platform's foundation, with everything researched (with nothing researched no terrain is laid at all). The game's own words: Shift+click is *Build ghost*, the force build; Ctrl+Shift+click is *Super-forced build*: "Automatically builds terrain under entities where needed and marks colliding entities in the way for deconstruction."

| In the way | Click (normal) | Shift+click (forced) | Ctrl+Shift+click (super-forced) |
|---|---|---|---|
| Water, empty space | refused | ghost, with landfill or foundation ghosts under it | the same |
| Tree, rock | refused | ghost; the tree or rock marked for deconstruction | the same |
| Another building (a chest on a pipe, a machine on a chest) | refused | refused | ghost; the building marked for deconstruction |
| Same fast-replace group, by hand (gate on wall, iron chest on wooden) | replaced at once | ghost; the old one marked for deconstruction, or an upgrade order (same type) | the same |
| Same fast-replace group, in a blueprint | left out | left out | ghost and deconstruction, or an upgrade order |
| The same building, the same way | stays | stays | stays |

So terrain comes with Shift already (the designer's Shift+click lays foundation as the game does), and Ctrl+Shift adds one thing: what's in the way goes. Chests need gravity (`surface_conditions`), so none go on a platform in any mode.

Super-forced build overrides no placement rule (checked in the game the same day, as the user expected): a thruster on Nauvis (pressure), an offshore pump on dry land (its tile rule), a chest on a platform (gravity) or a rocket silo on one (pressure), each over a building, is refused, and the building under it stays unmarked; a machine over the hub, which can't be deconstructed, is refused. Where the building could go, everything in the way is marked, three chests under an assembler as well as one, together with landfill or foundation laid under it. In a blueprint, the parts that can't go are left out and what's under them stays; the rest is built. A belt over a belt facing another way is rebuilt (ghost and deconstruction); an inserter is turned where it stands.

**In the designer (2026-12-19, in test):** Ctrl+Shift+click is super-forced build, with a building in hand, along a drag, and with a blueprint in hand. It has no robots, so "marked for deconstruction" means removed, in the same step of undo as the building, and the hand shows them gone before the click. It removes only where the building could go once they are (every rule of the surface holds, foundation laid as Shift lays it), and only when all of it can be removed (not the hub: no `minable`). A pole placed so takes its copper wires among the poles that stay. Shift and Ctrl change the hand's preview as they are pressed and let go.

## Built

- **Step 1, pipes (2026-12-19, tested by the user):** three captures in the game: rows and columns of 2 to 7 pipes from even and odd tiles, the four corners, the four T's, a cross, pipes to ground in pairs, alone and beside pipes, a pump, an infinity pipe, a storage tank, and machines with recipes, each with a pipe on every connection and again bare.
  - **Shapes:** a pipe takes the picture for the ways it joins its neighbours (`PipeShapes`): the names say where the pipe goes (`ending_up` joins upwards, `t_up` left, right and up); a pipe joining nothing is `straight_vertical_single`. A pipe joins a neighbour when an open connection there points back at it, of a category they share (`connection_category`: a fusion reactor's plasma joins no pipe).
  - **Windows:** a straight pipe shows its window where x + y is odd, and beside anything along its line that isn't a straight pipe the same way (an end, a corner, a T, a pipe to ground, a machine), so a run always shows a window next to where it ends. Every straight pipe in the captures follows it.
  - **Pipes to ground** draw their own picture for their direction; a pipe beside one's side doesn't join it.
  - **Which connections a recipe opens** (`FluidPort.Opens`), from the game's own neighbours: with no recipe all of them, except on machines that have none without a fluid recipe (`fluid_boxes_off_when_no_fluid_recipe`: assemblers 2 and 3, foundry, electromagnetic, cryogenic and biochamber). With a recipe, each kind (inputs, outputs) opens if the recipe has a fluid of that kind: the boxes its fluids name (`fluidbox_index`, from 1 among boxes of the kind: basic oil processing opens the refinery's second input and third output only), or else every box of the kind (plastic opens both of a chemical plant's inputs, neither output). This replaces M2's guess, "as many as the recipe has fluids, first ones first", which was wrong both ways. A chemical plant or refinery still draws pipe ends on its closed connections; the other machines have none there.
  - **In hand:** a pipe in hand takes its shape among the pipes there, and placed pipes and machines it would join are shown as they would become (a pipe's new shape, the windows beside it, a machine's pipe end gone), as belts were.
  - **Pipes to ground pair in hand,** as underground belts do (from the user's test, 2026-12-19): one placed with its open end facing an unpaired pipe to ground of the same kind within reach (`max_underground_distance`, 10), facing the same way, turns end for end to become its other end, and the hand shows it before the click; and a drag lays pairs at full reach, as the game does (the user): the entrance where it starts, its exit as far along as the pair can span (5 tiles for the yellow underground belt, 10 for the pipe to ground), the next entrance on the spot after it, nothing between; let go early and only the entrance stays. Each spot along a drag now pairs where it stands, for belts too (a fast drag copied the pairing worked out at the cursor).
  - The designer's drawing of the three layouts matches the game's screenshots piece for piece, windows included. 33 tests (the recipe cases as the game joined them, shapes, windows).
- **Step 2, heat pipes (2026-12-19, tested by the user):** one capture in the game (295 buildings, what joins what from `heat_neighbours`): rows and columns of heat pipe, 25 small loops, every shape, nuclear reactors bare, with three pipes and side by side, heating towers bare and with two pipes, heat exchangers each way, bare, with a pipe on the connection and with one beside its side.
  - **Shapes:** the same rule as pipes, under the heat pipe's own names (`connection_sprites`: `single`, `corner_right_up`, ...), no windows (`PipeArt.ReadHeat`). Straight pieces and corners come in six variations; the game showed the first everywhere except the last pieces built (it picks one as a pipe is laid and goes back to the first when a neighbour changes its shape), so the designer draws the first.
  - **What joins:** heat joins only heat (a heat pipe never joins a fluid pipe). A reactor joins pipes only at its 12 connections and joins a reactor beside it; a heating tower at its 4; a heat exchanger only at its one connection, never by its side (`heat_buffer.connections`, or `energy_source.connections` for a heat energy source).
  - **Patches:** a reactor or heating tower draws a short stub on each connection nothing joins and a longer one where something does (`connection_patches_disconnected`, `_connected`: one variation per connection, on the connection's own tile); a heat exchanger draws its end piece (`pipe_covers`) below a connection nothing joins.
  - **In hand:** a heat pipe takes its shape among the pipes there, and the reactor's patch shows as joined before the click.
  - The designer's drawing matches the game's screenshot piece for piece. 4 tests.
- **Step 3, walls and gates (2026-12-19, in test):** two captures in the game (321 buildings, what joins what from `wall_neighbours`): lone walls, rows and columns of 2 to 7, the four corners, the four T's, a cross, squares of 2×2, 3×3, 2×4 and 4×2, gates each way alone, in walls along and across their line, in runs of 1 to 3, at a wall's corner, two deep in a thick wall, and touching a wall on one side.
  - **What joins:** walls join walls on all four sides (of the same `visual_merge_group`); a gate joins walls and gates along its own line only: a gate facing north or south stands in a wall running up and down, one facing east or west in a wall running across. Walls don't join chests or pipes.
  - **A wall's picture** follows the walls to its right, below and to its left (`WallArt.Name`); one above changes nothing (the wall above reaches down over it). Gates don't count: a wall beside a gate it joins draws its own picture as if the gate weren't there, then a patch towards the gate (`gate_connection_patch`) and a red light (`wall_diode_red`, a glow the screenshots show by day).
  - **Squares:** where four walls make a square, the filling (`filling`) lies on the corner they share, half a tile up; the game draws it over the top two walls and under the bottom two, so the square's top-right wall draws it (found by matching its pixels in the screenshot).
  - **Gates:** closed, frame 0 of `vertical_animation` or `horizontal_animation`; an upright gate with a wall or gate joined below draws `wall_patch` reaching down onto it.
  - **Variations** are random in the game: the same walls built in the same order elsewhere, or in reverse, came out different. A blueprint doesn't keep them, so the designer picks one by the wall's tile (`WallArt.Variation`), the same each time. Shadows shared by every variation (`repeat_count`) are now read as one.
  - **In hand:** a wall or gate takes its picture among the walls there, and placed walls it changes are shown as they would become (shape, filling, a gate's patch and light).
  - **Fast replace** (from the user's test: in the game a gate dropped on a wall replaces it): a building placed by hand on one of the same `fast_replaceable_group` and the same footprint replaces it, in one step of undo (a gate on a wall, an iron chest on a wooden one, a fast belt on a belt); the same building facing the same way stays. One of its own type keeps the old one's settings and wires. The hand shows it without the red, and the old building gone from under it. A pasted blueprint doesn't replace, as in the game.
  - Not done: walls by water (`water_connection_patch`), gates over rails (M5), a wall's circuit connector.
  - The designer's drawing matches the game's screenshots piece for piece, except the random variations. 16 tests.
