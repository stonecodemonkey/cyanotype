# Themes: Cyanotype and Dark

Draft 3 (2026-12-26), after two review rounds (round 1: four blocking points; round 2: one; all fixed) and the user's answers. **Approved by the user, 2026-12-26.** The user's idea: the app's colours become a choice of theme, with **Cyanotype** (the colours of a real blueprint, deep Prussian blue paper with off-white lines) as the default and the dark theme the app has now, the user's MonolithTheme, as the option. Not yet reviewed or approved.

## 1. What is there now

- **The theme's files** (`src/Blueprint.App/Theme/`), merged by `App.xaml` in this order (by `Theme.xaml` at first; see §7's note):
  - `Palette.xaml`: MonolithTheme's 16 brushes (`WindowBackgroundBrush`, `NormalBrush`, `NormalBorderBrush`, `SelectedBackgroundBrush`, `HoverBrush`, three Disabled brushes, `AccentBrush`, `CheckIconBrush`, `FocusBorderBrush`, `MutedForegroundBrush`, `ErrorBrush`, `WarningBrush`, `InfoBrush`, `TextBrush`). It is the user's theme, copied unchanged (CLAUDE.md, Look).
  - `Controls.xaml` (MonolithTheme's control templates, unchanged) and `Designer.xaml` (the designer's own styles). Both reach the palette by `DynamicResource` (108 and 56 uses; the few `StaticResource` uses are styles, not brushes), so they follow a palette swapped at run time.
  - `Designer.xaml` adds four brushes of its own: `ConfirmBrush` and `ConfirmHoverBrush` (the game's green confirm button), `DangerBrush` and `DangerHoverBrush`.
- **The game-style panels use the palette too.** `GameWindow`, `GameColumn`, `GameRule` and `PartHeader` (the building windows, "Set up new blueprint", the planners' windows, the palette window, the mod view in the building frame: all `Border`s inside `MainWindow.xaml`, called panels below) take `NormalBrush`, `WindowBackgroundBrush`, `NormalBorderBrush` and `HoverBrush`. They copy the game's layout and icons, but their colours are MonolithTheme's, not the game's greys. So under Cyanotype they turn blue, which the user chose (§3).
- **Brushes taken in code:** 110 `FindResource("…Brush")` calls in the App's code (42 `TextBrush`, 21 `NormalBorderBrush`, 19 `MutedForegroundBrush`, and the rest). `FindResource` hands back the brush of the moment, so an element built in code keeps the old theme's colour after a swap until it is built again.
- **Colours written as numbers** (`Color.FromRgb`, `Brushes.…`, hex in XAML), about 60 in the App's code and 30 in `BlueprintCanvas`. Most are the game's own colours: wires, the grid cell's green, the mining bar, the blueprint tool's borders, the leave-out cyan, the red zero slot, quality, the checkered ground of a building's picture. §4 sorts them.
- **Real windows** (subclasses of `Window`): the main window, `StartupWindow` (shown first, from `App.OnStartup`), the modal `ImportWindow`, `ExportWindow` (`MainWindow.Import.cs`) and `NameDialog` (`Dialogs.cs`), and `JsonWindow` (`Dialogs.cs`), the one modeless one.
- **The title bar:** `DarkTitleBar.Use` (6 windows) asks Windows for a dark title bar (`DWMWA_USE_IMMERSIVE_DARK_MODE`).
- **The canvas ground** is `#1E1F22` with grid lines `#2A2C30`, fixed in `BlueprintCanvas` as `static readonly` frozen brushes. The main canvas, the import window's two canvases and the Preview pane (grid off) are `BlueprintCanvas`es.

## 2. The two themes

- **Dark:** `Palette.xaml` as it is. Nothing in it changes.
- **Cyanotype:** a new `Cyanotype.xaml` beside it, with the same 16 keys:

| Key | Cyanotype | Dark (now) | Role |
|---|---|---|---|
| `WindowBackgroundBrush` | `#0E2A47` | `#1e1e1e` | window ground, inset columns |
| `NormalBrush` | `#133659` | `#252526` | panels, the library, floating windows |
| `NormalBorderBrush` | `#2E5A85` | `#3e3e42` | borders, separators |
| `SelectedBackgroundBrush` | `#2A5F95` | `#264f78` | the selected row |
| `HoverBrush` | `#1A426B` | `#2d2d30` | under the mouse, part headers |
| `DisabledBackgroundBrush` | `#133659` | `#252526` | |
| `DisabledBorderBrush` | `#2E5A85` | `#3e3e42` | |
| `DisabledForegroundBrush` | `#5F7F9C` | `#6e6e6e` | |
| `AccentBrush` | `#7FD4FF` | `#297ADA` | focus, links, ticks, lit toggles |
| `CheckIconBrush` | `#7FD4FF` | `#297ADA` | |
| `FocusBorderBrush` | `#7FD4FF` | `#297ADA` | |
| `MutedForegroundBrush` | `#8FB0CC` | `#9d9d9d` | hints, captions |
| `ErrorBrush` | `#FF7A7A` | `#f14c4c` | |
| `WarningBrush` | `#F2C14E` | `#cca700` | |
| `InfoBrush` | `#7FD4FF` | `#3794ff` | |
| `TextBrush` | `#E8EEF4` | `White` | text, paper white |

- **Contrast** (WCAG ratios, worked out from the values): text on the window ground 12.5, on panels 10.6, on the selected row 5.7; muted text 6.4 on the ground and 5.4 on panels; accent 8.9; error 5.8; warning 8.7. All pass AA (4.5) for normal text except where Dark is weak too: disabled text (3.5 on the ground; Dark's is 3.3) and muted text on the selected row (2.9). Disabled text is allowed to be faint (WCAG exempts it).
- **Designer.xaml's own four brushes** stay the same in both themes: the green confirm button and the red danger button are the game's.
- **A rule for new controls:** Cyanotype's accent is light, so text on an accent background is written in `WindowBackgroundBrush`, not `TextBrush` (white on `#7FD4FF` is 1.6). No template puts text on the accent today.

## 3. What follows the theme, and what doesn't

| Part | Follows the theme | Why |
|---|---|---|
| The menu bar, the library tree, the header, the status bar, the Surface box, the dialogs (`NameDialog`, `ExportWindow`), the startup window, the import window, the JSON view (`JsonWindow`) | yes | the app's own frame |
| The building windows, "Set up new blueprint", the planners' windows, the palette window, pickers, Fields, the mod view | yes (the user, 2026-12-26) | they use the palette today |
| The shortcut bar | no | the game's own button art and colours (toolbar-design §2) |
| The canvas ground and its grid | the grid lines only (§5) | the game's sprites are drawn for a dark neutral ground |
| The canvas frame (the line between canvas and library) | yes | |
| Game colours: wires, quality, the grid cell's green and flag, the mining bar, the blueprint tool's borders, the leave-out cyan, the red zero slot, the confirm and danger buttons, the Preview's light-blue hint words, the checkered ground of a building's picture | no | they mean something to players |
| The title bar | yes (§6) | |

**Settled by the user (2026-12-26): the game-style panels follow the theme.** The question was whether they turn Cyanotype blue or stay dark in both themes. The reasoning: they use MonolithTheme's colours now, not the game's greys, so staying dark would mean adding a third colour set for them alone. Following the theme keeps one look across the app. Staying dark keeps them closer to the game's windows. Following the theme is the smaller change. Staying dark is more work than it looks: those panels are built in code with `FindResource` brushes and some literal colours, and each would need its own fixed dark brushes. The spec builds whichever the user picks.

## 4. Colours written as numbers

Each literal colour in the App's code and in `Designer.xaml` is one of these, and the build turns the first kind into palette keys:

- **The app's own colour, written as a number by mistake:** it moves to its palette key (or a new key, defined in both palettes). The build lists each one it finds in the sweep (§8 step 4) and reports the list with the screenshots.
- **A game colour:** it stays a number, with a comment saying it is the game's. The list in §3's "Game colours" row.
- **A colour on the canvas:** see §5.

A test (`ThemeTests`, in the Library tests, which don't reference the App: it finds the repo by walking up from the test's folder to `BlueprintDesigner.sln`'s folder, then reads `src/Blueprint.App/Theme/Palette.xaml` and `Cyanotype.xaml` as XML) checks that both palettes define the same keys, so a key added to one and not the other fails the build.

**The sweep's result (2026-12-26):** of the colours written as numbers in the App's code, two were the app's own error colour (`IndianRed` in the Parametrise window and the parametrised-build prompt) and now take `ErrorBrush`. The rest are the game's and stay: the planners' and blueprint tool's borders, wires, rail marks, quality and lamp colours, the shortcut bar, the range slider, the red limit buttons and taken slots, the equipment grid's backing, the Preview's hint words, the red zero slot, train and vehicle colours, white counts over icons, the startup check's green (beside the theme's red and amber; fine on both grounds). `Brushes.Transparent` is no colour. MonolithTheme's `Palette.xaml` can't gain keys (it stays unchanged), so a colour the app needs in both themes alike goes in `Designer.xaml`.

## 5. The canvas

- **The ground stays `#1E1F22` in both themes**, as the game's sprites, shadows and alt-mode marks were matched against a dark neutral ground.
- **The grid lines** follow the theme: Dark keeps `#2A2C30`; Cyanotype draws them pale blue, `#5B8DB8` at 30% opacity, so the ground reads as blueprint paper without tinting the buildings.
- `BlueprintCanvas` gains a `GridColor` property (default `#2A2C30`). The grid pen becomes per instance: made frozen from the colour when it is set, then `InvalidateVisual`. The Render project knows nothing of themes; the main window sets it on the main canvas; `ImportWindow`, which makes its two canvases in its own constructor, sets theirs itself from the current theme's grid colour (`Themes.GridColor`, §7). The Preview pane (no grid) and building pictures (checkered ground) are unchanged.
- **To show the user** (§8 step 5): faint pale lines on a dark ground are a light touch of "blueprint paper". The screenshots show it, and the user judges whether it reads as Cyanotype or wants more (a brighter line every 8 or 32 tiles, say).

## 6. The title bar

- **Dark:** as now, `DWMWA_USE_IMMERSIVE_DARK_MODE`.
- **Cyanotype:** dark mode on, and on Windows 11 (build 22000 and later) the caption colour (`DWMWA_CAPTION_COLOR`, 35) set to `WindowBackgroundBrush` and the caption text colour (`DWMWA_TEXT_COLOR`, 36) to `TextBrush`, each as a COLORREF (`0x00BBGGRR`). Windows 10 refuses those two attributes and keeps the dark bar, which is fine.
- **Back to Dark:** attributes 35 and 36 are set to `DWMWA_COLOR_DEFAULT` (`0xFFFFFFFF`), or the blue caption would stay.
- `DarkTitleBar` becomes `TitleBar`: `Use(window)` hooks `SourceInitialized` as now and applies the current theme; `Apply(window)` applies it at once through the window's existing handle. On a switch, `Apply` runs for every open window (`Application.Current.Windows`).

## 7. Choosing a theme

- **Where:** a new **View** menu on the menu bar, after Library, with **Theme ▸ Cyanotype** and **Theme ▸ Dark** as radio items (the current one ticked). **A View menu, the user's choice (2026-12-26):** the Library menu is about blueprints, and View has room for later display settings.
- **Saved** in `settings.json` as `"Theme": "Cyanotype"` or `"Dark"`. Missing or unknown means Cyanotype, so the first run, and the user's own next start, gets Cyanotype.
- **Nothing open that was built in code.** Panels built in code take their brushes once (`FindResource`, §1), and several hold work not yet committed (the Parametrise window's draft, the parametrised build waiting for values, Fields' big text editor, schedule and stop-name boxes). So the Theme items are greyed while any such panel is open; their tooltip says "Close the open window to change the theme". The test, from state that exists, re-evaluated each time the View menu opens: `SettingsOpen` (a building's window, both planners' windows, the mod view, Fields), `SetupOpen` (the setup panel, "Set up new blueprint"), `PickerOpen`, `PaletteOpen`, `ParamOpen` (Parametrise), `BuildOpen` (the parametrised-build prompt), or a `JsonWindow` among `Application.Current.Windows`. Popups that close on a click elsewhere close on the menu click anyway. Each of those panels builds its content afresh when it opens (none caches it), so the next one opened after a switch is in the new theme; the build checks this and lists any that doesn't. The modal windows (import, export, About) block the menu anyway. Nothing is closed by a switch, so nothing can be lost.
- **A switch takes effect at once:**
  1. `Application.Current.Resources.MergedDictionaries[0]` (the palette) is replaced by the other file; everything reaching the palette by `DynamicResource` repaints by itself (no brush is reached by `StaticResource`, checked in review).
     - **Fixed 2026-12-26** (the user saw only parts of the window change until a restart): `App.xaml` loaded `Theme.xaml` by `Source`, and a palette swapped inside it repainted only what was built afterwards. The three dictionaries now sit in `App.xaml` directly.
     - The header's name took its colour by `FindResource`, a copy; it now uses `SetResourceReference`.
     - `--switch-theme NAME` (dev) switches after start, never saved; a whole-window shot after a switch matches a fresh start in both directions.
  2. The main canvas's grid colour is set from the theme (`Themes.GridColor`); the import window's canvases read it when it next opens.
  3. `TitleBar.Apply` runs on every open window.
  4. The setting is saved.
- **No restart.** The blueprint in hand, the tool, the open blueprint and its undo are untouched.

## 8. Code and order of work

1. `Cyanotype.xaml`, and a small `Themes` class (the current theme, its grid colour, `Apply`). `App.xaml` (first `Theme.xaml`) keeps `Palette.xaml` as its first merged dictionary in XAML, so Dark always loads, even if Cyanotype is broken (§9): XAML dictionaries load in `App.InitializeComponent`, before `OnStartup` could catch anything. At the very top of `App.OnStartup`, before `StartupWindow` or any other window is made, and on both paths (a normal start, which loads `settings.json` there, and a tool run with `--screenshot`, which doesn't load it there), the app reads the theme: `--theme NAME` (a new dev option in `StartupOptions`, used for this run only and never saved) wins, else the setting, else Cyanotype. For Cyanotype it sets `MergedDictionaries[0]` to a new `ResourceDictionary` from `pack://application:,,,/Theme/Cyanotype.xaml` inside a try/catch; a failure is logged (`errors.log`), the theme stays Dark, and a flag tells `MainWindow` to say so on the status bar once it exists. `MainWindow` reads the same choice from `Themes`, not its own copy of the settings.
2. `ThemeTests`: the two palettes have the same keys.
3. The switch (§7): the View menu, the setting, greying the Theme items while a panel is open, `GridColor`, `TitleBar`.
4. §4's sweep of colours written as numbers: each moved to a key or marked as the game's.
5. **The check:** screenshots of the main window, the library, a building window, "Set up new blueprint", the palette window and a dialog in each theme (`--screenshot` with a new `--theme NAME` dev option), looked at by the user.

Docs: CLAUDE.md's Look line (two themes, Cyanotype the default; MonolithTheme unchanged as Dark).

## 9. Rolling back (the user, 2026-12-26: "make sure we can roll back if this blows up")

- **Its own branch.** The work is done on a branch `themes`, made from `m0-speed-spike` at the commit that approves this spec. Each step of §8 is its own commit there. It joins `m0-speed-spike` only when the user has tried it and says so. If it goes wrong, the branch is dropped and `m0-speed-spike` is as it was; a step that goes wrong is reverted by its own commit.
- **Dark is always one click away.** View ▸ Theme ▸ Dark puts back today's look exactly, as `Palette.xaml`, `Controls.xaml` and every control's template are unchanged.
- **If Cyanotype won't load** (a broken `Cyanotype.xaml`, say), the start falls back to `Palette.xaml`, logs the error in `errors.log`, and says so on the status bar, so the app always opens.
- **A way back from outside the app:** `"Theme": "Dark"` in `settings.json`, or the `--theme dark` option, starts it in Dark whatever the menu last saved.
- **The colour sweep** (§8 step 4) changes code in many files; it is one commit of its own, so it can be reverted alone without losing the rest.

## 10. Not here

- More themes, a light theme, or colours chosen by the user.
- Following Windows' own light or dark setting.
- Renaming the app (Cyanotype as the app's name was talked about; this spec is only the theme).
