# Cyanotype

<img src="docs/cyanotype-256.png" width="96" alt="">

**A blueprint designer for Factorio that runs outside the game.** Open your blueprint library, see each blueprint drawn with the game's own graphics, edit it by the game's own rules, and paste the string back into Factorio. What you design builds in the game exactly as drawn.

Cyanotype is for Factorio 2.1 with Space Age. It's free for noncommercial use and runs on Windows.

> **Unofficial.** Cyanotype is a fan project, not made by or affiliated with Wube Software. It needs your own copy of Factorio: every sprite, icon, sound and name is read from your install while it runs, and none of the game's files are included.

![Asteroid miner, a 3,563-building space platform, in the library and on the canvas](docs/screenshots/carbon-miner.png)

---

## Why

Planning in the game means pausing a save or keeping a sandbox open. Cyanotype keeps your blueprints as files on your PC, opens in seconds, and draws a 4,695-building platform smoothly. It doesn't copy the game's editor halfway; it follows the game:
- the game's placement rules;
- its building windows;
- its wire reach;
- its rail geometry;
- its keys.

Features were checked by building the result in Factorio and comparing the two, field by field.

---

## Your blueprint library

- **Files you own.** Your library is a folder on your PC. Books are folders, blueprints are text files holding the blueprint string, and the book remembers its active blueprint. Every edit saves itself. Use Explorer, git or a backup tool on it as you like. Changes made outside the app show up at once.
- **Import from Factorio.** *Library ▸ Import from Factorio…* starts the game on a small scenario of its own, exports your whole "My blueprints" library, and closes the game. Then you review what was found. Import never deletes or overwrites anything. When a blueprint in the game differs from yours, the two are shown side by side, zooming and panning together, and you choose; *Keep mine* is the default. Records you decline are remembered for next time. *Import from a file…* takes a text file of strings.
- **Paste and copy.** Ctrl+V pastes a blueprint, book, or planner string from the game into the selected folder. Ctrl+C copies a blueprint, or a whole folder as a book, ready to paste into Factorio.
- **A tree like the game's.**
  - Everything is sorted by name, books first, and a book copied into the game comes out in that order.
  - Each blueprint shows its icons.
  - Drag to move, Ctrl+drag to copy, F2 to rename, Delete to send to the Recycle Bin.
  - New book, View JSON and Show in Explorer are on the right-click menu.
- **Search** the library (Ctrl+F).
- **Planners** live in the library too. Deconstruction and upgrade planners sit in a Planners folder and work like quickbar slots: click to take one, right-click to set it up.
- **Hide the library** (Ctrl+L) for a full-width canvas. **Close the blueprint** (Ctrl+W).
- **Capture the canvas** (F12) as a PNG. *View ▸ Capture folder…* sets where captures are saved.

## Drawn as the game draws it

- **The game's sprites, joins and bends:**
  - belts with their curves, undergrounds and splitters;
  - pipes, pipes to ground and heat pipes joined as in the game;
  - walls and gates with their fills;
  - inserters with their arms;
  - poles facing their wires, and copper wires that sag;
  - rails, elevated rails, ramps and supports;
  - locomotives and wagons on the track;
  - cars, tanks, and spidertrons with their legs.
- **Space Age** platforms, foundations and asteroid collectors. Each blueprint knows its surface, and the game's surface conditions apply. Space Age graphics load only if your install has them.
- **Alt mode** (Alt), as in the game: recipes, modules, fluids at connections, filters, splitter priorities, drill outputs and quality badges.
- **Zoom from one inserter to a whole platform.** Zoomed out, buildings draw as clean shapes and track as centre lines, so even the biggest designs stay readable and fast.
- **Two themes** (View ▸ Theme): **Cyanotype**, blueprint blue, the default, and **Dark**.

![A raised roundabout zoomed out: track as centre lines](docs/screenshots/raised-roundabout.png)

## Editing by the game's rules

![The palette, the game's "Set ghost cursor" window, over a platform](docs/screenshots/palette.png)

- **The palette** is the game's "Set ghost cursor" window (E). It has every building, tile and module, the game's groups, search across all of them, and a quality row. **Q** picks up what's under the cursor. **R** turns, **H** and **V** flip.
- **Placement as in the game:**
  - belts drag in a straight line;
  - undergrounds and pipes to ground pair up at full reach;
  - fast replace works, for example a gate onto a wall;
  - Shift+click force-builds and lays foundation in space;
  - Ctrl+Shift+click super-force-builds, clearing what's in the way without breaking a placement rule;
  - tiles have a brush whose size is remembered.
- **Delete** by holding the right mouse button, taking each building's own mining time, with a sweep of one kind much faster.
- **Undo and redo** (Ctrl+Z, Ctrl+Y). One click-and-drag is one step, as in the game.
- **Copy, cut and paste** (Ctrl+C, Ctrl+X, Ctrl+V over the canvas). A blueprint in hand turns, flips and places as the game's does. Pasted over the same buildings, it pastes their settings and modules.
- **Copy and paste settings** between buildings: Shift+right-click to copy, Shift+left-click or drag to paste.
- **Wires:**
  - poles connect copper themselves as in the game;
  - red, green and copper wire by hand (Alt+R, Alt+G, Alt+C), with each building's real reach, quality included;
  - a pole drag follows the cursor at full reach;
  - supply areas and wire ghosts are shown.
- **Beacons** show the area they reach, with a box round each building they affect, in hand and under the cursor.
- **Turrets** show their range under the cursor, minimum range and firing arc included. With one in hand, the placed turrets' ranges show in red, so gaps are easy to spot. Artillery's range follows the research in your own save.
- **Pipe networks.** Point at a pipe or a machine and every pipeline joined to it shows in its fluid's colour, with mixed fluids marked in red. The status bar names the fluid and gives the pipeline's extent.
- **Overextended pipelines**, past the game's 320 tiles, are always marked in red, as in the game.
- **Rails:**
  - the rail planner, with curves, as in the game: click an arrowhead on the track and plan from it;
  - a drag on open ground lays track like belts;
  - elevated track, ramps and supports;
  - Shift+W/A/S/D pans without limit;
  - signals, chain signals and train stops;
  - trains that snap to the track and couple.
![The rail planner laying a curve from the end of the track](docs/screenshots/rail-planner.png)

- **The blueprint tool** (Alt+B). Drag a box over part of a design and set up a new blueprint with the game's filters, in a preview where a right-click leaves a building out. Then save it anywhere in your library.
- **Planners:**
  - deconstruction, with its filters and tile modes (Alt+D);
  - upgrade, with the game's upgrade rules, module mappings and quality (Alt+U); right-drag downgrades.
- **New blueprint** and **New space platform**, the latter starting from the game's starter pack.

## Every building window

Click a building with an empty hand to open its window, laid out as the game's.

![An assembler's window with its circuit and logistic panels](docs/screenshots/assembler-window.png)

- **Machines:**
  - recipe by the game's groups, with recipe quality;
  - building quality;
  - modules, only those the machine takes; Ctrl+click fills every slot.
- **Circuit and logistic panels** on everything that has them, with each setting the game offers and the game's defaults.
- **Logistics:**
  - requester, buffer and storage chests, roboports, logistic groups and sections;
  - landing pads and platform hubs, with orbital requests;
  - a warning wherever reading contents would feed back into the requests.
- **Combinators:** constant, arithmetic, decider (conditions and outputs) and selector; the speaker, which plays the instrument and note you pick; and the display panel.
- **Item filters with quality:** comparators, Any quality and quality-only filters, everywhere the game has them.
- **Everything else:**
  - inserters, belts, splitters, furnaces, drills and pumps;
  - labs with research conditions, radar and the agricultural tower;
  - turrets' target priorities, the asteroid collector's filters, the rocket silo and lamps.
- **Trains:**
  - the locomotive's schedule, edited as in the game: stations, wait conditions with and/or, interrupts shared by name, and train groups;
  - station names, groups and interrupts suggested from your whole library.
- **Names from your own save:** with the [World export](https://mods.factorio.com/mod/world-export) mod, your stations, train groups, interrupts and logistic groups are offered where you pick them. *Library ▸ Your world* chooses the save. From version 1.1.0 of the mod, your artillery range research comes along too.
- **Space platforms:** the hub's route plan, edited the same way.
- **Vehicles:** cars, tanks and spidertrons, with their equipment grids.

![A locomotive's schedule with wait conditions](docs/screenshots/schedule.png)

## Blueprint setup

- Name, icons, description and the components list. Snap to grid.
- **Parameters:**
  - the *Parametrise* window, with placeholders, formulas and Ingredient-of links;
  - placing a parametrised blueprint asks for its values beside the hand, as the game does, and builds what the game would build.

## Mods

- Buildings from your mods appear in the palette and draw with your mods' graphics.
- A **Mods** folder in the library lists each mod, its buildings, and the settings learned for them from your blueprints.
- A mod's own settings can be edited in a **Fields** window. The values are learned from your library, never guessed, and anything the app doesn't understand comes back unchanged.

## Faithful to your blueprints

- **Round trips are exact.** A blueprint opened and exported without edits comes back as the same JSON, including fields Cyanotype doesn't know.
- **Checked in the game.** Each feature was finished by building Cyanotype's output in Factorio and comparing the result field for field. The library import, parameters, vehicles, planners and the blueprint tool all ended with no differences.
- New blueprints carry the version of the Factorio you have installed.

![The Dark theme](docs/screenshots/dark-theme.png)

---

## Install

1. **Download** `Cyanotype-1.4.0-win-x64.zip` from [Releases](https://github.com/stonecodemonkey/cyanotype/releases).
2. **Unzip it** anywhere, for example in `C:\Games\Cyanotype`.
3. **Run** `Cyanotype.exe`. There's no installer and nothing else to install: .NET is inside the exe.

Windows may say *"Windows protected your PC"*, because the program is new and not signed. Click **More info**, then **Run anyway**.

**Requirements:** Windows 10 or 11, 64-bit, and Factorio 2.1 installed (Steam or standalone). Space Age is optional.

**Update:** replace `Cyanotype.exe` with the new one; your settings and library stay. **Uninstall:** delete the folder, and `%APPDATA%\Cyanotype` if you want the settings gone.

## Getting started

1. **First start.** The startup check finds your Factorio install and its files, and reads the game's data. If the data is missing, *Make it now* asks Factorio to write it, which takes a few seconds with the game closed. Then it asks where to keep your library.
2. **Bring your blueprints in:** *Library ▸ Import from Factorio…*, or paste strings with Ctrl+V.
3. **Back to the game:** select a blueprint and press Ctrl+C, then paste it into Factorio.

Your settings live in `%APPDATA%\Cyanotype`, on your PC.

## Keys

| Key | Does |
|---|---|
| E | Palette |
| Q | Pick up what's under the cursor / empty the hand |
| R, Shift+R | Turn |
| H, V | Flip |
| Left click / drag | Place |
| Hold right button | Delete |
| Shift+click | Force build |
| Ctrl+Shift+click | Super-force build |
| Shift+right-click, Shift+left-click | Copy / paste settings |
| Ctrl+Z, Ctrl+Y | Undo, redo |
| Ctrl+C, Ctrl+X, Ctrl+V | Copy, cut, paste |
| Alt | Alt mode |
| Alt+C, Alt+R, Alt+G | Copper, red, green wire |
| Alt+B, Alt+D, Alt+U | Blueprint, deconstruction, upgrade planner |
| G | Ground / elevated rail |
| Shift+W/A/S/D | Pan while planning rails |
| Ctrl+F | Search the library |
| Ctrl+L | Show or hide the library |
| F12 | Capture the canvas as a picture |
| Ctrl+W | Close the blueprint |
| F2, Delete | Rename, delete in the library |

## Building from source

Requires the .NET 10 SDK. Build and run with:

```
dotnet test src/BlueprintDesigner.sln
dotnet run --project src/Blueprint.App
```

`pwsh tools/release/make-release.ps1` builds the release zip.

The program is `Cyanotype.exe`. It is plain .NET and WPF, with no third-party libraries. It is written from scratch, with no code from other blueprint tools.

## Licence

Copyright (c) 2026 Brian Pruitt. [PolyForm Noncommercial 1.0.0](LICENSE.md): free to use, change and share for any noncommercial purpose.

Factorio is a trademark of Wube Software. Cyanotype is not affiliated with or endorsed by Wube Software.
