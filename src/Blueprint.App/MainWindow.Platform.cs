using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// The cargo landing pad's and the space platform hub's windows (m4-design-space §1, §2): their tall columns,
/// inventory, requests and, on the hub, the route plan shown still (§4); and their circuit panels.
/// </summary>
public partial class MainWindow
{
    private const double TallColumn = 700; // the height of Ghost cursor selection, which the other columns match and scroll in

    // ---- §1 Cargo landing pad ----

    private void LandingPadColumns(BlueprintEntity entity, EntityInfo info, LogisticInfo pad)
    {
        BuildingColumns.Children.Add(GhostCursorColumn());
        BuildingColumns.Children.Add(TallBorder(InventoryColumn(entity, info, null)));

        var column = new DockPanel();
        var top = RequestFlag(entity, "Trash unrequested", "trash_not_requested");
        DockPanel.SetDock(top, Dock.Top);
        column.Children.Add(top);
        if (pad.TrashSlots > 0)
        {
            var trash = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            trash.Children.Add(Heading("Trash slots"));
            trash.Children.Add(StillSlots(pad.TrashSlots, pad.TrashSlots, "\uE74D"));
            DockPanel.SetDock(trash, Dock.Bottom);
            column.Children.Add(trash);
        }
        // "Controlled by circuit network" shows only while Set requests is ticked (pad-controlled-by-circuit.png).
        var lead = ControlBehavior.GetBool(entity, "set_requests") ? StillBlock("Controlled by circuit network") : null;
        column.Children.Add(Scrolling(SectionsBlock(entity, robotsOnly: false, lead)));
        BuildingColumns.Children.Add(TallBorder(column));
    }

    // ---- §2 Space platform hub ----

    private void HubColumns(BlueprintEntity entity, EntityInfo info)
    {
        var provide = TopFlag(entity, "Provide materials to other platforms", "providing_to_other_platforms", fallback: false);
        BuildingColumns.Children.Add(TallBorder(InventoryColumn(entity, info, provide)));

        var column = new DockPanel();
        var top = TopFlag(entity, "Auto request missing construction materials.", "request_missing_construction_materials", fallback: true);
        DockPanel.SetDock(top, Dock.Top);
        column.Children.Add(top);
        var drops = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        drops.Children.Add(Heading("Orbital drop slots"));
        drops.Children.Add(StillSlots(PickerGrid.Columns, PickerGrid.Columns, "\uE898"));
        DockPanel.SetDock(drops, Dock.Bottom);
        column.Children.Add(drops);
        column.Children.Add(Scrolling(SectionsBlock(entity, robotsOnly: false, StillBlock("Requests for construction"), orbital: true)));
        BuildingColumns.Children.Add(TallBorder(column));

        BuildingColumns.Children.Add(TallBorder(Scrolling(RoutePlan(entity))));
    }

    /// <summary>
    /// The inventory column: the picture, an optional row under it, then the inventory with its limit, scrolling.
    /// Its size is the building's own plus every cargo bay's in the blueprint (<c>inventory_size_bonus</c>).
    /// </summary>
    private FrameworkElement InventoryColumn(BlueprintEntity entity, EntityInfo info, FrameworkElement? under)
    {
        var column = new DockPanel();
        var picture = Picture(entity, info);
        DockPanel.SetDock(picture, Dock.Top);
        column.Children.Add(picture);
        if (under is not null)
        {
            DockPanel.SetDock(under, Dock.Top);
            column.Children.Add(under);
        }
        int bonus = _history?.Blueprint.Entities.Sum(e => _prototypes?.Find(e.Name) is { Type: "cargo-bay" } bay ? bay.InventoryBonus : 0) ?? 0;
        column.Children.Add(Scrolling(InventoryWithLimit(entity, info.InventorySize + bonus)));
        return column;
    }

    private Border TallBorder(UIElement child) => new()
    {
        Style = (Style)FindResource("GameColumn"), Width = ColumnWidth, Height = TallColumn, Child = child,
        Margin = new Thickness(BuildingColumns.Children.Count > 0 ? 6 : 0, 0, 0, 0),
    };

    private static ScrollViewer Scrolling(UIElement content) => new()
    {
        Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
    };

    /// <summary>A block in the sections' frame that the game fills and a blueprint doesn't hold: its header and one row of still slots.</summary>
    private FrameworkElement StillBlock(string title)
    {
        var block = new StackPanel { Margin = new Thickness(0, 0, 0, 4) };
        block.Children.Add(new Border { Style = (Style)FindResource("SectionHeader"), Child = new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Foreground = (Brush)FindResource("TextBrush") } });
        block.Children.Add(StillSlots(PickerGrid.Columns, PickerGrid.Columns, null));
        return block;
    }

    /// <summary>
    /// A checkbox for one of the hub's top-level flags. The game writes both always (its starter pack:
    /// <c>request_missing_construction_materials: true</c>, <c>providing_to_other_platforms: false</c>), so a change writes the value either way.
    /// </summary>
    private FrameworkElement TopFlag(BlueprintEntity entity, string label, string key, bool fallback)
    {
        bool value = entity.Json[key] is JsonValue v && v.TryGetValue(out bool b) ? b : fallback;
        var box = new CheckBox { Content = label, IsChecked = value, Margin = new Thickness(0, 4, 0, 4) };
        box.Click += (_, _) => Change(entity, $"{(box.IsChecked == true ? "Ticked" : "Cleared")} {label.TrimEnd('.')}", e => e.Json[key] = box.IsChecked == true);
        return box;
    }

    // ---- §4 The route plan, shown still ----

    /// <summary>
    /// The hub's plan (its blueprint's <c>schedules</c> entry naming the hub), drawn as the game's third column and
    /// greyed throughout: M4 shows it, M5 edits it, and it comes back unchanged on export.
    /// </summary>
    private FrameworkElement RoutePlan(BlueprintEntity entity)
    {
        var panel = new StackPanel { IsEnabled = false };
        var plan = _history is null ? null : Schedules.Of(_history.Blueprint.Json, new HashSet<int> { entity.EntityNumber }).FirstOrDefault()?["schedule"] as JsonObject;

        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var delete = new Button { Style = (Style)FindResource("DangerButton") };
        DockPanel.SetDock(delete, Dock.Right);
        header.Children.Add(delete);
        // In the game this is the platform's name, with rename and delete-the-platform: the game's, not in a
        // blueprint (the user, 2026-12-23), so it is drawn empty. schedule.group is another field, kept as it came.
        var title = new StackPanel { Orientation = Orientation.Horizontal };
        title.Children.Add(new Button { Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE70F", Width = 22, Height = 22, Margin = new Thickness(6, 0, 0, 0) });
        header.Children.Add(title);
        panel.Children.Add(header);
        panel.Children.Add(Switch("Automatic", "Paused thrust", false, false, _ => { }));

        var stations = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        foreach (var record in (plan?["records"] as JsonArray ?? []).OfType<JsonObject>()) stations.Children.Add(Station(record));
        stations.Children.Add(PlanButton("+ Add station"));
        panel.Children.Add(new Border { Style = (Style)FindResource("SectionsFrame"), Child = stations });

        var interrupts = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        interrupts.Children.Add(new Border { Style = (Style)FindResource("SectionHeader"), Child = new TextBlock { Text = "Interrupts", FontWeight = FontWeights.SemiBold } });
        foreach (var interrupt in (plan?["interrupts"] as JsonArray ?? []).OfType<JsonObject>())
            interrupts.Children.Add(PlanRow(RichName(Str(interrupt["name"]) ?? "")));
        interrupts.Children.Add(PlanButton("+ Add interrupt"));
        panel.Children.Add(interrupts);
        if (plan is null) panel.Children.Add(Text("This platform has no plan in the blueprint.", muted: true, top: 10));
        return panel;
    }

    /// <summary>A station: play button, planet and name, pencil, Unload (<c>allows_unloading</c>, ticked when absent); then its wait conditions.</summary>
    private FrameworkElement Station(JsonObject record)
    {
        var block = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
        string? station = Str(record["station"]);
        var bar = new DockPanel();
        bar.Children.Add(new TextBlock { Text = "\uE768", FontFamily = new FontFamily("Segoe MDL2 Assets"), Width = 24, VerticalAlignment = VerticalAlignment.Center });
        var unload = new CheckBox { Content = "Unload", IsChecked = record["allows_unloading"] is not JsonValue u || !u.TryGetValue(out bool ub) || ub, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(unload, Dock.Right);
        bar.Children.Add(unload);
        var place = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (station is not null && _prototypes?.SignalIcon("space-location", station) is { } icon) place.Children.Add(LayerIcon(icon, 20));
        place.Children.Add(new TextBlock
        {
            Text = station is null ? "" : _prototypes?.FindSurface(station)?.Title ?? Pretty(station),
            Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
        });
        place.Children.Add(new TextBlock { Text = "\uE70F", FontFamily = new FontFamily("Segoe MDL2 Assets"), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        bar.Children.Add(place);
        block.Children.Add(new Border { Style = (Style)FindResource("SectionHeader"), Child = bar });

        bool first = true;
        foreach (var wait in (record["wait_conditions"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var row = new DockPanel { Margin = new Thickness(24, 2, 0, 0) };
            var join = new TextBlock
            {
                Text = first ? "" : (Str(wait["compare_type"]) ?? "and").ToUpperInvariant(), Width = 44, FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center,
            };
            row.Children.Add(join);
            row.Children.Add(PlanRow(WaitCondition(wait)));
            block.Children.Add(row);
            first = false;
        }
        var add = PlanButton("+ Add wait condition");
        add.Margin = new Thickness(68, 2, 0, 0);
        block.Children.Add(add);
        return block;
    }

    /// <summary>A wait condition in the game's wording (wait-conditions.png); a type not known is drawn by its name.</summary>
    private FrameworkElement WaitCondition(JsonObject wait)
    {
        string type = Str(wait["type"]) ?? "";
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        void Words(string text) => row.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        string Seconds() => (Int(wait["ticks"]) is { } t ? (t / 60.0).ToString("0.##", CultureInfo.InvariantCulture) : "?") + " s";
        switch (type)
        {
            case "all_requests_satisfied": Words("All requests satisfied"); break;
            case "any_request_not_satisfied": Words("Any request not satisfied"); break;
            case "any_request_zero": Words("Any request zero"); break;
            case "passenger_present": Words("Passenger present"); break;
            case "passenger_not_present": Words("Passenger not present"); break;
            case "time": Words(Seconds()); Words("passed"); break;
            case "inactivity": Words("Inactivity"); Words(Seconds()); break;
            case "damage_taken": Words("Damage taken"); Words(Int(wait["damage"])?.ToString(CultureInfo.InvariantCulture) ?? ""); break;
            case "circuit": Words("Circuit condition"); PlanCondition(row, wait["condition"] as JsonObject); break;
            case "item_count": Words("Item count"); PlanCondition(row, wait["condition"] as JsonObject); break;
            case "request_satisfied": Words("Request satisfied"); PlanCondition(row, wait["condition"] as JsonObject); break;
            case "request_not_satisfied": Words("Request not satisfied"); PlanCondition(row, wait["condition"] as JsonObject); break;
            default: Words(Pretty(type.Replace('_', '-'))); break;
        }
        return row;
    }

    /// <summary>A condition's signal, comparator and constant or second signal, as icons and text.</summary>
    private void PlanCondition(StackPanel row, JsonObject? condition)
    {
        if (condition is null) return;
        void Signal(JsonNode? node)
        {
            if (node is JsonObject s && Str(s["name"]) is { } n && _prototypes?.SignalIcon(Str(s["type"]) ?? "item", n) is { } icon)
            {
                var image = QualityIcon(icon, Str(s["quality"]), 20);
                ((FrameworkElement)image).Margin = new Thickness(0, 0, 6, 0);
                row.Children.Add(image);
            }
        }
        Signal(condition["first_signal"]);
        row.Children.Add(new TextBlock { Text = Str(condition["comparator"]) ?? "<", Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
        if (condition["second_signal"] is JsonObject) Signal(condition["second_signal"]);
        else row.Children.Add(new TextBlock { Text = (Int(condition["constant"]) ?? 0).ToString(CultureInfo.InvariantCulture), VerticalAlignment = VerticalAlignment.Center });
    }

    private Border PlanRow(UIElement content) => new()
    {
        Background = (Brush)FindResource("WindowBackgroundBrush"), BorderBrush = (Brush)FindResource("NormalBorderBrush"), BorderThickness = new Thickness(1),
        Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 2, 0, 0), Child = content, MinHeight = 30,
    };

    private Button PlanButton(string text) => new()
    {
        Content = text, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 4, 0, 0),
    };

    private static string? Str(JsonNode? node) => node is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    private static int? Int(JsonNode? node) =>
        node is JsonValue v ? v.TryGetValue(out int i) ? i : v.TryGetValue(out double d) ? (int)d : null : null;

    // ---- Circuit panels ----

    /// <summary>The landing pad's panel (§1), with the warning about Set requests with Read contents.</summary>
    private void LandingPadCircuit(StackPanel panel, BlueprintEntity entity, EntityInfo info, (bool Red, bool Green) wires, bool on)
    {
        bool loop = ControlBehavior.GetBool(entity, "set_requests") && ControlBehavior.GetBool(entity, "read_contents", true);
        Part(panel, "Input", "input_networks", entity, wires, on,
            Flag(entity, info, "Set requests", "set_requests", on),
            loop ? new TextBlock
            {
                Text = "Read contents is on too: the pad will request what it holds.", TextWrapping = TextWrapping.Wrap,
                Foreground = (Brush)FindResource("WarningBrush"), Margin = new Thickness(0, 6, 0, 0),
            } : null);
        ChestOutput(panel, entity, info, wires, on);
    }

    /// <summary>The hub's panel (§2).</summary>
    private void HubCircuit(StackPanel panel, BlueprintEntity entity, EntityInfo info, (bool Red, bool Green) wires, bool on)
    {
        Part(panel, "Input", "input_networks", entity, wires, on,
            Flag(entity, info, "Set requests", "set_requests", on),
            Flag(entity, info, "Send to platform", "send_to_platform", on, fallback: true));
        Part(panel, "Output", "output_networks", entity, wires, on,
            Flag(entity, info, "Read contents", "read_contents", on, fallback: true),
            Flag(entity, info, "Read empty slots", "read_empty_slots", on, governed: open => SignalRow(entity, "Output signal", "empty_slots_signal", "signal-E", open)),
            Flag(entity, info, "Read moving from", "read_moving_from", on),
            Flag(entity, info, "Read moving to", "read_moving_to", on),
            Flag(entity, info, "Read speed", "read_speed", on, governed: open => SignalRow(entity, "Speed", "speed_signal", "signal-V", open)),
            Flag(entity, info, "Read damage taken", "read_damage_taken", on, governed: open => SignalRow(entity, "Damage", "damage_taken_signal", "signal-D", open)));
    }
}
