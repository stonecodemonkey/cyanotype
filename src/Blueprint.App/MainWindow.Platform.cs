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
        // Under Requests for construction, "Controlled by circuit network" while Set requests is ticked, as on the
        // landing pad (hub-set-requests.png; m4-design-space §2, 2026-12-26).
        var lead = new StackPanel();
        lead.Children.Add(StillBlock("Requests for construction"));
        if (ControlBehavior.GetBool(entity, "set_requests")) lead.Children.Add(StillBlock("Controlled by circuit network"));
        column.Children.Add(Scrolling(SectionsBlock(entity, robotsOnly: false, lead, orbital: true)));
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
    /// The hub's route plan (m4-design-space §4, docs/m5-schedules.md step 4): the header (the platform's name, the
    /// game's, drawn empty with its pencil and delete greyed), Automatic/Paused thrust (live, greyed), then the schedule
    /// editor for the hub's entry in <c>schedules</c>.
    /// </summary>
    private FrameworkElement RoutePlan(BlueprintEntity entity)
    {
        var panel = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var delete = new Button { Style = (Style)FindResource("DangerButton"), IsEnabled = false, ToolTip = "The platform's, not in a blueprint" };
        DockPanel.SetDock(delete, Dock.Right);
        header.Children.Add(delete);
        // In the game this is the platform's name, with rename and delete-the-platform: the game's, not in a
        // blueprint (the user, 2026-12-23), so it is drawn empty. schedule.group is another field, kept as it came.
        var title = new StackPanel { Orientation = Orientation.Horizontal };
        title.Children.Add(new Button { Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE70F", Width = 22, Height = 22, Margin = new Thickness(6, 0, 0, 0), IsEnabled = false });
        header.Children.Add(title);
        panel.Children.Add(header);
        panel.Children.Add(Switch("Automatic", "Paused thrust", false, false, _ => { }));
        var editor = ScheduleEditor(new ScheduleOwner(ScheduleKind.Platform, entity, [entity.EntityNumber], null), scroll: false);
        editor.Margin = new Thickness(0, 8, 0, 0);
        panel.Children.Add(editor);
        return panel;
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
        node is JsonValue v ? v.TryGetValue(out int i) ? i : v.TryGetValue(out long l) ? (int)Math.Clamp(l, int.MinValue, int.MaxValue)
            : v.TryGetValue(out double d) ? (int)d : null : null;

    // ---- Circuit panels ----

    /// <summary>The landing pad's panel (§1), with the warning about Set requests with Read contents.</summary>
    private void LandingPadCircuit(StackPanel panel, BlueprintEntity entity, EntityInfo info, (bool Red, bool Green) wires, bool on)
    {
        Part(panel, "Input", "input_networks", entity, wires, on,
            Flag(entity, info, "Set requests", "set_requests", on),
            RequestLoopWarning(entity, "pad"));
        ChestOutput(panel, entity, info, wires, on);
    }

    /// <summary>
    /// The warning the game doesn't give (m4-design-space §1, the user): with Set requests and Read contents both
    /// ticked, the building requests what it already holds. Null when there's nothing to warn about.
    /// </summary>
    private UIElement? RequestLoopWarning(BlueprintEntity entity, string what) =>
        ControlBehavior.GetBool(entity, "set_requests") && ControlBehavior.GetBool(entity, "read_contents", true)
            ? new TextBlock
            {
                Text = $"Read contents is on too: the {what} will request what it holds.", TextWrapping = TextWrapping.Wrap,
                Foreground = (Brush)FindResource("WarningBrush"), Margin = new Thickness(0, 6, 0, 0),
            }
            : null;

    private static readonly string[] RequestFromValues = ["planet", "platforms", "all"];

    /// <summary>
    /// The hub's Planet / Platforms / All under Set requests (m4-design-space §2, hub-set-requests.png): where the
    /// circuit network's requests come from. Greyed while Set requests is unticked, but showing the value, as the game
    /// writes it either way; All is the default and is left out.
    /// </summary>
    private UIElement RequestFromRadios(BlueprintEntity entity, bool open)
    {
        string value = (ControlBehavior.Of(entity)?["request_from"] as System.Text.Json.Nodes.JsonValue)?.TryGetValue(out string? s) == true ? s! : "all";
        return RadioGroup(["Planet", "Platforms", "All"], Array.IndexOf(RequestFromValues, value), open,
            i => ChangeBehavior($"Set requests from {RequestFromValues[i]}", e =>
                ControlBehavior.SetNode(e, "request_from", i == 2 ? null : System.Text.Json.Nodes.JsonValue.Create(RequestFromValues[i]))), across: true);
    }

    /// <summary>The hub's panel (§2).</summary>
    private void HubCircuit(StackPanel panel, BlueprintEntity entity, EntityInfo info, (bool Red, bool Green) wires, bool on)
    {
        Part(panel, "Input", "input_networks", entity, wires, on,
            Flag(entity, info, "Set requests", "set_requests", on, governed: open => RequestFromRadios(entity, open)),
            RequestLoopWarning(entity, "hub"),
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
