using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// The car's, tank's and spidertron's windows (docs/vehicles.md §8), laid out as the game's shots show them. Which parts
/// a vehicle gets comes from its prototype (§8.1): the fuel row for a burner, Vehicle logistics where it has trash slots,
/// the grid button where it has an equipment grid, the label, colour and Auto targeting on a spider vehicle. The grid
/// button opens the equipment grid in place of the window; its × and Esc come back.
/// </summary>
public partial class MainWindow
{
    private bool _gridView; // the vehicle's equipment grid is shown in place of its window
    private readonly List<(Image Image, SpriteLayer Sprite)> _settingsSprites = [];

    private const string TrunkKey = "trunk_inventory", AmmoKey = "ammo_inventory";
    private const double GridCell = 40;

    private static readonly IconLayer AmmoPlaceholder = new("__core__/graphics/icons/mip/empty-ammo-slot.png", 64);
    private static readonly IconLayer FuelPlaceholder = new("__core__/graphics/icons/mip/empty-fuel-slot.png", 64);

    /// <summary>
    /// An edit that keeps a vehicle's keys where the game writes them (§8.6): a key it adds is moved to its place in
    /// <see cref="VehicleKeys.Order"/>. Any other building's edit runs as it is.
    /// </summary>
    private Action<BlueprintEntity> KeepVehicleKeys(Action<BlueprintEntity> change) => e =>
    {
        if (_prototypes?.Find(e.Name)?.Car is null)
        {
            change(e);
            return;
        }
        var before = e.Json.Select(p => p.Key).ToHashSet(StringComparer.Ordinal);
        change(e);
        VehicleKeys.PlaceNew(e.Json, before);
    };

    /// <summary>Leaves the equipment grid for the vehicle's window; false when the grid isn't shown.</summary>
    private bool LeaveGridView()
    {
        if (!_gridView || !SettingsOpen) return false;
        _gridView = false;
        if (CursorEquipment is not null) SetCursorItem(null); // going back empties the cursor (§9.2 1)
        ShowSettings();
        return true;
    }

    private void VehicleColumns(BlueprintEntity entity, EntityInfo info, VehicleArt car)
    {
        _settingsSprites.Clear();
        if (_gridView && car.Grid is { } grid)
        {
            GridColumns(entity, grid);
            return;
        }
        _gridView = false;
        BuildingColumns.Children.Add(GhostCursorColumn());

        var column = new StackPanel();
        if (car.Spider) column.Children.Add(SpiderHeader(entity));
        column.Children.Add(Picture(entity, info));
        // Live in the game, shown still (m4-design's rule, as the locomotive's): a tank's, not a spidertron's (the user's shots).
        if (car.RemoteDriving && !car.Spider)
            column.Children.Add(new Button { Content = "Drive remotely", IsEnabled = false, Margin = new Thickness(0, 2, 0, 4), ToolTip = "Live in the game" });
        if (car.FuelSlots > 0)
        {
            column.Children.Add(Rule());
            FuelSlotsRow(column, entity, car.FuelSlots, car.FuelCategories, "the " + Pretty(entity.Name).ToLowerInvariant(), SettleVehicleItems);
        }
        column.Children.Add(Rule());
        column.Children.Add(GunsRow(entity, car));
        column.Children.Add(Rule());
        column.Children.Add(Heading("Trunk", top: 4));
        column.Children.Add(TrunkSlots(entity, car));
        BuildingColumns.Children.Add(new Border
        {
            Style = (Style)FindResource("GameColumn"), Width = ColumnWidth, Child = column, Margin = new Thickness(6, 0, 0, 0),
        });

        if (car.Trash > 0)
            BuildingColumns.Children.Add(new Border
            {
                Style = (Style)FindResource("GameColumn"), Width = ColumnWidth, MaxHeight = TallColumn, Margin = new Thickness(6, 0, 0, 0),
                Child = Scrolling(VehicleLogistics(entity, car)),
            });
    }

    // ---- §8.3 The spidertron's header ----

    /// <summary>
    /// The label (else the vehicle's name) in bold with its pencil, which turns it into a box: Enter or leaving writes it,
    /// empty takes it away, Esc keeps it; then the colour's eyedropper and swatch (default orange). As spidertron-user.png.
    /// </summary>
    private FrameworkElement SpiderHeader(BlueprintEntity entity)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var color = ColorHeader(entity, Color.FromRgb(255, 128, 0));
        color.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(color, Dock.Right);
        row.Children.Add(color);
        string label = Str(entity.Json["label"]) ?? "";
        var shown = new TextBlock
        {
            Text = label.Length > 0 ? label : Pretty(entity.Name), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)FindResource("TextBrush"),
        };
        var edit = new Button { Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE70F", Width = 22, Height = 22, Margin = new Thickness(6, 0, 0, 0), ToolTip = "Edit the label" };
        var title = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        title.Children.Add(shown);
        title.Children.Add(edit);
        var box = new TextBox { Text = label, VerticalContentAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed, ToolTip = $"The {Pretty(entity.Name).ToLowerInvariant()}'s label" };
        edit.Click += (_, _) =>
        {
            title.Visibility = Visibility.Collapsed;
            box.Visibility = Visibility.Visible;
            box.Focus();
            box.SelectAll();
        };
        void Commit()
        {
            string now = Str(entity.Json["label"]) ?? "";
            if (box.Text == now) return;
            Change(box.Text.Length == 0 ? "Took the label away" : $"Labelled it {box.Text}", e =>
            {
                if (box.Text.Length == 0) e.Json.Remove("label");
                else e.Json["label"] = box.Text;
            });
        }
        box.KeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Enter) { Commit(); e.Handled = true; }
            else if (e.Key == System.Windows.Input.Key.Escape) { box.Text = label; System.Windows.Input.Keyboard.Focus(this); e.Handled = true; }
        };
        box.LostKeyboardFocus += (_, _) =>
        {
            Commit();
            box.Visibility = Visibility.Collapsed;
            title.Visibility = Visibility.Visible;
        };
        var both = new Grid();
        both.Children.Add(title);
        both.Children.Add(box);
        row.Children.Add(both);
        return row;
    }

    // ---- §8.2 Guns, their ammo slots, the grid button, Auto targeting ----

    private FrameworkElement GunsRow(BlueprintEntity entity, VehicleArt car)
    {
        var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
        if (car.Spider)
        {
            var targeting = AutoTargeting(entity);
            DockPanel.SetDock(targeting, Dock.Right);
            row.Children.Add(targeting);
        }
        var guns = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
        var filters = Vehicles.Filters(entity, AmmoKey);
        for (int i = 0; i < car.Guns.Count; i++)
        {
            var gun = car.Guns[i];
            int index = i + 1; // one ammo slot per gun, counted from 1
            var cell = new StackPanel { Margin = new Thickness(0, 0, 2, 0) };
            cell.Children.Add(new Border
            {
                Style = (Style)FindResource("PickerEmptySlot"), ToolTip = Pretty(gun.Name),
                Child = QualityIcon(_prototypes?.SignalIcon("item", gun.Name), null),
            });
            ItemFilter? filter = filters.TryGetValue(index, out var f) ? f : null;
            var slot = Slot(filter is { } shown ? ItemFilterContent(shown) : Faint(QualityIcon(AmmoPlaceholder, null)), true,
                _ => OpenItemFilterPicker(AmmoGroups(gun), "item", filter, qualityOnly: false,
                    (picked, _) => Change($"Filtered the {Pretty(gun.Name).ToLowerInvariant()}'s ammo to {ItemFilters.Describe(picked, Pretty)}",
                        e => Vehicles.SetFilter(e, index, picked, AmmoKey))),
                () => { if (filter is not null) Change($"Cleared the {Pretty(gun.Name).ToLowerInvariant()}'s ammo filter", e => Vehicles.SetFilter(e, index, null, AmmoKey)); },
                filter is { } tip ? ItemFilters.Describe(tip, Pretty) : "Ammo");
            cell.Children.Add(slot);
            guns.Children.Add(cell);
        }
        if (car.Grid is { } grid)
        {
            var button = new Button
            {
                Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE80A", Width = 40, Height = 40, Margin = new Thickness(8, 40, 0, 0),
                VerticalAlignment = VerticalAlignment.Top, ToolTip = $"Equipment grid ({GridSizeOf(entity, grid).Width}×{GridSizeOf(entity, grid).Height})",
            };
            button.Click += (_, _) =>
            {
                _gridView = true;
                ShowSettings();
            };
            guns.Children.Add(button);
        }
        row.Children.Add(guns);
        return row;
    }

    private static UIElement Faint(UIElement element)
    {
        element.Opacity = 0.5;
        return element;
    }

    /// <summary>The ammo a gun fires: items whose <c>ammo_category</c> is one of the gun's.</summary>
    private IReadOnlyList<PickerGroup> AmmoGroups(VehicleGun gun) =>
        PickerGrid.From(_prototypes!.Signals.Groups, s => s.Type == "item"
            && _prototypes.Settings.Item(s.Name)?.AmmoCategory is { } category && gun.AmmoCategories.Contains(category));

    /// <summary>Auto targeting: Without gunner and With gunner, writing both keys always (§8.3).</summary>
    private FrameworkElement AutoTargeting(BlueprintEntity entity)
    {
        var panel = new StackPanel { Margin = new Thickness(8, 0, 0, 0) };
        panel.Children.Add(Heading("Auto targeting"));
        var (without, with) = Vehicles.AutoTargeting(entity);
        var a = new CheckBox { Content = "Without gunner", IsChecked = without, Margin = new Thickness(0, 2, 0, 2) };
        var b = new CheckBox { Content = "With gunner", IsChecked = with, Margin = new Thickness(0, 2, 0, 2) };
        a.Click += (_, _) => Change($"{(a.IsChecked == true ? "Ticked" : "Cleared")} auto targeting without gunner", e => Vehicles.SetAutoTargeting(e, a.IsChecked == true, with));
        b.Click += (_, _) => Change($"{(b.IsChecked == true ? "Ticked" : "Cleared")} auto targeting with gunner", e => Vehicles.SetAutoTargeting(e, without, b.IsChecked == true));
        panel.Children.Add(a);
        panel.Children.Add(b);
        return panel;
    }

    // ---- §8.2 Trunk ----

    /// <summary>The trunk's slots, ten to a row: a click sets a slot's filter, a right click clears it.</summary>
    private FrameworkElement TrunkSlots(BlueprintEntity entity, VehicleArt car)
    {
        var filters = Vehicles.Filters(entity, TrunkKey);
        var panel = new WrapPanel { Width = PickerGrid.Columns * PickerGrid.Slot, HorizontalAlignment = HorizontalAlignment.Left };
        var blue = new SolidColorBrush(Color.FromArgb(0xB0, 0x2A, 0x6E, 0xB8));
        for (int i = 0; i < car.InventorySize; i++)
        {
            int index = i + 1;
            ItemFilter? filter = filters.TryGetValue(index, out var f) ? f : null;
            var slot = Slot(filter is { } shown ? ItemFilterContent(shown) : null, true,
                _ => OpenItemFilterPicker(ItemGroups(), "item", filter, qualityOnly: false,
                    (picked, _) => Change($"Filtered trunk slot {index} to {ItemFilters.Describe(picked, Pretty)}", e => Vehicles.SetFilter(e, index, picked, TrunkKey))),
                () => { if (filter is not null) Change($"Cleared trunk slot {index}'s filter", e => Vehicles.SetFilter(e, index, null, TrunkKey)); },
                filter is { } tip ? ItemFilters.Describe(tip, Pretty) : "Set a filter");
            if (filter is not null) slot.Background = blue;
            panel.Children.Add(slot);
        }
        return panel;
    }

    // ---- §8.4 Vehicle logistics ----

    private FrameworkElement VehicleLogistics(BlueprintEntity entity, VehicleArt car)
    {
        var column = new StackPanel();
        var enabled = new CheckBox
        {
            Content = "Vehicle logistics", IsChecked = Requests.Enabled(entity.Json), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 4),
        };
        enabled.Click += (_, _) => Change($"Turned vehicle logistics {(enabled.IsChecked == true ? "on" : "off")}", e => Requests.SetEnabled(e.Json, enabled.IsChecked == true));
        column.Children.Add(enabled);
        column.Children.Add(RequestFlag(entity, "Trash unrequested", "trash_not_requested"));
        column.Children.Add(SectionsBlock(entity, robotsOnly: false, noneIsNone: true));
        column.Children.Add(Heading("Trash slots", top: 10));
        column.Children.Add(StillSlots(car.Trash, car.Trash, "\uE74D"));
        return column;
    }

    // ---- §8.5, §9 The equipment grid ----

    /// <summary>The vehicle's grid size at its quality (§9.1: each way grown by the quality's bonus).</summary>
    private (int Width, int Height) GridSizeOf(BlueprintEntity entity, EquipmentGridSize grid) =>
        grid.At(_prototypes?.Settings.Quality(entity.Quality ?? "normal"));

    /// <summary>The equipment in the cursor (an item that places equipment, from Ghost cursor selection), else null.</summary>
    private (string Equipment, EquipmentArt Art, string? Quality)? CursorEquipment =>
        _cursorItem is { } c && _prototypes?.Settings.Item(c.Item)?.PlacesEquipment is { } name && _prototypes.Equipment(name) is { } art
            ? (name, art, c.Quality is "normal" ? null : c.Quality) : null;

    /// <summary>The cells each piece covers: known pieces by their shape, unknown ones by their one cell (§9.2 5).</summary>
    private List<(GridPiece Piece, EquipmentArt? Art, List<(int X, int Y)> Cells)> PieceCells(BlueprintEntity entity) =>
        EquipmentGrid.Pieces(entity.Json).Select(p =>
        {
            var art = _prototypes?.Equipment(p.Name);
            var cells = art is null ? [(p.X, p.Y)] : art.Cells().Select(c => (p.X + c.X, p.Y + c.Y)).ToList();
            return (p, art, cells);
        }).ToList();

    /// <summary>Whether a piece fits with its top-left at (x, y): inside the grid, of a category it takes, over no other piece.</summary>
    private static bool Fits(EquipmentArt art, int x, int y, (int Width, int Height) size, EquipmentGridSize grid,
        IEnumerable<(GridPiece Piece, EquipmentArt? Art, List<(int X, int Y)> Cells)> pieces) =>
        grid.Fits(art, x, y, size, pieces.SelectMany(p => p.Cells).ToHashSet());

    /// <summary>The top-left cell of a piece held centred under the mouse (§9.2 3): floor(mouse ÷ cell − size ÷ 2 + 0.5).</summary>
    private static (int X, int Y) HeldAt(Point mouse, EquipmentArt art) =>
        ((int)Math.Floor(mouse.X / GridCell - art.Width / 2.0 + 0.5), (int)Math.Floor(mouse.Y / GridCell - art.Height / 2.0 + 0.5));

    /// <summary>Rewrites a vehicle's <c>items</c> after a grid or fuel edit (§9.3), by the game data.</summary>
    private void SettleVehicleItems(BlueprintEntity e)
    {
        if (_prototypes is not { } protos) return;
        EquipmentGrid.SettleItems(e, name => protos.Equipment(name)?.Item, protos.EquipmentItems.Contains,
            protos.Settings.MenuKey, q => protos.Settings.Quality(q)?.Level);
    }

    /// <summary>
    /// The grid window: Ghost cursor selection, then Enable logistics while moving and the grid at the vehicle's quality
    /// (§9.2). Equipment from Ghost cursor selection follows the mouse, green where it fits and red where it doesn't; a
    /// click places it. A click on a piece, left or right, with nothing in the cursor takes it out.
    /// </summary>
    private void GridColumns(BlueprintEntity entity, EquipmentGridSize grid)
    {
        BuildingTitle.Text = $"{Pretty(entity.Name)} Equipment grid";
        BuildingColumns.Children.Add(GhostCursorColumn());
        var column = new StackPanel();
        bool moving = entity.Json["enable_logistics_while_moving"] is not JsonValue v || !v.TryGetValue(out bool b) || b;
        var box = new CheckBox { Content = "Enable logistics while moving", IsChecked = moving, Margin = new Thickness(0, 2, 0, 8) };
        box.Click += (_, _) => Change($"{(box.IsChecked == true ? "Ticked" : "Cleared")} Enable logistics while moving",
            e => e.Json["enable_logistics_while_moving"] = box.IsChecked == true);
        column.Children.Add(box);

        var size = GridSizeOf(entity, grid);
        var pieces = PieceCells(entity);
        int outside = pieces.Count(p => p.Cells.Any(c => c.X < 0 || c.Y < 0 || c.X >= size.Width || c.Y >= size.Height));
        // The canvas grows to show pieces past the grid's edge (§9.2 6).
        int right = Math.Max(size.Width, pieces.SelectMany(p => p.Cells).Select(c => c.X + 1).DefaultIfEmpty(0).Max());
        int bottom = Math.Max(size.Height, pieces.SelectMany(p => p.Cells).Select(c => c.Y + 1).DefaultIfEmpty(0).Max());
        var canvas = new System.Windows.Controls.Canvas
        {
            Width = right * GridCell, Height = bottom * GridCell, HorizontalAlignment = HorizontalAlignment.Left, Background = Brushes.Transparent,
        };
        for (int y = 0; y < size.Height; y++)
            for (int x = 0; x < size.Width; x++)
            {
                var cell = new Border { Style = (Style)FindResource("PickerEmptySlot"), Width = GridCell, Height = GridCell, IsHitTestVisible = false };
                System.Windows.Controls.Canvas.SetLeft(cell, x * GridCell);
                System.Windows.Controls.Canvas.SetTop(cell, y * GridCell);
                canvas.Children.Add(cell);
            }
        var backing = new SolidColorBrush(Color.FromRgb(0x3A, 0x3A, 0x3A));
        var red = new SolidColorBrush(Color.FromArgb(0xA0, 0xB0, 0x30, 0x30));
        foreach (var (piece, art, cells) in pieces)
        {
            bool fits = cells.All(c => c.X >= 0 && c.Y >= 0 && c.X < size.Width && c.Y < size.Height);
            // The backing covers only the cells the shape covers (a manual shape's points).
            foreach (var (cx, cy) in cells)
            {
                var under = new Border { Width = GridCell, Height = GridCell, Background = fits ? backing : red, IsHitTestVisible = false };
                System.Windows.Controls.Canvas.SetLeft(under, cx * GridCell);
                System.Windows.Controls.Canvas.SetTop(under, cy * GridCell);
                canvas.Children.Add(under);
            }
            int w = art?.Width ?? 1, h = art?.Height ?? 1;
            var face = new Grid { Width = w * GridCell, Height = h * GridCell, IsHitTestVisible = false };
            if (art?.Sprite is { } sprite)
            {
                var image = new Image { Stretch = Stretch.Uniform, Margin = new Thickness(1) };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                _settingsSprites.Add((image, sprite));
                face.Children.Add(image);
            }
            else if (art is not null) face.Children.Add(QualityIcon(_prototypes?.SignalIcon("item", art.Item), null));
            else face.Children.Add(new TextBlock
            {
                Text = Pretty(piece.Name), FontSize = 8, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)FindResource("TextBrush"),
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center,
            });
            if (piece.Quality is not null)
            {
                var mark = QualityIcon(null, piece.Quality, 24);
                if (mark is FrameworkElement m) { m.HorizontalAlignment = HorizontalAlignment.Left; m.VerticalAlignment = VerticalAlignment.Bottom; }
                face.Children.Add(mark);
            }
            System.Windows.Controls.Canvas.SetLeft(face, piece.X * GridCell);
            System.Windows.Controls.Canvas.SetTop(face, piece.Y * GridCell);
            canvas.Children.Add(face);
        }

        // The held piece's outline, green where it fits, red where it doesn't (§9.2 3).
        var hover = new System.Windows.Controls.Canvas { IsHitTestVisible = false };
        canvas.Children.Add(hover);
        void ShowHover(Point mouse)
        {
            hover.Children.Clear();
            if (CursorEquipment is not { } held) return;
            var (x, y) = HeldAt(mouse, held.Art);
            var brush = new SolidColorBrush(Fits(held.Art, x, y, size, grid, pieces) ? Color.FromArgb(0x70, 0x40, 0xC0, 0x40) : Color.FromArgb(0x70, 0xD0, 0x30, 0x30));
            foreach (var (cx, cy) in held.Art.Cells())
            {
                var r = new Border { Width = GridCell, Height = GridCell, Background = brush };
                System.Windows.Controls.Canvas.SetLeft(r, (x + cx) * GridCell);
                System.Windows.Controls.Canvas.SetTop(r, (y + cy) * GridCell);
                hover.Children.Add(r);
            }
        }
        // The piece under a cell: the last in grid's order covering it, so the top one of overlapping pieces (§9.2 6).
        GridPiece? PieceAt(Point mouse)
        {
            int cx = (int)Math.Floor(mouse.X / GridCell), cy = (int)Math.Floor(mouse.Y / GridCell);
            return pieces.LastOrDefault(p => p.Cells.Contains((cx, cy))).Piece;
        }
        void TakeOut(GridPiece piece) => Change($"Took {Pretty(piece.Name)} out of the grid", e =>
        {
            EquipmentGrid.Remove(e, piece.Index);
            SettleVehicleItems(e);
        });
        canvas.MouseMove += (_, e) => ShowHover(e.GetPosition(canvas));
        canvas.MouseLeave += (_, _) => hover.Children.Clear();
        canvas.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            if (grid.Locked) return;
            var mouse = e.GetPosition(canvas);
            if (CursorEquipment is { } held)
            {
                var (x, y) = HeldAt(mouse, held.Art);
                if (!Fits(held.Art, x, y, size, grid, pieces))
                {
                    Message(held.Art.Categories.Any(grid.Categories.Contains) ? $"{Pretty(held.Equipment)} doesn't fit there."
                        : $"{Pretty(held.Equipment)} doesn't go in this grid.");
                    return;
                }
                Change($"Put {Pretty(held.Equipment)} in the grid", ed =>
                {
                    EquipmentGrid.Place(ed, held.Equipment, held.Quality, x, y);
                    SettleVehicleItems(ed);
                });
                return;
            }
            if (PieceAt(mouse) is { } piece) TakeOut(piece);
        };
        canvas.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (grid.Locked || CursorEquipment is not null) return; // with equipment in the cursor a right click does nothing (§9.2 3)
            if (PieceAt(e.GetPosition(canvas)) is { } piece) TakeOut(piece);
        };
        column.Children.Add(canvas);
        column.Children.Add(Text($"Equipment grid size: {size.Width}×{size.Height}", muted: true, top: 8));
        if (outside > 0) column.Children.Add(Text($"{outside} piece{(outside == 1 ? " doesn't" : "s don't")} fit this grid.", top: 4));
        if (grid.Locked) column.Children.Add(Text("This grid is locked.", muted: true, top: 4));
        BuildingColumns.Children.Add(new Border
        {
            Style = (Style)FindResource("GameColumn"), Width = Math.Max(ColumnWidth, right * GridCell + 24), Child = column, Margin = new Thickness(6, 0, 0, 0),
        });
    }
}
