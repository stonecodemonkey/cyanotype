# Capture the canvas

Draft 3 (2027-01-02), reviewed by an agent in two rounds, nothing serious left, **approved by the user (2027-01-02)**. Built and tested by the user (2027-01-02). Asked for by the user (2027-01-02): capture the canvas from the designer, with a setting for where captures are saved.

## 1. What it does

**F12**, or **View ▸ Capture canvas**, saves a picture of the canvas to your capture folder, at once and without a dialog. F12 is what Steam uses in the game, and nothing in the designer uses it.

- **The picture is what the canvas shows**, at the screen's own pixel size: same place and zoom, with alt mode, the grid and the theme as they are. To picture a whole blueprint, press Home (Fit) first.
- **The canvas only.** The library, the menu, the Fit button, the shortcut bar and any window floating over the canvas are left out; what they cover is drawn.
- **With F12, what is under the cursor and in hand is in it**: a turret's range, a pipe network, a building about to be placed. That is as far as the canvas shows it: a module or copied settings on the cursor are drawn outside it, and a moving view hides the hand. From the menu none of that is in it: the capture clears the cursor's place first, as leaving the canvas does. That is how to get a clean picture, or move the cursor off the canvas before F12.
- **PNG**, in real screen pixels, with Windows' display scaling counted.

## 2. The file

`NAME YYYY-MM-DD HH.MM.SS.png`, in local time: `Sulfur Miner 2027-01-02 06.15.30.png`. NAME is the name of the blueprint on the canvas (not of what is selected in the library), made safe for a file as the library's files are (`Library.SafeName`), or `Blueprint` when it has none. If the file exists, ` (2)`, ` (3)` and so on is added: a capture never overwrites anything.

The status bar then says `Captured to C:\…\Sulfur Miner 2027-01-02 06.15.30.png`.

## 3. The folder

The app has no settings window; its settings are in the menus (Library folder…, Theme), so this one is too. In the View menu, after Theme:

| Item | |
|---|---|
| **Capture canvas** (F12) | greyed without a blueprint open |
| **Capture folder…** | chooses the folder; the tooltip names the one in use |
| **Open capture folder** | in Explorer; greyed until one is chosen. If it is gone, the status bar says so |

- There is no default. **The first capture asks for the folder**, then saves there. Windows' Pictures folder is often in OneDrive, and the app shouldn't put files there unasked. The question opens at the folder above your library's; Capture folder… opens at the folder in use when there is one.
- **It can be changed at any time** with Capture folder…, with or without a blueprint open (the user, 2027-01-02). The next capture goes to the new folder; earlier ones stay where they are.
- Cancelling the question captures nothing and changes nothing.
- It is kept as `CaptureFolder` in `settings.json`.
- If the folder is gone (a drive unplugged), the capture asks again, starting from the nearest folder above it that still exists, or from the library's if there is none. The picture is taken before the question, so it is the moment F12 was pressed.

## 4. When it can't

- **No blueprint open:** F12 says `Open a blueprint to capture it.`
- **The file can't be written** (folder read-only, disk full): the status bar says why, and a file this capture left half-written is removed.
- **F12 held down** captures once.
- F12 works with a floating window open and while typing in a box. It doesn't work in the import window or another dialog, which are windows of their own.

## 5. Building it

1. `MainWindow.Capture.cs`: the key, the menu items, the picture, the saving. The key is handled in `Window_PreviewKeyDown` beside `LibraryPanelKey`, before `BarKey` and `EditorKey`, which takes every key while "Set up new blueprint" is open; repeats are ignored.
2. The picture is made as `--screenshot` makes it today (`SaveScreenshotAsync`: a `VisualBrush` of the canvas into a `RenderTargetBitmap` at the screen's DPI). That part alone becomes one method both use, its size rounded and not cut off. The capture calls `Canvas.UpdateLayout()` and draws at once: the wait before it in `SaveScreenshotAsync` stays there, or a capture during a scroll would show a later view.
3. `Settings.CaptureFolder`. The file's name (name and time, in the invariant calendar) goes in Blueprint.Library, where the tests reach it; `Library.UniquePath` adds the (2).
4. The PNG is made in memory, then written with `FileMode.CreateNew`, so nothing can be overwritten.
5. Before the folder question opens, the canvas lets go of the mouse. `OnLostMouseCapture` ends placing, mining and drags today but not a copy or cut box, which would follow the cursor afterwards with no button held: it ends that too. The box is dropped, not carried out: `SelectionMade` is not raised (Cut would delete what is in it). A new event, `SelectionDropped`, has the main window clear its own `_selectBox` and the marks on the buildings; the tool stays in hand. Alt+Tab during a box then drops it as well, as it already ends placing.
6. The README gets a line.

Tests: names (unsafe characters, none, taken twice). In the app: a capture against a `--screenshot` of the same view; the first time, cancel, a folder that is gone, one that can't be written; F12 with something in hand and during a scroll, just after one, from the menu with the library hidden, with a schedule's popup open, and while dragging a cut box with no folder chosen (no marks left, nothing cut).

## 6. Left out

- **Copying the picture to the clipboard:** it would push out a blueprint string you had copied.
- **The whole blueprint in one large picture**, closer than the window fits. Possible later; a large platform at full detail is over 10,000 pixels wide.
