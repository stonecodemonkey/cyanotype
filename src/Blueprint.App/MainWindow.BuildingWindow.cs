using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// A building's window (m4-design §2), opened by a click on a building with an empty hand: the title bar with its
/// search, circuit, logistic and close buttons; Ghost cursor selection on the left where the window has it (§4.9);
/// the building's column (its picture on the checkered ground, then its sections); the circuit and logistic
/// panels stacked beside it. Which window a building gets is the coverage table (§5.12, <see cref="WindowCoverage"/>).
/// It opens centred every time and drags by its title bar. While it is open, clicks on the canvas do nothing.
/// Every change is one step of undo; undo and redo keep it open, and it closes if the building is gone.
/// </summary>
public partial class MainWindow
{
    private const double ColumnWidth = 430, PictureHeight = 150, GhostCursorRows = 14;

    private JsonObject? _settingsOf;          // the building whose window is open
    private bool _circuitOpen, _logisticOpen; // its side panels
    private bool _colorOpen;                  // the lamp's colour flyout
    private bool _keepWindow;                 // an edit whose control already shows it: no redraw
    private readonly List<(Image Image, IconLayer Layer, double Size)> _settingsIcons = [];
    private PickerGrid? _windowGrid;          // the grid in the window: Ghost cursor selection or "Select a recipe"
    private string _ghostQuality = "normal";  // Ghost cursor selection's pressed quality
    private (string Item, string Quality)? _cursorItem;   // what Ghost cursor selection put in the cursor
    private Point? _buildingDrag;

    private bool SettingsOpen => BuildingWindow.Visibility == Visibility.Visible;

    /// <summary>A click on the canvas with an empty hand opens the window of the building under it.</summary>
    private void ClickedCanvas(Point world)
    {
        if (SettingsOpen) return; // clicks on the canvas do nothing while a window is open (§2, Closing)
        CommitSetupText(); // typing in the setup panel is committed before the click acts (blueprint-setup §2)
        if (ShiftClickGrid(world)) return; // Shift+click sets Grid position while the panel is open (§4.1)
        if (DraftOpen) return; // "Set up new blueprint": the main canvas is locked; its clicks are the Preview pane's (blueprint-tool §4.1)
        if (WireInHand)
        {
            WireClick(world);
            return;
        }
        if (HandFull || _tool != Tool.None || _history is null || Canvas.Scene is not { } scene) return;
        int index = scene.ItemAt(world);
        if (index < 0 || index >= _history.Blueprint.Entities.Count) return;
        var entity = _history.Blueprint.Entities[index];
        if (_prototypes?.Find(entity.Name) is not { } info)
        {
            OpenSettings(entity); // Fields alone: no picture, no type's window (mod-support §6.1)
            return;
        }
        // A module in the cursor (from the palette): Ctrl+click puts it in every module slot of the machine, replacing what's there;
        // a plain click opens its window with the module still held, to put it in chosen slots (the user, 2026-12-22).
        if (_cursorItem is { } held && IsModule(held.Item) && Keyboard.Modifiers == ModifierKeys.Control)
        {
            FillWithModule(entity, info, held);
            return;
        }
        // The game opens no window for a fluid wagon (m5-plan §5 B6): what it holds is said instead.
        if (WindowCoverage.For(info.Type, entity.Name).Kind == WindowKind.NoWindow)
        {
            Message(info.Train is { } train
                ? $"{Pretty(entity.Name)}: holds {FluidWagonCapacity(entity, train):N0} fluid. The game opens no window for it."
                : $"{Pretty(entity.Name)}: the game opens no window for it.");
            return;
        }
        OpenSettings(entity);
    }

    private void OpenSettings(BlueprintEntity entity)
    {
        _settingsOf = entity.Json;
        _fieldsView = FieldsOnly(entity);
        _fieldsClosed.Clear();
        _fieldsOpened.Clear();
        _fieldsScroll = 0;
        _circuitOpen = _logisticOpen = _colorOpen = _descriptionOpen = false;
        _constantSlot = null;
        _fuelSlot = null;
        _barArmed = false;
        _gridView = false;
        _ghostQuality = "normal";
        BuildingOffset.X = BuildingOffset.Y = 0;
        CloseBuildingSearch();
        BuildingWindow.Visibility = Visibility.Visible;
        UpdatePaletteVisibility(); // one window at a time: the palette steps aside
        ShowSettings();
        Keyboard.Focus(this);
    }

    private void CloseSettings()
    {
        CommitPendingField(); // typing in a Fields box not yet committed: the close button takes no focus
        _pendingField = null;
        if (PickerOpen) CloseAllPickers();
        _settingsOf = null;
        _interruptEdit = null;
        _modView = null;
        _modViewMod = null;
        _plannerView = null;
        // A module stays in the cursor, as it stays in the game's hand; anything else Ghost cursor selection gave
        // is already the hand (a building) or goes nowhere yet.
        if (_cursorItem is { } c && !IsModule(c.Item)) SetCursorItem(null);
        BuildingWindow.Visibility = Visibility.Collapsed;
        BuildingColumns.Children.Clear();
        CircuitBody.Children.Clear();
        LogisticBody.Children.Clear();
        _settingsIcons.Clear();
        _settingsSprites.Clear();
        _windowGrid = null;
        UpdatePaletteVisibility();
    }

    private void BuildingClose_Click(object sender, RoutedEventArgs e)
    {
        if (!LeaveGridView()) CloseSettings();
    }

    /// <summary>The building whose window is open, as the blueprint has it now; null when it's gone (undone, mined).</summary>
    private BlueprintEntity? SettingsEntity =>
        _settingsOf is null || _history is null ? null : _history.Blueprint.Entities.FirstOrDefault(e => e.Json == _settingsOf);

    /// <summary>After an edit (this window's or any other, undo too): shows the building afresh, or closes for one that's gone.</summary>
    private void RefreshSettings()
    {
        if (!SettingsOpen) return;
        if (_modView is not null || _plannerView is not null) return; // no building on the canvas behind it
        if (SettingsEntity is null) CloseSettings();
        else if (!_keepWindow) ShowSettings();
    }

    /// <summary>Builds the window for the building: its title, columns and side panels.</summary>
    private void ShowSettings()
    {
        if (_modView is not null)
        {
            ShowModView();
            return;
        }
        if (_plannerView is not null)
        {
            ShowPlannerView();
            return;
        }
        if (SettingsEntity is not { } entity) return;
        var info = _prototypes?.Find(entity.Name);
        if (_fieldsView || info is null)
        {
            ShowFields(entity, info);
            return;
        }
        FieldsButton.Visibility = Visibility.Visible;
        FieldsButton.IsChecked = false;
        FillButton.Visibility = Visibility.Collapsed;
        string search = BuildingSearchBox.Text;
        BuildingColumns.Children.Clear();
        _settingsIcons.Clear();
        _settingsSprites.Clear();
        _windowGrid = null;
        var row = WindowCoverage.For(info.Type, entity.Name);
        BuildingTitle.Text = Pretty(entity.Name);
        HubPowerButton.Visibility = HubPinButton.Visibility = row.Kind == WindowKind.Hub ? Visibility.Visible : Visibility.Collapsed;

        var column = new StackPanel();
        var circuit = CircuitPanelFor(row.Kind, entity, info);
        var logistic = LogisticPanelFor(row.Kind, entity, info);
        // Ghost cursor selection is the map view's left column, and the designer is always as the map view
        // (§7 D, the user, 2026-12-23): every window with a left column shows it, all but these.
        bool ghostCursor = row.Kind is not (WindowKind.ConstantCombinator or WindowKind.ArithmeticCombinator or WindowKind.DeciderCombinator
            or WindowKind.SelectorCombinator or WindowKind.Speaker or WindowKind.DisplayPanel or WindowKind.Hub or WindowKind.Locomotive);

        switch (row.Kind)
        {
            case WindowKind.Crafting when info.Machine is { PicksRecipe: true } && entity.Recipe is null:
                ShowRecipeWindow(entity, info);
                break;
            case WindowKind.Crafting:
                column.Children.Add(Picture(entity, info));
                CraftingSections(column, entity, info);
                break;
            case WindowKind.Inserter:
                column.Children.Add(Picture(entity, info));
                InserterSections(column, entity, info);
                break;
            case WindowKind.Belt:
            case WindowKind.Wall:
            case WindowKind.RailSignal:
            case WindowKind.Accumulator:
            case WindowKind.HeatPipe:
            case WindowKind.Pipe:
            case WindowKind.OffshorePump:
            case WindowKind.LandMine:
                column.Children.Add(Picture(entity, info));
                break;
            case WindowKind.Furnace:
                column.Children.Add(Picture(entity, info));
                FurnaceSections(column, entity, info);
                break;
            case WindowKind.Splitter:
                column.Children.Add(Picture(entity, info));
                SplitterSections(column, entity);
                break;
            case WindowKind.TrainStop:
                column.Children.Add(TrainStopHeader(entity));
                column.Children.Add(Picture(entity, info));
                TrainStopSections(column, entity);
                break;
            case WindowKind.PowerSwitch:
                column.Children.Add(Picture(entity, info));
                PowerSwitchSections(column, entity);
                break;
            case WindowKind.Boiler:
            case WindowKind.Reactor:
                column.Children.Add(Picture(entity, info));
                FuelRows(column, info);
                break;
            case WindowKind.Pump:
                column.Children.Add(Picture(entity, info));
                PumpSections(column, entity);
                break;
            case WindowKind.Drill:
            case WindowKind.Nothing: // a beacon has module slots (§5.11)
                column.Children.Add(Picture(entity, info));
                if (ModuleSlots(info) > 0)
                {
                    column.Children.Add(Rule());
                    column.Children.Add(ModuleRow(entity, info));
                }
                break;
            case WindowKind.ArtilleryTurret:
                column.Children.Add(Picture(entity, info));
                ArtillerySections(column, entity);
                break;
            case WindowKind.Chest:
                column.Children.Add(Picture(entity, info));
                ChestSections(column, entity, info);
                break;
            case WindowKind.Lab:
                column.Children.Add(Picture(entity, info));
                LabSections(column, entity, info);
                break;
            case WindowKind.Radar:
                column.Children.Add(Picture(entity, info));
                break;
            case WindowKind.AgriculturalTower:
                column.Children.Add(Picture(entity, info));
                TowerSections(column, info);
                break;
            case WindowKind.Turret:
                column.Children.Add(Picture(entity, info));
                TurretSections(column, entity, info);
                break;
            case WindowKind.AsteroidCollector:
                column.Children.Add(Picture(entity, info));
                CollectorSections(column, entity, info);
                break;
            case WindowKind.Silo:
                SiloColumns(entity, info);
                break;
            case var k when IsCombinatorWindow(k):
                CombinatorSections(column, k, entity, info);
                break;
            case WindowKind.Roboport when info.Logistic is { } robots:
                column.Children.Add(Picture(entity, info));
                RoboportSections(column, entity, robots);
                break;
            case WindowKind.LandingPad when info.Logistic is { } pad:
                LandingPadColumns(entity, info, pad);
                break;
            case WindowKind.Hub:
                HubColumns(entity, info);
                break;
            case WindowKind.Locomotive when info.Train is { } train:
                LocomotiveColumn(column, entity, info, train);
                break;
            case WindowKind.CargoWagon when info.Train is { } train:
                CargoWagonColumn(column, entity, info, train);
                break;
            case WindowKind.ArtilleryWagon when info.Train is { } train:
                ArtilleryWagonColumn(column, entity, info, train);
                break;
            case WindowKind.Vehicle when info.Car is { } car:
                VehicleColumns(entity, info, car);
                break;
            case WindowKind.Lamp:
                column.Children.Add(LampHeader(entity));
                column.Children.Add(Picture(entity, info));
                LampSections(column, entity);
                break;
            default:
                // The fallback (§5.12), and every window not built yet (m4-design §9 steps 3 to 6): the picture,
                // the module slots it takes, and its settings kept as they are.
                column.Children.Add(Picture(entity, info));
                if (ModuleSlots(info) > 0)
                {
                    column.Children.Add(Rule());
                    column.Children.Add(ModuleRow(entity, info));
                }
                column.Children.Add(Text("Its settings are kept as they are; this designer doesn't edit them yet.", muted: true, top: 10));
                break;
        }

        if (BuildingColumns.Children.Count == 0)
        {
            if (ghostCursor) BuildingColumns.Children.Add(GhostCursorColumn());
            BuildingColumns.Children.Add(new Border { Style = (Style)FindResource("GameColumn"), Width = CombinatorWidth(row.Kind), Child = column, Margin = new Thickness(ghostCursor ? 6 : 0, 0, 0, 0) });
        }
        if (InterruptColumnFor(entity) is { } interruptColumn) BuildingColumns.Children.Add(interruptColumn);
        BuildingSearchButton.Visibility = _windowGrid is null ? Visibility.Collapsed : Visibility.Visible;
        if (_windowGrid is not null && search.Length > 0) _windowGrid.Search = search;

        ShowSidePanels(circuit, logistic);
        ResolvePaletteIcons();
    }

    // ---- The picture ----

    /// <summary>
    /// The building as the designer draws it, still, centred on the game's checkered ground, with what stands
    /// around it, as the game's camera shows it.
    /// </summary>
    private FrameworkElement Picture(BlueprintEntity entity, EntityInfo info, double width = ColumnWidth)
    {
        var picture = new BlueprintCanvas { Picture = true, Height = PictureHeight, Width = width - 22, ClipToBounds = true };
        picture.Icons = Canvas.Icons;
        picture.Sprites = Canvas.Sprites;
        picture.Scene = Canvas.Scene;
        var box = info.SelectionBox ?? info.CollisionBox;
        double w = Math.Max(1, box.Width), h = Math.Max(1, box.Height);
        if (entity.Orientation is { } o) // a vehicle: its box turned with it
        {
            double a = o * 2 * Math.PI, c = Math.Abs(Math.Cos(a)), s = Math.Abs(Math.Sin(a));
            (w, h) = (Math.Max(1, box.Width * c + box.Height * s), Math.Max(1, box.Width * s + box.Height * c));
        }
        double scale = Math.Min(BlueprintCanvas.PixelsPerTile, Math.Min((ColumnWidth - 40) / w, (PictureHeight - 20) / h));
        picture.Loaded += (_, _) => picture.CenterOn(new Point(entity.X, entity.Y), scale);
        return new Border
        {
            BorderBrush = (Brush)FindResource("NormalBorderBrush"), BorderThickness = new Thickness(1),
            Child = picture, Margin = new Thickness(0, 0, 0, 4),
        };
    }

    // ---- Side panels ----

    /// <summary>The circuit and logistic buttons, shown on types that have the panel; the panels, stacked, circuit on top.</summary>
    private void ShowSidePanels(FrameworkElement? circuit, FrameworkElement? logistic)
    {
        CircuitButton.Visibility = circuit is null ? Visibility.Collapsed : Visibility.Visible;
        LogisticButton.Visibility = logistic is null ? Visibility.Collapsed : Visibility.Visible;
        CircuitButton.IsChecked = _circuitOpen && circuit is not null;
        LogisticButton.IsChecked = _logisticOpen && logistic is not null;
        CircuitBody.Children.Clear();
        LogisticBody.Children.Clear();
        if (circuit is not null && _circuitOpen) CircuitBody.Children.Add(circuit);
        if (logistic is not null && _logisticOpen) LogisticBody.Children.Add(logistic);
        CircuitPanel.Visibility = CircuitBody.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        LogisticPanel.Visibility = LogisticBody.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        LogisticPanel.Margin = new Thickness(4, CircuitPanel.Visibility == Visibility.Visible ? 4 : 0, 0, 0);
        CircuitPanel.Margin = new Thickness(4, 0, 0, 0);
        // The spacer on the left matches the panels, so opening them leaves the window where it is, where there's room.
        SidePanels.UpdateLayout();
        BuildingFrame.UpdateLayout();
        double panels = SidePanels.ActualWidth;
        SidePanelsSpacer.Width = BuildingFrame.ActualWidth + 2 * panels <= Canvas.ActualWidth ? panels : 0;
    }

    private void CircuitButton_Click(object sender, RoutedEventArgs e)
    {
        _circuitOpen = CircuitButton.IsChecked == true;
        ShowSettings();
    }

    private void LogisticButton_Click(object sender, RoutedEventArgs e)
    {
        _logisticOpen = LogisticButton.IsChecked == true;
        ShowSettings();
    }

    /// <summary>Whether a red and a green wire are attached to the building (either side of a combinator counts).</summary>
    private (bool Red, bool Green) WiresOn(BlueprintEntity entity)
    {
        bool red = false, green = false;
        if (_history is null) return (false, false);
        foreach (var w in _history.Blueprint.Wires)
        {
            int c = w.Entity1 == entity.EntityNumber ? w.Connector1 : w.Entity2 == entity.EntityNumber ? w.Connector2 : 0;
            if (c is 1 or 3) red = true;
            if (c is 2 or 4) green = true;
        }
        return (red, green);
    }

    // ---- Ghost cursor selection (§4.9) ----

    /// <summary>
    /// The left column of every window that has one, as from the map view (§7 D): every item by the game's groups, fourteen rows tall, with the quality row
    /// (no check). A click puts the item in the cursor at the pressed quality; a building can then be placed on the
    /// canvas once the window is closed; a module goes into a module slot.
    /// </summary>
    private FrameworkElement GhostCursorColumn()
    {
        var grid = new PickerGrid(IconOf, ResolvePaletteIcons, (int)GhostCursorRows, _prototypes?.Settings.Qualities ?? [], check: false)
        {
            Quality = _ghostQuality,
            Current = _cursorItem is { } c ? ("item", c.Item) : null,
        };
        grid.QualityPressed += q => _ghostQuality = q;
        grid.Clicked += entry => GhostCursorClick(entry.Name, grid.Quality);
        _windowGrid = grid;
        grid.SetGroups(PickerGrid.From(_prototypes!.Signals.Groups, s => s.Type == "item"));
        var column = new DockPanel();
        var header = new TextBlock { Text = "Ghost cursor selection", Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(header, Dock.Top);
        column.Children.Add(header);
        column.Children.Add(grid);
        return new Border { Style = (Style)FindResource("GameColumn"), Child = column };
    }

    /// <summary>
    /// A click in Ghost cursor selection: the item goes in the cursor, or, when it is already there at the pressed
    /// quality, the cursor empties (§4.9). A building's item also puts the building in hand.
    /// </summary>
    private void GhostCursorClick(string item, string quality)
    {
        if (_cursorItem is { } c && c.Item == item && c.Quality == quality)
        {
            Take(null);
            SetCursorItem(null);
        }
        else
        {
            string? places = PlacedBy(item);
            Take(places, _handDirection, _handMirror, quality);
            SetCursorItem((item, quality));
            Keyboard.Focus(this);
        }
        if (_windowGrid is not null)
        {
            _windowGrid.Current = _cursorItem is { } now ? ("item", now.Item) : null;
            _windowGrid.Mark();
        }
    }

    /// <summary>The building an item places, by the palette's list; null for one that places none.</summary>
    private string? PlacedBy(string item) =>
        _prototypes?.Palette.SelectMany(g => g.Rows).SelectMany(r => r).FirstOrDefault(p => p.Item == item && p.Tile is null && !p.Module)?.Entity;

    /// <summary>Puts an item in the cursor (drawn by the mouse over the windows), or empties it.</summary>
    private void SetCursorItem((string Item, string Quality)? item)
    {
        _cursorItem = item;
        if (item is not null) DropCopied();
        CursorItem.Source = null;
        CursorItem.Visibility = Visibility.Collapsed;
        if (item is { } c && _prototypes?.SignalIcon("item", c.Item) is { } icon && Canvas.Icons is { } icons)
        {
            CursorItem.Source = icons.Get(icon, 32 * VisualTreeHelper.GetDpi(this).DpiScaleX);
            CursorItem.Visibility = Visibility.Visible;
            MoveCursorItem();
        }
        UpdateCursorBoxes(); // a beacon's area shows only with nothing on the cursor
    }

    private void MoveCursorItem()
    {
        if (_cursorItem is null && _copied is null && ToolItem is null) return;
        if (CursorItem.Source is null && _cursorItem is null && _copied is null)
        {
            // The tool's icon was still loading: take it now if it has come. Never back through ShowToolCursor, which
            // moves the cursor item: the two called each other until the stack ran out (a crash on the first Cut).
            if (ToolIcon() is not { } icon) return;
            CursorItem.Source = icon;
            CursorItem.Visibility = Visibility.Visible;
        }
        var at = Mouse.GetPosition(CursorLayer);
        System.Windows.Controls.Canvas.SetLeft(CursorItem, at.X + 6);
        System.Windows.Controls.Canvas.SetTop(CursorItem, at.Y + 6);
    }

    // ---- Module slots ----

    private static int ModuleSlots(EntityInfo info) => Prototypes.ModuleSlots(info);

    /// <summary>
    /// The module slots (§4.9): a module in the cursor goes in on a click where the machine and its recipe take it,
    /// into every empty slot on Shift+click; a right click empties a slot. Each is one step of undo.
    /// </summary>
    private FrameworkElement ModuleRow(BlueprintEntity entity, EntityInfo info)
    {
        var row = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        int slots = ModuleSlots(info);
        int inventory = AltIcons.ModuleInventory(info.Type);
        var held = entity.Slots(inventory);
        for (int slot = 0; slot < slots; slot++)
        {
            int at = slot;
            UIElement? content = held.TryGetValue(slot, out var m) ? QualityIcon(_prototypes!.SignalIcon("item", m.Name), m.Quality) : null;
            row.Children.Add(Slot(content, true,
                shift => PutModule(entity, info, at, shift),
                () =>
                {
                    if (held.ContainsKey(at)) Change($"Took a module out of {Pretty(entity.Name)}", e => e.SetSlot(inventory, at, null));
                },
                held.TryGetValue(slot, out var mm) ? Pretty(mm.Name) + (mm.Quality is null or "normal" ? "" : $" ({mm.Quality})") : "Module slot"));
        }
        return row;
    }

    /// <summary>Ctrl+click with a module: puts it in every slot of the building, or says why nothing changed.</summary>
    private void FillWithModule(BlueprintEntity entity, EntityInfo info, (string Item, string Quality) held)
    {
        if (ModuleSlots(info) == 0) Message($"{Pretty(entity.Name)} has no module slots.");
        else if (HoldsOnly(entity, info, held))
            Message($"{Pretty(entity.Name)} already has {Pretty(held.Item)}{(held.Quality == "normal" ? "" : $" ({held.Quality})")} in every slot.");
        else if (!PutModule(entity, info, 0, fill: true, replace: true))
            Message($"{Pretty(entity.Name)} doesn't take {Pretty(held.Item)}{(entity.Recipe is { } r ? $" with {Pretty(r)}" : "")}.");
    }

    /// <summary>Whether every module slot already holds this module at this quality.</summary>
    private static bool HoldsOnly(BlueprintEntity entity, EntityInfo info, (string Item, string Quality) module)
    {
        var held = entity.Slots(AltIcons.ModuleInventory(info.Type));
        return Enumerable.Range(0, ModuleSlots(info)).All(s => held.TryGetValue(s, out var m) && m.Name == module.Item && (m.Quality ?? "normal") == module.Quality);
    }

    private bool IsModule(string item) => _prototypes?.Settings.Module(item) is not null;

    /// <summary>Puts the cursor's module in a slot, in every empty one (fill), or in every slot (fill and replace);
    /// false when the machine and its recipe refuse it.</summary>
    private bool PutModule(BlueprintEntity entity, EntityInfo info, int slot, bool fill, bool replace = false)
    {
        if (_cursorItem is not { } c || _prototypes is null) return false;
        var settings = _prototypes.Settings;
        if (settings.Module(c.Item) is not { } module) return false;
        if (info.Machine is { } rules && !MachineSettings.Takes(rules, module, entity.Recipe is { } r ? settings.Recipe(r) : null)) return false;
        int inventory = AltIcons.ModuleInventory(info.Type);
        string? quality = c.Quality == "normal" ? null : c.Quality;
        if (fill)
        {
            var held = entity.Slots(inventory);
            Change(entity, replace ? $"Put {Pretty(c.Item)} in every slot of {Pretty(entity.Name)}" : $"Filled {Pretty(entity.Name)} with {Pretty(c.Item)}", e =>
            {
                for (int s = 0; s < ModuleSlots(info); s++)
                    if (replace || !held.ContainsKey(s)) e.SetSlot(inventory, s, c.Item, quality);
            });
        }
        else Change(entity, $"Put {Pretty(c.Item)} in {Pretty(entity.Name)}", e => e.SetSlot(inventory, slot, c.Item, quality));
        return true;
    }

    // ---- Search, dragging ----

    private void BuildingSearch_Click(object sender, RoutedEventArgs e)
    {
        if (BuildingSearchButton.IsChecked == true)
        {
            BuildingSearchBox.Visibility = Visibility.Visible;
            BuildingSearchBox.Focus();
        }
        else CloseBuildingSearch();
    }

    private void BuildingSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_windowGrid is not null) _windowGrid.Search = BuildingSearchBox.Text;
    }

    /// <summary>Closes the window's search box and its filter; true when it was open.</summary>
    private bool CloseBuildingSearch()
    {
        bool was = BuildingSearchBox.Visibility == Visibility.Visible;
        BuildingSearchButton.IsChecked = false;
        BuildingSearchBox.Visibility = Visibility.Collapsed;
        BuildingSearchBox.Text = "";
        if (was && Keyboard.FocusedElement == BuildingSearchBox) Keyboard.Focus(this);
        return was;
    }

    private void BuildingTitle_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && FindParent<ButtonBase>(d) is not null) return;
        _buildingDrag = e.GetPosition(Canvas);
        BuildingTitleBar.CaptureMouse();
        e.Handled = true;
    }

    private void BuildingTitle_MouseMove(object sender, MouseEventArgs e)
    {
        if (_buildingDrag is not { } from) return;
        var at = e.GetPosition(Canvas);
        BuildingOffset.X += at.X - from.X;
        BuildingOffset.Y += at.Y - from.Y;
        _buildingDrag = at;
        KeepInside(BuildingWindow, BuildingOffset);
    }

    private void BuildingTitle_MouseUp(object sender, MouseButtonEventArgs e)
    {
        _buildingDrag = null;
        BuildingTitleBar.ReleaseMouseCapture();
    }

    // ---- Changes ----

    /// <summary>One change to the open building, as one step of undo.</summary>
    private void Change(string description, Action<BlueprintEntity> change)
    {
        if (SettingsEntity is { } entity) Change(entity, description, change);
    }

    /// <summary>One step of undo on a given building: the open window's, or one Ctrl+clicked on the canvas.</summary>
    private void Change(BlueprintEntity entity, string description, Action<BlueprintEntity> change)
    {
        if (_history is null) return;
        var edit = new ChangeEntities(description, [entity], KeepVehicleKeys(change));
        if (!edit.IsEmpty) _history.Apply(edit);
    }

    /// <summary>One change to the open building's <c>control_behavior</c>, which goes with its last field.</summary>
    private void ChangeBehavior(string description, Action<BlueprintEntity> change) => Change(description, change);
}
