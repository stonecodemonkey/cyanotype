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
    private Prototypes? _prototypes;
    private BlueprintFile? _file;
    private Format.Blueprint? _blueprint;
    private bool _benchmarking;

    public MainWindow()
    {
        InitializeComponent();
        _options = StartupOptions.Parse(Environment.GetCommandLineArgs().Skip(1).ToArray());
        if (_options.Maximized) WindowState = WindowState.Maximized;
        CommandBindings.Add(new CommandBinding(FitCommand, (_, _) => Canvas.FitToView()));
        Canvas.ViewChanged += (_, _) => UpdateZoomText();
        _statusTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background,
            (_, _) => UpdateFrameText(), Dispatcher);
        Loaded += async (_, _) => await StartAsync();
        Closed += (_, _) => _meter.Dispose();
    }

    private async Task StartAsync()
    {
        if (_options.Import is { } import)
        {
            ImportAndClose(import, _options.LibraryFolder);
            return;
        }
        _statusTimer.Start();
        Canvas.Focus();

        _install = FindInstall();
        if (_install is not null)
        {
            Canvas.Icons = new IconCache(_install);
            Canvas.Sprites = new SpriteCache(_install);
        }

        string? dump = FindDump();
        if (dump is not null)
        {
            Message("Loading game data…");
            var watch = Stopwatch.StartNew();
            try
            {
                _prototypes = await Task.Run(() => Prototypes.Load(dump));
                Message($"Game data: {_prototypes.Placeable.Count} placeable entities, read in {watch.ElapsedMilliseconds} ms"
                        + (_install is null ? "; no install, so no icons" : ""));
                GenerateButton.IsEnabled = true;
            }
            catch (Exception e) when (e is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
            {
                Message("Could not read the prototype dump: " + e.Message);
            }
        }
        else Message("No prototype dump: every entity is drawn as unknown.");

        if (_blueprint is not null) ShowBlueprint(_blueprint); // pasted while loading: lay out again with the prototypes

        if (_options.BlueprintFile is { } path) Open(File.ReadAllText(path), Path.GetFileName(path));
        if (_options.Generate is { } count || _options.Bench) Generate(_options.Generate ?? 20000);
        if (_options.Bench) await RunBenchmarkAsync();
        if (_options.Screenshot is { } shot) await SaveScreenshotAsync(shot);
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
        await Task.Delay(2500); // icons and sprites load in the background
        Canvas.InvalidateVisual();
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle);
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(Canvas);
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
            (int)(Canvas.ActualWidth * dpi.DpiScaleX), (int)(Canvas.ActualHeight * dpi.DpiScaleY),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(Canvas);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using (var stream = File.Create(path)) encoder.Save(stream);
        Close();
    }

    private FactorioInstall? FindInstall()
    {
        if (_options.InstallPath is { } given && FactorioInstall.IsInstall(given)) return new FactorioInstall(given);
        if (FactorioInstall.Find() is { } found) return found;

        MessageBox.Show(this, "Factorio wasn't found in your Steam libraries. Choose the folder Factorio is installed in "
                              + "(the one holding bin and data). The designer draws with its graphics.",
            "Blueprint Designer", MessageBoxButton.OK, MessageBoxImage.Information);
        var dialog = new OpenFolderDialog { Title = "Choose the Factorio folder" };
        while (dialog.ShowDialog(this) == true)
        {
            if (FactorioInstall.IsInstall(dialog.FolderName)) return new FactorioInstall(dialog.FolderName);
            MessageBox.Show(this, "That folder has no data\\base folder in it.", "Blueprint Designer");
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

    private void Paste_Executed(object sender, ExecutedRoutedEventArgs e)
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
        if (file.IsBook)
        {
            // Titles start with the book's own name ("Starships / Hub"); the header shows it once instead.
            string book = file.Root["blueprint_book"]?["label"]?.GetValue<string>() ?? "(unnamed book)";
            string prefix = book + " / ";
            BookTitle.Text = book;
            BookTitle.ToolTip = book;
            BookList.ItemsSource = blueprints.Select(b => new BookItem(
                b.Title.StartsWith(prefix, StringComparison.Ordinal) ? b.Title[prefix.Length..] : b.Title,
                b.Blueprint.Entities.Count > 0 ? b.Blueprint.Entities.Count.ToString("N0") : b.Blueprint.Tiles.Count > 0 ? "tiles" : "empty",
                b)).ToList();
            BookPanel.Visibility = Visibility.Visible;
            BookList.SelectedIndex = 0; // shows it, through SelectionChanged
        }
        else
        {
            BookPanel.Visibility = Visibility.Collapsed;
            BookList.ItemsSource = null;
            ShowBlueprint(blueprints[0].Blueprint);
        }
        Message($"Opened from {source}" + (file.IsBook ? $": a book of {blueprints.Count} blueprints" : ""));
        CommandManager.InvalidateRequerySuggested();
    }

    private void BookList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (BookList.SelectedItem is BookItem item) ShowBlueprint(item.Entry.Blueprint);
    }

    private void ShowBlueprint(Format.Blueprint blueprint)
    {
        _blueprint = blueprint;
        var scene = Scene.Build(blueprint, _prototypes);
        Canvas.Scene = scene;
        Canvas.UpdateLayout();
        Canvas.FitToView();
        int unknown = _prototypes is null ? 0 : scene.UnknownCount;
        EntitiesText.Text = $"{scene.Items.Length:N0} entities" + (unknown > 0 ? $" ({unknown:N0} unknown)" : "")
                            + (blueprint.Label is { } label ? $" · {label}" : "");
    }

    private void Copy_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        if (_file is null) return;
        Clipboard.SetText(_file.Encode());
        Message("Blueprint string copied: paste it in the game.");
    }

    private void HasBlueprint(object sender, CanExecuteRoutedEventArgs e) => e.CanExecute = _file is not null;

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
        BookPanel.Visibility = Visibility.Collapsed;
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

    private void UpdateZoomText() => ZoomText.Text = $"zoom {Canvas.Zoom:0.##}× ({Canvas.Scale:0.#} px/tile)";

    private void UpdateFrameText() =>
        FrameText.Text = $"frame {_meter.AverageMs,5:0.0} ms (worst {_meter.WorstMs,5:0.0})  "
                         + $"OnRender {Canvas.LastRenderMs,5:0.00} ms  drawn {Canvas.LastVisibleCount:N0}"
                         + (Canvas.Icons is { } icons ? $"  icons {icons.Loaded}" + (icons.Failed > 0 ? $" ({icons.Failed} missing)" : "") : "")
                         + (Canvas.Sprites is { } sprites ? $"  sprites {sprites.Loaded}" + (sprites.Failed > 0 ? $" ({sprites.Failed} missing)" : "") : "");

    private void Message(string text) => MessageText.Text = text;
}

/// <summary>A line in the book list: the blueprint's name inside the book, and its building count (or "tiles", "empty").</summary>
public sealed record BookItem(string Name, string Detail, BookEntry Entry);
