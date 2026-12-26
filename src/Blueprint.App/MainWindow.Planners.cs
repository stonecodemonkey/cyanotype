using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Library;

namespace Blueprint.App;

/// <summary>
/// The game's planners (docs/toolbar-design.md §3, §6 steps 3 to 5), used as the player uses a planner in a quickbar
/// slot: a left click takes it in hand, every time; a right click opens its window. The bar's button (Alt+D) is one
/// such slot, its planner kept between uses (in settings.json); the library's Planners folder holds more, each its own
/// file, clicked the same way (the user, 2026-12-23). Drag a box and what its filters take goes, as one step of undo;
/// it stays in hand for the next box; Q, Escape or its button puts it away. The window, in the building window's
/// frame, is the game's: Trees/rocks only, the Entities and Tiles tabs, Whitelist or Blacklist, 30 filter slots, and
/// on the Tiles tab the tile selection mode. Edits save at once and have their own undo while the window is open.
/// </summary>
public partial class MainWindow
{
    /// <summary>The library's folder for planners, kept at the top of the tree.</summary>
    private const string PlannersFolderName = "Planners";

    private const string DeconstructionKey = "deconstruction_planner";

    /// <summary>A planner being edited or held: its string's JSON, its file (null for a fresh one), its own undo.</summary>
    private sealed class PlannerView
    {
        public PlannerView(JsonObject holder, string? path)
        {
            Holder = holder;
            Path = path;
            Key = holder.ContainsKey(UpgradeKey) ? UpgradeKey : DeconstructionKey;
            History = new EditHistory(new Format.Blueprint(Content));
        }

        /// <summary>"deconstruction_planner" or "upgrade_planner": the holder's key.</summary>
        public string Key { get; }
        public bool IsUpgrade => Key == UpgradeKey;
        public Tool Tool => IsUpgrade ? Tool.Upgrade : Tool.Deconstruct;

        public JsonObject Holder { get; }
        public string? Path { get; set; }
        public EditHistory History { get; }
        public bool TilesTab { get; set; }

        /// <summary>A pasted planner not in the library yet (docs/small-functions.md §2): no file, and not the bar's either.</summary>
        public bool Unsaved { get; set; }
        public JsonObject Content => (JsonObject)Holder[Key]!;
        public string Label => Content["label"] is JsonValue v && v.TryGetValue(out string? s) && s.Length > 0 ? s : IsUpgrade ? "Upgrade planner" : "Deconstruction planner";
    }

    private PlannerView? _plannerView;   // the planner whose window is open in the building window's frame
    private PlannerView? _heldPlanner;   // the planner in hand (with Tool.Deconstruct or Tool.Upgrade)
    private PlannerView? _barDeconstruct, _barUpgrade; // the bar buttons' own planners, kept between uses

    /// <summary>A bar button's planner, as it was left (settings.json), or fresh the first time.</summary>
    private PlannerView BarPlanner(bool upgrade = false)
    {
        if ((upgrade ? _barUpgrade : _barDeconstruct) is { } kept) return kept;
        JsonObject? holder = null;
        if ((upgrade ? _settings.BarUpgradePlanner : _settings.BarDeconstructionPlanner) is { } text)
            try { holder = BlueprintString.Decode(text) as JsonObject; }
            catch (Exception e) when (e is FormatException or System.Text.Json.JsonException) { }
        if (holder?[upgrade ? UpgradeKey : DeconstructionKey] is not JsonObject) holder = FreshPlanner(null, upgrade);
        var view = NewView(holder, null);
        if (upgrade) _barUpgrade = view;
        else _barDeconstruct = view;
        return view;
    }

    /// <summary>A fresh planner, as the game writes one: no settings, its keys in the game's order.</summary>
    private JsonObject FreshPlanner(string? label, bool upgrade = false)
    {
        var content = new JsonObject { ["settings"] = null, ["item"] = upgrade ? "upgrade-planner" : "deconstruction-planner" };
        if (label is not null) content["label"] = label;
        content["version"] = _newVersion;
        return new JsonObject { [upgrade ? UpgradeKey : DeconstructionKey] = content };
    }

    private PlannerView NewView(JsonObject holder, string? path)
    {
        var view = new PlannerView(holder, path);
        view.History.Changed += _ => PlannerChanged(view);
        return view;
    }

    // ---- In hand ----

    /// <summary>Alt+D or the bar's button: a fresh deconstruction planner in hand, or away again when one is held.</summary>
    private void ToggleDeconstruct()
    {
        if (_tool == Tool.Deconstruct)
        {
            SetTool(Tool.None);
            return;
        }
        UsePlanner(BarPlanner());
    }

    /// <summary>Puts a planner in hand: its filters decide what a box takes.</summary>
    private void UsePlanner(PlannerView view)
    {
        if (_history is null)
        {
            Message($"Open a blueprint first: the {(view.IsUpgrade ? "upgrade" : "deconstruction")} planner works on the one shown.");
            return;
        }
        if (SettingsOpen) CloseSettings(); // the canvas takes no box while a window is open
        Take(null);
        _heldPlanner = view;
        SetTool(view.Tool);
        Message(view.IsUpgrade
            ? $"{view.Label} in hand: drag a box to upgrade, a right drag to downgrade; Escape or Q puts it away. A right click on the planner opens its settings."
            : $"{view.Label} in hand: drag a box over what to remove; Escape or Q puts it away. A right click on the planner opens its settings.");
    }

    /// <summary>What a box would take with the planner in hand: the buildings and tiles it touches, by its settings.</summary>
    private (List<BlueprintEntity> Entities, List<BlueprintTile> Tiles) DeconstructChoice(Rect box)
    {
        var (entities, tiles) = InBox(box);
        var settings = DeconstructionSettings.Read(_heldPlanner?.Content);
        return settings.Choose(entities, e => (e.Name, _prototypes?.Find(e.Name)?.Type, e.Quality), tiles, QualityLevel);
    }

    /// <summary>The box is done: what the planner takes goes. One step of undo.</summary>
    private void Deconstruct(Rect box)
    {
        var (entities, tiles) = DeconstructChoice(box);
        if (entities.Count == 0 && tiles.Count == 0)
        {
            UpdateCursorBoxes();
            var touched = InBox(box);
            Message(touched is { Entities.Count: 0, Tiles.Count: 0 }
                ? "Nothing there to remove: no buildings, and no tiles (floor such as concrete, landfill, foundation) in the box."
                : $"{_heldPlanner?.Label ?? "The planner"} takes none of what's in the box ({Kinds(touched.Entities.Select(e => e.Name).Concat(touched.Tiles.Select(t => t.Name)))}): it takes {PlannerRules(_heldPlanner)}.");
            return;
        }
        var edits = new List<IEdit>();
        if (entities.Count > 0) edits.Add(new RemoveEntities(entities));
        if (tiles.Count > 0) edits.Add(new RemoveTiles(tiles));
        string description = "Removed " + Count(entities.Count, tiles.Count);
        _history!.Apply(new CombinedEdit(description, [.. edits]));
        UpdateCursorBoxes();
        Message($"{_heldPlanner?.Label ?? "The planner"} removed {Count(entities.Count, tiles.Count)} ({PlannerRules(_heldPlanner)}). Ctrl+Z puts it back.");
    }

    /// <summary>The names in a box with their counts, the commonest first: "49 refined-hazard-concrete-left, 3 inserter".</summary>
    private static string Kinds(IEnumerable<string> names)
    {
        var kinds = names.GroupBy(n => n).OrderByDescending(g => g.Count()).ToList();
        string shown = string.Join(", ", kinds.Take(4).Select(g => $"{g.Count()} {g.Key}"));
        return kinds.Count > 4 ? shown + $" and {kinds.Count - 4} more kinds" : shown;
    }

    /// <summary>What a planner takes, in words, for the status line: its tile selection mode and filters.</summary>
    private static string PlannerRules(PlannerView? view)
    {
        var s = DeconstructionSettings.Read(view?.Content);
        if (s.TreesAndRocksOnly) return "trees and rocks only";
        static string List(IEnumerable<KeyValuePair<int, string>> listed, bool blacklist, string kind)
        {
            var filters = listed.OrderBy(f => f.Key).Select(f => f.Value).ToList();
            return filters.Count == 0 ? $"every {kind}"
                : (blacklist ? $"every {kind} but " : $"only the {kind}s ") + string.Join(", ", filters);
        }
        string tiles = s.Tiles switch
        {
            DeconstructionSettings.TileMode.Never => "no tiles",
            DeconstructionSettings.TileMode.Only => "tiles only: " + List(s.TileFilters, s.TileBlacklist, "tile"),
            DeconstructionSettings.TileMode.Always => List(s.TileFilters, s.TileBlacklist, "tile") + ", with the buildings",
            _ => List(s.TileFilters, s.TileBlacklist, "tile") + " when it takes no building",
        };
        var buildings = s.EntityFilters.Where(f => f.Value.Name is not null)
            .Select(f => KeyValuePair.Create(f.Key, ItemFilters.Describe(f.Value, Pretty)));
        return s.Tiles == DeconstructionSettings.TileMode.Only ? tiles : $"{List(buildings, s.EntityBlacklist, "building")}; {tiles}";
    }

    /// <summary>A right click on a planner's bar button opens the window of the planner of that kind in hand (its own, if none is).</summary>
    private void BarRightClicked(string id)
    {
        if (id is not ("give-deconstruction-planner" or "give-upgrade-planner")) return;
        var tool = id == "give-upgrade-planner" ? Tool.Upgrade : Tool.Deconstruct;
        if (_tool == tool && _heldPlanner is { Unsaved: true })
        {
            Message("Save the planner in the library first (click an empty slot), then right-click it there for its window.");
            return;
        }
        if (_tool != tool || _heldPlanner is null)
        {
            if (tool == Tool.Upgrade) ToggleUpgrade();
            else ToggleDeconstruct();
            if (_heldPlanner is null || _tool != tool) return;
        }
        OpenPlannerView(_heldPlanner);
    }

    // ---- A pasted planner (docs/small-functions.md §2) ----

    /// <summary>An unsaved planner in hand: shown in the library's slots until it is saved or thrown away.</summary>
    private bool UnsavedPlanner => _heldPlanner is { Unsaved: true } && _tool is Tool.Deconstruct or Tool.Upgrade;

    /// <summary>
    /// A planner string's planner, as a holder of its own: itself, or a book's active item down through nested books.
    /// Null when the string's item is a blueprint, or a book whose active item is one.
    /// </summary>
    private static JsonObject? PastedPlanner(JsonObject root)
    {
        static JsonObject? Of(JsonObject holder) =>
            holder[DeconstructionKey] is JsonObject d ? new JsonObject { [DeconstructionKey] = d.DeepClone() }
            : holder[UpgradeKey] is JsonObject u ? new JsonObject { [UpgradeKey] = u.DeepClone() }
            : null;
        if (Of(root) is { } plain) return plain;
        for (var book = root["blueprint_book"] as JsonObject; book is not null;)
        {
            int active = book["active_index"] is JsonValue v && v.TryGetValue(out int a) ? a : 0;
            var slot = (book["blueprints"] as JsonArray)?.OfType<JsonObject>()
                .FirstOrDefault(c => c["index"] is JsonValue i && i.TryGetValue(out int n) && n == active);
            if (slot is null) return null;
            if (Of(slot) is { } chosen) return chosen;
            book = slot["blueprint_book"] as JsonObject;
        }
        return null;
    }

    /// <summary>Ctrl+V of a planner string: the planner in hand, unsaved, even with no blueprint open.</summary>
    private void TakeUnsavedPlanner(JsonObject holder)
    {
        if (SettingsOpen) CloseSettings();
        Take(null); // an unsaved blueprint or planner already in hand is thrown away, and says so
        var view = NewView(holder, null);
        view.Unsaved = true;
        _heldPlanner = view;
        SetTool(view.Tool);
        string open = _history is null ? " Open a blueprint to use it on." : "";
        Message($"\"{view.Label}\" in hand, not saved yet: drag a box to use it; click an empty slot in the library to keep it " +
                $"(a right click opens a book or folder). Q or Esc throws it away.{open}");
    }

    /// <summary>The hand is about to lose its planner: an unsaved one is gone, and says so.</summary>
    private void NoteUnsavedPlannerDropped()
    {
        if (_heldPlanner is not { Unsaved: true } view) return;
        view.Unsaved = false;
        Message("The unsaved planner was thrown away.");
    }

    /// <summary>Saves the unsaved planner in hand into a folder or a book's slot; the hand is emptied.</summary>
    private async Task PutHeldPlannerAsync(string folder, string? book, int? slot)
    {
        if (_heldPlanner is not { Unsaved: true } view || _libraryFolder is null) return;
        var holder = (JsonObject)view.Holder.DeepClone();
        string fallback = view.IsUpgrade ? "Unnamed upgrade planner" : "Unnamed deconstruction planner";
        string made;
        try
        {
            made = await Task.Run(() =>
            {
                string saved = LibraryOperations.Save(holder, folder, fallback);
                return book is not null && slot is { } index ? LibraryOperations.MoveToSlot(saved, book, index) : saved;
            });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Message($"Couldn't save it: {e.Message}");
            return;
        }
        view.Unsaved = false;
        SetTool(Tool.None);
        await RefreshLibraryAsync();
        foreach (var node in AllNodes)
            if (SamePath(node.Path, made))
                for (var parent = node.Parent; parent is not null; parent = parent.Parent) parent.IsExpanded = true;
        string where = Path.GetDirectoryName(made) is { } dir && !SamePath(dir, _libraryFolder) ? Path.GetFileName(dir) : "the library";
        Message($"Saved \"{Path.GetFileNameWithoutExtension(made)}\" in {where}: a left click takes it in hand, a right click opens its settings.");
    }

    // ---- In the library ----

    /// <summary>A planner file: the one held or open already when it is the same file, else read afresh.</summary>
    private async Task<PlannerView?> LoadPlannerAsync(string path)
    {
        PlannerView? Known() => SamePath(_heldPlanner?.Path, path) ? _heldPlanner : SamePath(_plannerView?.Path, path) ? _plannerView : null;
        if (Known() is { } known) return known;
        JsonObject holder;
        try
        {
            holder = await Task.Run(() => BlueprintString.Decode(File.ReadAllText(path))) as JsonObject ?? throw new FormatException("not a JSON object");
        }
        catch (Exception e) when (e is IOException or FormatException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            Message($"{Path.GetFileName(path)}: not a planner string ({e.Message})");
            return null;
        }
        if (Known() is { } meanwhile) return meanwhile; // a second click while this one read the file
        if (holder[DeconstructionKey] is not JsonObject && holder[UpgradeKey] is not JsonObject)
        {
            Message($"{Path.GetFileName(path)}: not a planner");
            return null;
        }
        return NewView(holder, path);
    }

    private static bool SamePath(string? a, string? b) => a is not null && b is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static bool IsPlannerFile(LibraryNode? row) =>
        row is { IsEmptySlot: false, Path: { } path } && File.Exists(path) && LibraryOperations.KindOf(path) is ItemKind.DeconstructionPlanner or ItemKind.UpgradePlanner;

    /// <summary>A left click on a planner in the library takes it in hand, as a click on its quickbar slot; on every click.</summary>
    private async Task TakePlannerFileAsync(string path)
    {
        if (_tool is Tool.Deconstruct or Tool.Upgrade && SamePath(_heldPlanner?.Path, path))
        {
            Message($"{_heldPlanner!.Label} is in hand: drag a box over the blueprint.");
            return;
        }
        if (await LoadPlannerAsync(path) is { } view) UsePlanner(view);
    }

    /// <summary>A right click on a planner in the library: its window.</summary>
    private async Task OpenPlannerFileAsync(string path)
    {
        if (SamePath(_plannerView?.Path, path) && SettingsOpen) return;
        if (await LoadPlannerAsync(path) is { } view) OpenPlannerView(view);
    }

    private void LibraryTree_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        // The row under the pointer, by hit test: the tree may hold the mouse capture, so the event's source is the tree.
        var hit = LibraryTree.InputHitTest(e.GetPosition(LibraryTree));
        var row = ItemAt(hit)?.DataContext as LibraryNode;
        // An unsaved new blueprint in hand goes into the empty slot clicked (blueprint-tool §5).
        if (row is { IsEmptySlot: true } && ReferenceEquals(row, _downSlot) && PutIntoSlot(row))
        {
            _downSlot = null;
            return;
        }
        if (row is null || !ReferenceEquals(row, _dragNode) || OnExpander(hit) || !IsPlannerFile(row)) return;
        Run(TakePlannerFileAsync(row.Path!));
    }

    /// <summary>Awaits a planner task from an event handler, so an unexpected error reaches the app's handler (shown, logged) instead of vanishing.</summary>
    private static async void Run(Task task) => await task;

    /// <summary>A right click on a planner opens its window instead of the library's menu (F2 and Del still rename and delete it).</summary>
    private void LibraryTree_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        // An unsaved blueprint in hand: a right click opens or closes a book or folder, as the game's opens a book (blueprint-tool §5.1).
        if (DrillRow(LibraryTree.InputHitTest(e.GetPosition(LibraryTree))) is { } drill)
        {
            drill.IsExpanded = !drill.IsExpanded;
            e.Handled = true;
            return;
        }
        if (ItemAt(LibraryTree.InputHitTest(e.GetPosition(LibraryTree))) is not { DataContext: LibraryNode row } item || !IsPlannerFile(row)) return;
        e.Handled = true;
        item.IsSelected = true;
        Run(OpenPlannerFileAsync(row.Path!));
    }

    /// <summary>The library's "New deconstruction planner": named, saved in the Planners folder, its window opened.</summary>
    private async void NewDeconstructionPlanner_Click(object sender, RoutedEventArgs e)
    {
        if (_libraryFolder is null)
        {
            Message("Choose a library folder first.");
            return;
        }
        if (NameDialog.Ask(this, "New deconstruction planner", "Name of the planner:", "Deconstruction planner") is not { } name) return;
        await SavePlannerAsync(FreshPlanner(name));
    }

    /// <summary>The library's "New upgrade planner": named, saved in the Planners folder.</summary>
    private async void NewUpgradePlanner_Click(object sender, RoutedEventArgs e)
    {
        if (_libraryFolder is null)
        {
            Message("Choose a library folder first.");
            return;
        }
        if (NameDialog.Ask(this, "New upgrade planner", "Name of the planner:", "Upgrade planner") is not { } name) return;
        await SavePlannerAsync(FreshPlanner(name, upgrade: true));
    }

    /// <summary>Saves a planner into the Planners folder (made when missing), then selects it, which opens its window.</summary>
    private async Task<string?> SavePlannerAsync(JsonObject holder)
    {
        string folder = Path.Combine(_libraryFolder!, PlannersFolderName);
        string made;
        try
        {
            made = await Task.Run(() =>
            {
                Directory.CreateDirectory(folder);
                return LibraryOperations.Save(holder, folder);
            });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Message($"Couldn't save it: {e.Message}");
            return null;
        }
        await RefreshLibraryAsync(made, show: true);
        Message($"Saved as {Path.GetRelativePath(_libraryFolder!, made)}: a left click takes it in hand, a right click opens its settings");
        return made;
    }

    // ---- Its window ----

    private void OpenPlannerView(PlannerView view)
    {
        if (SettingsOpen) CloseSettings();
        _plannerView = view;
        BuildingOffset.X = BuildingOffset.Y = 0;
        CloseBuildingSearch();
        BuildingWindow.Visibility = Visibility.Visible;
        UpdatePaletteVisibility();
        ShowPlannerView();
        Keyboard.Focus(this);
    }

    /// <summary>An edit of the planner (or its undo): saved to its file at once, and shown.</summary>
    private void PlannerChanged(PlannerView view)
    {
        if (view.Path is null && (view == _barDeconstruct || view == _barUpgrade))
        {
            if (view.IsUpgrade) _settings.BarUpgradePlanner = BlueprintString.Encode(view.Holder);
            else _settings.BarDeconstructionPlanner = BlueprintString.Encode(view.Holder);
            _settings.Save();
        }
        if (view.Path is { } path && File.Exists(path)) // gone (deleted, renamed in the library): not written back
        {
            try
            {
                Library.Library.WriteAllTextSafely(path, BlueprintString.Encode(view.Holder));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Message($"Couldn't save {Path.GetFileName(path)}: {e.Message}");
            }
        }
        if (_tool == view.Tool && _heldPlanner == view) UpdateCursorBoxes();
        if (_plannerView == view && SettingsOpen) ShowPlannerView();
    }

    /// <summary>One change to the planner, as one step of its undo; a change that changes nothing is not kept.</summary>
    private void ChangePlanner(PlannerView view, string description, Action<JsonObject> change)
    {
        var trial = (JsonObject)view.Content.DeepClone();
        change(trial);
        if (JsonNode.DeepEquals(trial, view.Content)) return;
        view.History.Apply(new ChangeJson(description, change));
    }

    private void ShowPlannerView()
    {
        if (_plannerView is not { } view) return;
        BuildingColumns.Children.Clear();
        _settingsIcons.Clear();
        _windowGrid = null;
        HubPowerButton.Visibility = HubPinButton.Visibility = Visibility.Collapsed;
        BuildingSearchButton.Visibility = Visibility.Collapsed;
        FieldsButton.Visibility = Visibility.Collapsed;
        FillButton.Visibility = Visibility.Collapsed;
        BuildingTitle.Text = view.Label;

        var column = new StackPanel();

        // Its name, as the game's pencil renames it.
        var name = new TextBox { Text = view.Content["label"] is JsonValue lv && lv.TryGetValue(out string? l) ? l : "", Width = 260 };
        void Rename()
        {
            string text = name.Text.Trim();
            ChangePlanner(view, "Renamed the planner", c =>
            {
                if (text.Length == 0) c.Remove("label");
                else if (c.ContainsKey("label")) c["label"] = text;
                else
                {
                    // Where the game writes it: after item, before settings.
                    var keys = c.ToList();
                    c.Clear();
                    foreach (var (key, value) in keys)
                    {
                        c[key] = value?.DeepClone();
                        if (key == "item") c["label"] = text;
                    }
                    if (!c.ContainsKey("label")) c["label"] = text;
                }
            });
            FollowPlannerLabel(view); // a library planner's file takes its label's name (blueprint-setup §3.1)
        }
        name.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Rename(); e.Handled = true; } };
        name.LostKeyboardFocus += (_, _) => Rename();
        // The pencil: the game's edit dialog, with the description and icons too (blueprint-setup §2).
        var pencil = new Button
        {
            Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE70F", Margin = new Thickness(4, 0, 0, 0),
            ToolTip = "Edit label, description and icons",
        };
        pencil.Click += (_, _) =>
        {
            Rename();
            OpenPlannerSetup(view);
        };
        var nameRow = new StackPanel { Orientation = Orientation.Horizontal };
        nameRow.Children.Add(name);
        nameRow.Children.Add(pencil);
        column.Children.Add(LabelledRow("Name", nameRow, true));

        if (view.IsUpgrade) UpgradeSections(column, view);
        else DeconstructionSections(column, view);
        PlannerButtons(column, view);

        BuildingColumns.Children.Add(new Border { Style = (Style)FindResource("GameColumn"), Width = ColumnWidth, Child = column });
        ShowSidePanels(null, null);
        ResolvePaletteIcons();
    }

    /// <summary>The deconstruction planner's settings: Trees/rocks only, the two tabs, Whitelist or Blacklist, the filters.</summary>
    private void DeconstructionSections(StackPanel column, PlannerView view)
    {
        var settings = DeconstructionSettings.Read(view.Content);
        column.Children.Add(CheckRow("Trees and rocks only", settings.TreesAndRocksOnly, true,
            on => ChangePlanner(view, on ? "Trees and rocks only" : "Not trees and rocks only", c => DeconstructionSettings.SetTreesAndRocksOnly(c, on))));
        column.Children.Add(Rule());

        // The game's two tabs.
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 2) };
        foreach (var (label, isTiles) in new[] { ("Entities", false), ("Tiles", true) })
        {
            var tab = new ToggleButton
            {
                Style = (Style)FindResource("PickerTab"), Content = label, IsChecked = view.TilesTab == isTiles,
                Height = 30, MinWidth = 90, Padding = new Thickness(12, 2, 12, 2), Margin = new Thickness(0, 0, 2, 0),
            };
            tab.Click += (_, _) =>
            {
                tab.IsChecked = true;
                if (view.TilesTab == isTiles) return;
                view.TilesTab = isTiles;
                ShowPlannerView();
            };
            tabs.Children.Add(tab);
        }
        column.Children.Add(tabs);

        bool tiles = view.TilesTab;
        bool enabled = !settings.TreesAndRocksOnly; // Trees/rocks only: the filters and tile modes don't apply
        bool blacklist = tiles ? settings.TileBlacklist : settings.EntityBlacklist;
        string modeKey = tiles ? "tile_filter_mode" : "entity_filter_mode";
        column.Children.Add(RadioGroup(["Whitelist", "Blacklist"], blacklist ? 1 : 0, enabled, i =>
            ChangePlanner(view, i == 1 ? "Blacklist" : "Whitelist", c => DeconstructionSettings.SetMode(c, modeKey, i)), across: true));

        if (tiles)
        {
            var modes = new ComboBox { Width = 160, ItemsSource = new[] { "Normal", "Always", "Never", "Only" }, SelectedIndex = (int)settings.Tiles };
            modes.SelectionChanged += (_, _) =>
            {
                int m = modes.SelectedIndex;
                if (m >= 0) ChangePlanner(view, $"Tile selection: {modes.SelectedItem}", c => DeconstructionSettings.SetMode(c, "tile_selection_mode", m));
            };
            column.Children.Add(LabelledRow("Tile selection", modes, enabled));
        }

        // Tile selection Only takes no buildings: say so where the entity filters are (the user, 2026-12-25).
        if (!tiles && settings.Tiles == DeconstructionSettings.TileMode.Only && !settings.TreesAndRocksOnly)
            column.Children.Add(Text("Tile selection is Only (Tiles tab): this planner takes no buildings, so these filters don't apply.", muted: false));

        // The filters: three rows of ten, as the game's. Entity filters take a quality and comparator
        // (docs/quality-filters.md §3, §4); tile filters are names only.
        var grid = new UniformGrid { Columns = 10, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        for (int index = 0; index < DeconstructionSettings.FilterSlots; index++)
        {
            int i = index;
            if (tiles)
            {
                string? tile = settings.TileFilters.GetValueOrDefault(i);
                grid.Children.Add(Slot(tile is null ? null : FilterIcon(tile, true), enabled,
                    _ => OpenFilterPicker(true, tile, picked => ChangePlanner(view, $"Filter: {Pretty(picked)}", c => DeconstructionSettings.SetFilter(c, "tile_filters", i, picked))),
                    tile is null ? null : () => ChangePlanner(view, $"Cleared the filter {Pretty(tile)}", c => DeconstructionSettings.SetFilter(c, "tile_filters", i, null)),
                    tile is null ? null : Pretty(tile)));
                continue;
            }
            ItemFilter? filter = settings.EntityFilters.TryGetValue(i, out var held) ? held : null;
            grid.Children.Add(Slot(filter is { } f ? FilterContent(f.Name is { } n ? FilterIcon(n, false) : null, f) : null, enabled,
                _ => OpenItemFilterPicker(PlannerGroups(false), "entity", filter, qualityOnly: false, (picked, _) =>
                    ChangePlanner(view, $"Filter: {ItemFilters.Describe(picked, Pretty)}", c => DeconstructionSettings.SetEntityFilter(c, i, picked))),
                filter is null ? null : () => ChangePlanner(view, $"Cleared the filter {ItemFilters.Describe(filter.Value, Pretty)}", c => DeconstructionSettings.SetEntityFilter(c, i, null)),
                filter is { } tip ? ItemFilters.Describe(tip, Pretty) : null));
        }
        column.Children.Add(grid);
        column.Children.Add(Text(tiles
            ? settings.Tiles switch
            {
                DeconstructionSettings.TileMode.Always => "Tiles: always, with the buildings.",
                DeconstructionSettings.TileMode.Never => "Tiles: never.",
                DeconstructionSettings.TileMode.Only => "Tiles only: no buildings.",
                _ => "Tiles: only in a box with no buildings the planner takes.",
            }
            : settings.EntityFilters.Values.All(f => f.Name is null) && !blacklist ? "No filters: it takes every building." : blacklist ? "It takes every building but these." : "It takes only these.", muted: true));
    }

    /// <summary>Use, Save to library (a bar's planner), Copy string.</summary>
    private void PlannerButtons(StackPanel column, PlannerView view)
    {
        column.Children.Add(Rule());
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
        var use = new Button { Content = _heldPlanner == view && _tool == view.Tool ? "In hand" : "Use", Padding = new Thickness(12, 1, 12, 1), IsEnabled = _history is not null };
        use.ToolTip = _history is null ? "Open a blueprint first" : "Takes it in hand, to drag a box over the blueprint";
        ToolTipService.SetShowOnDisabled(use, true);
        use.Click += (_, _) =>
        {
            CloseSettings();
            UsePlanner(view);
        };
        buttons.Children.Add(use);
        if (view.Path is null)
        {
            var save = new Button { Content = "Save to library", Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(12, 1, 12, 1), IsEnabled = _libraryFolder is not null };
            save.ToolTip = "Saves a copy in the library's Planners folder; the bar's planner stays as it is";
            save.Click += async (_, _) =>
            {
                if (NameDialog.Ask(this, "Save the planner", "Name of the planner:", view.Label) is not { } label) return;
                var copy = (JsonObject)view.Holder.DeepClone();
                ((JsonObject)copy[view.Key]!)["label"] = label;
                await SavePlannerAsync(copy);
            };
            buttons.Children.Add(save);
        }
        var copy = new Button { Content = "Copy string", Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(12, 1, 12, 1) };
        copy.Click += (_, _) =>
        {
            Clipboard.SetText(BlueprintString.Encode(view.Holder));
            Message("The planner's string is on the clipboard: paste it into the game's library to import it.");
        };
        buttons.Children.Add(copy);
        column.Children.Add(buttons);
    }

    /// <summary>A filter's icon: the building's or the tile's, else its name.</summary>
    private UIElement FilterIcon(string name, bool tile)
    {
        var icon = tile
            ? _prototypes?.Palette.SelectMany(g => g.Rows).SelectMany(r => r).FirstOrDefault(p => p.Tile?.Tile == name)?.Icon
            : _prototypes?.Find(name)?.Icon is { Count: > 0 } own ? own
            : _prototypes?.Palette.SelectMany(g => g.Rows).SelectMany(r => r).FirstOrDefault(p => p.Tile is null && p.Entity == name)?.Icon;
        if (icon is { Count: > 0 }) return IconOf(icon, PickerGrid.SlotIcon);
        return new TextBlock { Text = Pretty(name), FontSize = 9, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
    }

    /// <summary>The picker for a filter: the palette's buildings, or its tiles, by the palette's groups.</summary>
    private void OpenFilterPicker(bool tiles, string? current, Action<string> pick)
    {
        if (_prototypes is null) return;
        var groups = PlannerGroups(tiles);
        if (groups.Count == 0) return;
        OpenPicker(tiles ? "Select a tile" : "Select an entity", groups,
            current is null ? null : (tiles ? "tile" : "entity", current, "normal"), null, (entry, _) => pick(entry.Name), quality: false);
    }

    /// <summary>The palette's buildings, or its tiles, by the palette's groups: what a deconstruction filter offers.</summary>
    private List<PickerGroup> PlannerGroups(bool tiles)
    {
        var groups = new List<PickerGroup>();
        if (_prototypes is null) return groups;
        foreach (var group in _prototypes.Palette)
        {
            var rows = group.Rows
                .Select(r => (IReadOnlyList<PickerEntry>)r
                    .Where(p => !p.Module && (tiles ? p.Tile is not null : p.Tile is null))
                    .Select(p => tiles
                        ? new PickerEntry("tile", p.Tile!.Tile, p.Icon, Pretty(p.Tile.Tile))
                        : new PickerEntry("entity", p.Entity, p.Icon, Pretty(p.Entity)))
                    .DistinctBy(p => p.Name).ToList())
                .Where(r => r.Count > 0).ToList();
            if (rows.Count > 0) groups.Add(new PickerGroup(group.Name, group.Icon, rows));
        }
        return groups;
    }
}
