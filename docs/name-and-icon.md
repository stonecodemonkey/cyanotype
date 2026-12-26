# The name Cyanotype, and its icons

Draft 1 (2026-12-26). **Approved by the user, 2026-12-26**; the review round running at approval found three gaps in the folder's move and some missed text, folded in below as built. **Built 2026-12-26.** The user (2026-12-26): rename the app to **Cyanotype**, and give it an icon set for the title bar, the taskbar, the program file, and later the installer and the desktop shortcut. Until now the app was "Blueprint Designer" (CLAUDE.md, decided at M0) and used Windows' default icon.

## 1. The name

**What shows "Cyanotype":**
- every window's title: the main window "Cyanotype"; the others keep their own titles ("Import from Factorio", "About your Factorio", …) as now, since Windows shows the app's icon beside them;
- the program file, **Cyanotype.exe** (`AssemblyName` in `Blueprint.App.csproj`): the taskbar, Task Manager, a shortcut and the installer go by it. Product and title in the assembly's version info ("Cyanotype"), so Windows' "Open with" and Properties name it right;
- the startup check window and About your Factorio, wherever they say "Blueprint Designer"; message box titles (the error box, Factorio not found, choose a library folder) and the Import from Factorio prompt;
- the README's title and first lines, which keep saying it is unofficial, not affiliated with Wube Software, and needs a copy of Factorio (CLAUDE.md "Keep it clearly unofficial").

**What keeps its name** (inside, never seen by the user): the projects and namespaces (`Blueprint.Format`, `.GameData`, `.Render`, `.Library`, `.App`), the solution, the drag-and-drop format string, the dev tools and their scenarios (`bpd-…`), the docs' history. Messages that say "the designer" stay: it is what the app does.

**The app's own folder:** `%APPDATA%\BlueprintDesigner` (settings, learned fields, the error log, declined imports) becomes `%APPDATA%\Cyanotype`. `AppPaths.Folder` works the folder out once, on first use, before any path in it is read (the crash log's path is a static field, settings load first thing): 
- the new folder exists: it is used; an old folder beside it (an old build still running, say) is left alone;
- else the old folder exists: it is moved (`Directory.Move`, one rename on the same drive); if that fails (`IOException` or `UnauthorizedAccessException`: a file open elsewhere), the new folder is used if it now exists (another copy of the app moved it meanwhile), else the old one for this run, and the move is tried again next start;
- else the new folder, made when first written.
A failed move is logged, once the app is up, in the folder the run uses. Nothing is copied twice, nothing lost.

**The theme named Cyanotype** keeps its name: it is the app's own look, and View ▸ Theme ▸ Cyanotype reads as "the app's colours". (The other is Dark.)

## 2. The icons

**The drawing** (shown to the user, 2026-12-26): a rounded square of Prussian blue (the theme's `#0E2A47` edge, a brighter `#1B4F8A` sheet), a faint grid in the theme's accent `#7FD4FF`, and on it a white drawing of a machine (a square with a smaller square inside) fed by a belt (two lines, a chevron between them), as a blueprint shows one. Drawn from scratch: nothing from the game, no Factorio logo.

**Each size drawn on its own:** the layout is a 16 × 16 grid, each size drawn at 8× and scaled down, strokes never under a pixel. Below 48 px the grid thins to every fourth line; below 32 px the chevron goes; below 24 px the inner square goes; so 16 px stays a clear box and belt.

**The set:**
- **`Cyanotype.ico`**, one file with 16, 20, 24, 32, 40, 48, 64, 96, 128 and 256 px (Windows picks by scale: 16 and 20 the title bar at 100 % and 125 %, 24 to 40 the taskbar, 48 to 256 Explorer and the desktop). It is the program's icon (`ApplicationIcon`), which every WPF window shows in its title bar and the taskbar unless it sets its own; none does.
- **PNGs of each size**, for the README and a later installer or store page, written by the tool to the folder it is given, not kept in the repo except `docs/cyanotype-256.png`, copied by hand for the README.
- **Stored as Windows' own icons are:** entries below 256 px as 32-bit BMP, 256 px as PNG, so older shell readers show every size (the tool writes the file itself; Pillow's writer stores all as PNG).
- **The installer and desktop shortcut** (none exists yet) take the same `.ico`; nothing more to draw.

**Made by a dev tool,** `tools/icon/make_icons.py` (needs Python with Pillow, dev only, never shipped; `python tools/icon/make_icons.py OUT_DIR`): it writes `src/Blueprint.App/Cyanotype.ico` and the PNGs. The `.ico` is the app's own art and is kept in the repo; changing the drawing is a change to the tool, run again.

## 3. Code and order of work

1. The icon: the tool, `Cyanotype.ico` in the App project as `ApplicationIcon`.
2. The name: `AssemblyName`, `Product`/`AssemblyTitle`, the main window's title, the startup window and About text, the README; the app folder's move (`AppPaths.Folder`, one place for the four paths now spelled out in `App.xaml.cs`, `Settings.cs`, `MainWindow.Mods.cs`, `MainWindow.Import.cs`).
3. CLAUDE.md: the name decided is Cyanotype; the toolchain's run line and the app folder's path.
4. The check: the title bar and taskbar at 100 % (a capture of the running window, as for this spec); the folder moved on a copy of the user's `%APPDATA%\BlueprintDesigner`; 843 tests.

**Checked (2026-12-26):** the title bar shows the icon and "Cyanotype", the taskbar the icon (a capture of the running window); with a file in the old folder held open the move failed, was logged there and the run used the old folder; with nothing open the next start moved it whole, the library and settings as before (a backup was kept); stale `Blueprint.App.exe` builds of the old target removed from `bin`; tests pass.

## 4. Confirmed by the user (2026-12-26)

1. The program file named **Cyanotype.exe** (the taskbar and shortcuts go by it): yes.
2. The app folder moved to `%APPDATA%\Cyanotype`, as §1: yes.
3. The theme keeps the name Cyanotype: yes.
4. The drawing as shown: yes ("nice icons").
