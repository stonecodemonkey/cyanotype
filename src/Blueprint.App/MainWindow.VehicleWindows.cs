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
            FuelSlotsRow(column, entity, car.FuelSlots, car.FuelCategories, "the " + Pretty(entity.Name).ToLowerInvariant());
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
                VerticalAlignment = VerticalAlignment.Top, ToolTip = $"Equipment grid ({grid.Width}×{grid.Height})",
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

    // ---- §8.5 The equipment grid ----

    /// <summary>The grid window: Ghost cursor selection, then Enable logistics while moving, the grid read-only, its size.</summary>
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

        var canvas = new System.Windows.Controls.Canvas { Width = grid.Width * GridCell, Height = grid.Height * GridCell, HorizontalAlignment = HorizontalAlignment.Left };
        for (int y = 0; y < grid.Height; y++)
            for (int x = 0; x < grid.Width; x++)
            {
                var cell = new Border { Style = (Style)FindResource("PickerEmptySlot"), Width = GridCell, Height = GridCell };
                System.Windows.Controls.Canvas.SetLeft(cell, x * GridCell);
                System.Windows.Controls.Canvas.SetTop(cell, y * GridCell);
                canvas.Children.Add(cell);
            }
        if (entity.Json["grid"] is JsonArray pieces)
            foreach (var piece in pieces.OfType<JsonObject>())
            {
                if (Str(piece["equipment"]?["name"]) is not { } name) continue;
                string? quality = Str(piece["equipment"]?["quality"]);
                int px = Int(piece["position"]?["x"]) ?? 0, py = Int(piece["position"]?["y"]) ?? 0;
                var art = _prototypes?.Equipment(name);
                int w = art?.Width ?? 1, h = art?.Height ?? 1;
                var face = new Grid();
                if (art?.Sprite is { } sprite)
                {
                    var image = new Image { Stretch = Stretch.Uniform };
                    RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                    _settingsSprites.Add((image, sprite));
                    face.Children.Add(image);
                }
                else face.Children.Add(QualityIcon(_prototypes?.SignalIcon("item", name), null));
                if (quality is not null and not "normal")
                {
                    var mark = QualityIcon(null, quality, 24);
                    if (mark is FrameworkElement m) { m.HorizontalAlignment = HorizontalAlignment.Left; m.VerticalAlignment = VerticalAlignment.Bottom; }
                    face.Children.Add(mark);
                }
                var shape = new Border
                {
                    // The equipment fills its cells, its own picture on the grid (spidertron-grid-user.png).
                    Width = w * GridCell, Height = h * GridCell, Child = face, Padding = new Thickness(1),
                    Background = new SolidColorBrush(Color.FromRgb(0x3A, 0x3A, 0x3A)),
                    ToolTip = Pretty(name) + (quality is not null and not "normal" ? $" ({quality})" : ""),
                };
                System.Windows.Controls.Canvas.SetLeft(shape, px * GridCell);
                System.Windows.Controls.Canvas.SetTop(shape, py * GridCell);
                canvas.Children.Add(shape);
            }
        column.Children.Add(canvas);
        column.Children.Add(Text($"Equipment grid size: {grid.Width}×{grid.Height}", muted: true, top: 8));
        column.Children.Add(Text("Placing equipment comes later; the grid is kept as the blueprint has it.", muted: true, top: 4));
        BuildingColumns.Children.Add(new Border
        {
            Style = (Style)FindResource("GameColumn"), Width = Math.Max(ColumnWidth, grid.Width * GridCell + 24), Child = column, Margin = new Thickness(6, 0, 0, 0),
        });
    }
}
