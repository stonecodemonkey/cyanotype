# Poles' areas, who powers what, and roboports' networks

Draft 3, 2027-01-01, corrected from the game itself (section 5) and two reviews. **Approved by the user (2027-01-01), with the in-hand extras of section 1. Built and tested by the user (2027-01-01).**

The wish (the user, 2027-01-01), as the game does it:

- the cursor over any power pole shows its area of effect;
- the cursor over any powered building highlights the pole or substation it is connected to;
- the cursor over a roboport shows lines to the other roboports it is connected to, its logistic coverage and its construction coverage.

## 1. What it does

| The cursor | What shows |
|---|---|
| Over a placed pole, nothing on the cursor | The area it powers, and a blue box round each building it powers |
| Over a placed building that uses or makes electricity, nothing on the cursor | A blue box round each pole whose area reaches it |
| Over a placed roboport, nothing on the cursor | Its whole network: the logistic areas (orange) and construction areas (green) of every roboport joined to it, straight or through others, and a dashed line between each two that are joined. And its poles' blue boxes, since it uses electricity |
| A building that uses or makes electricity in hand | The area of every placed pole |
| A roboport in hand | The same, and every placed roboport's areas, its own, and a dashed line to each it would join |
| A logistic chest in hand | Every placed roboport's areas |
| Anything else in hand or on the cursor, a planner or a copy tool, mining, "Set up new blueprint" open, a key scrolling the view | As now |

It only shows: nothing is written to the blueprint, and there is no setting. "Nothing on the cursor" is as for beacons ([beacon-area.md](beacon-area.md) section 1). The building under the cursor keeps its yellow box and whatever else it shows now (a beacon its area, a turret its range, an inserter its marks); these come on top of that.

With a pole in hand the designer already shows its area, the placed poles' areas and a blue box round each building it would power. That stays as it is, its colour too.

## 2. Poles and what they power

- **The area** is a square round the pole's `position`, `supply_area_distance` tiles each way: small 2.5, medium 3.5, big 2, substation 9. Quality adds to it through `MachineSettings.PoleAt`, as for a pole in hand (a legendary medium pole: 8.5, as in the game). The API's most is 64, which `PoleAt` doesn't hold to yet: it will.
- **Powered** means the building's collision box, turned with the building, overlaps the area. Measured: 321 placements. Inserters or assembling machines stood round each of the four poles and a legendary medium one; steam engines and recyclers, facing north and east, round the normal medium pole. The rule agrees with every one.
- **Edges that only touch** can't arise with the game's buildings on their tiles. Taken as not overlapping, as for beacons.
- **Which buildings:** those whose `energy_source` is electric, makers as well as users (`EntityInfo.Electric`): solar panels and accumulators were pictured. Power switches have no energy source, so they get no box.
- **More than one pole** reaching a building: each gets a box, whether or not they are on one network (pictured both ways).
- **No pole in reach:** only the yellow box, as now.
- **Space platforms** power everything without poles, but a blueprint doesn't say where it is for, and poles can be in one. A pole in the blueprint is marked there like anywhere else.

## 3. Roboports

- **Areas:** squares round the `position`: `logistics_radius` 25 tiles each way, `construction_radius` 55. Quality doesn't change them (asked at legendary).
- **Joined:** two roboports are joined when their connection squares meet: each way, x and y, they stand no farther apart than the two `logistics_connection_distance` added together. Where a prototype has none it is its `logistics_radius`, so for the game's roboport 25 + 25 = 50. Measured at 46 to 54 along x, along y and on the diagonal: joined up to and including 50, not at 51. Two roboports with different distances (mods) couldn't be measured; the sum is assumed.
- **The network** is every roboport reached from this one by such joins. A roboport that isn't joined shows nothing, even where the areas overlap.
- `draw_logistic_radius_visualization` and `draw_construction_radius_visualization`: when false, that roboport's area isn't drawn (mods; from the API's page, not pictured).
- Power and robots aren't looked at: a blueprint holds neither.

## 4. How it looks

Measured in the game's pictures:

| | The game's | Strength |
|---|---|---|
| A pole's area (`radius_visualisation_picture`) | (55, 85, 217) blue | 28% |
| Logistic area (`logistic_radius_visualization`) | (255, 136, 0) orange | 35% |
| Construction area (`construction_radius_visualization`) | (131, 217, 55) green | 35% |
| Boxes round poles and powered buildings | the cursor box `electricity`, already used here | |
| Lines | `utility-sprites`' `short_indication_line`, one picture a tile long: a dash 20 pixels long and about 7 thick, a gap of 12, at 32 pixels a tile. The dashes' middles stand at whole tiles from one end and aren't stretched to fit, on diagonals too | the picture's own |

- **Areas that overlap stay even:** all the orange is one shape and all the green another, with no edge line.
- **Orange takes the place of green** where they overlap; they don't mix. So the green shape has the drawn orange cut out of it.
- **Depth:** areas on the ground, under buildings and shadows, where beacons' areas go. Lines run from the middle of one roboport to the middle of the other, over the buildings, with the boxes.
- **The lines keep one size on screen** at every zoom (the user's choice after trying it, 2027-01-01; the game's grow and shrink): dashes 15 pixels long and 5 thick, gaps of 9, the game's own size at 24 pixels a tile.
- **Zoomed out to footprints, the lines go,** as in the game (the user, 2027-01-01): below 9.6 pixels a tile, where the designer stops drawing buildings' pictures. The areas and boxes stay.
- **Buildings keep their detail down to 9.6 pixels a tile** (the game's zoom 0.3, the furthest pictured; the user, 2027-01-01: in the game two roboports 50 tiles apart are seen in detail, almost three north to south). It was 24, set for speed in M0.
- The lines are drawn as plain yellow dashes with an orange edge, the colours of the game's picture, so they need no game file.

## 5. What the game does: seen

`tools/power-robots-look` ran unattended on 2027-01-01: 350 placements asked through the game's own API (`electric_networks`, `logistic_cell`) and 25 pictures, no errors. The answers (`rules.json`) and pictures are in `game-reference\power-robots`.

Also seen; the last three were added at the user's choice, the first was left out (section 7):

- A logistic chest in reach of the roboport gets a blue box too. Over such a chest, the game shows the roboport's areas and a box round the roboport.
- A roboport in hand shows every placed roboport's areas, its own, and lines to those it would join.
- A logistic chest in hand shows every placed roboport's areas.
- A building that uses electricity in hand shows every placed pole's area.

## 6. How it is built

- **In hand:** `AddPowerAndRobotsHand`, where beacons' and turrets' are; what the building would replace is left out. How blue mixes with orange under a roboport in hand wasn't pictured: blue goes on top. Lines between roboports already placed aren't drawn then: the picture had none to show.
- **Green round orange:** `AreaCut`, tested tile by tile. WPF's own cut took 9 ms on each move with 50 roboports.
- **Data:** `EntityInfo.Robots`, a new `RoboportInfo(Logistic, Construction, Connection, DrawLogistic, DrawConstruction)`, null for everything else.
- **Rules,** pure functions in GameData, tested without a window: `PowerReach.Area(pole)` and, for powered, the overlap test beacons use (`BeaconAreas.Reaches`), which also takes the place of the one written out for a pole in hand in `UpdateCursorBoxes`; `RoboportNetworks.From(index)` gives the roboports and the joined pairs.
- **App:** `MainWindow.PowerAndRobots.cs`, called where `AddBeaconHover` and `AddRangeHover` are, with the same check for an empty cursor.
- **Drawing:** the canvas gets the coloured shapes as it gets the turrets' ranges (a brush and a shape, drawn in `DrawAreas`), and a list of lines drawn with the cursor boxes, each line by itself with a dashed pen (one shape with all their crossings was twice as slow). Nothing is redrawn while the cursor stays on one building. Both are set and cleared wherever `Areas` is, the early return while "Set up new blueprint" is open included.
- **Speed:** one pass through the buildings on each move of the mouse, as for beacons, so an undo or an edit under a still cursor can't leave old marks.

## 7. Left out unless the user wants them

The boxes round logistic chests over a roboport, and the areas and box over a chest. Which chests get a box (by their middle or their box, in this roboport's area or the whole network's) would need one more short run.

## 8. Steps

1. The run: done. Two reviews: done. A last check of this draft: no issues. Then the user's approval.
2. The data and the rules, with tests: the game's 350 answers as numbers in the tests (no game file); made-up roboports for the missing fields, the false switches and unequal distances; `PoleAt` held to 64; networks of one, a chain, a ring, and two apart.
3. The hover over poles and powered buildings, then roboports; each beside the game's picture.
4. Speed on the 4,695-entity platform with 200 poles and 50 roboports added (`--ghost-bench`, given a way to keep the mouse on one building: now it moves a tile right each step and soon leaves it), over a pole, a powered building and a roboport in a dense cluster of 50: a move of the mouse costs no more than with a beacon (2.9 ms, and 6.0 with its drawing).
5. All the tests, then the user tries it.

## 9. Measured

On the platform with 200 poles and 50 roboports side by side, a move of the mouse (release build, median): over a pole 0.2 ms, over a roboport 1.3 to 2.2, a roboport in hand 3.4 to 4.1. Drawing, where the empty view takes 12.6 ms: over a pole 23, over a roboport in a network of 49 spaced 50 tiles apart 12 to 23. Over one of the 50 side by side, with its 1,225 lines, about 80 ms, once, as the cursor arrives: over the target, for a layout nobody builds.

**Scrolling in detail.** The app's own timer (`--time-pan`) said one frame in 200 was missed at 10 pixels a tile. It was wrong: it times when the app draws, not what reaches the screen, and the user saw it stutter. An event trace of the graphics kernel, counting the refreshes at which the picture stood still:

| | Sulfur Miner, 10 pixels a tile | Six big platforms side by side (28,170 buildings), 9.6 |
|---|---|---|
| All drawn again each frame (`4d4ccd3`) | 131 of 551 | not traced |
| Blocks made new as they come into view | 0 of 552 | 133 of 1,108 |
| Blocks used again | 0, 0 and 1 of 552 | 3, 1 and 3 of about 1,110 |

So the blueprint is drawn into blocks of 256 pixels kept as bitmaps (`BlueprintCanvas.Blocks.cs`), for the view and one round it, and scrolling slides them; those left behind are drawn again for where the view is going. WPF makes a bitmap the first time it is seen, which a whole column at once shows as a hitch, but draws one seen before again while it is out of view. Scrolling at half speed did as well without using blocks again (3 of 2,264), so the speed stayed. Blocks and the whole drawing give the same picture (`--flicker FILE --detail 9.6`, with `--hand`, `--mouse`, `--click`, `--key Undo` or `NoAlt`: no more than a pixel or two differ by over 8 of 255). While a pipe network is shown, or the hand changes buildings under it, all is still drawn each frame; so neither is shown while the view moves.

**While the view moves** (by key or dragged; the user, 2027-01-01), nothing is highlighted and what is in hand isn't drawn; both are back when it stops. Kept: track being planned, whose path is followed as the view goes (Shift+W, A, S, D), and the hand while a mouse button is at work (placing, a box, mining). A press while scrolling shows what is in hand again and acts on it.

**Building while the view moves** (the user, 2027-01-01: a must): a held button's work goes on as the view scrolls under a still mouse, as when a line is built by walking in the game: conveyors, pipes, every building placed along a drag, poles, tiles, track, a blueprint repeated, the box of the copy, cut and planner tools, settings pasted. Until then only the mouse's own moves did it (`BlueprintCanvas.DragOn`). Laying the blueprint out again for each building took 20 ms; a line's buildings of one frame now go down together (`Together`), so beside 4,206 buildings a frame takes 32 to 47 ms, before 127 to 412. Undergrounds, signals, diagonal track, and what clears its way or needs foundation laid still go one by one.

Checked with real key presses and a held button, 32 and 9.6 pixels a tile (2027-01-01). First the view scrolled on after the key was let go: with frames slower than the screen's, a tick of `ScreenClock` was always waiting, and ticks go before input. Now a late tick lets input be read before the next, and each asks Windows whether the key and the button are down.
