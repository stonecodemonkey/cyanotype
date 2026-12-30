# An overextended pipeline

Draft 5, 2026-12-30: measured in the game (§2, §3), with the user's answers (§6), reviewed three rounds. **Approved by the
user, 2026-12-30.**

The wish ([backlog.md](backlog.md), found 2026-12-29 while measuring for [pipe-network.md](pipe-network.md)): a pipeline
longer than the game allows should be marked, as the game marks it. Such a pipeline carries nothing: the game stops it and
says "Pipeline overextended".

## 1. What it does

- **A pipeline over the limit is drawn in red with crosses, always:** hovered or not, with alt mode on or off, with
  anything in hand, at every zoom. It appears with the edit that makes the pipeline too long, and goes with the edit or undo
  that mends it.
- **The status bar gives a pipeline's extent,** as the game's tooltip does: "extent 17/320" (§4).
- **It only shows.** Nothing is written to the blueprint, nothing is refused, and there is no setting.

A blueprint can only show its own part of a pipeline. Two blueprints that are each short enough can still make one too long
where they meet in the game, and the designer can't know that. Nor does it follow fluid through mining drills (§2).

How often it will show: no blueprint in the user's library has fluid buildings spanning more than 141 tiles, so none is
marked today. It is for long pipelines drawn in the designer, and for bases copied whole.

## 2. The rule

**A pipeline's extent** is the longer side of the box round the collision boxes of everything the fluid is in. It is not the
length of pipe, and not the two sides added up. A pipeline is overextended when its extent is more than its limit. The
number shown is rounded up: 320 pipes in a row measure 319.58, show as 320 and work; 321 measure 320.58, show as 321 and
don't. (Up, not to the nearest: picture 37 measures 11.49 and shows 12.)

What the fluid is in is what [pipe-network.md](pipe-network.md) §4 puts corners or a line on:

| Counts, with its whole collision box | Doesn't count |
|---|---|
| Pipes, pipes to ground, infinity pipes, tanks | A machine the pipeline only starts or ends at (refinery, chemical plant, pump, offshore pump, pumpjack) |
| Machines the fluid passes through (boiler for its water, steam engine, electromagnetic plant, thruster, ...), even with a pipe on one side only | A valve, for the pipeline at its output |
| A valve, for the pipeline on its plain side | |

The tiles between two pipes to ground count, since the box spans them.

**Nothing in it.** Two machines joined directly, output to input, are a network with nothing the fluid is in. It has no
extent and is never overextended.

**Mining drills are left out,** as they are from the networks: the game opens a drill's fluid connections only on ore that
needs a fluid, which a blueprint doesn't hold. In the game acid passes from drill to drill, so an acid line through a
uranium field can be longer than the designer says, and go unmarked.

**From the game**, by its tooltips ("Pipeline extent") in the pictures of `game-reference\pipe-network`, and from 42 on by
`get_fluid_segment_extent_bounding_box` too (`tools/pipe-network-look`, 2026-12-30, game 2.1.28.4):

| Picture | Laid out | The game says |
|---|---|---|
| 03, 25, 26, 27 | Pipes, a pair of pipes to ground and a tank: 17 by 8 tiles, the last three of the 17 the tank's | 17 |
| 41 | A crossing of pipes, 10 by 7 | 10 |
| 22, 23 | Three pipes at a refinery's input; at its output | 3; 3 |
| 10 | Three pipes, an electromagnetic plant 4 wide, three pipes | 10 |
| 37 | Four pipes and two of those plants | 12 |
| 39 | Four pipes and a boiler 3 wide, nothing past it | 7 |
| 29, 30 | Four pipes on a valve's plain side; at its output | 5; 4 |
| 18 | 341 pipes in a row | 341, overextended |
| 42 | 320 pipes in a row | 320, working |
| 43, 44 | 321 pipes in a row, flat; upright | 321, overextended |
| 45 | An L of 200 by 200 | 200, working |
| 46 to 55 | Pipes, a pair of pipes to ground, a boiler and a tank on one line, a chemical plant taking from it | 341, overextended |
| 56 | Three pipes, a thruster 4 wide, three pipes | 9.58 by 4.49 measured, the thruster in it (no pipe hovered) |
| 57 | Three pipes, a fusion reactor 6 wide, three pipes | 11.58 by 5.80 measured, the reactor in it (no pipe hovered) |
| 11 | Two fluids meeting at a plant; over one line's four pipes | 4, without the plant |

**The limit** is 320: `default_pipeline_extent` in the game's utility constants, read from the data. A mod can give a fluid
box its own, `max_pipeline_extent`, and a pipeline takes the least of "all the fluidboxes that comprise it" (the API's
words). By the table above those are the boxes of what the fluid is in, not of a machine it only ends at. Nothing in the
game or in the user's mods sets one. Only this pipeline's own boxes count: a low limit on a thruster's fuel box says nothing
about its oxidizer pipeline.

**Mixed networks.** Where two fluids meet, the designer shows one network and the game keeps two pipelines (picture 11), so
their extents aren't known. A mixed network gives no extent and isn't marked as overextended. Mending the mix brings the mark up, if
one is due.

## 3. How it looks

The same whether hovered or not, with alt mode or without (pictures 46 to 52):

- each pipe's and pipe to ground's line with crosses, the dashes under the ground, and corners round each tank and each
  machine the fluid passes through, all in red (255, 0, 0), as a mixed network's are;
- a red arrow where a machine is joined, in place of alt mode's blue one (a mixed network's arrows have their fluids'
  colours);
- the building under the cursor has its yellow box in place of the red corners;
- no fluid icons of its own and no red boxes on odd buildings: those mean mixed fluids.

**The two marks.** The game puts its red alert icon (`pipeline_disabled_icon`) on the pipeline at two points: the first pipe
past the limit counted from one end, and the first counted from the other. On a row of 341 that is 20 pipes in from each end
(picture 55, and the small map in 47, 51 and 53); on a row of 321, the last pipe at each end (43). A pump between the two
ends both troubles, if neither part is then too long itself. The designer draws the icon there too, one tile wide, over the
line and under alt mode's icons, and never smaller than 16 pixels. The game's flashes; the designer's doesn't.

Which point, for any shape: along the longer side of the pipeline's box (left to right if the sides are equal), take the
buildings the fluid is in that reach further than the limit from the box's left (or top) edge, and of those the one that
reaches past it by the least; on a tie, the topmost (or leftmost). The other mark is the same from the right (or bottom)
edge. The mark stands at that building's centre. This gives the game's points on both rows. On a bent pipeline, or where a
tank or machine is picked, the game's own choice isn't measured.

**Telling the two faults apart.** The game uses one picture for both, the red drop that already marks mixed fluids here:

| | Too long | Mixed fluids |
|---|---|---|
| The red drop | On the line, at two points | On the edge of the building that doesn't belong |
| Fluid icons and red boxes | No | Yes |
| Arrows | Red | In each fluid's colour |
| Shows | Always | While hovered |
| Status bar | "Pipeline overextended: ..." | "... and ... meet" |

**Zoomed out.** The crosses can't be made out below 16 pixels a tile, and drawing thousands of them is slow. There the
pipeline is one plain red line, never thinner than 2 pixels: along its pipes, straight from end to end under the ground, and
through a tank or a machine from each joined connection to its middle, so that it has no gaps. Hovering changes nothing
about the line there; it only adds the corners and arrows, which the unhovered line leaves out at that size. The two marks stay. A whole 320-tile pipeline only fits on a screen at about 6 pixels
a tile, so this is how it will mostly be found. (The game keeps its sprites down to a smaller size, picture 53, and then
changes to its map, which shows no red, picture 54. The designer keeps the red.)

**Not marked:** a blueprint in hand, the Preview pane of "Set up new blueprint", the library import's pictures,
the still picture in a building's window. They show no networks now either.

## 4. The status bar

While the cursor is over a building with a network, as now, with:

- **One network:** ", extent 17/320" at the end: "Pipeline: water, 16 pipes, 1 tank, extent 17/320".
- **One, overextended:** "Pipeline overextended: water, 341 pipes, extent 341/320".
- **Several:** as now, but an overextended one is always listed, by itself: "Pipelines: water (overextended, 341/320), steam".
  With no known fluid: "Pipelines: no known fluid (overextended, 341/320), steam". A pump between two water lines, one of them
  overextended: "Pipelines: water (overextended, 341/320), water".
- **Mixed, or with nothing in it (§2):** as now, without an extent.

The game gives the extent over pipes, pipes to ground and tanks, and not over machines (pictures 48 to 52). Here a machine
joined to one network gives it too, as it gives that network's fluid and counts.

**The notice.** While any pipeline is overextended, whatever the cursor is over, the status bar has an item of its own: "1
pipeline overextended", "2 pipelines overextended". (The game's alert counts the marks, so 2 for one pipeline.) A click
moves the view, at the same zoom, to a pipeline's first mark, the next click to its second (first is the one that
stands further left, or further up, whichever end it was counted from), then on to
the next pipeline, and round again. Pipelines go by their first mark, left to right, then top to bottom. When an edit
changes where any mark is, the round starts again.

## 5. How it is built

**Data** (`Blueprint.GameData`)

- `Prototypes` reads the default limit. `FluidPort` carries its box's own limit, for mods. A pipe to ground's underground
  connection belongs to the same box and takes the same one.
- `PipeNetwork` gains `Extent` (as measured, not rounded; null when mixed or when `Through` is empty), `Limit`,
  `Overextended` and its two marks (§3). The box is over `PipeNetwork.Through`, which is already the set §2 describes, each
  building by its collision box turned with it (`Placement.Facing`). The limit is the least among the network's own both-ways
  connections.
- `PipeStatus` writes §4's words.

**Rendering** (`Blueprint.Render`)

- `NetworkPicture.Of` takes red lines, dashes and corners from either fault, and keeps the two apart for the rest: arrows in
  their fluids' colours, drops, icons and red boxes for a mixed network; red arrows for an overextended one. It doesn't draw the two marks.
- Alt mode's marks give way to the overextended pictures' arrows as they do to the hover's (`BlueprintCanvas.Replaced`).
- `BlueprintCanvas` gets `Overextended`, a list drawn just before `Network`, in the small-zoom branch too. Each entry has its
  `PipeNetwork`, its picture, and its plain line as one frozen geometry, drawn with a pen sized by the zoom as
  `Scene.RailLines` is.
- `NetworkPicture` keeps its lines and dashes network by network, apart from its drops, arrows and boxes, so that the canvas
  can leave out one network's. From 16 pixels a tile up, the canvas skips an entry the hover's picture
  draws, so that no red goes down twice. Below that it draws the entry's plain line, and leaves out that
  network's lines and dashes from the hover's picture.
- The canvas draws the two marks itself, for every entry, at every zoom, hovered or not: after `Network`, before alt mode's
  icons, at one tile or 16 pixels, whichever is larger. Skipping an entry skips only its picture.

**App** (`Blueprint.App`, `MainWindow.PipeNetwork.cs`)

- One helper sets the canvas's scene and the overextended list together, in place of the places that set `Canvas.Scene`
  now; no scene clears the list. It is given the blueprint the scene was laid out from, since opening another one sets the
  scene before the edit history changes over. The cursor's movements don't touch the list.
  `--time-edits` goes through the same helper, with a line of its own for it, or its budgets would miss this work.

**Speed.** Networks are worked out only on a hover now, and this needs them after every edit. So a cheap test comes first:
the box round the collision boxes of every building with a fluid connection, taken while the scene is laid out. If its longer side is within the
least limit in the data, nothing can be overextended and no network is worked out. That is every blueprint in the user's
library, whose edits then cost what they do now. Budgets, measured with `--time-edits`:

- a blueprint within the limit: no measurable change to an edit;
- one past it, with 5,000 buildings: under 10 ms more an edit;
- drawing an overextended pipeline of 2,000 pipes: under 3 ms a frame at any zoom.

## 6. Decided by the user, 2026-12-30

1. **The notice** in the status bar (§4), with a click that moves the view: yes. (Where to was then thought to be the ends.)
2. **The extent for every pipeline** hovered, not only the overextended ones: yes, as the game does.

## 7. Steps

1. The game run: done (§2, §3). Its pictures are 42 to 57.
2. The review: three rounds, and the user's approval: done.
3. The data, the rule and the words, with tests.
4. The drawing, the status bar, and the notice.
5. The check: a designer screenshot beside the game's for pictures 42 to 55, `--time-edits`, and the user's own try.

**Tests**

- Every row of §2's table of pictures, laid out the same way, gives the game's number.
- 320 and 321; upright and flat; the L; a limit lowered by one box in the line, and by a machine at its end, which must not
  count.
- A thruster with a low limit on one fluid's box: only that fluid's pipeline takes it.
- The two marks: on rows of 321 and 341, flat and upright, at the game's points; on an L with a side over 320; on a tie;
  the first and second on a row more than twice the limit.
- Two chemical plants joined output to input: no extent, not marked.
- A machine at the end doesn't count, and one the fluid passes through does, turned each way.
- Removing one pipe from the middle of a 341 line clears it, and undo brings it back.
- A mixed network over the limit isn't marked.
- A blueprint within the limit never works its networks out.
- Every line of text in §4, the notice's too, and the order its clicks go round, with two pipelines and
  after an edit.

## 8. Left out

- Suggesting where to put a pump, which is how such a pipeline is mended: it ends one pipeline and starts another.
- The alert icon's flashing.
- A warning while a pipe is still in hand.
- Fluid through mining drills (§2).
- Refusing the edit: the game doesn't.
- Marking a stored blueprint in the library's tree.

## 9. As built, 2026-12-30, tested by the user

`PipeNetwork.Extent`, `Limit` and `Marks`, and `PipeNetworks.Overextended` (GameData); `OverextendedPipeline` and
`BlueprintCanvas.DrawNetworks` (Render); `ShowScene`, which sets the canvas's scene everywhere, and the notice
(`MainWindow.PipeNetwork.cs`).

- **Against the game's answers** (`PipelineExtentTests`): every row of §2's table that says an extent, and the marks on
  straight rows, are the same.
- **Against the game's pictures:** 46, 47, 50 and 55 side by side: lines, dashes, corners, arrows and the mark are the same,
  but for the boiler's icons in alt mode, which it has none of without a recipe ([backlog.md](backlog.md)).
- **An entry's picture and plain line are made when first drawn,** and the plain line joins straight runs into one stroke.
- **Speed** (`--time-edits`, with Factorio running beside it): within the limit, 0.7 ms an edit for 4,929 buildings. Past it,
  with 4,965 buildings, 1,965 of them one pipeline: 10 to 12 ms an edit, so about at the budget of 10 or a little over;
  drawing it, about 3 ms a frame close up and nothing that can be measured zoomed out.
