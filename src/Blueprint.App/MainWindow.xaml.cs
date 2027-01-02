using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Blueprint.App.Dev;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;
using Microsoft.Win32;

namespace Blueprint.App;

public partial class MainWindow : Window
{
    public static readonly RoutedCommand FitCommand = new();

    private readonly StartupOptions _options;
    private readonly FrameMeter _meter = new();
    private readonly DispatcherTimer _statusTimer;
    private FactorioInstall? _install;

    /// <summary>What the designer makes new is stamped with: the install's version (docs/small-functions.md §1).</summary>
    private long _newVersion = Format.Blueprint.DefaultVersion;
    private Prototypes? _prototypes;
    private BlueprintFile? _file;
    private Format.Blueprint? _blueprint;
    private bool _benchmarking;
    private readonly StartupResult? _startup;

    /// <summary>The install's version for new things, remembered so a log without a map build doesn't drop it to build 0.</summary>
    private void ReadNewVersion(FactorioInstall install)
    {
        if (GameCheck.NewBlueprintVersion(install.InstallPath, install.UserDataPath, _settings.LastGameVersion) is not { } version) return;
        _newVersion = version.Packed;
        if (_settings.LastGameVersion != version.ToString())
        {
            _settings.LastGameVersion = version.ToString();
            _settings.Save();
        }
    }

    /// <param name="startup">What the startup check found (the game and its data, read); null for tool runs, which find it themselves.</param>
    public MainWindow(StartupResult? startup = null)
    {
        _startup = startup;
        InitializeComponent();
        TitleBar.Use(this);
        _options = StartupOptions.Parse(Environment.GetCommandLineArgs().Skip(1).ToArray());
        ApplyThemeToCanvas(); // docs/theme.md §5
        if (Themes.LoadError is { } themeError) Loaded += (_, _) => Message(themeError); // §9: Dark stood in for Cyanotype
        if (_options.Maximized) WindowState = WindowState.Maximized;
        // The dev buttons and the frame timings (a readout from the M0 speed test) only for development runs.
        if (_options.Dev || _options.Bench || _options.Generate is not null)
        {
            _meter.Start();
            GenerateButton.Visibility = BenchButton.Visibility = FrameItem.Visibility = FrameSeparator.Visibility = Visibility.Visible;
        }
        CommandBindings.Add(new CommandBinding(FitCommand, (_, _) => Canvas.FitToView()));
        HookEditor();
        Canvas.ViewChanged += (_, _) => UpdateZoomText();
        _statusTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background,
            (_, _) => UpdateFrameText(), Dispatcher);
        Loaded += (_, _) => ApplyLibrarySettings(); // docs/library-panel.md §1
        Loaded += async (_, _) => await StartAsync();
        Closed += (_, _) =>
        {
            _meter.Dispose();
            _watcher?.Dispose();
        };
    }

    private async Task StartAsync()
    {
        if (_options.Import is { } import)
        {
            ImportAndClose(import, _options.LibraryFolder);
            return;
        }
        if (FrameItem.IsVisible) _statusTimer.Start(); else _statusTimer.Stop(); // made running
        Canvas.Focus();
        if (_startup is { } read)
        {
            // The game data before the library: the last blueprint is then laid out once, with its buildings known.
            UseInstall(read.Install);
            _prototypes = read.Prototypes;
            BuildPalette();
            BuildShortcutBar();
            FillSurfaceBox();
            Dev.StartClock.Mark("palette and toolbar built");
        }
        if (_options.BlueprintFile is null && _options.Generate is null && !_options.Bench) await OpenLibraryAsync(ask: _startup is null);
        Dev.StartClock.Mark("library read");
        if (_startup is null && FindInstall() is { } found) UseInstall(found);

        void UseInstall(FactorioInstall install)
        {
            _install = install;
            Canvas.Icons = new IconCache(install);
            Canvas.Sprites = new SpriteCache(install);
            ReadNewVersion(install);
        }

        string? dump = _startup is null ? FindDump() : null;
        if (_startup is { } checkedAtStart)
        {
            Message($"Factorio {GameCheck.Version(checkedAtStart.Install.InstallPath)}: {checkedAtStart.Prototypes.Placeable.Count:N0} buildings");
            GenerateButton.IsEnabled = true;
            ResolveIcons();
            await LoadModsAsync();
            Dev.StartClock.Mark("library read again");
        }
        else if (dump is not null)
        {
            Message("Loading game data…");
            var watch = Stopwatch.StartNew();
            try
            {
                _prototypes = await Task.Run(() => Prototypes.Load(dump));
                Message($"Game data: {_prototypes.Placeable.Count} placeable entities, read in {watch.ElapsedMilliseconds} ms"
                        + (_install is null ? "; no install, so no icons" : ""));
                GenerateButton.IsEnabled = true;
                BuildPalette();
                BuildShortcutBar();
                FillSurfaceBox();
                ResolveIcons();
                await LoadModsAsync();
            }
            catch (Exception e) when (e is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
            {
                Message("Could not read the prototype dump: " + e.Message);
            }
        }
        else Message("No prototype dump: every entity is drawn as unknown.");

        if (_startup is null && _blueprint is not null) ShowBlueprint(_blueprint); // pasted while loading: lay out again with the prototypes

        if (_options.TimeStart is { } startReport)
        {
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle);
            Dev.StartClock.Mark("idle");
            Dev.StartClock.Write(startReport);
            Close();
            return;
        }

        if (_options.Detail is { } detail) BlueprintCanvas.DetailMinScale = detail;
        if (_options.BlueprintFile is { } path) Open(File.ReadAllText(path), Path.GetFileName(path));
        if (_options.Generate is { } count || _options.Bench) Generate(_options.Generate ?? 20000);
        if (_options.Bench) await RunBenchmarkAsync();
        if (_options.TimePan is { } pans && Canvas.Scene is not null)
        {
            File.WriteAllText(pans, await new Dev.PanTimer(Canvas, () => _install is null ? null : new SpriteCache(_install)).RunAsync(_options.Zoom ?? 32));
            Close();
        }
        else if (_options.Flicker is { } flicker && Canvas.Scene is not null)
        {
            await Task.Delay(2500); // sprites and icons load
            if (_options.Detail is not null)
            {
                // With --hand and --mouse, what the cursor shows too; --click X,Y edits there between scrolls, --key Undo and NoAlt after.
                if (_options.Hand is { } held) Take(held);
                _mouseWorld = _options.Mouse;
                UpdateGhost();
                Action? edit = _options.Clicks.Count == 0 ? null : () =>
                {
                    foreach (var at in _options.Clicks) Place(at, first: true);
                    if (_options.Steps.Contains("Undo")) Undo();
                    if (_options.Steps.Contains("NoAlt")) Canvas.AltMode = false;
                    _mouseWorld = _options.Mouse;
                    UpdateGhost();
                };
                File.WriteAllText(flicker, await Dev.FlickerTest.CompareBlocks(Canvas, _options.Zoom is { } one ? [one] : [9.6, 9.6, 10, 16, 24, 37.5], flicker, edit));
            }
            else File.WriteAllText(flicker, Dev.FlickerTest.Run(Canvas, _options.Zoom is { } only ? [only] : [6, 12]));
            Close();
        }
        else if (_options.TimeEdits is { } times) await TimeEditsAsync(times);
        else if (_options.Screenshot is { } shot)
        {
            if (Enum.TryParse<ThemeName>(_options.SwitchTheme, ignoreCase: true, out var theme)) SwitchTheme(theme, save: false);
            if (_options.HideLibrary) SetLibraryShown(false, save: false);
            if (_options.CloseBlueprint) CloseBlueprint(save: false);
            await SaveScreenshotAsync(shot);
        }
    }

    /// <summary>Saves every blueprint string in a text file into the library folder, reports what it made, and closes.</summary>
    private void ImportAndClose(string file, string? library)
    {
        var report = new System.Text.StringBuilder();
        try
        {
            if (library is null) throw new ArgumentException("--import needs --library FOLDER.");
            string[] strings = File.ReadAllText(file).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            int done = 0;
            foreach (string text in strings)
            {
                try
                {
                    var holder = BlueprintString.Decode(text) as System.Text.Json.Nodes.JsonObject
                        ?? throw new FormatException("not a JSON object");
                    string made = Blueprint.Library.Library.Import(holder, library);
                    int blueprints = Directory.Exists(made)
                        ? Directory.GetFiles(made, "*" + Blueprint.Library.Library.BlueprintExtension, SearchOption.AllDirectories).Length
                        : 1;
                    report.AppendLine($"{Path.GetFileName(made)}  ({blueprints} file{(blueprints == 1 ? "" : "s")})");
                    done++;
                }
                catch (Exception e) when (e is FormatException or System.Text.Json.JsonException or IOException)
                {
                    report.AppendLine($"Skipped a string starting {text[..Math.Min(12, text.Length)]}…: {e.Message}");
                }
            }
            report.Insert(0, $"Imported {done} of {strings.Length} strings into {library}:\n\n");
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException)
        {
            report.Insert(0, "Import failed: " + e.Message + "\n");
        }
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file))!, Path.GetFileNameWithoutExtension(file) + "-report.txt"), report.ToString());
        MessageBox.Show(this, report.ToString(), "Import");
        Close();
    }

    /// <summary>Dev: saves the canvas as a PNG (to check drawing without a person looking), then exits.</summary>
    private async Task SaveScreenshotAsync(string path)
    {
        if (_options.Zoom is { } zoom && Canvas.Scene is { Bounds.IsEmpty: false } scene)
            Canvas.CenterOn(_options.Center ?? new Point(scene.Bounds.X + scene.Bounds.Width / 2, scene.Bounds.Y + scene.Bounds.Height / 2), zoom);
        if (_options.Hand is { } hand)
        {
            Take(hand);
            if (_options.Turn) Rotate(back: false);
            foreach (var step in _options.Steps)
            {
                if (step is Point click)
                {
                    _mouseWorld = click;
                    Place(click, first: true);
                }
                else if (step is "G" && RailInHand) SwitchRailLayer();
                else if (step is "R" or "ShiftR")
                {
                    _mouseWorld = _options.Mouse ?? _mouseWorld;
                    Rotate(back: step is "ShiftR");
                }
            }
            for (int i = 0; i < _options.Drag.Count; i++)
            {
                if (i == 0) _history?.BeginGroup();
                _mouseWorld = _options.Drag[i];
                Place(_options.Drag[i], first: i == 0);
                if (i == _options.Drag.Count - 1) EndGroup();
            }
            if ((_options.Clicks.Count > 0 || _options.Drag.Count > 0) && _history is not null)
                File.WriteAllText(Path.ChangeExtension(path, ".json"), _history.Blueprint.Json.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            _mouseWorld = _options.Mouse;
            UpdateGhost();
        }
        else if (_options.Mouse is { } hover)
        {
            // The cursor over the canvas with an empty hand; --key Copy then copies the settings there, the cursor still.
            _mouseWorld = hover;
            UpdateGhost();
            if (_options.Steps.Contains("Copy")) CopySettingsAt(hover);
        }
        if (_options.Hand is not null || _options.Mouse is not null)
        {
            if (_options.GhostBench > 0 && _options.Mouse is { } from)
            {
                var lines = new List<string>();
                for (int k = 0; k < _options.GhostBench; k++)
                {
                    _mouseWorld = new Point(from.X + (_options.GhostStill ? 0.01 * (k % 2) : k), from.Y);
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    UpdateGhost();
                    double ghost = watch.Elapsed.TotalMilliseconds;
                    watch.Restart();
                    Canvas.UpdateLayout(); // the redraw the move asked for
                    var target = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Canvas.ActualWidth, (int)Canvas.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    target.Render(Canvas);
                    lines.Add($"{_mouseWorld.Value.X} ghost {ghost:F1} ms, draw {watch.Elapsed.TotalMilliseconds:F1} ms, parts {Canvas.Ghost?.Parts.Count}");
                }
                File.WriteAllLines(Path.ChangeExtension(path, ".bench.txt"), lines);
            }
        }
        if (_options.Palette) SetPaletteOpen(true);
        await Task.Delay(2500); // icons and sprites load in the background
        FrameworkElement shot = Canvas;
        if (_options.ModBuilding is { } modBuilding)
        {
            OpenModView(modBuilding, _modCatalog?.Find(modBuilding)); // a mod's name shows the mod, else the building
            await Task.Delay(1500);
            ResolvePaletteIcons();
            shot = (FrameworkElement)Content;
        }
        else if (_options.Parametrise)
        {
            OpenParametrise();
            await Task.Delay(1500);
            // A tick on the first unticked item row, to show its placeholder arriving (the user's test of C2).
            var timer = System.Diagnostics.Stopwatch.StartNew();
            if (_draft?.Rows.FirstOrDefault(r => !r.IsNumber && !r.Ticked) is { } row) TickDraftRow(row, true);
            UpdateLayout();
            File.WriteAllText(Path.ChangeExtension(_options.Screenshot!, ".time.txt"), $"{_draft?.Rows.Count} rows, tick {timer.Elapsed.TotalMilliseconds:F0} ms");
            await Task.Delay(1500);
            ResolveParamIcons();
            shot = (FrameworkElement)Content;
        }
        else if (_options.Paste is { } pasteFile)
        {
            // A parametrised string as Ctrl+V takes it, the first slot filled, the hand at --mouse; what is in hand written beside the shot.
            var timer = System.Diagnostics.Stopwatch.StartNew();
            PasteIntoHand(File.ReadAllText(pasteFile));
            double paste = timer.Elapsed.TotalMilliseconds;
            double pick = 0;
            if (_options.Pick?.Split(':') is [var type, var name, ..] parts && _buildSlots.FirstOrDefault(s => !s.IsNumber) is { } slot && _buildHeld is { } held)
            {
                timer.Restart();
                _buildIds[slot.Parameter] = new BuildValue(type, name, parts.Length > 2 ? parts[2] : "normal");
                ResolveBuild(held);
                ShowBuild();
                pick = timer.Elapsed.TotalMilliseconds;
            }
            _mouseWorld = _options.Mouse ?? _mouseWorld;
            UpdateGhost();
            if (_print is not null)
                File.WriteAllText(Path.ChangeExtension(_options.Screenshot!, ".hand.txt"),
                    $"paste {paste:F0} ms, pick {pick:F0} ms, {_buildSlots.Count} slots\n"
                    + string.Join("\n", _print.Entities.Select(e => e.Json.ToJsonString())));
            await Task.Delay(1500);
            ResolvePaletteIcons();
            _mouseWorld = _options.Mouse ?? _mouseWorld; // the real mouse may have left the canvas meanwhile
            UpdateGhost();
            await Task.Delay(500);
            shot = (FrameworkElement)Content;
        }
        else if (_options.ToolBox?.Split(',') is [var x1, var y1, var x2, var y2] && _history is not null)
        {
            double D(string s) => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
            ToggleBlueprintTool();
            BlueprintBox(new Rect(new Point(D(x1), D(y1)), new Point(D(x2), D(y2))));
            if (_newDraft is { } draft && _options.ToolFilters is { } named)
            {
                foreach (string word in named.Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    bool on = !word.StartsWith('-');
                    if (Enum.TryParse<BlueprintFilter>(word.TrimStart('-'), true, out var filter)) draft.Filters = draft.Filters.With(filter, on);
                }
                DraftChanged();
            }
            if (_options.ToolCreate)
            {
                CreateBlueprint_Click();
                if (_print is not null) File.WriteAllText(Path.ChangeExtension(_options.Screenshot!, ".txt"), _print.Encode(railGrid: GridStepOf(_print)));
                _mouseWorld = _options.Mouse ?? _mouseWorld;
                UpdateGhost();
            }
            await Task.Delay(1500);
            ResolvePaletteIcons();
            shot = (FrameworkElement)Content;
        }
        else if (_options.Planner is { } plannerFile)
        {
            if (await LoadPlannerAsync(Path.GetFullPath(plannerFile)) is { } view)
            {
                OpenPlannerView(view);
                if (_options.PlannerPick?.Split(':') is [var side, var at, ..] parts && int.TryParse(at, out int pairIndex))
                {
                    OpenUpgradePicker(view, pairIndex, side, UpgradeSettings.Read(view.Content).Mappers.FirstOrDefault(m => m.Index == pairIndex));
                    await Task.Delay(300);
                    // A slot of the settings box: the Nth slot button under the picker's box.
                    if (parts.Length > 2 && int.TryParse(parts[2], out int slot)
                        && PickerHost.Content is System.Windows.Controls.DockPanel body && body.Children.OfType<System.Windows.Controls.Border>().FirstOrDefault() is { } box
                        && FindSlots(box).Skip(slot).FirstOrDefault() is { } button)
                        button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                }
            }
            await Task.Delay(1500);
            ResolvePaletteIcons();
            shot = (FrameworkElement)Content;
        }
        else if (_options.Open is { } open)
        {
            // The whole window; with the window of the building there, if there is one (an empty spot shows the window as it is).
            if (_history is not null && Canvas.Scene is { } openScene
                && openScene.ItemAt(open) is var index and >= 0 && index < _history.Blueprint.Entities.Count)
            {
                var opened = _history.Blueprint.Entities[index];
                if (_options.Module?.Split(':') is [var module, ..] named && _prototypes?.Find(opened.Name) is { } openedInfo)
                {
                    SetCursorItem((module, named.Length > 1 ? named[1] : "normal"));
                    FillWithModule(opened, openedInfo, _cursorItem!.Value);
                    File.WriteAllText(Path.ChangeExtension(path, ".txt"), $"{MessageText.Text}\n{opened.Json.ToJsonString()}\n");
                }
                OpenSettings(opened);
                if (_options.Panels)
                {
                    _circuitOpen = _logisticOpen = true;
                    ShowSettings();
                }
                if (_options.Grid)
                {
                    _gridView = true;
                    ShowSettings();
                }
            }
            await Task.Delay(1500);
            ResolvePaletteIcons();
            shot = (FrameworkElement)Content;
        }
        if (_options.Window)
        {
            ResolvePaletteIcons();
            shot = (FrameworkElement)Content;
        }
        Canvas.InvalidateVisual();
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle);
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(Canvas);
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
            (int)(shot.ActualWidth * dpi.DpiScaleX), (int)(shot.ActualHeight * dpi.DpiScaleY),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, System.Windows.Media.PixelFormats.Pbgra32);
        // Through a brush: rendering the canvas itself would keep its place in the window (offset by the library panel).
        var visual = new System.Windows.Media.DrawingVisual();
        using (var context = visual.RenderOpen())
            context.DrawRectangle(new System.Windows.Media.VisualBrush(shot), null, new Rect(0, 0, shot.ActualWidth, shot.ActualHeight));
        bitmap.Render(visual);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using (var stream = File.Create(path)) encoder.Save(stream);
        if (_options.Window) await Task.Delay(8000); // time for a screen capture of the window as Windows shows it
        Close();
    }

    private void AboutFactorio_Click(object sender, RoutedEventArgs e) =>
        new StartupWindow(_settings, about: true, owner: this).ShowDialog();

    private FactorioInstall? FindInstall()
    {
        if (_options.InstallPath is { } given && FactorioInstall.IsInstall(given)) return new FactorioInstall(given, GameCheck.UserDataOf(given));
        if (FactorioInstall.Find() is { } found) return found;

        MessageBox.Show(this, "Factorio wasn't found in your Steam libraries. Choose the folder Factorio is installed in "
                              + "(the one holding bin and data). The designer draws with its graphics.",
            "Cyanotype", MessageBoxButton.OK, MessageBoxImage.Information);
        var dialog = new OpenFolderDialog { Title = "Choose the Factorio folder" };
        while (dialog.ShowDialog(this) == true)
        {
            if (FactorioInstall.IsInstall(dialog.FolderName)) return new FactorioInstall(dialog.FolderName, GameCheck.UserDataOf(dialog.FolderName));
            MessageBox.Show(this, "That folder has no data\\base folder in it.", "Cyanotype");
        }
        return null;
    }

    private string? FindDump()
    {
        string? path = _options.DumpPath ?? Prototypes.DefaultDumpPath;
        if (path is not null && File.Exists(path)) return path;

        var dialog = new OpenFileDialog
        {
            Title = "Choose the prototype dump (data-raw-dump.json, from factorio.exe --dump-data)",
            Filter = "Prototype dump|data-raw-dump.json|JSON|*.json",
            InitialDirectory = Path.Combine(FactorioInstall.DefaultUserDataPath, "script-output"),
        };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private async void Paste_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        string text;
        try
        {
            text = Clipboard.GetText();
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            Message("The clipboard is busy; try again.");
            return;
        }
        if (string.IsNullOrWhiteSpace(text))
        {
            Message("The clipboard holds no text. Copy a blueprint string first.");
            return;
        }
        if (await PasteIntoLibraryAsync(text))
        {
            ShowLibraryIfHidden(); // so the user sees where it went (docs/library-panel.md §1)
            return;
        }
        Open(text, "clipboard");
    }

    private void Open(string text, string source)
    {
        BlueprintFile file;
        try
        {
            file = BlueprintFile.Decode(text);
        }
        catch (Exception e) when (e is FormatException or System.Text.Json.JsonException)
        {
            Message($"Not a blueprint string ({source}): {e.Message}");
            return;
        }
        var blueprints = file.Blueprints;
        if (blueprints.Count == 0)
        {
            Message("That has no blueprints in it (a planner, or an empty book).");
            return;
        }
        _file = file;
        _shownPath = null;
        ShowBlueprint(blueprints[0].Blueprint);
        Message($"Opened from {source}" + (file.IsBook ? $": a book of {blueprints.Count} blueprints" : ""));
        CommandManager.InvalidateRequerySuggested();
    }

    private void ShowBlueprint(Format.Blueprint blueprint)
    {
        _blueprint = blueprint;
        BlueprintHeader.Visibility = Visibility.Visible;
        ShowHeaderName(blueprint);
        ShowGridCell(blueprint);
        UseSurface(blueprint, _shownPath);
        var scene = Scene.Build(blueprint, _prototypes, platform: _surface?.Platform);
        Dev.StartClock.Mark("blueprint laid out");
        ShowScene(scene, blueprint);
        _ = Canvas.PreloadSprites();
        Canvas.UpdateLayout();
        Canvas.FitToView();
        ShowCounts(blueprint, scene);
        StartEditing(blueprint);
        if (Dev.StartClock.On)
            Dispatcher.BeginInvoke(() => Dev.StartClock.Mark(_prototypes is null ? "blueprint on screen, its buildings unknown" : "blueprint on screen"), DispatcherPriority.Loaded);
    }

    private void ShowCounts(Format.Blueprint blueprint, Scene scene)
    {
        int unknown = _prototypes is null ? 0 : scene.UnknownCount;
        EntitiesText.ToolTip = null;
        EntitiesText.Text = $"{scene.Items.Length:N0} entities" + (unknown > 0 ? $" ({unknown:N0} unknown)" : "")
                            + CheckPlaced(blueprint, scene)
                            + (blueprint.Label is { } label ? $" · {label}" : "");
    }

    private void Copy_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        string text;
        try
        {
            if (SelectedNode is { } node) text = StringOf(node);
            else if (_file is not null) text = _file.IsBook ? BlueprintString.Encode(Library.Library.SortedForGame(_file.Root)) : _file.Encode();
            else return;
        }
        catch (Exception ex) when (ex is IOException or FormatException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            Message($"Couldn't read it: {ex.Message}");
            return;
        }
        Clipboard.SetText(text);
        Message(SelectedNode is { IsDirectory: true } ? "Book string copied: paste it in the game." : "Blueprint string copied: paste it in the game.");
    }

    private void HasBlueprint(object sender, CanExecuteRoutedEventArgs e) => e.CanExecute = _file is not null || SelectedNode is not null;

    private void Fit_Click(object sender, RoutedEventArgs e) => Canvas.FitToView();

    private void Generate_Click(object sender, RoutedEventArgs e) => Generate(20000);

    private void Generate(int count)
    {
        if (_prototypes is null)
        {
            Message("The generator needs the prototype dump.");
            return;
        }
        var watch = Stopwatch.StartNew();
        _file = TestBlueprint.Generate(_prototypes, count);
        _shownPath = null;
        ShowBlueprint(_file.Blueprints[0].Blueprint);
        Message($"Generated {count:N0} entities in {watch.ElapsedMilliseconds} ms");
        CommandManager.InvalidateRequerySuggested();
    }

    private async void Bench_Click(object sender, RoutedEventArgs e) => await RunBenchmarkAsync();

    private async Task RunBenchmarkAsync()
    {
        if (_benchmarking) return;
        if (Canvas.Scene is null || Canvas.Scene.Items.Length == 0)
        {
            Message("Open or generate a blueprint first.");
            return;
        }
        _benchmarking = true;
        BenchButton.IsEnabled = false;
        Message("Benchmark running: hands off the mouse for about 35 seconds…");
        var results = await new Benchmark(Canvas, _meter).Run();
        string report = Benchmark.Report(results, Canvas.Scene.Items.Length, Canvas.RenderSize);
        _benchmarking = false;
        BenchButton.IsEnabled = true;
        Canvas.FitToView();

        if (_options.BenchOut is { } outPath) File.WriteAllText(outPath, report);
        Message("Benchmark done.");
        if (_options.ExitAfterBench)
        {
            Close();
            return;
        }
        Clipboard.SetText(report);
        MessageBox.Show(this, report + "\nThe report is on the clipboard.", "Benchmark");
    }

    private void UpdateZoomText() => ZoomText.Text = $"zoom {Canvas.Zoom:0.##}× ({Canvas.ScreenPixelsPerTile:0.#} px/tile)";

    private void UpdateFrameText() =>
        FrameText.Text = $"frame {_meter.AverageMs,5:0.0} ms (worst {_meter.WorstMs,5:0.0})  "
                         + $"OnRender {Canvas.LastRenderMs,5:0.00} ms  drawn {Canvas.LastVisibleCount:N0}"
                         + (Canvas.Icons is { } icons ? $"  icons {icons.Loaded}" + (icons.Failed > 0 ? $" ({icons.Failed} missing)" : "") : "")
                         + (Canvas.Sprites is { } sprites ? $"  sprites {sprites.Loaded}" + (sprites.Failed > 0 ? $" ({sprites.Failed} missing)" : "") : "");

    private void Message(string text) => MessageText.Text = text;
}
