using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// The rolling stock's windows (docs/m5-plan.md §5 B6), laid out as the game's shots show them: the locomotive (its
/// group, colour and copy-colour toggle; the Schedule tab shown still until stage E; the Fuel tab), the cargo wagon
/// (its slots with filters and the limit), the artillery wagon (auto targeting, its shells shown). The fluid wagon has
/// none, as in the game: a click says what it holds.
/// </summary>
public partial class MainWindow
{
    private bool _trainFuelTab;      // the locomotive's window: Fuel (true) or Schedule
    private int? _fuelSlot;          // the fuel slot whose count is shown for setting
    private bool _barArmed;          // the cargo wagon's red X clicked: the next slot click puts the limit there

    /// <summary>The locomotive's fuel inventory, as its exports' insert plans number it.</summary>
    private const int FuelInventory = 1;

    // ---- The status line ----

    /// <summary>The game's status line over the picture: a green or red dot and its words (shown still).</summary>
    private FrameworkElement StatusLine(string text, bool good)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 0, 6) };
        row.Children.Add(new System.Windows.Shapes.Ellipse
        {
            Width = 8, Height = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0),
            Fill = new SolidColorBrush(good ? Color.FromRgb(0x5C, 0xD0, 0x4A) : Color.FromRgb(0xE0, 0x3A, 0x2E)),
        });
        row.Children.Add(new TextBlock { Text = text, Foreground = (Brush)FindResource("TextBrush"), VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    // ---- Locomotive ----

    private void LocomotiveColumn(StackPanel column, BlueprintEntity entity, EntityInfo info, RollingStockArt train)
    {
        var schedule = ScheduleOf(entity);
        column.Children.Add(LocomotiveHeader(entity, train, schedule));
        bool fuelled = entity.Slots(FuelInventory).Count > 0;
        column.Children.Add(StatusLine(fuelled ? "Normal" : "No fuel", fuelled));
        column.Children.Add(Picture(entity, info));
        // Live in the game, shown still here (m4-design's rule for live parts): Drive remotely, Automatic/Manual.
        column.Children.Add(new Button { Content = "Drive remotely", IsEnabled = false, Margin = new Thickness(0, 2, 0, 6), ToolTip = "Live in the game" });
        var mode = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 8), Opacity = 0.6, ToolTip = "Live in the game" };
        mode.Children.Add(new TextBlock { Text = "Automatic", Foreground = (Brush)FindResource("TextBrush"), Margin = new Thickness(0, 0, 8, 0) });
        mode.Children.Add(new TextBlock { Text = "Manual", FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("TextBrush") });
        column.Children.Add(mode);

        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 6) };
        foreach (var (title, fuel) in new[] { ("Schedule", false), ("Fuel", true) })
        {
            var tab = new ToggleButton { Style = (Style)FindResource("GameTab"), Content = title, IsChecked = _trainFuelTab == fuel };
            tab.Click += (_, _) =>
            {
                _trainFuelTab = fuel;
                ShowSettings();
            };
            tabs.Children.Add(tab);
        }
        column.Children.Add(tabs);
        if (_trainFuelTab) FuelTab(column, entity, train);
        else ScheduleTab(column, entity, schedule);
    }

    /// <summary>The schedule this locomotive rides (its entry in <c>schedules</c>), or null.</summary>
    private JsonObject? ScheduleOf(BlueprintEntity locomotive) =>
        _history?.Blueprint.Json["schedules"] is JsonArray schedules
            ? schedules.OfType<JsonObject>().FirstOrDefault(s => Trains.Numbers(s).Contains(locomotive.EntityNumber))?["schedule"] as JsonObject
            : null;

    /// <summary>
    /// The header: the train's group with its pencil (still: groups are stage E), then the eyedropper and swatch of
    /// M4's colour flyout and the copy-colour-from-train-stop toggle.
    /// </summary>
    private FrameworkElement LocomotiveHeader(BlueprintEntity entity, RollingStockArt train, JsonObject? schedule)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var tint = train.Color;
        var colors = (StackPanel)ColorHeader(entity, Color.FromRgb((byte)Math.Round(tint.R * 255), (byte)Math.Round(tint.G * 255), (byte)Math.Round(tint.B * 255)));
        colors.Margin = new Thickness(8, 0, 0, 0);
        bool copies = Vehicles.CopiesStopColor(entity, train.CopyColorDefault);
        var copy = new ToggleButton
        {
            Style = (Style)FindResource("PaletteTitleToggle"), Width = 30, Height = 30, Margin = new Thickness(4, 0, 0, 0), IsChecked = copies,
            Content = QualityIcon(_prototypes?.SignalIcon("item", "train-stop"), null, 22),
            ToolTip = "Copy colour from train stop",
        };
        copy.Click += (_, _) => Change(copy.IsChecked == true ? "Set it to copy the train stop's colour" : "Set it to keep its own colour",
            e => Vehicles.SetCopiesStopColor(e, copy.IsChecked == true, train.CopyColorDefault));
        colors.Children.Add(copy);
        DockPanel.SetDock(colors, Dock.Right);
        row.Children.Add(colors);
        string? group = schedule?["group"] is JsonValue g && g.TryGetValue(out string? gs) ? gs : null;
        var name = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Train groups come with the schedule editor (stage E)" };
        name.Children.Add(new TextBlock { Text = group ?? "[No group assigned]", FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("TextBrush") });
        name.Children.Add(new TextBlock { Text = "\uE70F", FontFamily = new FontFamily("Segoe MDL2 Assets"), Margin = new Thickness(6, 0, 0, 0), Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(name);
        return row;
    }

    /// <summary>
    /// The Schedule tab, shown still until stage E: "Train is in a group" when it is; each station in order (red where the
    /// blueprint has no stop of that name), its wait conditions in words with the and/or between them; then Interrupts.
    /// </summary>
    private void ScheduleTab(StackPanel column, BlueprintEntity entity, JsonObject? schedule)
    {
        if (schedule is null)
        {
            column.Children.Add(Text("No schedule.", muted: true));
            return;
        }
        if (schedule["group"] is not null) column.Children.Add(Heading("Train is in a group \u24D8", 2));
        var stops = _history?.Blueprint.Entities.Select(e => Str(e.Json["station"])).OfType<string>().ToHashSet() ?? [];
        var red = new SolidColorBrush(Color.FromRgb(0xE8, 0x6A, 0x5A));
        if (schedule["records"] is JsonArray records)
            foreach (var record in records.OfType<JsonObject>())
            {
                string station = Str(record["station"]) ?? "(a temporary stop)";
                column.Children.Add(new TextBlock
                {
                    Text = station, Margin = new Thickness(0, 8, 0, 2), FontWeight = FontWeights.Bold,
                    Foreground = stops.Contains(station) ? (Brush)FindResource("TextBrush") : red,
                });
                if (record["wait_conditions"] is JsonArray conditions)
                {
                    bool first = true;
                    foreach (var c in conditions.OfType<JsonObject>())
                    {
                        string joint = first ? "" : (Str(c["compare_type"]) == "or" ? "OR  " : "AND  ");
                        column.Children.Add(Text(joint + WaitWords(c), top: 1));
                        first = false;
                    }
                }
            }
        if (schedule["interrupts"] is JsonArray interrupts && interrupts.Count > 0)
        {
            column.Children.Add(Heading("Interrupts \u24D8", 10));
            foreach (var i in interrupts.OfType<JsonObject>())
                column.Children.Add(Text("\u25B6  " + (Str(i["name"]) ?? ""), top: 2));
        }
        column.Children.Add(Text("The schedule is edited in stage E; it is kept as it is.", muted: true, top: 10));
    }

    /// <summary>A wait condition in the game's words (as window-1-locomotive.png words them).</summary>
    private static string WaitWords(JsonObject c)
    {
        string type = Str(c["type"]) ?? "";
        double Seconds() => (Int(c["ticks"]) ?? 0) / 60.0;
        string Condition()
        {
            if (c["condition"] is not JsonObject k) return "";
            string first = k["first_signal"]?["name"] is JsonValue f && f.TryGetValue(out string? fs) ? Pretty(fs) : "?";
            string comparator = Str(k["comparator"]) ?? "<";
            string second = k["second_signal"]?["name"] is JsonValue s && s.TryGetValue(out string? ss) ? Pretty(ss) : (Int(k["constant"]) ?? 0).ToString();
            return $"{first} {comparator} {second}";
        }
        return type switch
        {
            "time" => $"{Seconds():0.#} s passed",
            "inactivity" => $"{Seconds():0.#} s of inactivity",
            "full" => "Full cargo inventory",
            "empty" => "Empty cargo inventory",
            "circuit" => "Circuit: " + Condition(),
            "item_count" => "Item count: " + Condition(),
            "fluid_count" => "Fluid count: " + Condition(),
            "fuel_item_count_any" => "Fuel (any): " + Condition(),
            "fuel_item_count_all" => "Fuel (all): " + Condition(),
            _ => Pretty(type.Replace('_', '-')) + (c["condition"] is not null ? ": " + Condition() : ""),
        };
    }

    /// <summary>
    /// The Fuel tab: the locomotive's fuel slots as an insert plan (B6), each slot a fuel it burns and a count. A click
    /// on an empty slot picks a fuel (a full stack); on a filled one, shows its count to set; the right button clears it.
    /// </summary>
    private void FuelTab(StackPanel column, BlueprintEntity entity, RollingStockArt train)
    {
        var fuels = FuelsFor(train);
        var slots = entity.Slots(FuelInventory);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        for (int i = 0; i < train.FuelSlots; i++)
        {
            int at = i;
            var held = slots.TryGetValue(at, out var h) ? h : ((string Name, string? Quality)?)null;
            UIElement? content = null;
            if (held is { } fuel)
            {
                var grid = new Grid { Width = PickerGrid.SlotIcon, Height = PickerGrid.SlotIcon };
                grid.Children.Add(QualityIcon(_prototypes?.SignalIcon("item", fuel.Name), fuel.Quality));
                var number = SlotNumber(ConstantText(entity.SlotCount(FuelInventory, at)));
                number.VerticalAlignment = VerticalAlignment.Bottom;
                number.Margin = new Thickness(0, 0, -3, -4);
                grid.Children.Add(number);
                content = grid;
            }
            var slot = Slot(content, true,
                _ =>
                {
                    if (held is not null)
                    {
                        _fuelSlot = _fuelSlot == at ? null : at;
                        ShowSettings();
                        return;
                    }
                    OpenPicker("Select fuel", PickerGrid.From(_prototypes!.Signals.Groups, s => s.Type == "item" && fuels.Contains(s.Name)), null, null,
                        (entry, quality) =>
                        {
                            int stack = _prototypes.Settings.Item(entry.Name)?.StackSize ?? 1;
                            _fuelSlot = at;
                            Change($"Put {Pretty(entry.Name)} in the locomotive", e => e.SetSlot(FuelInventory, at, entry.Name, quality, stack));
                        }, selectFirst: true);
                },
                () =>
                {
                    if (held is null) return;
                    if (_fuelSlot == at) _fuelSlot = null;
                    Change("Took the fuel out", e => e.SetSlot(FuelInventory, at, null));
                },
                held is { } f ? Pretty(f.Name) : "Fuel");
            if (_fuelSlot == at && held is not null) slot.BorderBrush = (Brush)FindResource("AccentBrush");
            row.Children.Add(slot);
        }
        column.Children.Add(row);
        if (_fuelSlot is { } chosen && slots.TryGetValue(chosen, out var chosenFuel))
        {
            int stack = _prototypes?.Settings.Item(chosenFuel.Name)?.StackSize ?? 1;
            column.Children.Add(LabelledRow("Count", SliderBox(1, stack, 1, stack, entity.SlotCount(FuelInventory, chosen), true,
                v => Change($"Set the fuel to {v}", e => e.SetSlot(FuelInventory, chosen, chosenFuel.Name, chosenFuel.Quality, v))), true));
        }
    }

    /// <summary>The items a locomotive burns: those whose fuel categories meet its own.</summary>
    private HashSet<string> FuelsFor(RollingStockArt train)
    {
        var fuels = new HashSet<string>(StringComparer.Ordinal);
        if (_prototypes is null) return fuels;
        foreach (var group in _prototypes.Signals.Groups)
            foreach (var row in group.Rows)
                foreach (var s in row)
                    if (s.Type == "item" && _prototypes.Settings.Item(s.Name) is { } item && item.Fuel.Any(train.FuelCategories.Contains))
                        fuels.Add(s.Name);
        return fuels;
    }

    // ---- Cargo wagon ----

    /// <summary>A cargo wagon's slots at its quality: <c>inventory_size</c>, times the quality's multiplier where quality counts (B6).</summary>
    private int CargoSlots(BlueprintEntity entity, RollingStockArt train)
    {
        double multiplier = train.QualityAffectsInventory ? _prototypes?.Settings.Quality(entity.Quality)?.CargoWagonInventory ?? 1 : 1;
        return (int)Math.Round(train.InventorySize * multiplier);
    }

    /// <summary>
    /// The cargo wagon's slots (cargo-wagon.png): a filtered slot shows its item on blue; past the limit, slots are
    /// orange; the red X after the slots. A click on a slot picks its filter, the right button clears it. A click on the
    /// X arms the limit: the next click on a slot puts it there, a second click on the X takes it away.
    /// </summary>
    private void CargoWagonColumn(StackPanel column, BlueprintEntity entity, EntityInfo info, RollingStockArt train)
    {
        column.Children.Add(StatusLine("Normal", true));
        column.Children.Add(Picture(entity, info));
        int size = CargoSlots(entity, train);
        var filters = Vehicles.Filters(entity);
        int? bar = Vehicles.Bar(entity);
        var panel = new WrapPanel { Width = PickerGrid.Columns * PickerGrid.Slot, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0) };
        var orange = new SolidColorBrush(Color.FromRgb(0xD8, 0x50, 0x10));
        var blue = new SolidColorBrush(Color.FromArgb(0xB0, 0x2A, 0x6E, 0xB8));
        for (int i = 0; i < size; i++)
        {
            int index = i + 1; // filters count slots from 1
            var filter = filters.TryGetValue(index, out var fv) ? fv : ((string Name, string Quality)?)null;
            var slot = Slot(filter is { } f ? QualityIcon(_prototypes?.SignalIcon("item", f.Name), f.Quality) : null, true,
                _ =>
                {
                    if (_barArmed)
                    {
                        _barArmed = false;
                        Change($"Limited the wagon to {index - 1} slots", e => Vehicles.SetBar(e, index - 1));
                        return;
                    }
                    OpenItemPicker("Set the filter", filter?.Name, filter?.Quality ?? "normal",
                        (name, quality) => Change($"Filtered slot {index} to {Pretty(name)}", e => Vehicles.SetFilter(e, index, name, quality)));
                },
                () => { if (filter is not null) Change($"Cleared slot {index}'s filter", e => Vehicles.SetFilter(e, index, null)); },
                filter is { } tip ? Pretty(tip.Name) : _barArmed ? "Put the limit here" : "Set a filter");
            if (bar is { } limit && i >= limit) slot.Background = orange;
            else if (filter is not null) slot.Background = blue;
            panel.Children.Add(slot);
        }
        var x = new ToggleButton
        {
            Style = (Style)FindResource("PaletteTitleToggle"), Content = "\uE711", Width = 40, Height = 40, Foreground = Brushes.White, IsChecked = _barArmed,
            Background = new SolidColorBrush(Color.FromRgb(0xB0, 0x30, 0x30)),
            ToolTip = _barArmed ? (bar is null ? "Click a slot to put the limit there" : "Click a slot to move the limit, or here to take it away")
                : bar is null ? "No limit: click, then click a slot" : $"Limited to {bar} slots: click, then click a slot",
        };
        x.Click += (_, _) =>
        {
            if (_barArmed && bar is not null)
            {
                _barArmed = false;
                Change("Took the wagon's limit away", e => Vehicles.SetBar(e, null));
                return;
            }
            _barArmed = !_barArmed;
            ShowSettings();
        };
        panel.Children.Add(x);
        column.Children.Add(panel);
    }

    // ---- Artillery wagon ----

    /// <summary>The artillery wagon (window-4): its status, Auto targeting, and its ammo slot, shells shown as a blueprint has them (not settable, B6).</summary>
    private void ArtilleryWagonColumn(StackPanel column, BlueprintEntity entity, EntityInfo info, RollingStockArt train)
    {
        var shells = entity.Json["items"] is JsonArray items
            ? items.OfType<JsonObject>().Select(i => Str(i["id"]?["name"])).OfType<string>().ToList()
            : [];
        column.Children.Add(StatusLine(shells.Count > 0 ? "Normal" : "No ammo", shells.Count > 0));
        column.Children.Add(Picture(entity, info));
        ArtillerySections(column, entity);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0), ToolTip = "Shells are kept as the blueprint has them" };
        if (shells.Count == 0) row.Children.Add(StillRow(Math.Max(1, train.InventorySize)));
        else
            foreach (var shell in shells)
                row.Children.Add(Slot(QualityIcon(_prototypes?.SignalIcon("item", shell), null), false, null));
        column.Children.Add(row);
    }

    // ---- Fluid wagon ----

    /// <summary>A fluid wagon's capacity at its quality: <c>capacity</c>, times the quality's multiplier where quality counts (B6).</summary>
    private double FluidWagonCapacity(BlueprintEntity entity, RollingStockArt train)
    {
        double multiplier = train.QualityAffectsCapacity ? _prototypes?.Settings.Quality(entity.Quality)?.FluidWagonCapacity ?? 1 : 1;
        return train.FluidCapacity * multiplier;
    }
}
