using Blueprint.Format;
using System.Windows.Controls;
using System.Windows;
using System.Text.Json.Nodes;
using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Blueprint.GameData;
using Blueprint.Library;

namespace Blueprint.App;

/// <summary>
/// The Mods folder at the top of the library tree (docs/mod-support.md §4): every enabled mod with buildings, in load
/// order, with its buildings, from what the user's install leaves on disk (<see cref="ModCatalog"/>). Nothing on disk
/// backs these rows: they can't be renamed, moved or deleted, and selecting one leaves the canvas as it is.
/// </summary>
public partial class MainWindow
{
    private ModCatalog? _modCatalog;
    private LibraryIndex? _learned; // mod-support §5: what the whole library holds, kept in learned.json

    private static readonly string LearnedPath = AppPaths.In("learned.json");

    /// <summary>
    /// Brings the index up to date with the library in the background: read in full the first time (or after
    /// learned.json is lost), then only files whose write time changed, the designer's own auto-save included.
    /// </summary>
    private async Task RefreshLearnedAsync(string root)
    {
        var old = _learned;
        try
        {
            _learned = await Task.Run(() =>
            {
                var start = old ?? LibraryIndex.Load(LearnedPath);
                var fresh = LibraryIndex.Refresh(start, root, out bool changed);
                if (changed || old is null && start.Files.Count == 0)
                {
                    try { fresh.Save(LearnedPath); }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // read again next time
                }
                return fresh;
            });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Names the library uses that the game data lacks, with how many and in how many blueprints.</summary>
    private List<(string Name, int Buildings, int Files)> NotInstalled() =>
        _learned is not { } index || _prototypes is not { } prototypes ? []
            : index.NameCounts().Where(n => prototypes.Find(n.Key) is null).Select(n => (n.Key, n.Value.Buildings, n.Value.Files)).ToList();
    private HashSet<string>? _paletteEntities;

    /// <summary>Works out which buildings are which mod's, once the game data is in, and adds the Mods folder.</summary>
    private async Task LoadModsAsync()
    {
        if (_install is not { } install || _prototypes is not { } prototypes) return;
        try
        {
            _modCatalog = await Task.Run(() => ModCatalog.Build(install, prototypes));
            Dev.StartClock.Mark("mods read");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Message("Couldn't read your mods: " + e.Message);
            return;
        }
        _paletteEntities = prototypes.Palette.SelectMany(g => g.Rows).SelectMany(r => r).Select(i => i.Entity)
            .Where(e => e.Length > 0).ToHashSet(StringComparer.Ordinal);
        await RefreshLibraryAsync();
        // The library as it stays from here: the open blueprint's row in sight, once the tree is laid out (an opened folder's rows come after Loaded).
        if (_selectedModel is { } open) _ = Dispatcher.BeginInvoke(() => ContainerOf(open)?.BringIntoView(), System.Windows.Threading.DispatcherPriority.ContextIdle);
    }

    /// <summary>The Mods folder to put at the top of the tree, or null when there is nothing to show.</summary>
    private LibraryNode? ModsFolder()
    {
        if (_modCatalog is not { } catalog || _prototypes is not { } prototypes) return null;
        var missing = NotInstalled();
        if (catalog.Mods.Count == 0 && catalog.OtherBuildings.Count == 0 && missing.Count == 0) return null;
        return LibraryNode.ModsFolder(catalog, prototypes.Blueprintable, Pretty, e => _paletteEntities?.Contains(e) == true, missing);
    }

    /// <summary>Each mod row's thumbnail, when the mod has one, drawn where a blueprint's icons are.</summary>
    private void ShowModThumbnails(IEnumerable<LibraryNode> nodes)
    {
        foreach (var node in nodes)
        {
            if (node is not { Mod: ModRow.Mod, ModInfo: { } mod, IconsDone: false }) continue;
            node.IconsDone = true;
            try
            {
                using var stream = ModCatalog.OpenThumbnail(mod);
                if (stream is null) continue;
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = 32;
                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();
                node.IconImages.Add(image);
            }
            catch (Exception e) when (e is IOException or NotSupportedException or InvalidOperationException) { }
        }
    }

    // ---- The Mods folder's windows (mod-support §4, draft 9): information, nothing to take ----

    private string? _modView;        // the Mods folder's building shown in the building window's frame, or null
    private ModInfo? _modViewMod;    // or the mod shown, with _modView set to its name

    /// <summary>
    /// A click or Enter on a mod, a Mods building or a Not installed name opens its window: what the designer knows of it.
    /// True when the row was one of those.
    /// </summary>
    private bool OpenModRow(LibraryNode? node)
    {
        switch (node)
        {
            case { Mod: ModRow.Mod, ModInfo: { } mod }:
                OpenModView(mod.Name, mod);
                return true;
            case { Mod: ModRow.Building or ModRow.Missing, Entity: { } entity }:
                OpenModView(entity, null);
                return true;
            default:
                return false;
        }
    }

    private void OpenModView(string name, ModInfo? mod)
    {
        if (SettingsOpen) CloseSettings();
        _modView = name;
        _modViewMod = mod;
        BuildingOffset.X = BuildingOffset.Y = 0;
        CloseBuildingSearch();
        BuildingWindow.Visibility = Visibility.Visible;
        UpdatePaletteVisibility();
        ShowModView();
    }

    private void ShowModView()
    {
        if (_modView is not { } name) return;
        BuildingColumns.Children.Clear();
        _settingsIcons.Clear();
        _windowGrid = null;
        HubPowerButton.Visibility = HubPinButton.Visibility = Visibility.Collapsed;
        BuildingSearchButton.Visibility = Visibility.Collapsed;
        FieldsButton.Visibility = Visibility.Collapsed;
        FillButton.Visibility = Visibility.Collapsed;
        _learned ??= LibraryIndex.Load(LearnedPath);
        var column = _modViewMod is { } mod ? ModColumn(mod) : BuildingColumn(name);
        var scroll = new ScrollViewer { Content = column, MaxHeight = Math.Max(300, Canvas.ActualHeight - 160), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        BuildingColumns.Children.Add(new Border { Style = (Style)FindResource("GameColumn"), Width = FieldsWidth, Child = scroll });
        ShowSidePanels(null, null);
        ResolvePaletteIcons();
    }

    /// <summary>A mod: that the designer found it installed and enabled, where, what it needs, and its buildings.</summary>
    private StackPanel ModColumn(ModInfo mod)
    {
        BuildingTitle.Text = mod.Title;
        var column = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
        column.Children.Add(Text($"Installed and enabled: {mod.Name} {mod.Version}. The designer draws its buildings from the game data and lists them below.", top: 0));
        column.Children.Add(LabelledRow("Where", new TextBlock { Text = mod.Location + (mod.Zip ? "  (zip)" : ""), TextWrapping = TextWrapping.Wrap, MaxWidth = FieldsWidth - 120, Foreground = (Brush)FindResource("TextBrush") }, true));
        if (mod.Dependencies.Count > 0)
            column.Children.Add(LabelledRow("Needs", new TextBlock { Text = string.Join(", ", mod.Dependencies), TextWrapping = TextWrapping.Wrap, MaxWidth = FieldsWidth - 120, Foreground = (Brush)FindResource("TextBrush") }, true));
        var reveal = new Button { Content = "Reveal in File Explorer", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(10, 1, 10, 1) };
        reveal.Click += (_, _) => Reveal(mod);
        column.Children.Add(reveal);

        column.Children.Add(Rule());
        column.Children.Add(Heading($"Its buildings ({mod.Buildings.Count})", top: 4));
        var counts = _learned!.NameCounts();
        foreach (string building in mod.Buildings.OrderBy(Pretty, StringComparer.CurrentCultureIgnoreCase))
        {
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 0), ToolTip = building };
            int fields = _learned.Learn(building).Count;
            int used = counts.GetValueOrDefault(building).Buildings;
            var note = new TextBlock
            {
                Text = $"{(used == 0 ? "not in your blueprints" : $"{used} in your blueprints")}  ·  {(fields == 0 ? "no settings learned" : $"{fields} {(fields == 1 ? "field" : "fields")} learned")}",
                FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("MutedForegroundBrush"),
            };
            DockPanel.SetDock(note, Dock.Right);
            row.Children.Add(note);
            if (_prototypes?.Find(building) is { Icon.Count: > 0 } info)
            {
                var icon = IconOf(info.Icon, 24);
                icon.Margin = new Thickness(0, 0, 8, 0);
                DockPanel.SetDock(icon, Dock.Left);
                row.Children.Add(icon);
            }
            row.Children.Add(new TextBlock { Text = Pretty(building), VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("TextBrush") });
            column.Children.Add(row);
        }
        return column;
    }

    /// <summary>A building: its mod, how often the library uses it, and the fields its mod writes into blueprint strings for it.</summary>
    private StackPanel BuildingColumn(string building)
    {
        BuildingTitle.Text = Pretty(building);
        var info = _prototypes?.Find(building);
        var column = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        if (info is { Icon.Count: > 0 }) head.Children.Add(IconOf(info.Icon, 32));
        var (used, files) = _learned!.NameCounts().GetValueOrDefault(building);
        string where = used == 0 ? "Not in your blueprints yet." : $"{used} in {files} {(files == 1 ? "blueprint" : "blueprints")} of your library.";
        head.Children.Add(new TextBlock
        {
            Text = info is null ? $"{building}: not in the game data, so its mod isn't installed or enabled. {where}"
                : $"From {ModTitleOf(building) ?? "the game"}. {where}",
            Margin = new Thickness(info is null ? 0 : 8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap,
            MaxWidth = FieldsWidth - 70, Foreground = (Brush)FindResource("TextBrush"),
        });
        column.Children.Add(head);

        column.Children.Add(Rule());
        column.Children.Add(Heading("Fields in your blueprints", top: 4));
        var learned = _learned.Learn(building);
        if (learned.Count == 0)
            column.Children.Add(Text(
                "None yet: no blueprint in your library has this building with settings of its mod. To teach the designer, set one up in the game, "
                + "copy it into a blueprint, and paste the string into the library (Ctrl+V). The fields it writes show here, and every building of this name "
                + "gets an editor for them.", muted: true, top: 4));
        foreach (var field in learned)
        {
            int depth = field.Segments.Count - 2;
            var row = new DockPanel { Margin = new Thickness(depth * FieldIndent, 3, 0, 0), ToolTip = LearnedTip(field.Path, field) };
            var seen = new TextBlock { Text = $"seen in {field.Seen} of {field.Of}", FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("MutedForegroundBrush") };
            DockPanel.SetDock(seen, Dock.Right);
            row.Children.Add(seen);
            var key = new TextBlock { Text = field.Key, Width = Math.Max(80, 190 - depth * FieldIndent), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = (Brush)FindResource("TextBrush") };
            DockPanel.SetDock(key, Dock.Left);
            row.Children.Add(key);
            row.Children.Add(new TextBlock { Text = string.Join(", ", field.Kinds.Order().Select(KindWords)), VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("MutedForegroundBrush") });
            column.Children.Add(row);
        }
        if (info is not null)
            column.Children.Add(Text("Place it from the palette (E). A click on one in a blueprint opens its settings.", muted: true, top: 10));
        return column;
    }

    private static string KindWords(string kind) => kind switch
    {
        "multiline" => "text with line breaks",
        "boolean" => "true or false",
        "null" => "empty",
        _ => kind,
    };

    /// <summary>Reveal in File Explorer on a mod: its folder at its path in mods\ (a link as the link), or its zip selected.</summary>
    private static bool RevealMod(LibraryNode? node)
    {
        if (node is not { Mod: ModRow.Mod, ModInfo: { } mod }) return node?.IsVirtual == true;
        Reveal(mod);
        return true;
    }

    private static void Reveal(ModInfo mod)
    {
        string args = mod.Zip ? $"/select,\"{mod.Location}\"" : $"\"{mod.Location}\"";
        Process.Start(new ProcessStartInfo("explorer.exe", args) { UseShellExecute = true });
    }
}
