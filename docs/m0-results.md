# M0 results

Built per [m0-plan.md](m0-plan.md). This page holds the measurements and what they mean for the canvas.

## What was built

- `Blueprint.Format`: string codec, model over `JsonNode`, strict tree comparison (`JsonTree`). Round trip exact for `samples/egg-burner.txt` and the user's `biter-farm-nauvis-2-gleba` (checked also with `blueprint.py`).
- `Blueprint.GameData`: Steam install lookup (`libraryfolders.vdf`, registry fallback), `__mod__/` paths (install `data/`, mod folders, mod zips), entity prototypes from the dump (any prototype with a `collision_box`; placeable when an item's `place_result` or a rail planner's `rails` names it).
- `Blueprint.Render`: `BlueprintCanvas` (one element, `OnRender`, culled through a 32-tile grid), lazy icon cache (left 64×64 of the 120×64 file, loaded on a background thread), styles per type family.
- `Blueprint.App`: one window, Ctrl+V / Ctrl+C, book picker, status bar with frame time. Dev only: `Generate 20k`, `Benchmark`, and the flags `--generate [N]`, `--bench`, `--bench-out FILE`, `--exit`, `--maximized`, `--screenshot FILE.png`.

Found on the way: Factorio 2.1 ships a sixth built-in mod, `data/recycler` (the recycler's icon is `__recycler__/...`). Built-in mods are now any `data/<mod>` with an `info.json`, not a fixed list.

## Measurements

Generated blueprint: 20,000 random placeable entities weighted by 1/area (so small entities dominate, as in real builds), packed roughly square (about 190 × 250 tiles). The benchmark pans in a circle for 4 s at each zoom; the first 0.5 s is not counted. "Frame" is the interval between `CompositionTarget.Rendering` frames (vsync is 16.7 ms on this 60 Hz screen); "OnRender" is the time to build the drawing on the UI thread. Icons start at 10 px/tile.

Release build, Intel Arc A770, WPF render tier 2, 60 Hz, **Factorio closed** (2026-12-18). Two windowed runs agreed within noise; the first is shown.

Window 1384×812:

| px/tile | frame avg | p95 | worst | OnRender | entities drawn |
|--:|--:|--:|--:|--:|--:|
| 1.2 (all in view) | 25.7 ms | 33.6 | 33.6 | 0.84 ms | 20,000 |
| 4 | 16.7 ms | 16.7 | 16.7 | 0.20 ms | 5,962 |
| 10 (icons start) | 16.7 ms | 16.7 | 16.7 | 0.21 ms | 1,573 |
| 16 | 16.7 ms | 16.7 | 16.7 | 0.09 ms | 614 |
| 32 | 16.7 ms | 16.7 | 16.7 | 0.05 ms | 161 |
| 64 | 16.8 ms | 16.7 | 33.9 | 0.03 ms | 41 |

Maximized, 1920×960:

| px/tile | frame avg | p95 | worst | OnRender | entities drawn |
|--:|--:|--:|--:|--:|--:|
| 1.4 (all in view) | 26.7 ms | 33.3 | 33.9 | 1.21 ms | 20,000 |
| 4 | 16.7 ms | 16.7 | 16.7 | 0.22 ms | 7,229 |
| 10 (icons start) | 19.8 ms | 33.3 | 33.3 | 0.26 ms | 2,269 |
| 16 | 16.7 ms | 16.7 | 16.7 | 0.13 ms | 1,001 |
| 32 | 16.7 ms | 16.7 | 16.7 | 0.06 ms | 258 |
| 64 | 16.7 ms | 16.7 | 16.7 | 0.04 ms | 69 |

Runs made while Factorio was running (48% CPU, same GPU) were two to four times slower across the board, OnRender included: close the game before measuring.

## What it means (first build)

- **M0's bar is met:** mid zoom holds vsync (16.7 ms) with icons, OnRender well under 1 ms, windowed and maximized.
- Two weak spots, both on WPF's composition thread (OnRender stays near 1 ms): the whole blueprint in view (about 26 ms) and maximized at 10 px/tile (p95 33 ms).

## Fixes tried (2026-12-18)

1. **Footprints merged per cell and style.** Each 32×32-tile cell's rectangles become one frozen `StreamGeometry` per style, drawn under one transform; outlines are that geometry's stroke. A few hundred draws a frame instead of one per entity.
2. **Icon mipmaps.** The icon file's own 32, 16 and 8 px copies are cut out and the smallest one at least as big as the screen size is drawn.

What each did, measured by switching parts off one at a time (maximized, 10 px/tile, 2,270 entities): without outlines 16.7 ms, without icons 16.7 ms, mipmaps on or off no difference (19.0 vs 19.8 ms). **Per-entity outlines were the cost, not icons;** fix 1 removed it. Mipmaps are kept for their look (the game's own small art), not for speed.

The generator was also made harder: picks are sorted by height before packing, so rows are dense and the blueprint is about square (before, one tall entity left a whole row half empty, and the new dump's mod entities made that worse).

Dense blueprint, after both fixes, Factorio closed:

| px/tile | maximized 1920×960: frame avg / p95 | entities | windowed 1384×812: frame avg / p95 | entities |
|--:|--:|--:|--:|--:|
| all in view (4.4 / 3.7) | 17.0 / 16.7 ms | 20,000 | 16.7 / 16.7 ms | 20,000 |
| 4 | 16.7 / 16.7 ms | 14,823 | 16.7 / 16.7 ms | 15,724 |
| 10 (icons start) | 25.1 / 50.0 ms | 4,954 | 22.4 / 33.6 ms | 3,569 |
| 16 | 20.3 / 33.3 ms | 2,149 | 16.9 / 16.7 ms | 1,406 |
| 32 | 16.7 / 16.7 ms | 516 | 16.7 / 16.7 ms | 312 |
| 64 | 16.8 / 16.7 ms | 138 | 16.7 / 16.7 ms | 85 |

("Entities" with icons off is everything in the cells drawn; with icons on, those in view.)

**Where that left the canvas:** footprints solved at any count; icons topped out at about 1,500 to 2,000 image draws a frame on this machine, all of it WPF composing images, not our code.

## Detail by zoom, like the game (2026-12-18)

The game itself turns everything into shaded squares once zoomed out far enough; it doesn't try to show detail there. The designer now does the same:

| px/tile | drawn |
|--:|---|
| under 16 | shaded footprints, no outlines |
| 16 to 24 | footprints with outlines |
| 24 and up (zoom 0.75) | footprints, outlines and icons (in M1: sprites) |

Outlines moved up from 6 px/tile because stroking about 9,000 footprints at 10 px/tile still dropped frames (21.6 ms); fills are cheap at any count.

Dense blueprint, maximized 1920×960, Factorio closed, two runs (the second shown; the first matched within noise):

| px/tile | frame avg | p95 | entities |
|--:|--:|--:|--:|
| all in view (4.4) | 16.7 ms | 16.7 | 20,000 |
| 4 | 16.7 ms | 16.7 | 14,867 |
| 10 | 17.1 ms | 16.7 | 10,486 |
| 16 | 16.7 ms | 16.7 | 6,482 |
| 24 (icons) | 16.8 ms | 16.7 | 994 |
| 32 | 16.7 ms | 16.7 | 516 |
| 64 | 17.0 ms | 16.7 | 138 |

Single slow frames (33 to 50 ms) turn up once or twice per run at random zooms in every configuration; p95 stays at vsync.

**M0 is done:** 20,000 entities pan and zoom at 60 fps at every zoom, windowed and maximized. WPF stays. The user tried it: "as good an experience as I get in the game."

**For M1:** sprites draw from 24 px/tile up, where a dense maximized view holds about 1,000 entities. With two to four layers each that is 2,000 to 4,000 image draws, above the ceiling measured here. Measure that first in M1. If it drops frames, the options are a higher threshold for full sprites, or caching each cell as a bitmap (the plan's first fallback).

## Prototype dump

The app now reads the game's own dump first (`%APPDATA%\Factorio\script-output\data-raw-dump.json`, written by `factorio.exe --dump-data` with the user's enabled mods; about 5 s with the game closed), then the development copy in `mods\_shared`. With the fresh dump the user's `ratio-combinator` draws (M0 shows only an icon's first layer, untinted, so it looks like an arithmetic combinator).
