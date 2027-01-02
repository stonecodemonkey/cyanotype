using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Library;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// The blueprint tool (docs/blueprint-tool.md): the bar's Blueprint button (Alt+B) puts it in hand; a box over the open
/// blueprint opens "Set up new blueprint" with the game's filters, a Shift+drag skips the window. Create puts the new
/// blueprint in hand, unsaved, as the game leaves it in the cursor; the user keeps it by putting it in the library: a
/// click on a book or folder (docs/sorted-library.md §4; a right click opens a book or folder, §5.1).
/// </summary>
public partial class MainWindow
{
    /// <summary>The tool's border (the blueprint item's select.border_color), and its Shift+drag one (alt_select).</summary>
    private static readonly Color BlueprintBorder = Color.FromRgb(57, 156, 251);
    private static readonly Color BlueprintBypassBorder = Color.FromRgb(77, 204, 255);

    /// <summary>"Set up new blueprint"'s draft (§4.1): what the box took, and everything set in the window.</summary>
    private sealed class NewBlueprintDraft
    {
        public required Rect Box { get; init; }
        public required List<BlueprintEntity> Entities { get; init; }
        public required List<BlueprintTile> Tiles { get; init; }
        public required IReadOnlyList<BlueprintFilter> Shown { get; init; }
        public BlueprintFilterSet Filters { get; set; } = BlueprintFilterSet.Defaults;
        public BlueprintLeaveOuts Left { get; } = new();
        public string? Label { get; set; }
        public string? Description { get; set; }
        public List<BlueprintIcon> Icons { get; set; } = [];
        public bool IconsByHand { get; set; }
        public GridSettings? Grid { get; set; }
        public int CellX { get; set; }
        public int CellY { get; set; }

        /// <summary>What goes in as things stand: the filtered clone (§4.4), made again on each change.</summary>
        public Format.Blueprint? Included { get; set; }
    }

    private NewBlueprintDraft? _newDraft;
    private int _unsavedShown; // what the tree was last loaded for: 0 nothing unsaved, 1 a blueprint, 2 a planner

    private bool DraftOpen => SetupOpen && _setup?.Kind == SetupKind.NewBlueprint && _newDraft is not null;

    /// <summary>A new blueprint, or a pasted planner, in hand that isn't in the library yet (§5; docs/small-functions.md §2).</summary>
    private bool UnsavedInHand => _print is { Unsaved: true } || UnsavedPlanner;

    // ---- The tool ----

    /// <summary>Alt+B or the bar's button: the blueprint tool in hand, or away again when it is held.</summary>
    private void ToggleBlueprintTool()
    {
        if (_tool == Tool.Blueprint)
        {
            SetTool(Tool.None);
            return;
        }
        if (_history is null)
        {
            Message("Open a blueprint first: the blueprint tool makes a new blueprint from a box over the one shown.");
            return;
        }
        if (DraftOpen) CloseDraft();
        Take(null);
        SetTool(Tool.Blueprint);
        Message("Blueprint tool: drag a box over what the new blueprint should hold (Shift+drag: no window). Esc or Q puts it away.");
    }

    /// <summary>The box is released: the window, or with Shift the blueprint at once (§3).</summary>
    private void BlueprintBox(Rect box)
    {
        if (_history is null || _prototypes is null) return;
        var (entities, tiles) = InBox(box);
        if (entities.Count == 0 && tiles.Count == 0)
        {
            UpdateCursorBoxes();
            Message("Nothing there to make a blueprint of.");
            return;
        }
        var draft = new NewBlueprintDraft
        {
            Box = box, Entities = entities, Tiles = tiles, Shown = BlueprintTool.Shown(entities, _prototypes),
        };
        RefilterDraft(draft);
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            // The game's alt_select bypasses the window with the defaults (§10: nothing is remembered).
            CreateFromDraft(draft);
            return;
        }
        _newDraft = draft;
        SetTool(Tool.None); // the canvas answers the window's clicks while it is open; Esc gives the tool back
        OpenSetup(new SetupTarget(SetupKind.NewBlueprint));
        ShowDraftPreview();
        UpdateBar();
        Message("Set up new blueprint: in the Preview, right-click a building to leave it out of the new blueprint, left-click to put it back; Alt+Ctrl+right click a component to leave out every one.");
    }

    /// <summary>Works out what goes in after a change, and the default icons unless they were set by hand.</summary>
    private void RefilterDraft(NewBlueprintDraft draft)
    {
        if (_history is null || _prototypes is null) return;
        draft.Included = BlueprintTool.Apply(_history.Blueprint, draft.Entities, draft.Tiles, draft.Filters, draft.Left, _prototypes);
        if (!draft.IconsByHand) draft.Icons = [.. DefaultIconsOf(draft.Included)];
    }

    /// <summary>Closes the window without making anything; the tool comes back to the hand (§4.1).</summary>
    private void CloseDraft(bool keepTool = false)
    {
        if (_setup?.Kind == SetupKind.NewBlueprint) CloseSetup(commit: false);
        ClearDraft();
        if (keepTool && _history is not null) SetTool(Tool.Blueprint);
    }

    /// <summary>Forgets the draft and its marks (the setup panel has closed).</summary>
    private void ClearDraft()
    {
        if (_newDraft is null) return;
        _newDraft = null;
        _draftPane = null;
        _paneShown = null;
        _paneSources = new(ReferenceEqualityComparer.Instance);
        Canvas.KeptBox = null;
        if (_history is not null) ShowGridCell(_history.Blueprint);
        UpdateCursorBoxes();
        UpdateBar();
    }

    // ---- The Preview pane (Â§4.1, draft 5) ----

    private BlueprintCanvas? _draftPane; // the window's Preview pane while "Set up new blueprint" is open
    private Dictionary<JsonObject, JsonObject> _paneSources = new(ReferenceEqualityComparer.Instance); // the pane's clones â†’ the open blueprint's
    private Format.Blueprint? _paneShown; // what the pane draws
    private bool _paneFitted;
    private Point? _paneMouse;

    /// <summary>The right side of the window: "Preview", the game's hint, and the pane.</summary>
    private FrameworkElement DraftPreview()
    {
        var pane = new BlueprintCanvas { Icons = Canvas.Icons, Sprites = Canvas.Sprites, ShowGrid = false, AltMode = true };
        pane.Focusable = false; // the fields keep the keys; W/A/S/D never pan it (Â§4.1)
        pane.WorldMouseMove += world =>
        {
            _paneMouse = pane.Panning ? null : world;
            ShowPaneHover();
        };
        pane.MouseLeave += (_, _) =>
        {
            _paneMouse = null;
            ShowPaneHover();
        };
        pane.Clicked += world =>
        {
            // a still left click restores (Â§4.3)
            if (_newDraft is { } draft && PaneEntityAt(world) is { } json && draft.Left.Entities.Remove(json)) DraftChanged();
        };
        pane.MiningButton += held =>
        {
            // a right press leaves out; nothing is mined
            if (held && _newDraft is { } draft && _paneMouse is { } world && PaneEntityAt(world) is { } json && draft.Left.Entities.Add(json)) DraftChanged();
        };
        pane.ShiftLeftPress = world =>
        {
            // Shift+click only moves the grid cell (Â§4.2 item 4): no restore, no pan
            CommitSetupText();
            if (_newDraft is { Grid: not null }) DraftMoveCell((int)Math.Floor(world.X), (int)Math.Floor(world.Y));
            return true;
        };
        pane.SizeChanged += (_, _) => FitPane();
        _draftPane = pane;
        _paneFitted = false;

        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var hint = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("TextBrush") };
        var blue = new SolidColorBrush(Color.FromRgb(0x5D, 0xB8, 0xF6));
        hint.Inlines.Add(new System.Windows.Documents.Run("Right-click") { Foreground = blue });
        hint.Inlines.Add(new System.Windows.Documents.Run(" to remove, "));
        hint.Inlines.Add(new System.Windows.Documents.Run("Left-click") { Foreground = blue });
        hint.Inlines.Add(new System.Windows.Documents.Run(" to restore."));
        DockPanel.SetDock(hint, Dock.Right);
        header.Children.Add(hint);
        header.Children.Add(new TextBlock { Text = "Preview", FontWeight = FontWeights.SemiBold, Foreground = (Brush)FindResource("TextBrush") });
        var side = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        side.Children.Add(header);
        side.Children.Add(new Border
        {
            Child = pane, BorderThickness = new Thickness(1), BorderBrush = (Brush)FindResource("NormalBorderBrush"),
        });
        ShowDraftPreview();
        return side;
    }

    /// <summary>Fits the pane to the box once it has a size, no closer than twice the canvas's tile size (Â§4.1).</summary>
    private void FitPane()
    {
        if (_paneFitted || _draftPane is not { ActualWidth: > 0, ActualHeight: > 0 } pane || _newDraft is not { } draft) return;
        var box = draft.Box;
        double scale = Math.Min(BlueprintCanvas.PixelsPerTile * 2,
            Math.Min(pane.ActualWidth / (box.Width + 4), pane.ActualHeight / (box.Height + 4)));
        pane.CenterOn(new Point(box.X + box.Width / 2, box.Y + box.Height / 2), scale);
        _paneFitted = true;
    }

    /// <summary>
    /// Draws the new blueprint into the pane as it stands: the box's contents as the filters leave them, the modules left
    /// out by hand gone, the buildings and tile types left out by hand tinted cyan, the draft's grid cell (Â§4.1).
    /// The main canvas keeps only the box.
    /// </summary>
    private void ShowDraftPreview()
    {
        if (_newDraft is not { } draft || _history is null || _prototypes is null)
        {
            Canvas.KeptBox = null;
            return;
        }
        Canvas.KeptBox = draft.Box;
        Canvas.KeptBoxBorder = BlueprintBorder;
        if (_draftPane is not { } pane) return;
        var modulesOnly = new BlueprintLeaveOuts();
        modulesOnly.Modules.UnionWith(draft.Left.Modules);
        var sources = new Dictionary<JsonObject, JsonObject>(ReferenceEqualityComparer.Instance);
        var shown = BlueprintTool.Apply(_history.Blueprint, draft.Entities, draft.Tiles, draft.Filters, modulesOnly, _prototypes, sources);
        _paneSources = sources;
        _paneShown = shown;
        var scene = Scene.Build(shown, _prototypes, platform: _surface?.Platform);
        pane.Scene = scene;
        var left = new List<(Rect, double)>();
        for (int i = 0; i < scene.Items.Length && i < shown.Entities.Count; i++)
            if (sources.TryGetValue(shown.Entities[i].Json, out var source) && draft.Left.Entities.Contains(source))
                left.Add((scene.Items[i].Select, scene.Items[i].SelectAngle));
        foreach (var t in shown.Tiles)
            if (draft.Left.Tiles.Contains(t.Name)) left.Add((new Rect(t.X, t.Y, 1, 1), 0.0));
        pane.LeftOut = left;
        pane.GridCell = draft.Grid is { } g ? new Rect(draft.CellX, draft.CellY, g.Width, g.Height) : null;
        FitPane();
        ShowPaneHover();
    }

    /// <summary>The copy tool's box on the building under the mouse in the pane, a left-out one too (Â§4.1).</summary>
    private void ShowPaneHover()
    {
        if (_draftPane is not { Scene: { } scene } pane) return;
        var boxes = new List<(Rect, CursorBox, double)>();
        if (_paneMouse is { } world && _prototypes?.CursorBoxes.TryGetValue("copy", out var take) == true && scene.ItemAt(world) is var i and >= 0)
            boxes.Add((scene.Items[i].Select, take!, scene.Items[i].SelectAngle));
        pane.CursorBoxes = boxes;
    }

    /// <summary>The open blueprint's building under a point of the pane: the pane's clone, then its source (Â§4.1).</summary>
    private JsonObject? PaneEntityAt(Point world)
    {
        if (_draftPane is not { Scene: { } scene } || _newDraft is null) return null;
        int index = scene.ItemAt(world);
        if (_paneShown is not { } shown || index < 0 || index >= shown.Entities.Count) return null;
        return _paneSources.TryGetValue(shown.Entities[index].Json, out var source) ? source : null;
    }


    private void DraftChanged()
    {
        if (_newDraft is not { } draft) return;
        RefilterDraft(draft);
        ShowDraftPreview();
        RefreshSetup();
    }

    /// <summary>Alt+Ctrl+right click on a component leaves out every one of it; Alt+Ctrl+left puts them back (§4.3).</summary>
    private void DraftComponent(Component component, bool leaveOut)
    {
        if (_newDraft is not { } draft || _prototypes is null) return;
        if (component.Tile)
        {
            foreach (var name in draft.Tiles.Select(t => t.Name).Where(n => _prototypes.Items.TileItem(n) == component.Item).Distinct())
                if (leaveOut) draft.Left.Tiles.Add(name); else draft.Left.Tiles.Remove(name);
        }
        else if (BlueprintTool.IsModule(component.Item, _prototypes))
        {
            if (leaveOut) draft.Left.Modules.Add(component.Item); else draft.Left.Modules.Remove(component.Item);
        }
        else
        {
            string quality = component.Quality ?? "normal";
            var matching = draft.Entities.Where(e => _prototypes.Blueprintable.TryGetValue(e.Name, out var item) && item == component.Item && e.Quality == quality).ToList();
            if (matching.Count == 0)
            {
                Message($"{Pretty(component.Item)} goes in with the buildings that hold it: leave those out instead.");
                return;
            }
            foreach (var e in matching)
                if (leaveOut) draft.Left.Entities.Add(e.Json); else draft.Left.Entities.Remove(e.Json);
        }
        DraftChanged();
    }

    /// <summary>
    /// Components for the draft (§4.2 item 5): what goes in, then a building or tile left out by hand with 0 on a red
    /// slot, so it can be clicked back. A module left out leaves the list, as the game's does.
    /// </summary>
    private void ShowDraftComponents(WrapPanel panel, NewBlueprintDraft draft)
    {
        panel.Children.Clear();
        if (_prototypes is null || _history is null || draft.Included is not { } included) return;
        var list = Components.For(included.Entities.Select(e => e.Json), included.Tiles.Select(t => t.Name), _prototypes).ToList();
        // Before the hand's leave-outs, for the zeros.
        var unleft = new BlueprintLeaveOuts();
        unleft.Modules.UnionWith(draft.Left.Modules);
        var before = BlueprintTool.Apply(_history.Blueprint, draft.Entities, draft.Tiles, draft.Filters, unleft, _prototypes);
        foreach (var c in Components.For(before.Entities.Select(e => e.Json), before.Tiles.Select(t => t.Name), _prototypes))
        {
            bool placed = c.Tile || _prototypes.Blueprintable.Values.Contains(c.Item);
            if (placed && !list.Any(l => l.Item == c.Item && l.Quality == c.Quality && l.Tile == c.Tile)) list.Add(c with { Count = 0 });
        }
        foreach (var component in list)
        {
            bool zero = component.Count == 0;
            var cell = new Grid
            {
                Width = 40, Height = 40, Margin = new Thickness(0, 0, 2, 2),
                Background = zero ? new SolidColorBrush(Color.FromRgb(0x8A, 0x2A, 0x24)) : (Brush)FindResource("WindowBackgroundBrush"),
            };
            var icon = QualityIcon(_prototypes.SignalIcon("item", component.Item), component.Quality, 32);
            ((FrameworkElement)icon).HorizontalAlignment = HorizontalAlignment.Center;
            ((FrameworkElement)icon).VerticalAlignment = VerticalAlignment.Center;
            cell.Children.Add(icon);
            cell.Children.Add(new TextBlock
            {
                Text = ConstantText(component.Count), FontWeight = FontWeights.SemiBold, Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 2, 0),
                Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 1, BlurRadius = 2, Opacity = 0.9 },
            });
            string what = Pretty(component.Item) + (component.Quality is { } q ? $" ({Pretty(q)})" : "");
            cell.ToolTip = $"{what} × {component.Count:N0}\nAlt+Ctrl+right click to remove all components of that type.\nAlt+Ctrl+left click to add all components of that type back.";
            var c2 = component;
            cell.MouseRightButtonUp += (_, e) =>
            {
                if (Keyboard.Modifiers != (ModifierKeys.Alt | ModifierKeys.Control)) return;
                e.Handled = true;
                _altAlone = false;
                DraftComponent(c2, leaveOut: true);
            };
            cell.MouseLeftButtonUp += (_, e) =>
            {
                if (Keyboard.Modifiers != (ModifierKeys.Alt | ModifierKeys.Control)) return;
                e.Handled = true;
                _altAlone = false;
                DraftComponent(c2, leaveOut: false);
            };
            panel.Children.Add(cell);
        }
    }

    /// <summary>The Filters section (§4.2 item 6): the checkboxes the game shows for this selection, in its order.</summary>
    private void DraftFilters(StackPanel column, NewBlueprintDraft draft)
    {
        column.Children.Add(Caption("Filters", 10));
        foreach (var filter in draft.Shown)
        {
            var box = new CheckBox
            {
                Content = filter switch
                {
                    BlueprintFilter.StationNames => "Train stop names",
                    BlueprintFilter.Fuel => "Vehicle fuel",
                    _ => filter.ToString(),
                },
                IsChecked = draft.Filters[filter], Margin = new Thickness(0, 4, 0, 0),
                ToolTip = filter switch
                {
                    BlueprintFilter.Trains => "Include trains in the blueprint",
                    BlueprintFilter.Vehicles => "Include vehicles (other than trains) in the blueprint",
                    _ => null,
                },
            };
            var f = filter;
            box.Click += (_, _) =>
            {
                CommitSetupText();
                draft.Filters = draft.Filters.With(f, box.IsChecked == true);
                DraftChanged();
            };
            column.Children.Add(box);
        }
    }

    // ---- The draft's grid (§4.2 item 4) ----

    private int DraftStep(NewBlueprintDraft draft) =>
        draft.Included is { } b && b.Entities.Any(e => _prototypes?.Find(e.Name) is { PasteGrid: 2 }) ? 2 : 1;

    private Rect? DraftOutline(NewBlueprintDraft draft) =>
        draft.Included is { } b ? ContentsBounds(b.Entities, b.Tiles) : null;

    /// <summary>Grid position: the cell's corner counted from the outline of what goes in.</summary>
    private (int X, int Y) DraftGridPosition(NewBlueprintDraft draft) =>
        DraftOutline(draft) is { } r ? (draft.CellX - (int)r.Left, draft.CellY - (int)r.Top) : (0, 0);

    private void DraftSetSnap(bool on)
    {
        if (_newDraft is not { } draft) return;
        if (!on)
        {
            draft.Grid = null;
            DraftChanged();
            return;
        }
        int step = DraftStep(draft);
        if (DraftOutline(draft) is not { } outline)
        {
            draft.Grid = new GridSettings(step, step, true);
            DraftChanged();
            return;
        }
        int w = (int)outline.Width, h = (int)outline.Height, left = (int)outline.Left, top = (int)outline.Top;
        if (step == 2)
        {
            w += w % 2;
            h += h % 2;
            left = 2 * (int)Math.Floor(left / 2.0);
            top = 2 * (int)Math.Floor(top / 2.0);
        }
        draft.CellX = left;
        draft.CellY = top;
        draft.Grid = new GridSettings(w, h, true, BlueprintSetup.Mod(left, w), BlueprintSetup.Mod(top, h));
        DraftChanged();
    }

    private void DraftGridSize(string text, bool width)
    {
        if (_newDraft is not { Grid: { } grid } draft) return;
        if (Whole(text) is not { } n || n < 1 || n > 1000) Message($"{text.Trim()} is an invalid snap to grid value.");
        else if (n % 2 == 1 && DraftStep(draft) == 2) Message("Snap to grid value for this blueprint has to be multiple of 2.");
        else draft.Grid = width ? grid with { Width = n } : grid with { Height = n };
        DraftChanged();
    }

    /// <summary>Moves the draft's cell, never the buildings (§4.2): refused by an odd number of tiles on the 2-tile grid.</summary>
    private void DraftMoveCell(int x, int y)
    {
        if (_newDraft is not { Grid: not null } draft) return;
        int dx = x - draft.CellX, dy = y - draft.CellY;
        if ((dx % 2 != 0 || dy % 2 != 0) && DraftStep(draft) == 2) Message("Grid position value for this blueprint has to be multiple of 2.");
        else
        {
            draft.CellX = x;
            draft.CellY = y;
        }
        DraftChanged();
    }

    private void DraftGridPositionTyped(string text, bool x)
    {
        if (_newDraft is not { Grid: not null } draft || DraftOutline(draft) is not { } r || Whole(text) is not { } n)
        {
            RefreshSetup();
            return;
        }
        if (x) DraftMoveCell((int)r.Left + n, draft.CellY);
        else DraftMoveCell(draft.CellX, (int)r.Top + n);
    }

    private void DraftSetAbsolute(bool absolute)
    {
        if (_newDraft is not { Grid: { } grid } draft || grid.Absolute == absolute) return;
        draft.Grid = absolute
            ? grid with { Absolute = true, OffsetX = BlueprintSetup.Mod(draft.CellX, grid.Width), OffsetY = BlueprintSetup.Mod(draft.CellY, grid.Height) }
            : grid with { Absolute = false, OffsetX = 0, OffsetY = 0 };
        DraftChanged();
    }

    private void DraftAbsoluteTyped(string text, bool x)
    {
        if (_newDraft is not { Grid: { Absolute: true } grid } draft || Whole(text) is not { } n)
        {
            RefreshSetup();
            return;
        }
        draft.Grid = x ? grid with { OffsetX = n } : grid with { OffsetY = n };
        DraftChanged();
    }

    // ---- Create (§4.2 item 7) ----

    private void CreateBlueprint_Click()
    {
        CommitSetupText();
        if (_newDraft is not { } draft) return;
        CreateFromDraft(draft);
    }

    /// <summary>The new blueprint in hand, unsaved; refused when nothing is left to go in.</summary>
    private void CreateFromDraft(NewBlueprintDraft draft)
    {
        if (draft.Included is not { } included) return;
        var held = BlueprintFilters.Take(included);
        if (held.IsEmpty)
        {
            Message("The blueprint is empty.");
            return;
        }
        held.Label = string.IsNullOrEmpty(draft.Label) ? null : draft.Label;
        held.Description = string.IsNullOrEmpty(draft.Description) ? null : draft.Description;
        held.Icons = draft.Icons.Count > 0 ? draft.Icons : DefaultIconsOf(included);
        if (draft.Grid is { } grid) held.SetGrid(grid, draft.CellX, draft.CellY);
        held.Version = _newVersion; // a new blueprint (docs/small-functions.md §3a)
        held.Unsaved = true;
        if (DraftOpen) CloseSetup(commit: false);
        ClearDraft();
        TakePrint(held);
        string name = held.Label is { } l ? $"\"{l}\"" : "The new blueprint";
        Message($"{name} in hand, not saved yet: click a book in the library to keep it (a right click opens a book). " +
                "Q or Esc throws it away.");
    }

    /// <summary>Called wherever the hand changes: the tree shows a row for its top while something unsaved is held (docs/sorted-library.md §4).</summary>
    private void SyncUnsavedHand()
    {
        int kind = _print is { Unsaved: true } ? 1 : UnsavedPlanner ? 2 : 0;
        if (kind == _unsavedShown) return;
        _unsavedShown = kind;
        if (kind != 0) ShowLibraryIfHidden(); // it is saved by a click in the library (docs/library-panel.md §1)
        Run(RefreshLibraryAsync());
    }

    /// <summary>The hand is about to be emptied or replaced: an unsaved blueprint there is lost, and says so.</summary>
    private void NoteUnsavedDropped()
    {
        if (_print is not { Unsaved: true }) return;
        _print.Unsaved = false;
        Message("The unsaved blueprint was thrown away.");
    }

    // ---- Saving from the hand (§5) ----

    /// <summary>Saves the unsaved blueprint in hand into a folder or book; the hand is emptied, the canvas stays.</summary>
    private async Task PutHeldBlueprintAsync(string folder)
    {
        if (UnsavedPlanner)
        {
            await PutHeldPlannerAsync(folder);
            return;
        }
        if (_print is not { Unsaved: true } held || _libraryFolder is null) return;
        var holder = (JsonObject)BlueprintString.Decode(held.Encode(railGrid: held.Grid is not null && GridStepOf(held) == 2 ? 2 : 1));
        string made;
        try
        {
            made = await Task.Run(() => LibraryOperations.Save(holder, folder));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Message($"Couldn't save it: {e.Message}");
            return;
        }
        held.Unsaved = false;
        if (Searching) _keptShown.Add(made); // shown until the search's text changes
        Take(null);
        await RefreshLibraryAsync();
        foreach (var node in AllNodes)
            if (SamePath(node.Path, made))
                for (var parent = node.Parent; parent is not null; parent = parent.Parent) parent.IsExpanded = true;
        string where = Path.GetDirectoryName(made) is { } dir && !SamePath(dir, _libraryFolder) ? Path.GetFileName(dir) : "the library";
        Message($"Saved \"{held.Label ?? Path.GetFileNameWithoutExtension(made)}\" in {where}.");
    }

    private int GridStepOf(HeldBlueprint held) => held.Entities.Any(e => _prototypes?.Find(e.Name) is { PasteGrid: 2 }) ? 2 : 1;

    private LibraryNode? _downSave; // the row a left button went down on to save what is in hand

    /// <summary>The book or plain folder a right click opens or closes: only with an unsaved blueprint in hand (§5.1); else the menu.</summary>
    private LibraryNode? DrillRow(object? source) =>
        UnsavedInHand && source is not null && ItemAt(source)?.DataContext is LibraryNode { IsDirectory: true, IsVirtual: false, IsSaveRow: false } row ? row : null;

    /// <summary>The row when a click on it saves what is in hand: a book, a folder or the top row; else null.</summary>
    private static LibraryNode? SaveTarget(LibraryNode? row) =>
        row is { IsVirtual: false } && (row.IsSaveRow || row.IsDirectory || row.Kind == ItemKind.Book) ? row : null;

    /// <summary>
    /// A left click (mouse-up) or Enter on a book, a folder or the top row with something unsaved in hand: saved there.
    /// A single-file book takes nothing in, and the Planners folder only planners: said so, and the hand keeps it.
    /// </summary>
    private void SaveHeldInto(LibraryNode row)
    {
        if (!row.IsSaveRow && !row.IsDirectory)
        {
            Message($"{row.Name} is a book kept as a single file: nothing can be put in it. Click another book.");
            return;
        }
        if (!UnsavedPlanner && _libraryFolder is { } root && LibraryOperations.IsInside(row.Path, Path.Combine(root, PlannersFolderName)))
        {
            Message($"{PlannersFolderName} is for planners: click another book for the blueprint.");
            return;
        }
        Run(PutHeldBlueprintAsync(row.Book ?? row.Path));
    }
}
