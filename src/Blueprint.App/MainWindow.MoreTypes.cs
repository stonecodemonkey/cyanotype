using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// The windows of m4-design §9 step 4b: labs (with their research conditions), the radar's panel, the
/// agricultural tower, turrets (target priorities), the asteroid collector (chunk filters) and the rocket silo.
/// Laid out from the game's own screenshots (game-reference\windows\probe-4a, lab-set-research.png,
/// turret-target-priorities.png, turret-target-picker.png). Main windows first, then panels.
/// </summary>
public partial class MainWindow
{
    // ---- Labs ----

    /// <summary>
    /// The science packs it takes (still, faint), its module slots, and, while Set research is ticked, its research
    /// conditions (<c>control_behavior.conditions</c>: each a technology, a condition and, for an infinite
    /// technology, a level), with "+ Add Research Condition" (lab-set-research.png).
    /// </summary>
    private void LabSections(StackPanel column, BlueprintEntity entity, EntityInfo info)
    {
        if (info.Slots?.Packs is { Count: > 0 } packs)
        {
            column.Children.Add(Rule());
            var row = new WrapPanel { Width = PickerGrid.Columns * PickerGrid.Slot, HorizontalAlignment = HorizontalAlignment.Left };
            foreach (var pack in packs)
                row.Children.Add(new Border
                {
                    Style = (Style)FindResource("PickerEmptySlot"), ToolTip = Pretty(pack),
                    Child = _prototypes?.SignalIcon("item", pack) is { } icon ? new ContentControl { Content = LayerIcon(icon, PickerGrid.SlotIcon), Opacity = 0.5 } : null,
                });
            column.Children.Add(row);
        }
        if (ModuleSlots(info) > 0)
        {
            column.Children.Add(Rule());
            column.Children.Add(ModuleRow(entity, info));
        }
        if (!ControlBehavior.GetBool(entity, "set_research")) return;
        column.Children.Add(Rule());
        var conditions = ControlBehavior.Of(entity)?["conditions"] as JsonArray;
        for (int i = 0; i < (conditions?.Count ?? 0); i++)
            column.Children.Add(ResearchConditionBlock(entity, i, conditions![i] as JsonObject));
        var add = new Button { Content = "+ Add Research Condition", Margin = new Thickness(0, 4, 0, 0), Padding = new Thickness(6, 4, 6, 4), HorizontalAlignment = HorizontalAlignment.Stretch };
        // The game writes count on every condition, 0 where it sets no level (the 4b export run).
        add.Click += (_, _) => ChangeConditions(entity, "Added a research condition", list => list.Add(new JsonObject { ["count"] = 0 }));
        column.Children.Add(add);
    }

    /// <summary>One research condition: the technology's card on the left; the header with its delete button, then the condition.</summary>
    private FrameworkElement ResearchConditionBlock(BlueprintEntity entity, int index, JsonObject? item)
    {
        string? name = Str(item?["name"]);
        var tech = name is null ? null : _prototypes?.Technology(name);
        int? count = Int(item?["count"]);

        var block = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        var card = new Button
        {
            Width = 70, Height = 84, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(2), Focusable = false,
            ToolTip = name is null ? "Select a technology" : Pretty(name),
        };
        var face = new Grid();
        if (tech is not null) face.Children.Add(IconOf(tech.Icon, 60));
        else if (name is not null) face.Children.Add(new TextBlock { Text = Pretty(name), TextWrapping = TextWrapping.Wrap, FontSize = 10 });
        if (tech is { Infinite: true } || count is > 0)
            face.Children.Add(new TextBlock
            {
                Text = count is > 0 ? count.ToString() : "∞", FontSize = 11, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Foreground = (Brush)FindResource("TextBrush"),
            });
        card.Content = face;
        card.Click += (_, _) => OpenTechnologyPicker(name, picked =>
            ChangeConditions(entity, $"Set the research condition to {Pretty(picked)}", list =>
            {
                if (list[index] is not JsonObject o) list[index] = o = new JsonObject { ["count"] = 0 };
                // The game's order: condition, name, count.
                if (o.ContainsKey("name")) o["name"] = picked;
                else o.Insert(o.ContainsKey("condition") ? 1 : 0, "name", picked);
            }));
        DockPanel.SetDock(card, Dock.Left);
        block.Children.Add(card);

        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var delete = new Button { Style = (Style)FindResource("DangerButton"), ToolTip = "Delete" };
        delete.Click += (_, _) => ChangeConditions(entity, "Deleted a research condition", list => list.RemoveAt(index));
        DockPanel.SetDock(delete, Dock.Right);
        header.Children.Add(delete);
        header.Children.Add(new TextBlock { Text = "Research Condition", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("TextBrush") });
        var right = new StackPanel();
        right.Children.Add(header);
        right.Children.Add(ConditionRow(Blueprint.Format.Condition.Read(item?["condition"]), ConditionWildcards, true,
            c => ChangeConditions(entity, "Set a research condition", list =>
            {
                if (list[index] is not JsonObject o) list[index] = o = new JsonObject { ["count"] = 0 };
                if (c.ToJson() is { } json)
                {
                    // The game's order: condition, name, count.
                    if (o.ContainsKey("condition")) o["condition"] = json;
                    else o.Insert(0, "condition", json);
                }
                else o.Remove("condition");
            })));
        block.Children.Add(right);
        return new Border
        {
            BorderBrush = (Brush)FindResource("NormalBorderBrush"), BorderThickness = new Thickness(1), Padding = new Thickness(4),
            Margin = new Thickness(0, 0, 0, 4), Child = block,
        };
    }

    /// <summary>One change to the lab's research conditions, as one step of undo; the list goes when emptied.</summary>
    private void ChangeConditions(BlueprintEntity entity, string description, Action<JsonArray> edit) =>
        ChangeBehavior(description, e =>
        {
            var list = ControlBehavior.Of(e)?["conditions"] is JsonArray a ? (JsonArray)a.DeepClone() : [];
            edit(list);
            ControlBehavior.SetNode(e, "conditions", list.Count == 0 ? null : list);
        });

    /// <summary>"Select a technology": every technology that isn't hidden, in the game's order, on one tab.</summary>
    private void OpenTechnologyPicker(string? current, Action<string> pick)
    {
        if (_prototypes is not { Technologies: { Count: > 0 } techs }) return;
        var rows = techs.Select(t => new PickerEntry("technology", t.Name, t.Icon, Pretty(t.Name)))
            .Chunk(PickerGrid.Columns).Select(c => (IReadOnlyList<PickerEntry>)c).ToList();
        OpenPicker("Select a technology", [new PickerGroup("technologies", techs[0].Icon, rows)],
            current is null ? null : ("technology", current, "normal"), null, (entry, _) => pick(entry.Name), selectFirst: true, quality: false);
    }

    // ---- Radar ----

    /// <summary>
    /// The radar's panel, which has no Input or Output part (radar.png): Mode of operation, Surface or Universe
    /// (<c>mode</c>: 2 is universe, the game's export; surface is left out), and the channel for Universe
    /// (<c>universe_channel</c>, a signal).
    /// </summary>
    private void RadarCircuit(StackPanel panel, BlueprintEntity entity, bool on)
    {
        var body = new StackPanel { Margin = new Thickness(10, 6, 10, 8) };
        bool universe = ControlBehavior.GetInt(entity, "mode", 1) == 2;
        body.Children.Add(Heading("Mode of operation"));
        body.Children.Add(RadioGroup(["Surface", "Universe"], on ? (universe ? 1 : 0) : -1, on,
            i => ChangeBehavior(i == 1 ? "Set the radar to universe" : "Set the radar to surface", e =>
            {
                if (i == 1) ControlBehavior.SetInt(e, "mode", 2, alwaysWritten: true);
                else ControlBehavior.SetNode(e, "mode", null);
            })));
        body.Children.Add(new Border { Style = (Style)FindResource("GameRule"), Margin = new Thickness(-10, 6, -10, 0) });
        body.Children.Add(SignalRow(entity, "Channel", "universe_channel", null, on && universe));
        panel.Children.Add(body);
    }

    // ---- Agricultural tower ----

    /// <summary>Its input (seeds) and output slots, still: a blueprint holds neither.</summary>
    private void TowerSections(StackPanel column, EntityInfo info)
    {
        column.Children.Add(Heading("Input", 6));
        column.Children.Add(StillSlots(info.Slots?.Input ?? 3, info.Slots?.Input ?? 3, null));
        column.Children.Add(Heading("Output", 6));
        column.Children.Add(StillSlots(info.Slots?.Output ?? 2, info.Slots?.Output ?? 2, null));
    }

    // ---- Turrets ----

    /// <summary>
    /// The ammo slots (still; ammo turrets), Target priorities (<c>priority-list</c>: [{index, name}], an entity
    /// per slot, from "Set the filter") and Ignore unlisted targets (<c>ignore-unprioritised</c>, left out when off).
    /// </summary>
    private void TurretSections(StackPanel column, BlueprintEntity entity, EntityInfo info)
    {
        if (info.Type == "ammo-turret" && info.InventorySize > 0)
        {
            column.Children.Add(Rule());
            column.Children.Add(StillRow(info.InventorySize, "\uE945"));
        }
        column.Children.Add(Rule());
        column.Children.Add(Heading("Target priorities", 4));
        column.Children.Add(IndexedSlots(entity, "priority-list", "entity", "target",
            (current, taken, pick) => OpenPicker("Set the filter", PickerGrid.From(_prototypes!.Signals.Groups, s => s.Type == "entity"),
                current is null ? null : ("entity", current, "normal"), null, (entry, _) => pick(entry.Name),
                tinted: e => taken.Contains(e.Name) && e.Name != current, quality: false)));
        bool ignore = entity.Json["ignore-unprioritised"] is JsonValue v && v.TryGetValue(out bool b) && b;
        var box = new CheckBox { Content = "Ignore unlisted targets", IsChecked = ignore, Margin = new Thickness(0, 6, 0, 0) };
        box.Click += (_, _) => Change(box.IsChecked == true ? "Ticked Ignore unlisted targets" : "Cleared Ignore unlisted targets", e =>
        {
            if (box.IsChecked == true) e.Json["ignore-unprioritised"] = true;
            else e.Json.Remove("ignore-unprioritised");
        });
        column.Children.Add(box);
    }

    /// <summary>
    /// A row of slots for a list written as [{index, name}] (a turret's targets, a collector's chunk filters):
    /// a click picks for that slot, a right click clears it; each slot keeps its own index. Ten slots, or more in
    /// rows of ten when the list goes further.
    /// </summary>
    private FrameworkElement IndexedSlots(BlueprintEntity entity, string key, string iconType, string what,
        Action<string?, IReadOnlySet<string>, Action<string>> open)
    {
        var held = new Dictionary<int, string>();
        if (entity.Json[key] is JsonArray list)
            foreach (var node in list)
                if (Int(node?["index"]) is int i && Str(node?["name"]) is { } n) held[i] = n;
        int last = held.Count == 0 ? 0 : held.Keys.Max();
        int count = Math.Max(PickerGrid.Columns, (last + PickerGrid.Columns) / PickerGrid.Columns * PickerGrid.Columns); // an empty slot after the last
        var taken = held.Values.ToHashSet();
        var row = new WrapPanel { Width = PickerGrid.Columns * PickerGrid.Slot, HorizontalAlignment = HorizontalAlignment.Left };
        for (int slot = 1; slot <= count; slot++)
        {
            int at = slot;
            string? name = held.GetValueOrDefault(at);
            row.Children.Add(Slot(name is null ? null : QualityIcon(_prototypes?.SignalIcon(iconType, name), null), true,
                _ => open(name, taken, picked => Change($"Set {Pretty(entity.Name)}'s {what} {at} to {Pretty(picked)}", e => SetIndexed(e.Json, key, at, picked))),
                () => { if (name is not null) Change($"Cleared {Pretty(entity.Name)}'s {what} {at}", e => SetIndexed(e.Json, key, at, null)); },
                name is null ? null : Pretty(name)));
        }
        return row;
    }

    /// <summary>Sets or clears one entry of an [{index, name}] list, kept in index order; the list goes when emptied.</summary>
    private static void SetIndexed(JsonObject entity, string key, int index, string? name)
    {
        var list = entity[key] as JsonArray;
        var entries = (list ?? []).OfType<JsonObject>().Where(o => Int(o["index"]) != index).Select(o => (JsonObject)o.DeepClone()).ToList();
        if (name is not null) entries.Add(new JsonObject { ["index"] = index, ["name"] = name });
        entries.Sort((a, b) => (Int(a["index"]) ?? 0).CompareTo(Int(b["index"]) ?? 0));
        if (entries.Count == 0) entity.Remove(key);
        else entity[key] = new JsonArray(entries.ToArray<JsonNode?>());
    }

    // ---- Asteroid collector ----

    /// <summary>
    /// Asteroid chunk filter (<c>chunk-filter</c>: [{index, name}], an asteroid chunk per slot), then the result
    /// inventory (still; <c>result-inventory</c> is the game's and kept as it is).
    /// </summary>
    private void CollectorSections(StackPanel column, BlueprintEntity entity, EntityInfo info)
    {
        column.Children.Add(Rule());
        column.Children.Add(Heading("Asteroid chunk filter", 4));
        column.Children.Add(IndexedSlots(entity, "chunk-filter", "asteroid-chunk", "chunk filter",
            (current, taken, pick) => OpenPicker("Select an asteroid chunk", PickerGrid.From(_prototypes!.Signals.Groups, s => s.Type == "asteroid-chunk"),
                current is null ? null : ("asteroid-chunk", current, "normal"), null, (entry, _) => pick(entry.Name),
                tinted: e => taken.Contains(e.Name) && e.Name != current, quality: false)));
        if (info.InventorySize > 0)
        {
            column.Children.Add(Rule());
            column.Children.Add(StillSlots(info.InventorySize, info.InventorySize, null));
        }
    }

    // ---- Rocket silo ----

    /// <summary>
    /// The silo's two columns (rocket-silo.png): the picture, the rocket part, its crafting row, the module slots
    /// and Rocket progress; then the rocket inventory, the game's buttons (greyed), Logistic requests with
    /// "Automatic requests from space platforms" (<c>use_transitional_requests</c>) and the trash slots.
    /// </summary>
    private void SiloColumns(BlueprintEntity entity, EntityInfo info)
    {
        BuildingColumns.Children.Add(GhostCursorColumn());

        var middle = new StackPanel();
        middle.Children.Add(Picture(entity, info));
        string recipe = entity.Recipe ?? "rocket-part";
        var part = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
        if (_prototypes?.SignalIcon("recipe", recipe) is { } icon) part.Children.Add(LayerIcon(icon, PickerGrid.SlotIcon));
        part.Children.Add(new TextBlock { Text = Pretty(recipe), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), Foreground = (Brush)FindResource("TextBrush") });
        middle.Children.Add(part);
        middle.Children.Add(Rule());
        var crafting = new DockPanel();
        var result = StillRow(1);
        DockPanel.SetDock(result, Dock.Right);
        crafting.Children.Add(result);
        var ingredients = StillRow(_prototypes?.Settings.Recipe(recipe)?.Ingredients?.Count ?? 3);
        DockPanel.SetDock(ingredients, Dock.Left);
        crafting.Children.Add(ingredients);
        crafting.Children.Add(CraftingProgress());
        middle.Children.Add(crafting);
        if (ModuleSlots(info) > 0)
        {
            middle.Children.Add(Rule());
            middle.Children.Add(ModuleRow(entity, info));
        }
        middle.Children.Add(Rule());
        middle.Children.Add(Heading("Rocket progress", 2));
        middle.Children.Add(CraftingProgress());
        var second = CraftingProgress();
        second.Margin = new Thickness(6, 6, 6, 0);
        middle.Children.Add(second);
        BuildingColumns.Children.Add(SiloBorder(middle));

        var right = new StackPanel();
        right.Children.Add(Heading("Rocket inventory"));
        // A silo that launches to platforms sizes its rocket by weight, and the game's window shows one row of ten
        // (rocket-silo.png) where the rocket's prototype says 20.
        right.Children.Add(StillSlots(PickerGrid.Columns, PickerGrid.Columns, null));
        var buttons = new StackPanel { IsEnabled = false, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
        foreach (var label in new[] { "Deliver cargo", "Build new space platform", "Travel to space platform" })
            buttons.Children.Add(new Button { Content = label, Width = 190, Margin = new Thickness(0, 0, 0, 4), Padding = new Thickness(6, 3, 6, 3) });
        right.Children.Add(buttons);
        right.Children.Add(Rule());
        right.Children.Add(Heading("Logistic requests", 4));
        bool automatic = entity.Json["use_transitional_requests"] is JsonValue v && v.TryGetValue(out bool b) && b;
        var box = new CheckBox { Content = "Automatic requests from space platforms", IsChecked = automatic, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 4) };
        box.Click += (_, _) => Change(box.IsChecked == true ? "Ticked Automatic requests from space platforms" : "Cleared Automatic requests from space platforms", e =>
        {
            if (box.IsChecked == true) e.Json["use_transitional_requests"] = true;
            else e.Json.Remove("use_transitional_requests");
        });
        right.Children.Add(box);
        right.Children.Add(StillSlots(PickerGrid.Columns, PickerGrid.Columns, null));
        if (info.Slots is { Trash: > 0 } slots)
        {
            right.Children.Add(Heading("Trash slots", 6));
            right.Children.Add(StillSlots(slots.Trash, slots.Trash, "\uE74D"));
        }
        BuildingColumns.Children.Add(SiloBorder(right));
    }

    private Border SiloBorder(UIElement child) => new()
    {
        Style = (Style)FindResource("GameColumn"), Width = ColumnWidth, Child = child,
        Margin = new Thickness(BuildingColumns.Children.Count > 0 ? 6 : 0, 0, 0, 0),
    };

    // ---- Circuit panels ----

    /// <summary>The step 4b types' circuit panels; false for a kind that isn't one of them.</summary>
    private bool MoreCircuit(WindowKind kind, StackPanel panel, BlueprintEntity entity, EntityInfo info, (bool Red, bool Green) wires, bool on)
    {
        switch (kind)
        {
            case WindowKind.Lab:
                Part(panel, "Input", "input_networks", entity, wires, on, Flag(entity, info, "Set research", "set_research", on));
                Part(panel, "Output", "output_networks", entity, wires, on,
                    Flag(entity, info, "Read contents", "read_contents", on),
                    Flag(entity, info, "Read research cost", "read_research_cost", on),
                    Flag(entity, info, "Read technology level", "read_technology_level", on,
                        governed: open => SignalRow(entity, "Level", "technology_level_signal", "signal-L", open)));
                return true;
            case WindowKind.Radar:
                RadarCircuit(panel, entity, on);
                return true;
            case WindowKind.AgriculturalTower:
                Part(panel, "Input", "input_networks", entity, wires, on,
                    EnableIf(entity, "circuit_enabled", on),
                    Flag(entity, info, "Enable harvesting condition", "enable_harvesting_condition", on, governed: open =>
                        ConditionRow(ControlBehavior.GetCondition(entity, "harvesting_condition"), ConditionWildcards, open,
                            c => ChangeBehavior("Set the harvesting condition", e => ControlBehavior.SetCondition(e, c, "harvesting_condition")))),
                    Flag(entity, info, "Enable planting condition", "enable_planting_condition", on, governed: open =>
                        ConditionRow(ControlBehavior.GetCondition(entity, "planting_condition"), ConditionWildcards, open,
                            c => ChangeBehavior("Set the planting condition", e => ControlBehavior.SetCondition(e, c, "planting_condition")))));
                Part(panel, "Output", "output_networks", entity, wires, on, Flag(entity, info, "Read contents", "read_contents", on));
                return true;
            case WindowKind.Turret:
                Part(panel, "Input", "input_networks", entity, wires, on,
                    EnableIf(entity, "circuit_enabled", on),
                    Flag(entity, info, "Set priority list", "set_priority_list", on),
                    Flag(entity, info, "Set ignore unlisted targets", "set_ignore_unlisted_targets", on, governed: open =>
                        ConditionRow(ControlBehavior.GetCondition(entity, "ignore_unlisted_targets_condition"), ConditionWildcards, open,
                            c => ChangeBehavior("Set the ignore unlisted targets condition", e => ControlBehavior.SetCondition(e, c, "ignore_unlisted_targets_condition")))));
                if (info.Circuit is not null && Blueprint.GameData.CircuitPanel.For(info.Type, entity.Name) is { Output: true })
                    Part(panel, "Output", "output_networks", entity, wires, on, Flag(entity, info, "Read ammunition", "read_ammo", on));
                return true;
            case WindowKind.AsteroidCollector:
                Part(panel, "Input", "input_networks", entity, wires, on,
                    EnableIf(entity, "circuit_enabled", on),
                    Flag(entity, info, "Set filters", "circuit_set_filters", on));
                // Include hands is ticked by default in the game (checked in game; the API reference says off).
                Part(panel, "Output", "output_networks", entity, wires, on,
                    Flag(entity, info, "Read contents", "circuit_read_contents", on,
                        governed: open => Flag(entity, info, "Include hands", "include_hands", open, fallback: true, bold: false)));
                return true;
            case WindowKind.Silo:
                Part(panel, "Output", "output_networks", entity, wires, on,
                    Mode(entity, info, "read_items_mode", ["None", "Read contents", "Read orbital requests"], on, fallback: 1),
                    Flag(entity, info, "Read launched", "read_launched", on, governed: open => SignalRow(entity, "Output signal", "launched_signal", "signal-R", open)));
                return true;
            default:
                return false;
        }
    }
}
