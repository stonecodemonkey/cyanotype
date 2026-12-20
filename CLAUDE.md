# Blueprint Designer

A visual Factorio blueprint designer that runs outside the game: open a blueprint string, see it drawn with the game's own sprites, edit it, and export a string to paste back in. A separate product, not a mod. The proposal is [docs/proposal.md](docs/proposal.md) and the research behind it is [docs/research.md](docs/research.md).

## Start here

- **Status (2026-12-19):** M0 and M1 committed (`3be2137`, edges `2f1c6b9`). **M2 done** on branch `m0-speed-spike` (step 9, the done check: the user's whole library round-trips, and a blueprint edited in the app built in the game exactly as written): the library (tree, icons, MonolithTheme, empty slots, active blueprint) is done; the editor's steps 1 (edits and undo, `86b2af5`) 2 (palette, hand, place, R, Q, undo keys, auto-save, New blueprint, `a6b1529`) 3 (belts drawn with the game's sprites and bends, in hand too; drags stay on one line as in the game, `dc81fe4`) 3b (undergrounds, `f8e51d0`, and splitters, `3cef878`) and 4 (placement rules: the surface picker, surface conditions, tiles and tile rules from the game data; Shift+click force build lays foundation; tiles in the palette; E opens the palette; New space platform from the game's starter pack) are done and tested; then the remembered 8×8 tile brush, loose foundation and the no-holes rule (`565952e`), and 4b, the startup check (install, the game's own files, game data with Make it now, library; About your Factorio on the toolbar), 5, delete (hold the right button: each building's own mining time, a sweep of the same kind much faster), and 5b, poles (copper wires itself as the game does, checked in game; a pole drag follows the cursor at full reach; red and green carry along a drag started on a pole; ghost wires, supply areas, the game's cursor boxes, picking by selection box, Q over a tile takes its brush); and 8, flip with H and V (brought forward; every building flipped in game, `Flipping` in the game data; in test); pipe ends at fluid connections (`FluidPort`, compared with the game's screenshot); and 6, copy and cut tools and paste (Ctrl+C, Ctrl+X, Ctrl+V over the canvas; a blueprint in hand turns, flips and places as the game's does, checked in game; `HeldBlueprint`; tested by the user); and 7, undo through the window (a click and its drag, or one hold of the right button, is one step of undo, `EditHistory.BeginGroup`; Undo and Redo on the toolbar; the hand and the tools drawn at every zoom; tested by the user); 173 tests pass. See [docs/m2-plan.md](docs/m2-plan.md); M1's results are in [docs/m1-results.md](docs/m1-results.md).
- **M3 done** ([docs/m3-plan.md](docs/m3-plan.md)): step 1, pipes, pipes to ground and infinity pipes drawn by their joins and windows, and which connections a recipe opens, all checked against the game's own screenshots and `fluidbox_neighbours`; pipes to ground pair in hand and a drag lays pairs at full reach, as underground belts do (tested by the user); step 2, heat pipes, joined only to heat and to reactors', towers' and heat exchangers' connections, with their patches, checked against the game's screenshot and `heat_neighbours` (tested by the user); step 3, walls and gates, by their joins (`wall_neighbours`), with squares' filling, gates' patches and red lights, variations picked by tile as the game's are random (tested by the user); fast replace by hand (a gate on a wall) and Ctrl+Shift+click super-forced build, which removes what's in the way but breaks no placement rule, both checked in the game with `build_mode` (tested by the user; the table is in the M3 plan); step 4, inserters, drawn at rest with their arms as the game draws them (the hand at `starting_distance`, the elbow raised by `hand_size`; checked against the game's screenshots), with the game's marks: the yellow bar at the pickup, the triangle at the drop (on a belt's lane), white boxes on what an inserter reaches (tested by the user); 247 tests pass; step 5, the done check: the user's Smelter Column and Power Plant and a walled section (in place of the proposal's overgrowth row, which tests none of M3) match the game's screenshots piece for piece; **M3 done**. Copper wires still draw straight where the game's sag, with longer shadows (wires are M4). **M4** ([docs/m4-plan.md](docs/m4-plan.md)): step 1, alt mode (Alt, or the toolbar's Alt mode button): recipes, modules, fluids at connections, filters, splitter priorities, drill outputs and quality badges, matched to the game's screenshots; step 2, the settings window (a click on a building with an empty hand: quality, recipe by the game's groups, recipe quality, modules it takes; agrees with all 421 of the game's `set_recipe` and `can_insert` answers; tested by the user); 269 tests pass. Development paused for research (the user's call): every palette building's settings, in the window and in the circuit and logistic panels, are in [docs/settings-checklist.md](docs/settings-checklist.md), with fields, the game's defaults and status. The checklist and the revised M4 order were agreed with the user (2026-12-20). Red and green wires by hand are done (`8b5fe1b`: the game's reach for every prototype, quality for poles; combinator arrows); 306 tests pass. The first circuit panels were rejected as unlike the game's, so every building window was specified first: [docs/m4-design.md](docs/m4-design.md) and, for the landing pad and hub, [docs/m4-design-space.md](docs/m4-design-space.md), reviewed by an agent until no issues were left and **approved by the user (2026-12-20)**. Build only to those specs; their §7 lists what is still to confirm and when. **Next:** m4-design §9 step 1, quality in the palette; then the unattended export run (§7 B, both pages) before step 2. The game tools now close Factorio normally: a forced stop left the next launch rebuilding its sprite cache for a minute. Turning follows the game, checked with its own `rotate` (`PlacedTurn`: placed buildings turn more strictly than in hand). The rail planner with curves is M5. Gun, laser, rocket and tesla turrets keep no facing. Call the book's `active_index` "active blueprint" to the user: "Make selected" confused them.
- **Look:** the user's own MonolithTheme (flat, VS Code dark), copied into `src/Blueprint.App/Theme/` from `C:\My\Code\My Language\MyCode\Scripting\Core\MonolithTheme`; `Palette.xaml` and `Controls.xaml` stay as the original, `Designer.xaml` adds what the designer needs. New controls get styles there, against the palette's brushes. Windows that subclass `Window` take the theme's style explicitly, and `DarkTitleBar.Use`.
- **Decided:** M2 starts with the library: files and folders under `C:\My\factorio\blueprints` (books are folders that keep the game's slots in a `book.json`, blueprints `.txt` strings, plain folders sorted as Explorer does, auto-save, a JSON view); see [docs/m2-plan.md](docs/m2-plan.md). C# and WPF on .NET 10; name Blueprint Designer; mods' buildings supported through the user's dump; Windows only; email Wube (factorio@factorio.com) only once there's something to show.
- **Background:** this came out of work in `C:\My\factorio\mods` (the user's Factorio mods: Ratio combinator, Railnet Health, Factory Stats). The designer is a separate product and shares nothing with them except the dump and `blueprint.py` in `mods\_shared`.

## Working with the user

- **Local-only repo** until the app is fully functional: no remote, no push, no GitHub. Work on branches (M0 is on `m0-speed-spike`). Commit only when asked. Ask before any batch of subagent or `claude -p` runs, with a count.
- If a suggestion would break the design, say so and why; otherwise go ahead.
- When the user has to do something (run the app, paste a blueprint, test in game), give numbered "your turn" steps.
- The user tests in game in fresh saves and runs Factorio 2.1 with Space Age.
- Docs are local Markdown in `docs/`, not online documents.
- Shell gotcha on this machine: bash heredocs turn backslash escapes into real characters. For anything with backslashes, write a file instead. Many files are CRLF; keep a file's newline style when editing it.

## Rules

- **Built from scratch.** Don't fork or copy code from another blueprint editor, renderer or library (FBE, Draftsman, piebro's visualizer, ...). Reading their docs to learn the format is fine; copying their code is not.
- **Licence: PolyForm Noncommercial 1.0.0**, the official text in `LICENSE.md` (unchanged; no `Required Notice:` line yet).
- **No third-party libraries in the shipped app.** Use .NET and WPF only. Test frameworks are dev-only and never shipped.
- **Ship no Wube files.** Sprites, the prototype dump and the locale files are read from the user's own Factorio install at run time. Never commit a game PNG, a `data-raw-dump.json`, a locale `.cfg` or anything cut from them: not in `samples/`, not in test data, not in screenshots under `docs/`. Load Space Age graphics only when the install has `data/space-age`.
- **Keep it clearly unofficial**: no Factorio logo; the README says it is not affiliated with Wube Software and needs a copy of Factorio.
- **Round trips are sacred.** A blueprint opened and exported without edits must come back with the same JSON, including the fields the designer doesn't understand.

## Layout

```
blueprint-designer/
  docs/        proposal.md, research.md, m0-plan.md, m0-results.md, m1-plan.md, m1-results.md, m2-plan.md, m3-plan.md, m4-plan.md
  src/         BlueprintDesigner.sln: Blueprint.Format, .GameData, .Render, .Library, .App
  tests/       Blueprint.Format.Tests, .GameData.Tests, .Library.Tests (MSTest, dev only)
  tools/       dev-only scripts (game-capture: the game's own screenshots of a blueprint;
               library-export: the user's whole blueprint library as strings, through LuaPlayer.blueprints)
  samples/     the user's own blueprint strings for round-trip tests; never game files
               (egg-burner.txt: pipes, inserters, chests and wires; simple-platform.txt: a small platform;
               starships.txt: the user's book of 29 platforms, up to 4,695 entities)
```

## Game data on this machine

- Install: `C:\Program Files (x86)\Steam\steamapps\common\Factorio` (`data/core`, `base`, `space-age`, `quality`, `elevated-rails`, and in 2.1 `recycler`).
- User data: `%APPDATA%\Factorio` (`mods/`, `script-output/`).
- The user's comparison screenshots (game art, so never in the repo): `C:\My\factorio\screenshots` (local; the user dislikes OneDrive, so never put files there).
- Prototype dumps: the game's own, with the user's mods, at `%APPDATA%\Factorio\script-output\data-raw-dump.json` (the app reads it first; `factorio.exe --dump-data` remakes it in about 5 s with the game closed), and a development copy at `C:\My\factorio\mods\_shared\data-raw-dump.json`. Look data up there instead of guessing; never copy either into this repo.
- `C:\My\factorio\mods\_shared\blueprint.py` decodes and encodes blueprint strings, handy for checking what the app writes.

## Toolchain

- Build and test: `dotnet test src/BlueprintDesigner.sln`. Run: `dotnet run --project src/Blueprint.App`. Benchmark: `--bench` (see `StartupOptions.cs`); close Factorio first, it shares the GPU.
- The app's own files: `%APPDATA%\BlueprintDesigner\settings.json` (library folder, last selection) and `errors.log` (unexpected errors: shown to the user, logged, and the app keeps running). Read the log first when the user reports a crash.
- Compare with the game: `--screenshot FILE --zoom PX --center X,Y` saves the designer's view; `tools/game-capture/` builds the same blueprint in Factorio and saves the game's own screenshots (keep both outside the repo: they hold game art).

.NET 10 SDK (installed), C#, WPF. Windows only.
