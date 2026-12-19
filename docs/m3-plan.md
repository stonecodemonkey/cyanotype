# M3: connections

Goal (from the proposal): pipes and pipes to ground, heat pipes, walls and gates, inserters, drawn as the game draws them among their neighbours, in hand too. **Done when** a smelter column and an overgrowth row look as they do in game.

Each kind is worked out from the game first, as belts were in M2: a test layout built in the game by a scenario (`create_entity`), its screenshots at 64 pixels a tile, and what the game itself says joins what (2.1's `LuaEntity.fluidbox_neighbours`, `wall_neighbours`, `heat_neighbours`; 2.1 has no `fluidbox` or `neighbours`). The designer then draws the same layout and the two are compared piece by piece. The screenshots are game art and stay out of the repo.

## Steps

1. Pipes, pipes to ground, infinity pipes; which connections a crafting machine's recipe opens.
2. Heat pipes.
3. Walls and gates.
4. Inserters.
5. Done check: a smelter column and an overgrowth row against the game.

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
