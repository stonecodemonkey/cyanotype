# Blueprint Designer

A visual Factorio blueprint designer that runs outside the game: open a blueprint string, see it drawn with the game's own sprites, edit it, and export a string to paste back in. A separate product, not a mod. The proposal is [docs/proposal.md](docs/proposal.md) and the research behind it is [docs/research.md](docs/research.md).

## Start here

- **Status (2026-12-18):** M0 done and accepted by the user (feels as smooth as the game): 20,000 entities pan and zoom at 60 fps at every zoom (Factorio closed). Detail by zoom like the game: shaded footprints under 16 px/tile, outlines from 16, icons from 24. Numbers in [docs/m0-results.md](docs/m0-results.md). 14 tests pass. Nothing committed yet.
- **Next step: M1** (generic sprite renderer, books, quality badges; see [docs/proposal.md](docs/proposal.md)). First measure sprites at 24 px/tile maximized: WPF tops out at about 1,500 to 2,000 image draws a frame here.
- **Decided:** C# and WPF on .NET 10; name Blueprint Designer; mods' buildings supported through the user's dump; Windows only; email Wube (factorio@factorio.com) only once there's something to show.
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
  docs/        proposal.md, research.md, m0-plan.md, m0-results.md
  src/         BlueprintDesigner.sln: Blueprint.Format, .GameData, .Render, .App
  tests/       Blueprint.Format.Tests, Blueprint.GameData.Tests (MSTest, dev only)
  samples/     the user's own blueprint strings for round-trip tests; never game files
               (egg-burner.txt: a 2.1 blueprint with pipes, inserters, chests and wires)
```

## Game data on this machine

- Install: `C:\Program Files (x86)\Steam\steamapps\common\Factorio` (`data/core`, `base`, `space-age`, `quality`, `elevated-rails`, and in 2.1 `recycler`).
- User data: `%APPDATA%\Factorio` (`mods/`, `script-output/`).
- Prototype dumps: the game's own, with the user's mods, at `%APPDATA%\Factorio\script-output\data-raw-dump.json` (the app reads it first; `factorio.exe --dump-data` remakes it in about 5 s with the game closed), and a development copy at `C:\My\factorio\mods\_shared\data-raw-dump.json`. Look data up there instead of guessing; never copy either into this repo.
- `C:\My\factorio\mods\_shared\blueprint.py` decodes and encodes blueprint strings, handy for checking what the app writes.

## Toolchain

- Build and test: `dotnet test src/BlueprintDesigner.sln`. Run: `dotnet run --project src/Blueprint.App`. Benchmark: `--bench` (see `StartupOptions.cs`); close Factorio first, it shares the GPU.

.NET 10 SDK (installed), C#, WPF. Windows only.
