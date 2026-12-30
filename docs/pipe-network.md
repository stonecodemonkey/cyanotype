# A pipe's network under the cursor

Draft 5, 2026-12-29: measured in the game (§3), with the user's answers (§6), reviewed three rounds. **Approved by the user (2026-12-29)**. Built and tested by the user, 2026-12-29 (§9).

The wish (the user, 2026-12-29): hovering over a pipe should show the pipe network.

What prompted it: a supercapacitor plant takes electrolyte at both of its inputs. One of them touched the holmium solution
pipe, so the plant joined the two lines, and nothing on the canvas showed it.

## 1. What it does

| The cursor, nothing in hand | What shows |
|---|---|
| Over a pipe, pipe to ground or storage tank | The network it is in |
| Over a machine, pump, boiler, thruster or anything else with fluid connections | Each network one of its open connections is joined to, each in its own fluid's colour |
| Over anything else; anything in hand or on the cursor; mining; a planner or a copy tool; "Set up new blueprint" open | As now |

A connection with nothing joined to it shows nothing: a plant standing alone looks as it does now, and so does a single pipe.

It only shows. Nothing is written to the blueprint, and nothing stays once the cursor moves off. "Nothing in hand" is the
rule a beacon's area uses ([beacon-area.md](beacon-area.md) §1): no wire, item or copied settings either.

The game has this too: "Show fluid pipeline visualization when selected: when hovering over an entity, show that entity's
fluid pipelines", on by default since 2.1.24. The designer looks the same and shows more (the user, 2026-12-29):

| | The game | The designer |
|---|---|---|
| Alt mode off | Nothing | Shows |
| Over a refinery, chemical plant or pump, which fluid doesn't pass through | Nothing | Each network joined to it |
| Over a ghost, the nearest thing to a blueprint | Nothing | Shows: everything here is a blueprint |
| Two fluids meeting | Two networks, with a red drop where they clash | One network, marked (§6) |

## 2. What belongs to a network

A network is every fluid connection that fluid can reach from the one under the cursor. It spreads in three ways.

Everything here about inputs and outputs reads the connection's own `flow_direction` (`input-output` when it names none).
It is never the fluid box's `production_type`, which is what `FluidPort.Flow` holds: a steam engine's box is an `input`, and
steam still passes through it.

**Between neighbours.** Two open connections that face each other on touching tiles and share a connection category, unless
both are `input` or both are `output`. Which connections a recipe opens is `FluidPort.Opens`: a recipe with one fluid opens
every input. Heat connections (`FluidPort.Heat`) are not fluid and stay out.

**Underground.** A pipe to ground and its other end: the nearest one along its line, within its reach (10 tiles), that
faces the opposite way and shares a category. One in between that faces the same way as the first blocks it; one lying
across doesn't. Empty space or lava on any tile between the ends breaks the pair. In a blueprint that means a space
platform with a tile between them that has no foundation. Whether it is a platform is the value the scene was built with,
which follows the surface the user picked. A blueprint with no foundation at all, such as a hub copied without its tiles,
says nothing about gaps, so there nothing is broken.

**Through a building**, between connections of one fluid box that are both `input-output`:

| Building | Fluid passes through |
|---|---|
| Pipe, pipe to ground, storage tank, infinity pipe | Yes, between all its connections |
| Boiler and heat exchanger (water), steam engine and turbine, flamethrower turret | Yes, from side to side |
| Boiler and heat exchanger (steam) | No: an output |
| Thruster; fusion reactor | Yes, each fluid by itself |
| Fusion generator | No: of its nine connections, two take plasma in, five pass plasma on, two give hot fluoroketone |
| Electromagnetic plant | Yes, between inputs that carry the same fluid, and between outputs that do |
| Assembling machine, chemical plant, refinery, foundry, biochamber, cryogenic plant | No: their connections are `input` or `output` only |
| Pump | No: a network ends on each side |
| Valve | Its plain side is part of that side's network; its output side is another |
| Offshore pump, pumpjack | No: one connection |

The electromagnetic plant's row is the case that prompted this. With a one-fluid recipe (supercapacitor, superconductor,
processing unit, quantum processor, ...) the recipe merges its two input boxes into one, so they are one stretch of pipeline.

Mining drills' inputs stay out, as they do now: the game opens them only on ore that needs a fluid.

**Turned, mirrored and flipped.** H and V move a machine's connections: a chemical plant making sulfur takes water on the
left, and after H on the right. The network uses each building's direction and mirror through `FluidPort.Place`, which now
agrees with the game for every building (§3).

**The fluid.** A blueprint holds no fluids, so the designer works the fluid out from the connections joined to the network:

- a crafting machine's, by its recipe (`RecipeFluids.FluidFor`);
- a fluid box's fixed `filter` (a boiler's water and steam, a thruster's fuel);
- a pump's `fluid_filter`, for the networks on both its sides;
- an infinity pipe's `infinity_settings.name`.

None of these gives a network without a known fluid. Two different ones give a mixed network (§6).

## 3. What the game answered

Unattended runs, 2026-12-29, game 2.1.28.4. Pictures and answers are in `game-reference\pipe-network`, outside the repo.

**The rules** (`tools/pipe-network-probe`, headless: every building with fluid boxes, with every fluid recipe it makes, read
with `get_fluid_segment_id` and `get_fluid_box_pipe_connections`). §2 is what it gave. In particular:

- An electromagnetic plant with one input fluid is one pipeline from side to side; with two, two. Its two outputs are one.
- A chemical plant with one input fluid still has two separate pipelines at its inputs.
- Pipes to ground: joined 10 tiles apart, not at 11. Over empty space or lava, not joined; over water, joined.
- Outputs face to face, and inputs face to face, don't join.
- Plasma has two categories, `fusion-reactor` and `fusion-generator`. A reactor's four plasma connections have the first, a
  generator's five plasma outputs the second, and its two plasma inputs both. So a generator takes plasma from a reactor or
  from the generator before it, and generators side by side don't join. Tried on every one of them with a made-up plasma
  pipe, as the game has none.

**Every direction and flip** (the user's request). All 28 buildings with fluid boxes, without a recipe and with each fluid
recipe, facing each way, mirrored and not, as they are and after the game's own H and V: 3,600 states, with a pipe tried at
each connection. `FluidPortGameCheck` compares the place, way and fluid of every connection, and what H and V turn each
building into: 0 differences, after two faults were corrected. (The offshore pump's flips are left out: the game refused
them for want of a shore.) What each connection joined, and which pipeline it was in, is in the results too, for §7's test.

- **A flipped pumpjack** had its connection on the wrong side in the designer. A pipe drawn as joined there wasn't, in game.
- **A cryogenic plant with two fluids** (sulfur, lithium, fluoroketone, solid fuel from ammonia, ammonia rocket fuel) had the
  wrong fluid in alt mode at two of its three inputs. The game keeps a fluid's boxes together, and the first fluids take the
  boxes left over: `fluid = rank × fluids ÷ boxes`, rounded down. Checked on a made-up machine with five inputs too.

**The look** (`tools/pipe-network-look`: 41 pictures of the game's window, the building under the cursor chosen by script).
§4 is what they show.

Not measured: whether the game refuses a player's own hand where two fluids would meet; the network of a filtered pipeline
with no fluid in it; whether the pipe ends between two inputs, or two outputs, face to face look different from joined ones.
The designer draws those as joined, and this feature leaves that drawing alone.

## 4. How it looks

As the game's pictures show, over the buildings and the wires, and under alt mode's icons:

- **Pipes:** a thin line along each pipe's middle, in its shape: the `*_visualization` picture for the shape the pipe is
  drawn with. A pipe to ground has one for each direction (`visualization`), ending in a round dot.
- **Underground:** a dashed line from one end to the other: `fluid_visualization_connection_underground` on each tile
  between, turned a quarter for a run from east to west (the picture is upright).
- **Any other building the network goes through:** a tank, a valve on its plain side, a machine the fluid passes through.
  Four corners round its selection box, in the network's colour. The art is the game's white box, `train_visualization`,
  tinted; the yellow one can't be. A building where the network only ends has none.
- **Arrows,** on the edge where a machine is joined to a pipe or to another machine, in the network's colour: one, pointing
  the way the fluid goes (`fluid_visualization_connection`), or two, one each way, where the machine's connection is
  `input-output` (`..._both_ways`). Between two machines there is one set, and the two-way one wins.
- **No arrow** at a connection with `hide_connection_info`: every one of a pipe's, a pipe to ground's and a tank's, a pump's
  input, and a valve's plain side.
- **A connection with nothing joined to it** keeps alt mode's blue arrow, though its building is in the network.
- **A valve's output arrow** takes the network's colour from either side, as the game's does.
- **The building under the cursor** keeps its usual yellow box in place of coloured corners.
- **Colour:** worked out from the fluid's `base_color` as hue, saturation and value: saturation less 0.1, not below 0, and
  value 0.8. Measured on nine fluids, pale ones too, to within one step of 255. Steam, crude oil and lithium brine all come
  out (204, 204, 204). Grey, (127, 127, 127), when no fluid is known. The game's pictures are white and grey, and take it
  as a tint.
- **Alt mode's blue arrows** give way to the coloured ones, connection by connection. The fluid icons stay.
- **Zoomed out:** the same pieces, smaller. Very far out the game changes to its map; the designer keeps the pieces.

A mod's pipe without these pictures gets a plain line of the same width in its colour.

## 5. How it is built

**Data** (`Blueprint.GameData`)

- `FluidPort` gains `FlowDirection`, the box's fixed `Filter`, `Box`, which fluid box of the building it belongs to, and
  `HidesInfo` (`hide_connection_info`).
- The pipe to ground's underground connection gets its own field on `EntityInfo` (its way, reach and categories). It must
  not go into `Ports`: everything there is treated as a connection to the next tile, so the pipe behind would draw as joined.
- The visualization pictures, the tinted corners' art, and a fluid's colour.
- `PipeNetworks`: a pure class, tested without a window. It is given each building's placed, open connections and the
  tiles without foundation, and gives each connection's network: buildings, joins, underground runs, fluids,
  and for a mixed one its odd connections. The rule for
  two connections joining is here.

**Rendering** (`Blueprint.Render`)

- `Scene.PortsOf` already places every connection and says which are open. The scene hands that to `PipeNetworks`, less the
  heat connections. How pipes and pipe ends are drawn (`Scene.Joins`) doesn't change.
- `BlueprintCanvas` gets a `Network` property, drawn just before `DrawAlt`, and also in the branch for small zooms, which
  returns before that point.
- `AltMark` says which connection an arrow is for, so `DrawAlt` can leave out the ones the network replaces.

**App** (`Blueprint.App`, a new `MainWindow.PipeNetwork.cs`)

- A call in `UpdateCursorBoxes`' hover branch, beside `AddBeaconHover`, with the same conditions. Every other path through
  `UpdateCursorBoxes`, the early return for "Set up new blueprint" included, clears the network and its status text.
- The status bar gets an item of its own. `MessageText` holds the results of edits and why a building is tinted, and
  sharing it would overwrite them.

**Speed.** The networks are worked out once for each `Scene`, the first time one is needed. Setting the network that is
already shown does nothing. The canvas redraws on each move over a building as it does now, for the yellow box. The budget,
on the 4,695-entity platform: under 20 ms to work out all its networks, and under 2 ms more a frame with the largest shown.

## 6. Decided by the user, 2026-12-29

1. **Mixed fluids are marked** while hovering. How, for approval, since plain red is nearly electrolyte's own colour and a
   red box on every building wouldn't say which one is wrong:
   - **the network** in the game's red with crosses, which it uses for a pipeline that can't work: `*_disabled_visualization`
     tinted (255, 0, 0). Its corners and undergrounds take the same red;
   - **each connection that says which fluid it carries** shows that fluid's icon, in alt mode or not, and its arrow in that
     fluid's own colour;
   - **the odd ones out** get the game's red drop (`fluid_mixing_icon`) on that connection, as the game marks a clash: one
     tile wide, centred on the building's edge, under the arrow. Their building gets a red box (`not_allowed`) in place of
     its corners.
   The odd ones are found stretch by stretch, so that the building where the lines meet is the one marked. A stretch is what
   pipes, pipes to ground, tanks and other buildings that name no fluid join together; it ends at every connection that names
   a fluid. Two machines joined directly are a stretch of their own. Where a stretch's connections name different fluids, the
   odd ones are those with a fluid other than the one most of them name; on a tie, all of them. Only joined connections
   count. An infinity pipe with a fluid set counts once on each stretch touching it, and its icon and drop go at its centre.
   The building under the cursor keeps its yellow box, and its drop shows. Over a building joined to several networks, only
   the mixed ones are marked.
2. **The fluid is named** in the status bar:
   - one network: "Pipeline: electrolyte, 20 pipes, 1 tank, 4 machines". Pipes are pipes, pipes to ground and infinity
     pipes; machines are every other building joined to it, the ones it ends at included. A count of none is left out, and
     one is singular;
   - no known fluid: "Pipeline: no known fluid, 20 pipes". Among several networks, those are left out, unless none is
     known: "Pipelines: no known fluid";
   - mixed: "Pipeline: electrolyte and holmium solution meet, 20 pipes, 4 machines", all of them named;
   - over a building joined to several: "Pipelines: water, crude oil, petroleum gas", each fluid once, a mixed one as
     "electrolyte and holmium solution meet".
3. **No setting** to turn it off, as with beacon areas.
4. **With a pipe in hand,** nothing for now.
5. **More than the game shows:** the table in §1 stands. Every building with a fluid connection is tested flipped with H and
   V (§3).

## 7. Steps

1. The game runs (§3): done. The two faults they found: corrected, with tests.
2. The review: three rounds, and the user's approval: done.
3. The data and `PipeNetworks`, with tests.
4. The drawing and the hover; the mixed marks and the status bar.
5. The check: a designer screenshot beside the game's for each case of §3, and the user's own try.

**Tests**

- Every row of §2's table, on the real game data. By name: steam engines in a row, boilers side by side, a fusion reactor
  joined to a generator, generators end to end and side by side, two chemical plants input to input and output to output.
- **Every building with a fluid connection, each way, mirrored, and flipped with H and V, with each fluid recipe:** a pipe put
  at each connection, and the network's buildings and fluid at every one compared with the game's answers: what it
  joined, and which connections share a pipeline. Skipped unless
  `BPD_PIPE_CHECK` names the results, which stay outside the repo; `FluidPortGameCheck` does this for the connections now.
- The run's other cases, building by building, but for "meet built", where the game keeps the two pipelines apart and the
  designer shows one mixed network.
- Pipes to ground: nearest partner, one past the reach, one in between facing the same way, one lying across, a gap in a
  platform's foundation, a hub with no tiles. A pipe behind a pipe to ground still draws unjoined.
- The case that prompted this: a supercapacitor plant with electrolyte on one input and a holmium solution line touching
  the other gives one network with two fluids. With that line passing the plant by pipe to ground, it gives two networks.
  With two buildings naming holmium solution on that line, the drop is on the plant's connection to it and nowhere else.
- The same plant flipped with H and with V, so that the line touches or misses.

## 8. Left out

- How much fluid there is, and how fast it flows: a blueprint holds neither.
- The game's "Visualize pipeline" tick box and hotkey, which keep a network showing after the cursor leaves.
- A blueprint in hand.
- Heat networks.
- The 320-tile limit ([backlog.md](backlog.md)). The game always draws such a pipeline in red with crosses, hovered or not.
  Once that is built, the drops and boxes tell a mixed network from an overlong one.
- The hand's own pairing of pipes to ground, which doesn't look for gaps in the foundation.

## 9. As built, 2026-12-29

`PipeNetworks` and `PipeStatus` (GameData), `NetworkPicture` (Render), `MainWindow.PipeNetwork.cs`. `FluidPort.Placed` took over
`Scene.PortsOf`.

- **Against the game's answers** (`PipeNetworkGameCheck`): every building each way, mirrored and flipped, with each fluid
  recipe, and the probe's layouts: 0 differences. The probe gives a valve's output its box's segment number, though the pipe
  there is on another pipeline; the test goes by that pipe's own.
- **Against the game's pictures:** 21 of §3's cases, side by side: where the game draws a network, lines, dashes, corners, arrows and
  colours are the same; §1's table and §6's marks differ by design, as does a pipeline whose fluid no building says (grey).
  What differs was so before: a machine without a recipe (boiler, steam engine, fusion reactor) has no blue arrows or fluid
  icons in alt mode, and the fusion reactor's links aren't drawn ([backlog.md](backlog.md), "Looks and alt mode").
- **Speed** on the 4,695-entity platform (`--time-edits`): all networks in 6 ms (16 ms the first time); the largest one, 112
  buildings, adds 1 ms a frame.
