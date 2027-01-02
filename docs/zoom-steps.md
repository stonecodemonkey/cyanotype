# Zoom steps

Draft 3, reviewed by an agent in two rounds, **approved by the user (2027-01-02)**. Built and tested by the user (2027-01-02). The main window's canvas did sit at a fraction of a pixel (56.96 down), so both windows use layout rounding (§3.7).

## 1. Why

One click of the wheel multiplies the zoom by 1.2, and opening a blueprint picks whatever zoom makes it fit. So a tile is almost never a whole number of screen pixels: 9.6, 13.8, 28.7. WPF then draws one tile 9 pixels wide and the next 10, or blurs the edge between them, and two accumulators side by side come out different.

Compared in the designer on 2027-01-01 (Sulfur Miner, `game-reference\zoom-steps`): at 9.6 and 28.7 pixels a tile, copies of one building differ from each other; at 10 and 28 they are the same, pixel for pixel to the eye.

The 1.2 was the first version's own choice. It was never compared with the game, whose wheel step is in neither its data nor its API docs. This spec doesn't claim to match it.

What it is not: a speed gain. None is expected, in scrolling or in zooming.

## 2. The steps

Screen pixels a tile:

| | |
|---|---|
| Blocks | 0.5, 1, 2, 3, 4, 5, 6, 7, 8 |
| Detail | 10, 12, 14, 16, 20, 24, 28, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256 |

- From 4 up, each doubling has four steps (×1, ×1.25, ×1.5, ×1.75), so a click changes the size by 14 to 25%, near today's 20%. From 10 to 64 is 11 clicks; today it is a little over 10.
- Below 4, whole pixels leave wider steps: 3 to 4 is 33%, 2 to 3 is 50%, 0.5 to 1 and 1 to 2 double.
- Every step is whole pixels but 0.5, kept because the canvas goes that far out today and a blueprint wider than the window at 1 pixel a tile must still fit.
- 7, 112 and 224 were not in the list first shown to the user. They fill the three widest gaps above 4.
- The last detailed step is 10 where today it is 9.6: 4% less is seen each way. `DetailMinScale` stays 9.6.

### Windows display scaling

A step counts real screen pixels; the canvas's `Scale` counts WPF units. `Scale = step / DpiScaleX`. At 150%, step 48 is `Scale` 32.

- The farthest step is 0.5 screen pixels at every scaling, so a scaled display sees at least as far out as today. The lower limit in `SetView` and `CenterOn` becomes 0.5 / `DpiScaleX`.
- The closest stays `MaxScale`, 256 WPF units. On scaled displays the ladder goes on above 256 pixels by the same rule (320, 384, 448, 512, 640, ...), made by the rule and not listed in code.
- The thresholds (`DetailMinScale` 9.6, outlines and grid at 16, pipeline pictures at 16) stay in WPF units, so what is drawn still depends on how big it looks. The last detailed step is then 10 at 100%, 12 at 125%, 16 at 150%, 20 at 175% and 200%. At 150% and 175% that is 10 and 16% less each way than the 9.6 limit allows today.
- The app has no per-monitor DPI manifest: WPF uses the main display's scale, as it was when the app started, and Windows stretches the window on a monitor with another. Steps are whole pixels on monitors with the main display's scale.

## 3. What changes

1. **The wheel** goes one step for each click (`Delta` 120), to the next step in or out. Smaller movements, from touchpads and fine wheels, add up until they make 120, and what is left over counts towards the next step (200 is one step and 80 kept). Turning the other way starts the count again, and so does reaching either end. Each canvas keeps its own count. The event is handled, and `WorldMouseMove` raised, whether or not it made a step, as now.
   - The world point under the cursor stays where it is. Today that fails while the view is being dragged: the next mouse move goes back to where the drag began, and the picture jumps (`OnMouseMove` works from `_dragOrigin` and `_dragStart`, which `ZoomAt` leaves alone). A step taken while a drag is held therefore starts the drag's reckoning again from the cursor and the new origin. The point first pressed is kept apart, so that a drag doesn't turn into a click.
2. **A zoom between steps** (from a dev option, §4, or a canvas not yet fitted at an unusual scaling such as 225%) goes to the nearest step beyond it in the wheel's direction.
3. **Fit** (opening a blueprint, View ▸ Fit, after the benchmark) takes the largest step at which the blueprint fits, at most 64 WPF units a tile as now. Its margin goes from 2 tiles on each side to 1, to give back part of what rounding down takes. If no step fits, it takes the farthest one, centred, and the edges are cut off, as now.
4. **The blueprint tool's Preview pane** and **the import window's two pictures** fit the same way: 1 tile of margin, at most 64 WPF units, down to a step. The Preview pane still fits the tool's box. The import takes the smaller of its two pictures' fits, then the step, and its panes share that zoom, as now.
5. **The status bar** shows real pixels, so a step's own number, except at a zoom between steps: `zoom 0.31× (10 px/tile)`. The × stays as it is: 1× is 32 WPF units a tile.
6. **Grid lines** are rounded to screen pixels. Today `DrawGrid` rounds to WPF units, so on a scaled display the lines come unevenly (at 150%, step 32: 31.5 and 33 pixels apart) and would leave the tiles' edges. The lines keep their half-unit offset and their thickness.
7. **The canvas's corner** must lie on a whole screen pixel, or every tile is drawn alike but equally soft. It sits under rows as high as their text, so it may not today; not measured. The build measures it first. If it is at a fraction, `UseLayoutRounding` on the main window's root and the import window's rounds it; `Shift` is not touched. That can move other controls by less than a pixel, so the rest of the window is looked over afterwards.

Fit, measured over the 216 blueprints of the user's library copy:

| Canvas | Margin | Size against today, median | Worst | Under 0.8 | Opens in blocks, was detailed |
|---|---|---|---|---|---|
| 1356×783 | 2 tiles | 0.94 | 0.77 | 2 | 1 |
| 1356×783 | **1 tile** | 0.98 | 0.77 | 2 | 1 |
| 1559×931 | 2 tiles | 0.92 | 0.67 | 1 | 3 |
| 1559×931 | **1 tile** | 1.00 | 0.82 | 0 | 1 |

(Bounds here are the entities' and tiles' positions plus one tile each side, not the scene's exact bounds.)

## 4. What stays

- `SetView` and `CenterOn` take any scale. `--zoom`, `--flicker`, `--time-pan`, `--time-edits` and `--bench` work at any zoom as before, in WPF units; `--zoom`'s help says so. The benchmark keeps its own fit, so its numbers compare with older ones.
- The small picture in a building's window is fitted to its building at any scale: it is one still picture, and rounding would make it smaller.
- Blocks, scrolling, and where the world's zero is drawn (`Shift`).
- No zoom keys, no animation between steps, no setting.

## 5. Building it

1. `ZoomSteps` in Blueprint.GameData (pure numbers, so the tests can reach it): `Next(scale, direction, dpi, min, max)`, `Fitting(scale, dpi, min, max)`, which gives the farthest step when none fits, and for 0; and the wheel's counting. Comparisons allow for rounding error, so that a step divided by 1.5 or 1.75 and multiplied back is the same step.
2. `BlueprintCanvas`: the wheel and the drag it re-anchors, `DrawGrid`, the lower limit, `FitToView`, and one helper both panes use for fitting. `ZoomAt(factor)` has no other caller and becomes `ZoomStep(screen, steps)`.
3. `MainWindow.BlueprintTool.cs` (`FitPane`), `ImportWindow.cs` (`Fit`), `MainWindow.xaml.cs` (`UpdateZoomText`), `StartupOptions.cs` (`--zoom`'s help).

Tests: every step up and back down at 100, 125, 150, 175, 200 and 225%; from between steps; at both ends; small deltas adding up, turning back, and 240 at once; a fit never larger than asked (but for rounding error), and the farthest step when nothing fits.

Checks in the app: the wheel with real input, on the canvas and both panes; the point under the cursor after ten clicks in and ten out; the wheel during a drag, which must neither jump nor end as a click; the canvas's corner in the window; opening the largest and smallest library blueprints; `--flicker` at 10 and 28.

Not checked on a scaled display: this machine's two monitors are both at 100%. The arithmetic is tested, the look is not.

## 6. For the user to decide

1. The steps in §2.
2. The smaller margin in §3.3.
