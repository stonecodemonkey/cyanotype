using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Blueprint.GameData;
using Microsoft.Win32;

namespace Blueprint.App;

/// <summary>What the startup check hands the designer: the user's Factorio and its game data, read.</summary>
public sealed record StartupResult(FactorioInstall Install, Prototypes Prototypes);

/// <summary>
/// The game data, read from the moment the app starts while its first window is still being made. Used only when the
/// startup check settles on the same file, unchanged since; otherwise it is read then, as without this.
/// </summary>
internal sealed class EarlyGameData
{
    private readonly Task<(string Path, DateTime Written, Prototypes Prototypes)?> _reading;

    public EarlyGameData(Settings settings)
    {
        string? folder = settings.InstallFolder;
        _reading = Task.Run<(string, DateTime, Prototypes)?>(() =>
        {
            try
            {
                if (FactorioInstall.Find(folder) is not { } install) return null;
                string path = GameCheck.DumpPathOf(install.UserDataPath);
                if (!File.Exists(path)) return null;
                var written = File.GetLastWriteTimeUtc(path);
                return (path, written, Prototypes.Load(path));
            }
            catch (Exception)
            {
                return null; // the check reads it again, and says what is wrong
            }
        });
    }

    public async Task<Prototypes?> ForAsync(string path) =>
        await _reading is { } early && string.Equals(early.Path, path, StringComparison.OrdinalIgnoreCase)
            && early.Written == File.GetLastWriteTimeUtc(path) ? early.Prototypes : null;
}

/// <summary>
/// The startup check: before the designer opens, the user's Factorio, the files the game keeps,
/// the game data the designer draws from and the library, each line green, amber or red with
/// the button that fixes it. When all is well it only shows while the game data is read. The
/// app needs the user's own game (it ships none of its files), so a missing or wrong one is
/// said plainly here, never shown as a blueprint of unknown buildings. Opened later from the
/// toolbar, the same list is "About your Factorio": what the designer is using, read only.
/// </summary>
public sealed class StartupWindow : Window
{
    private enum State { Good, Warning, Bad, Busy, Waiting }

    private readonly Settings _settings;
    private readonly bool _about;
    private readonly Line _game, _files, _data, _library;
    private readonly Button _go;
    private readonly TextBlock _note;
    private FactorioInstall? _install;
    private bool _busy, _useStale;
    private readonly EarlyGameData? _early;

    /// <summary>Raised once the check has passed and the game data is read: open the designer with it.</summary>
    public event Action<StartupResult>? Ready;

    /// <summary>The app's version, from the project's &lt;Version&gt; (docs/release-plan.md §2).</summary>
    internal static string Version => System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "";

    /// <param name="about">Opened from the designer: shows what it is using, and changes apply at the next start.</param>
    /// <param name="early">The game data being read since the app started, or null to read it when it is needed.</param>
    internal StartupWindow(Settings settings, bool about = false, Window? owner = null, EarlyGameData? early = null)
    {
        _early = early;
        _settings = settings;
        _about = about;
        Title = about ? "About your Factorio" : "Cyanotype";
        SetResourceReference(StyleProperty, typeof(Window)); // the theme's window style (WPF applies it only to plain Window)
        TitleBar.Use(this);
        Width = 760;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        if (owner is not null)
        {
            Owner = owner;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
        }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var panel = new StackPanel { Margin = new Thickness(18, 14, 18, 14) };
        panel.Children.Add(new TextBlock
        {
            Text = about ? "What the designer is using" : "Checking your Factorio",
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 10),
        });
        _game = new Line(panel, "Factorio");
        _files = new Line(panel, "The game's own files");
        _data = new Line(panel, "Game data");
        _library = new Line(panel, "Blueprint library");

        _note = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };
        _note.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
        panel.Children.Add(_note);

        var notice = new TextBlock
        {
            Text = $"Cyanotype {Version} is not made by or affiliated with Wube Software. It draws with your own copy of Factorio, "
                   + "read from where you installed it; it carries none of the game's files.",
            TextWrapping = TextWrapping.Wrap,
            FontSize = 11,
            Margin = new Thickness(0, 12, 0, 0),
        };
        notice.SetResourceReference(TextBlock.ForegroundProperty, "MutedForegroundBrush");
        panel.Children.Add(notice);

        _go = new Button { Content = "Open the designer", IsDefault = true, Padding = new Thickness(12, 3, 12, 3), Margin = new Thickness(0, 0, 8, 0) };
        _go.Click += async (_, _) => await GoAsync();
        var quit = new Button { Content = about ? "Close" : "Quit", IsCancel = true, Padding = new Thickness(12, 3, 12, 3) };
        quit.Click += (_, _) => Close();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        if (!about) buttons.Children.Add(_go);
        buttons.Children.Add(quit);
        panel.Children.Add(buttons);
        Content = panel;

        Loaded += async (_, _) => await CheckAsync();
    }

    /// <summary>Checks every line; at start, with nothing to fix, reads the game data and opens the designer.</summary>
    private async Task CheckAsync()
    {
        _note.Text = "";
        _install = FactorioInstall.Find(_settings.InstallFolder);
        if (_install is not { } install)
        {
            _game.Set(State.Bad, "Factorio wasn't found in your Steam libraries or in Program Files. Choose the folder it is installed in "
                                 + "(the one holding bin and data): the designer draws with its graphics and reads its buildings from it.",
                ("Choose folder…", ChooseInstall));
            _files.Set(State.Waiting, "Found once Factorio is.");
            _data.Set(State.Waiting, "Made once Factorio is found.");
            CheckLibrary();
            _go.IsEnabled = false;
            return;
        }

        var expansions = GameCheck.ExpansionsIn(install.InstallPath);
        _game.Set(State.Good,
            $"{install.InstallPath}\nVersion {GameCheck.Version(install.InstallPath) ?? "unknown"} · "
            + (GameCheck.FromSteam(install.InstallPath) ? "installed through Steam" : "standalone install")
            + " · " + (expansions.Count == 0 ? "no expansions" : string.Join(", ", expansions.Select(Pretty))),
            ("Open folder", () => OpenFolder(install.InstallPath)), ("Choose another…", ChooseInstall));

        string user = install.UserDataPath;
        if (Directory.Exists(user))
        {
            var mods = GameCheck.EnabledMods(user).Where(m => m != "base" && !GameCheck.Expansions.Contains(m) && m != "recycler").ToList();
            _files.Set(State.Good, $"{user}\n" + (mods.Count == 0 ? "No mods on" : $"{mods.Count} mod{(mods.Count == 1 ? "" : "s")} on: {string.Join(", ", mods)}"),
                ("Open folder", () => OpenFolder(user)));
        }
        else _files.Set(State.Warning, $"{user} isn't there yet: start Factorio once, and it makes it.");

        bool dataReady = CheckData(install);
        CheckLibrary();
        _go.IsEnabled = dataReady;
        if (!_about && dataReady && (_data.State == State.Good || _useStale)) await GoAsync();
    }

    /// <summary>The game data line; true when there is game data to read.</summary>
    private bool CheckData(FactorioInstall install)
    {
        if (_busy) return false;
        (DateTime, string)? recorded = _settings.DumpWritten is { } w && _settings.DumpMods is { } m ? (w, m) : null;
        var dump = GameCheck.Dump(install.InstallPath, install.UserDataPath, recorded);
        (string, Action) make = ("Make it now", async () => await MakeDumpAsync(install));
        if (dump.Path is null)
        {
            _data.Set(State.Bad, "Not made yet. The designer reads the game's own list of everything in it, your mods' buildings included; "
                                 + "Factorio makes it in about 5 seconds, with the game closed.", make);
            return false;
        }
        string made = $"Made {dump.Written:d MMM yyyy, HH:mm}, in {dump.Path}";
        if (dump.StaleBecause is { } why && !_useStale)
        {
            _data.Set(State.Warning, $"{made}\nOut of date: {why}. Make it again so the designer draws what the game has now.",
                make, ("Use it anyway", () => { _useStale = true; _ = GoAsync(); }));
            return true;
        }
        _data.Set(State.Good, made + (_about ? "" : "\nReading it…"), make);
        return true;
    }

    private void CheckLibrary()
    {
        string? folder = _settings.LibraryFolder;
        if (folder is null || !Directory.Exists(folder))
        {
            _library.Set(State.Warning, (folder is null ? "None chosen yet." : $"{folder} isn't there any more.")
                                        + " Your blueprints are kept as files in a folder of your choosing; books are folders in it.",
                ("Choose folder…", ChooseLibrary));
            return;
        }
        int count;
        try
        {
            count = Directory.EnumerateFiles(folder, "*" + Library.Library.BlueprintExtension, SearchOption.AllDirectories).Count();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _library.Set(State.Warning, $"{folder} can't be read: {e.Message}", ("Choose folder…", ChooseLibrary));
            return;
        }
        _library.Set(State.Good, $"{folder}\n{count:N0} blueprint{(count == 1 ? "" : "s")}",
            ("Open folder", () => OpenFolder(folder)), ("Choose another…", ChooseLibrary));
    }

    /// <summary>Reads the game data and hands everything to the designer.</summary>
    private async Task GoAsync()
    {
        if (_about || _busy || _install is not { } install) return;
        string path = GameCheck.DumpPathOf(install.UserDataPath);
        if (!File.Exists(path)) return;
        _busy = true;
        _go.IsEnabled = false;
        _data.Set(State.Busy, "Reading the game data…");
        var watch = Stopwatch.StartNew();
        try
        {
            Dev.StartClock.Mark("startup check");
            var prototypes = (_early is null ? null : await _early.ForAsync(path)) ?? await Task.Run(() => Prototypes.Load(path));
            Dev.StartClock.Mark("game data read");
            // What the mods were when this game data was read: if they change and it doesn't, it is out of date.
            _settings.DumpWritten = File.GetLastWriteTime(path);
            _settings.DumpMods = GameCheck.ModsFingerprint(install.UserDataPath);
            _settings.Save();
            _data.Set(State.Good, $"{prototypes.Placeable.Count:N0} buildings, read in {watch.ElapsedMilliseconds:N0} ms");
            Ready?.Invoke(new StartupResult(install, prototypes));
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            _busy = false;
            _data.Set(State.Bad, $"Couldn't read it: {e.Message}. Making it again usually mends it.", ("Make it now", async () => await MakeDumpAsync(install)));
        }
    }

    private async Task MakeDumpAsync(FactorioInstall install)
    {
        if (_busy) return;
        if (GameCheck.GameRunning())
        {
            _note.Text = "Factorio is running. Close it, then press Make it now again: the game data is made by starting the game once more, without a window.";
            return;
        }
        _busy = true;
        _note.Text = "";
        _data.Set(State.Busy, "Factorio is making the game data, with your mods (about 5 seconds)…");
        string? failed = await GameCheck.MakeDumpAsync(install.InstallPath);
        _busy = false;
        _useStale = false;
        if (failed is not null)
        {
            _data.Set(State.Bad, failed, ("Try again", async () => await MakeDumpAsync(install)));
            return;
        }
        if (_about) _note.Text = "New game data made: the designer uses it from its next start.";
        await CheckAsync();
    }

    private void ChooseInstall()
    {
        var dialog = new OpenFolderDialog { Title = "Choose the folder Factorio is installed in (it holds bin and data)" };
        while (dialog.ShowDialog(this) == true)
        {
            if (FactorioInstall.HasGame(dialog.FolderName))
            {
                _settings.InstallFolder = dialog.FolderName;
                _settings.Save();
                if (_about) _note.Text = "The designer uses that Factorio from its next start.";
                _ = CheckAsync();
                return;
            }
            MessageBox.Show(this, "That folder has no Factorio in it: look for the one holding bin and data.", Title);
        }
    }

    private void ChooseLibrary()
    {
        var dialog = new OpenFolderDialog { Title = "Choose the folder for your blueprint library" };
        if (dialog.ShowDialog(this) != true) return;
        _settings.LibraryFolder = dialog.FolderName;
        _settings.LastSelected = null;
        _settings.Save();
        if (_about) _note.Text = "The library opens there from the designer's next start (or use Library folder… now).";
        _ = CheckAsync();
    }

    private static void OpenFolder(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // Explorer not starting isn't worth more than nothing happening.
        }
    }

    private static string Pretty(string name) => name switch
    {
        "space-age" => "Space Age",
        "elevated-rails" => "Elevated rails",
        _ => char.ToUpperInvariant(name[0]) + name[1..].Replace('-', ' '),
    };

    /// <summary>One line of the check: a coloured dot, a title, what was found, and the buttons that fix it.</summary>
    private sealed class Line
    {
        private readonly Ellipse _dot = new() { Width = 12, Height = 12, Margin = new Thickness(0, 4, 10, 0), VerticalAlignment = VerticalAlignment.Top };
        private readonly TextBlock _detail = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
        private readonly StackPanel _buttons = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };

        public State State { get; private set; }

        public Line(Panel into, string title)
        {
            var grid = new Grid { Margin = new Thickness(0, 6, 0, 6) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold });
            _detail.SetResourceReference(TextBlock.ForegroundProperty, "MutedForegroundBrush");
            text.Children.Add(_detail);
            Grid.SetColumn(text, 1);
            Grid.SetColumn(_buttons, 2);
            _buttons.Margin = new Thickness(10, 0, 0, 0);
            grid.Children.Add(_dot);
            grid.Children.Add(text);
            grid.Children.Add(_buttons);
            into.Children.Add(grid);
        }

        public void Set(State state, string detail, params (string Label, Action Click)[] buttons)
        {
            State = state;
            _detail.Text = detail;
            if (state == State.Good) _dot.Fill = GoodBrush;
            else _dot.SetResourceReference(Shape.FillProperty, state switch
            {
                State.Warning => "WarningBrush",
                State.Bad => "ErrorBrush",
                State.Busy => "InfoBrush",
                _ => "DisabledForegroundBrush",
            });
            _buttons.Children.Clear();
            foreach (var (label, click) in buttons)
            {
                var button = new Button { Content = label, Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(6, 0, 0, 0) };
                button.Click += (_, _) => click();
                _buttons.Children.Add(button);
            }
        }

        private static readonly Brush GoodBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x89, 0xd1, 0x85))); // VS Code's green, beside the theme's red and amber

        private static Brush Frozen(Brush b)
        {
            b.Freeze();
            return b;
        }
    }
}
