using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// The upgrade planner (docs/toolbar-design.md §3, §6 step 5): held and kept as the deconstruction planner is (the bar's
/// button, Alt+U, or a planner in the library's Planners folder). A drag replaces each building its mappers take with
/// its To, in place (position, direction, settings and wires kept), and the modules its item mappers take; Shift+drag
/// downgrades, each To back to its From. One step of undo. Which To a From may have is the game's rule
/// (<see cref="UpgradeRules"/>); a pair the rule refuses, from a string, is kept but does nothing. Its window: rows of
/// four From → To pairs, as the game's.
/// </summary>
public partial class MainWindow
{
    private const string UpgradeKey = "upgrade_planner";

    /// <summary>The game's select and reverse_select border colours for the upgrade planner (green, and yellow for Shift).</summary>
    private static readonly Color UpgradeBorder = Color.FromRgb(71, 255, 73), DowngradeBorder = Color.FromRgb(246, 255, 0);

    /// <summary>Alt+U or the bar's button: the bar's upgrade planner in hand, or away again when one is held.</summary>
    private void ToggleUpgrade()
    {
        if (_tool == Tool.Upgrade)
        {
            SetTool(Tool.None);
            return;
        }
        UsePlanner(BarPlanner(upgrade: true));
    }

    private int QualityLevel(string quality) => _prototypes?.Settings.Quality(quality)?.Level ?? 0;

    /// <summary>The modules (by name and quality) a building holds, from its <c>items</c>.</summary>
    private static IEnumerable<(string Name, string Quality)> ItemsIn(BlueprintEntity entity) =>
        entity.Json["items"] is JsonArray items
            ? items.OfType<JsonObject>().Select(i => i["id"] as JsonObject)
                .Where(id => id?["name"] is JsonValue)
                .Select(id => (id!["name"]!.GetValue<string>(), id["quality"] is JsonValue q && q.TryGetValue(out string? qs) ? qs : "normal"))
                .Distinct()
            : [];

    /// <summary>What a box would change with the upgrade planner in hand: each building, what it becomes, its modules' changes.</summary>
    private List<(BlueprintEntity Entity, string Name, string Quality, IReadOnlyDictionary<(string, string), (string, string)> Modules)> UpgradeChoice(Rect box, bool down)
    {
        var result = new List<(BlueprintEntity, string, string, IReadOnlyDictionary<(string, string), (string, string)>)>();
        if (_prototypes is null) return result;
        var rules = _prototypes.Upgrades;
        var settings = UpgradeSettings.Read(_heldPlanner?.Content);
        foreach (var entity in InBox(box).Entities)
        {
            var to = down
                ? settings.Downgrade(entity.Name, entity.Quality, rules.Allowed, rules.NextUpgrade)
                : settings.Upgrade(entity.Name, entity.Quality, QualityLevel, rules.Allowed, rules.NextUpgrade);
            var modules = new Dictionary<(string, string), (string, string)>();
            foreach (var (name, quality) in ItemsIn(entity))
                if ((down ? settings.DowngradeModule(name, quality) : settings.UpgradeModule(name, quality, QualityLevel)) is { } m)
                    modules[(name, quality)] = m;
            if (to is null && modules.Count == 0) continue;
            result.Add((entity, to?.Name ?? entity.Name, to?.Quality ?? entity.Quality, modules));
        }
        return result;
    }

    /// <summary>The box is done: each building the mappers take becomes its To (Shift: back to its From). One step of undo.</summary>
    private void UpgradeBox(Rect box, bool down)
    {
        var changes = UpgradeChoice(box, down);
        string label = _heldPlanner?.Label ?? "The upgrade planner";
        if (changes.Count == 0)
        {
            UpdateCursorBoxes();
            var touched = InBox(box).Entities;
            Message(touched.Count == 0 ? "No buildings in the box."
                : UpgradeSettings.Read(_heldPlanner?.Content).Mappers.Count == 0 ? $"{label} has no mappers yet: a right click on it sets them."
                : $"{label} {(down ? "downgrades" : "upgrades")} none of what's in the box ({Kinds(touched.Select(e => e.Name))}).");
            return;
        }
        string description = $"{(down ? "Downgraded" : "Upgraded")} {changes.Count} {(changes.Count == 1 ? "building" : "buildings")}";
        _history!.Apply(new UpgradeEntities(description, changes));
        UpdateCursorBoxes();
        Message($"{label}: {description.ToLowerInvariant()} ({Kinds(changes.Select(c => $"{c.Entity.Name} → {c.Name}"))}). Ctrl+Z puts them back.");
    }

    // ---- Its window ----

    /// <summary>The upgrade planner's mappers, four pairs to a row, as the game's window shows them, with a free row below.</summary>
    private void UpgradeSections(StackPanel column, PlannerView view)
    {
        var settings = UpgradeSettings.Read(view.Content);
        int last = settings.Mappers.Count == 0 ? -1 : settings.Mappers.Max(m => m.Index);
        int rows = Math.Max(4, (last + 1 + 3) / 4 + 1);
        var grid = new Grid { Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        for (int c = 0; c < 4; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            if (c < 3) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        }
        for (int r = 0; r <= rows; r++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int c = 0; c < 4; c++)
            foreach (var (text, offset) in new[] { ("From", 0), ("To", 1) })
            {
                var head = Text(text, muted: false, top: 0);
                head.FontWeight = FontWeights.SemiBold;
                head.Margin = new Thickness(2, 0, 0, 2);
                Grid.SetColumn(head, c * 3 + offset);
                grid.Children.Add(head);
            }
        var byIndex = settings.Mappers.ToDictionary(m => m.Index);
        for (int index = 0; index < rows * 4; index++)
        {
            int i = index;
            var m = byIndex.GetValueOrDefault(i);
            int row = i / 4 + 1, col = i % 4 * 3;
            ItemFilter? fromFilter = m?.FromName is { } fn ? ItemFilter.Of(fn, m.FromQuality, m.FromComparator) : null;
            var from = Slot(fromFilter is { } ff ? FilterContent(UpgradeItemIcon(m!.FromType, ff.Name!), ff) : null, true,
                _ => OpenUpgradePicker(view, i, "from", m),
                m?.FromName is null ? null : () => ChangePlanner(view, $"Cleared From {Pretty(m.FromName)}", c => UpgradeSettings.SetSide(c, i, "from", null, null, null)),
                fromFilter is { } ft ? ItemFilters.Describe(ft, Pretty) : "From: what to replace");
            var to = Slot(m?.ToName is { } tn ? UpgradeIcon(m.ToType, tn, m.ToQuality) : null, m?.FromName is not null,
                _ => OpenUpgradePicker(view, i, "to", m),
                m?.ToName is null ? null : () => ChangePlanner(view, $"Cleared To {Pretty(m.ToName)}", c => UpgradeSettings.SetSide(c, i, "to", null, null, null)),
                m?.ToName is { } tt ? Pretty(tt) + (m.ToQuality is { } tq ? $" ({tq})" : "")
                : m?.FromName is { } f && _prototypes?.Upgrades.NextUpgrade(f) is { } next ? $"To: none set, so its next upgrade, {Pretty(next)}" : "To: what replaces it");
            Grid.SetRow(from, row);
            Grid.SetColumn(from, col);
            Grid.SetRow(to, row);
            Grid.SetColumn(to, col + 1);
            grid.Children.Add(from);
            grid.Children.Add(to);
        }
        column.Children.Add(grid);
        column.Children.Add(Text("A drag replaces each From with its To; Shift+drag puts each To back to its From. A From with no To takes its next upgrade, as in the game. Settings, wires and direction stay.", muted: true));
    }

    /// <summary>A From or To slot's icon: the building's or the module's, with its quality's mark.</summary>
    private UIElement UpgradeIcon(string? type, string name, string? quality)
    {
        var grid = new Grid { Width = PickerGrid.SlotIcon, Height = PickerGrid.SlotIcon };
        grid.Children.Add(UpgradeItemIcon(type, name));
        if (quality is not null) grid.Children.Add(QualityIcon(null, quality));
        return grid;
    }

    /// <summary>The building's or the module's icon alone, else its name.</summary>
    private UIElement UpgradeItemIcon(string? type, string name)
    {
        var icon = type == "item"
            ? _prototypes?.Palette.SelectMany(g => g.Rows).SelectMany(r => r).FirstOrDefault(p => p.Module && p.Item == name)?.Icon
            : _prototypes?.Find(name)?.Icon;
        if (icon is { Count: > 0 }) return IconOf(icon, PickerGrid.SlotIcon);
        return new TextBlock { Text = Pretty(name), FontSize = 9, TextWrapping = TextWrapping.Wrap };
    }

    /// <summary>
    /// The picker for one side of a mapper. From: the palette's buildings the game lets an upgrade planner take, and its
    /// modules (any quality). To: what the rule allows for the From (itself at another quality, and its group), or for a
    /// module the other modules; at the quality picked (normal keeps the building's own).
    /// </summary>
    private void OpenUpgradePicker(PlannerView view, int index, string side, UpgradeMapper? mapper)
    {
        if (_prototypes is null) return;
        var rules = _prototypes.Upgrades;
        bool to = side == "to";
        if (to && mapper?.FromName is null) return;
        bool moduleFrom = mapper?.FromType == "item";
        var targets = to && !moduleFrom ? rules.TargetsFor(mapper!.FromName!).ToHashSet() : null;
        var groups = new List<PickerGroup>();
        foreach (var group in _prototypes.Palette)
        {
            var rows = group.Rows
                .Select(r => (IReadOnlyList<PickerEntry>)r
                    .Where(p => p.Tile is null && (to
                        ? moduleFrom ? p.Module : !p.Module && targets!.Contains(p.Entity)
                        : p.Module || rules.CanUpgrade(p.Entity)))
                    .Select(p => p.Module ? new PickerEntry("item", p.Item, p.Icon, Pretty(p.Item)) : new PickerEntry("entity", p.Entity, p.Icon, Pretty(p.Entity)))
                    .DistinctBy(p => p.Name).ToList())
                .Where(r => r.Count > 0).ToList();
            if (rows.Count > 0) groups.Add(new PickerGroup(group.Name, group.Icon, rows));
        }
        if (groups.Count == 0)
        {
            Message(to ? $"{Pretty(mapper!.FromName!)} upgrades to nothing else: only its quality changes." : "Nothing here can be upgraded.");
            return;
        }
        if (!to)
        {
            // From: "Set the filter", with the comparator and Any quality (docs/quality-filters.md §3).
            ItemFilter? held = mapper?.FromName is { } fn ? ItemFilter.Of(fn, mapper.FromQuality, mapper.FromComparator) : null;
            OpenItemFilterPicker(groups, mapper?.FromType ?? "entity", held, qualityOnly: false, (picked, type) =>
                ChangePlanner(view, $"From: {ItemFilters.Describe(picked, Pretty)}", c =>
                {
                    UpgradeSettings.SetSide(c, index, side, type, picked.Name, picked.Quality, picked.Comparator);
                    // A new From whose To the rule no longer allows loses that To.
                    if (UpgradeSettings.Read(c).Mappers.FirstOrDefault(m => m.Index == index) is { ToName: { } t } kept
                        && ((kept.ToType == "item") != (type == "item") || type == "entity" && !rules.Allowed(picked.Name!, t)))
                        UpgradeSettings.SetSide(c, index, "to", null, null, null);
                }));
            return;
        }
        string? currentName = to ? mapper?.ToName : mapper?.FromName;
        string? currentType = to ? mapper?.ToType : mapper?.FromType;
        string currentQuality = (to ? mapper?.ToQuality : null) ?? "normal";
        OpenPicker(to ? "Upgrade to" : "Upgrade from", groups,
            currentName is null ? null : (currentType ?? "entity", currentName, currentQuality), null,
            (entry, quality) =>
            {
                string? q = to && quality != "normal" ? quality : null;
                ChangePlanner(view, $"{(to ? "To" : "From")}: {Pretty(entry.Name)}", c =>
                {
                    UpgradeSettings.SetSide(c, index, side, entry.Type, entry.Name, q);
                    // A new From whose To the rule no longer allows loses that To.
                    if (!to && UpgradeSettings.Read(c).Mappers.FirstOrDefault(m => m.Index == index) is { ToName: { } t } kept
                        && ((kept.ToType == "item") != (entry.Type == "item") || entry.Type == "entity" && !rules.Allowed(entry.Name, t)))
                        UpgradeSettings.SetSide(c, index, "to", null, null, null);
                });
            }, quality: to);
    }
}
