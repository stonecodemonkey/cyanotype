# Blueprint Designer

A visual Factorio blueprint designer that runs outside the game: open a blueprint string, see it drawn with the game's own sprites, edit it, and export a string to paste back in. A separate product, not a mod. The proposal is [docs/proposal.md](docs/proposal.md) and the research behind it is [docs/research.md](docs/research.md).

## Start here

- **Status (2026-12-19):** M0 done and accepted. **M1 in progress** on branch `m0-speed-spike` (uncommitted): sprites, shadows, quality badges, tile art, wires, and hubs/cargo bays/landing pads joined up as in the game; 42 tests pass; 60 fps holds with sprites from 24 px/tile. See [docs/m1-plan.md](docs/m1-plan.md) and [docs/m1-results.md](docs/m1-results.md).
- **Next step:** hub, cargo bays and foundation on `samples/simple-platform.txt` confirmed by the user (2026-12-19); wire points confirmed, connector boxes and thinner wires to recheck; then the user's book against the game; fix what looks wrong outside the M3/M5 types.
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
  docs/        proposal.md, research.md, m0-plan.md, m0-results.md, m1-plan.md, m1-results.md, m2-plan.md
  src/         BlueprintDesigner.sln: Blueprint.Format, .GameData, .Render, .Library, .App
  tests/       Blueprint.Format.Tests, .GameData.Tests, .Library.Tests (MSTest, dev only)
  tools/       dev-only scripts (game-capture: the game's own screenshots of a blueprint)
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
- Compare with the game: `--screenshot FILE --zoom PX --center X,Y` saves the designer's view; `tools/game-capture/` builds the same blueprint in Factorio and saves the game's own screenshots (keep both outside the repo: they hold game art).

.NET 10 SDK (installed), C#, WPF. Windows only.
