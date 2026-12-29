using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// The windows of m4-design §9 step 4a: furnaces, splitters, the train stop, rail signals, the roboport's
/// circuit panel, power (power switch, accumulator, boiler, reactor, heat pipe), fluids (pipes, tanks, pumps),
/// mining drills, the artillery turret, the land mine and a wall beside a gate. Main windows first, then panels.
/// </summary>
public partial class MainWindow
{
    // ---- §5.2 Furnaces ----

    /// <summary>The source slot, the progress bar and the result slots, the fuel slots under them (burner furnaces); then modules.</summary>
    private void FurnaceSections(StackPanel column, BlueprintEntity entity, EntityInfo info)
    {
        var slots = info.Slots;
        column.Children.Add(Rule());
        var row = new DockPanel();
        var results = StillRow(slots?.Result ?? 1);
        DockPanel.SetDock(results, Dock.Right);
        row.Children.Add(results);
        var source = StillRow(slots?.Source ?? 1);
        DockPanel.SetDock(source, Dock.Left);
        row.Children.Add(source);
        row.Children.Add(CraftingProgress());
        column.Children.Add(row);
        FuelRows(column, info);
        if (ModuleSlots(info) > 0)
        {
            column.Children.Add(Rule());
            column.Children.Add(ModuleRow(entity, info));
        }
    }

    /// <summary>A burner's fuel slots, and its burnt-result slots beside them where it has any (still: a blueprint holds no fuel).</summary>
    private void FuelRows(StackPanel column, EntityInfo info)
    {
        if (info.Slots is not { Fuel: > 0 } slots) return;
        column.Children.Add(Rule());
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(StillRow(slots.Fuel, "\uE945"));
        if (slots.Burnt > 0)
        {
            var burnt = StillRow(slots.Burnt);
            burnt.Margin = new Thickness(PickerGrid.Slot, 0, 0, 0);
            row.Children.Add(burnt);
        }
        column.Children.Add(row);
    }

    /// <summary>A row of still, empty slots, with a faint glyph.</summary>
    private StackPanel StillRow(int count, string? glyph = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        for (int i = 0; i < count; i++)
            row.Children.Add(new Border
            {
                Style = (Style)FindResource("PickerEmptySlot"),
                Child = glyph is null ? null : new TextBlock
                {
                    Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 14, Opacity = 0.35,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("TextBrush"),
                },
            });
        return row;
    }

    /// <summary>The crafting progress bar, at 0 %: a blueprint crafts nothing.</summary>
    private Border CraftingProgress() => new()
    {
        Height = 20, Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
        Background = (Brush)FindResource("HoverBrush"), BorderBrush = (Brush)FindResource("NormalBorderBrush"), BorderThickness = new Thickness(1),
        Child = new TextBlock { Text = "0%", HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center },
    };

    // ---- §5.4 Splitters ----

    /// <summary>Input priority and Output priority, each a checkbox and a Left ◯ Right switch; the filter slot beside Output priority.</summary>
    private void SplitterSections(StackPanel column, BlueprintEntity entity)
    {
        column.Children.Add(Rule());
        column.Children.Add(PriorityRow(entity, "Input priority", "input_priority", null));
        column.Children.Add(Rule());
        var filter = entity.Json["filter"];
        var held = ItemFilters.Read(filter);
        var slot = Slot(held is { } shown ? ItemFilterContent(shown) : null, true,
            _ => OpenItemFilterPicker(ItemGroups(), "item", held, qualityOnly: true, (picked, _) =>
                Change($"Set {Pretty(entity.Name)}'s filter to {ItemFilters.Describe(picked, Pretty)}", e =>
                {
                    // Written as the game writes it, keeping the filter's other keys (docs/quality-filters.md §4).
                    var json = e.Json["filter"] as JsonObject ?? new JsonObject();
                    ItemFilters.Set(json, picked, ItemFilters.Single);
                    if (e.Json["filter"] is null) e.Json["filter"] = json;
                })),
            () => { if (filter is not null) Change($"Cleared {Pretty(entity.Name)}'s filter", e => e.Json.Remove("filter")); },
            held is { } tip ? ItemFilters.Describe(tip, Pretty) : "Filter");
        column.Children.Add(PriorityRow(entity, "Output priority", "output_priority", slot));
    }

    /// <summary>A priority (<c>input_priority</c> or <c>output_priority</c>: "left", "right", or absent for none).</summary>
    private FrameworkElement PriorityRow(BlueprintEntity entity, string label, string key, UIElement? right)
    {
        string? side = Str(entity.Json[key]);
        var row = new DockPanel();
        if (right is not null)
        {
            DockPanel.SetDock(right, Dock.Right);
            row.Children.Add(right);
        }
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var box = new CheckBox { Content = label, IsChecked = side is not null };
        box.Click += (_, _) => Change($"{(box.IsChecked == true ? "Set" : "Cleared")} {Pretty(entity.Name)}'s {label.ToLowerInvariant()}", e =>
        {
            if (box.IsChecked == true) e.Json[key] = "left";
            else e.Json.Remove(key);
        });
        left.Children.Add(box);
        left.Children.Add(Switch("Left", "Right", side == "right", side is not null, toRight =>
            Change($"Set {Pretty(entity.Name)}'s {label.ToLowerInvariant()} to the {(toRight ? "right" : "left")}", e => e.Json[key] = toRight ? "right" : "left")));
        row.Children.Add(left);
        return row;
    }

    // ---- §5.7 Train stop ----

    /// <summary>The header row (§2): the station's name with its pencil on the left, the colour on the right.</summary>
    private FrameworkElement TrainStopHeader(BlueprintEntity entity)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var color = ColorHeader(entity);
        color.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(color, Dock.Right);
        row.Children.Add(color);
        string name = Str(entity.Json["station"]) ?? "";
        var box = new TextBox { Text = name, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "The station's name" };
        void Commit()
        {
            if (box.Text != (Str(entity.Json["station"]) ?? "")) Change($"Named the train stop {box.Text}", e => e.Json["station"] = box.Text);
        }
        box.KeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Enter) { Commit(); e.Handled = true; }
            else if (e.Key == System.Windows.Input.Key.Escape) { box.Text = name; System.Windows.Input.Keyboard.Focus(this); e.Handled = true; }
        };
        box.LostKeyboardFocus += (_, _) => Commit();
        // The pencil opens the list of names (docs/world-export.md §2). It takes no focus, so a click on it doesn't end
        // the typing by itself; what was typed is kept first, which rebuilds the window, so the list opens after that,
        // at the pencil there is then.
        var pencil = new Button { Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE70F", ToolTip = "Choose a station name", Margin = new Thickness(6, 0, 0, 0) };
        System.Windows.Automation.AutomationProperties.SetName(pencil, "Choose a station name");
        pencil.Click += (_, _) =>
        {
            Commit();
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () =>
            {
                if (_stopPencil is { IsLoaded: true } at)
                    OpenStopPicker(at, "Station name", "Name the stop as typed", picked =>
                    {
                        if (SettingsEntity is { } stop && picked != Str(stop.Json["station"])) Change($"Named the train stop {picked}", e => e.Json["station"] = picked);
                    });
            });
        };
        _stopPencil = pencil;
        DockPanel.SetDock(pencil, Dock.Right);
        row.Children.Add(pencil);
        row.Children.Add(box);
        return row;
    }

    /// <summary>The open train stop window's pencil.</summary>
    private Button? _stopPencil;

    /// <summary>Enable train limit (<c>manual_trains_limit</c>, absent for none) and Priority (<c>priority</c>, 50 when absent).</summary>
    private void TrainStopSections(StackPanel column, BlueprintEntity entity)
    {
        column.Children.Add(Rule());
        int? limit = Int(entity.Json["manual_trains_limit"]);
        var limitRow = new DockPanel();
        var limitBox = new CheckBox { Content = "Enable train limit", IsChecked = limit is not null, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        limitBox.Click += (_, _) => Change(limitBox.IsChecked == true ? "Set a train limit" : "Took the train limit away", e =>
        {
            if (limitBox.IsChecked == true) e.Json["manual_trains_limit"] = 1;
            else e.Json.Remove("manual_trains_limit");
        });
        DockPanel.SetDock(limitBox, Dock.Left);
        limitRow.Children.Add(limitBox);
        limitRow.Children.Add(SliderBox(0, 10, 0, int.MaxValue, limit ?? 1, limit is not null, v => Change($"Set the train limit to {v}", e => e.Json["manual_trains_limit"] = v)));
        column.Children.Add(limitRow);
        column.Children.Add(Rule());
        int priority = Int(entity.Json["priority"]) ?? 50;
        var priorityRow = new DockPanel();
        var label = new TextBlock { Text = "Priority", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        DockPanel.SetDock(label, Dock.Left);
        priorityRow.Children.Add(label);
        priorityRow.Children.Add(SliderBox(0, 255, 0, 255, priority, true, v => Change($"Set the priority to {v}", e =>
        {
            if (v == 50) e.Json.Remove("priority");
            else e.Json["priority"] = v;
        })));
        column.Children.Add(priorityRow);
    }

    // ---- §5.9 Power, fluids, defence ----

    /// <summary>The power switch's State (<c>switch_state</c>, which the game always writes, off by default).</summary>
    private void PowerSwitchSections(StackPanel column, BlueprintEntity entity)
    {
        column.Children.Add(Rule());
        column.Children.Add(Heading("State"));
        bool on = entity.Json["switch_state"] is JsonValue v && v.TryGetValue(out bool b) && b;
        column.Children.Add(Switch("Off", "On", on, true, toOn => Change(toOn ? "Switched the power switch on" : "Switched the power switch off", e => e.Json["switch_state"] = toOn)));
    }

    /// <summary>The pump's fluid filter (<c>fluid_filter</c>, a fluid's name): the fluid picker; a right click clears it.</summary>
    private void PumpSections(StackPanel column, BlueprintEntity entity)
    {
        column.Children.Add(Rule());
        string? fluid = Str(entity.Json["fluid_filter"]);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock { Text = "Filter", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) });
        row.Children.Add(Slot(fluid is null ? null : QualityIcon(_prototypes?.SignalIcon("fluid", fluid), null), true,
            _ => OpenPicker("Select filter", PickerGrid.From(_prototypes!.Signals.Groups, s => s.Type == "fluid"), fluid is null ? null : ("fluid", fluid, "normal"), null,
                (entry, _) => Change($"Set {Pretty(entity.Name)}'s filter to {Pretty(entry.Name)}", e => e.Json["fluid_filter"] = entry.Name), selectFirst: true),
            () => { if (fluid is not null) Change($"Cleared {Pretty(entity.Name)}'s filter", e => e.Json.Remove("fluid_filter")); },
            fluid is null ? "Filter" : Pretty(fluid)));
        column.Children.Add(row);
    }

    /// <summary>The artillery turret's Auto targeting (<c>artillery_auto_targeting</c>, on by default; the game writes it either way).</summary>
    private void ArtillerySections(StackPanel column, BlueprintEntity entity)
    {
        column.Children.Add(Rule());
        bool auto = entity.Json["artillery_auto_targeting"] is not JsonValue v || !v.TryGetValue(out bool b) || b;
        var box = new CheckBox { Content = "Auto targeting", IsChecked = auto };
        box.Click += (_, _) => Change(box.IsChecked == true ? "Turned auto targeting on" : "Turned auto targeting off", e => e.Json["artillery_auto_targeting"] = box.IsChecked == true);
        column.Children.Add(box);
    }

    // ---- Circuit panels ----

    /// <summary>The step 4a types' circuit panels; false for a kind that isn't one of them.</summary>
    private bool OtherCircuit(WindowKind kind, StackPanel panel, BlueprintEntity entity, EntityInfo info, (bool Red, bool Green) wires, bool on)
    {
        switch (kind)
        {
            case WindowKind.Furnace:
                Part(panel, "Input", "input_networks", entity, wires, on, EnableIf(entity, "circuit_enabled", on));
                Part(panel, "Output", "output_networks", entity, wires, on,
                    Flag(entity, info, "Read contents", "read_contents", on, governed: open => Flag(entity, info, "Include in crafting", "include_in_crafting", open, fallback: true, bold: false)),
                    info.Slots is { Fuel: > 0 } ? Flag(entity, info, "Read fuel", "read_fuel", on) : null,
                    Flag(entity, info, "Read ingredients", "read_ingredients", on),
                    Flag(entity, info, "Read recipe finished", "read_recipe_finished", on, governed: open => SignalRow(entity, "Control signal", "recipe_finished_signal", null, open)),
                    Flag(entity, info, "Read working", "read_working", on, governed: open => SignalRow(entity, "Control signal", "working_signal", null, open)));
                return true;
            case WindowKind.Splitter:
                // The conditions' panel defaults (I < 0 and I > 0; O likewise) are shown, not written (checklist).
                Part(panel, "Input", "input_networks", entity, wires, on,
                    Flag(entity, info, "Set input side", "set_input_side", on,
                        governed: open => SideConditions(entity, "input", "signal-I", open)),
                    Flag(entity, info, "Set output side", "set_output_side", on,
                        governed: open => SideConditions(entity, "output", "signal-O", open)),
                    Flag(entity, info, "Set filter", "set_filter", on));
                return true;
            case WindowKind.TrainStop:
                Part(panel, "Input", "input_networks", entity, wires, on,
                    EnableIf(entity, "circuit_enabled", on),
                    Flag(entity, info, "Send to train", "send_to_train", on, fallback: true),
                    Flag(entity, info, "Set train limit", "set_trains_limit", on, governed: open => SignalRow(entity, "Control signal", "trains_limit_signal", "signal-L", open)),
                    Flag(entity, info, "Set priority", "set_priority", on, governed: open => SignalRow(entity, "Control signal", "priority_signal", "signal-P", open)));
                Part(panel, "Output", "output_networks", entity, wires, on,
                    Flag(entity, info, "Read train contents", "read_from_train", on),
                    Flag(entity, info, "Read stopped train", "read_stopped_train", on, governed: open => SignalRow(entity, "Output signal", "train_stopped_signal", "signal-T", open)),
                    Flag(entity, info, "Read train count", "read_trains_count", on, governed: open => SignalRow(entity, "Output signal", "trains_count_signal", "signal-C", open)));
                return true;
            case WindowKind.RailSignal:
                Part(panel, "Input", "input_networks", entity, wires, on,
                    Flag(entity, info, "Close signal", "circuit_close_signal", on, governed: open => ConditionRow(ControlBehavior.GetCondition(entity), ConditionWildcards, open,
                        c => ChangeBehavior("Set the close condition", e => ControlBehavior.SetCondition(e, c)))));
                Part(panel, "Output", "output_networks", entity, wires, on,
                    Flag(entity, info, "Read signal", "circuit_read_signal", on, governed: open => RailSignalOutputs(entity, info, open)));
                return true;
            case WindowKind.Roboport:
                Part(panel, "Output", "output_networks", entity, wires, on,
                    Mode(entity, info, "read_items_mode", ["None", "Read logistic network contents", "Read logistic network requests"], on, fallback: 1),
                    Flag(entity, info, "Read robot statistics", "read_robot_stats", on, governed: open => RobotStatistics(entity, open)));
                return true;
            case WindowKind.PowerSwitch:
            case WindowKind.OffshorePump:
            case WindowKind.LandMine:
                Part(panel, "Input", "input_networks", entity, wires, on, EnableIf(entity, "circuit_enabled", on));
                return true;
            case WindowKind.Accumulator:
                Part(panel, "Output", "output_networks", entity, wires, on,
                    Flag(entity, info, "Read charge", "read_charge", on, fallback: true, governed: open => SignalRow(entity, "Output signal", "output_signal", "signal-A", open)));
                return true;
            case WindowKind.Boiler:
                Part(panel, "Input", "input_networks", entity, wires, on, EnableIf(entity, "circuit_enabled", on));
                if (info.Slots is { Fuel: > 0 }) Part(panel, "Output", "output_networks", entity, wires, on, Flag(entity, info, "Read fuel", "read_fuel", on));
                return true;
            case WindowKind.Reactor:
            case WindowKind.HeatPipe:
                Part(panel, "Output", "output_networks", entity, wires, on,
                    kind == WindowKind.Reactor ? Flag(entity, info, "Read fuel", "read_fuel", on) : null,
                    Temperature(entity, info, on));
                return true;
            case WindowKind.Pipe:
                Part(panel, "Output", "output_networks", entity, wires, on,
                    Mode(entity, info, "circuit_mode_of_operation", ["None", "Read contents", "Read pipeline contents"], on, fallback: 1),
                    Temperature(entity, info, on));
                return true;
            case WindowKind.Pump:
                Part(panel, "Input", "input_networks", entity, wires, on,
                    EnableIf(entity, "circuit_enabled", on),
                    Flag(entity, info, "Set filter", "set_filter", on));
                return true;
            case WindowKind.Drill:
                Part(panel, "Input", "input_networks", entity, wires, on, EnableIf(entity, "circuit_enabled", on));
                Part(panel, "Output", "output_networks", entity, wires, on,
                    Flag(entity, info, "Read resources", "circuit_read_resources", on, fallback: true,
                        governed: open => Mode(entity, info, "circuit_resource_read_mode", ["This miner", "Entire patch"], open)));
                return true;
            case WindowKind.ArtilleryTurret:
                Part(panel, "Input", "input_networks", entity, wires, on, EnableIf(entity, "circuit_enabled", on));
                Part(panel, "Output", "output_networks", entity, wires, on, Flag(entity, info, "Read ammunition", "read_ammo", on, fallback: true));
                return true;
            case WindowKind.Wall:
                Part(panel, "Input", "input_networks", entity, wires, on,
                    Flag(entity, info, "Open gate", "circuit_open_gate", on, governed: open => ConditionRow(ControlBehavior.GetCondition(entity), ConditionWildcards, open,
                        c => ChangeBehavior("Set the gate's condition", e => ControlBehavior.SetCondition(e, c)))));
                Part(panel, "Output", "output_networks", entity, wires, on,
                    Flag(entity, info, "Read sensor", "circuit_read_sensor", on, governed: open => SignalRow(entity, "Output signal", "output_signal", "signal-G", open)));
                return true;
            default:
                return false;
        }
    }

    /// <summary>A splitter side's Left and Right conditions, showing the panel's defaults where none is written.</summary>
    private UIElement SideConditions(BlueprintEntity entity, string side, string signal, bool open)
    {
        var panel = new StackPanel();
        foreach (var (label, comparator) in new[] { ("Left", "<"), ("Right", ">") })
        {
            string key = $"{side}_{label.ToLowerInvariant()}_condition";
            var condition = ControlBehavior.Has(entity, key) ? ControlBehavior.GetCondition(entity, key) : new Blueprint.Format.Condition(new SignalId("virtual", signal), comparator);
            panel.Children.Add(LabelledRow(label, ConditionRow(condition, ConditionWildcards, open,
                c => ChangeBehavior($"Set the {side} side's {label.ToLowerInvariant()} condition", e => ControlBehavior.SetCondition(e, c, key))), open));
        }
        return panel;
    }

    /// <summary>A rail signal's output signals: red, yellow and green, and blue on a chain signal.</summary>
    private UIElement RailSignalOutputs(BlueprintEntity entity, EntityInfo info, bool open)
    {
        var panel = new StackPanel();
        panel.Children.Add(SignalRow(entity, "Red", "red_output_signal", "signal-red", open));
        panel.Children.Add(SignalRow(entity, "Yellow", "orange_output_signal", "signal-yellow", open));
        panel.Children.Add(SignalRow(entity, "Green", "green_output_signal", "signal-green", open));
        if (info.Type == "rail-chain-signal") panel.Children.Add(SignalRow(entity, "Blue", "blue_output_signal", "signal-blue", open));
        return panel;
    }

    /// <summary>The roboport's five statistics, each with its signal.</summary>
    private UIElement RobotStatistics(BlueprintEntity entity, bool open)
    {
        var panel = new StackPanel();
        foreach (var (label, key, signal) in new[]
        {
            ("Available logistic bots", "available_logistic_output_signal", "signal-X"),
            ("Total logistic bots", "total_logistic_output_signal", "signal-Y"),
            ("Available construction bots", "available_construction_output_signal", "signal-Z"),
            ("Total construction bots", "total_construction_output_signal", "signal-T"),
            ("Roboports in network", "roboport_count_output_signal", "signal-R"),
        })
            panel.Children.Add(SignalRow(entity, label, key, signal, open));
        return panel;
    }

    /// <summary>Read temperature, with its signal (T).</summary>
    private UIElement Temperature(BlueprintEntity entity, EntityInfo info, bool on) =>
        Flag(entity, info, "Read temperature", "read_temperature", on, governed: open => SignalRow(entity, "Output signal", "temperature_signal", "signal-T", open));
}
