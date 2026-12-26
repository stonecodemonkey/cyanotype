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
/// its To, in place (position, direction, settings and wires kept), and the modules its item mappers take; a right drag (the game's reverse_select)
/// downgrades, each To back to its From. One step of undo. Which To a From may have is the game's rule
/// (<see cref="UpgradeRules"/>); a pair the rule refuses, from a string, is kept but does nothing. Its window: rows of
/// four From → To pairs, as the game's.
/// </summary>
public partial class MainWindow
{
    private const string UpgradeKey = "upgrade_planner";

    /// <summary>The game's select, reverse_select and alt_select border colours for the upgrade planner: green; yellow for
    /// a right drag (downgrade); orange for Shift (cancel upgrade).</summary>
    private static readonly Color UpgradeBorder = Color.FromRgb(71, 255, 73), DowngradeBorder = Color.FromRgb(246, 255, 0),
        CancelUpgradeBorder = Color.FromRgb(239, 153, 34);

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

    /// <summary>
    /// What a box would change with the upgrade planner in hand (docs/upgrade-modules.md §5): each building, what it
    /// becomes and its module slots after. An underground belt's partner comes along, judged by the mappers on its own
    /// (§5.6); each building once.
    /// </summary>
    private List<UpgradeChange> UpgradeChoice(Rect box, bool down) =>
        _prototypes is null || _history is null ? []
        : Blueprint.GameData.UpgradeBox.Choose(_history.Blueprint, InBox(box).Entities, UpgradeSettings.Read(_heldPlanner?.Content), _prototypes, down);

    /// <summary>The box is done: each building the mappers take becomes its To (a right drag: back to its From). One step of undo.</summary>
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
        var renamed = changes.Where(c => (c.Name, c.Quality) != (c.Entity.Name, c.Entity.Quality)).ToList();
        string buildings = changes.Count == 1 ? "building" : "buildings";
        string description = renamed.Count == 0
            ? $"{(down ? "Downgraded" : "Changed")} modules in {changes.Count} {buildings}"
            : $"{(down ? "Downgraded" : "Upgraded")} {changes.Count} {buildings}";
        // Named before the edit renames them.
        string kinds = renamed.Count == 0 ? Kinds(changes.Select(c => c.Entity.Name)) : Kinds(renamed.Select(c => $"{c.Entity.Name} → {c.Name}"));
        var settings = _prototypes!.Settings;
        _history!.Apply(new UpgradeEntities(description, changes, settings.MenuKey, q => settings.Quality(q)?.Level));
        UpdateCursorBoxes();
        Message($"{label}: {description.ToLowerInvariant()} ({kinds}). Ctrl+Z puts them back.");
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
            var from = Slot(fromFilter is { } ff ? UpgradeFromContent(m!, ff) : null, true,
                _ => OpenUpgradePicker(view, i, "from", m),
                m?.FromName is null ? null : () => ChangePlanner(view, $"Cleared From {Pretty(m.FromName)}", c => UpgradeSettings.SetSide(c, i, "from", null, null, null)),
                fromFilter is { } ft ? ItemFilters.Describe(ft, Pretty) + (m!.ModuleFilter is { } mf ? $", only in {ItemFilters.Describe(mf, Pretty)}" : "") : "From: what to replace");
            var to = Slot(m?.ToName is not null ? UpgradeToContent(m) : null, m?.FromName is not null,
                _ => OpenUpgradePicker(view, i, "to", m),
                m?.ToName is null ? null : () => ChangePlanner(view, $"Cleared To {Pretty(m.ToName)}", c => UpgradeSettings.SetSide(c, i, "to", null, null, null)),
                UpgradeToTip(m));
            Grid.SetRow(from, row);
            Grid.SetColumn(from, col);
            Grid.SetRow(to, row);
            Grid.SetColumn(to, col + 1);
            grid.Children.Add(from);
            grid.Children.Add(to);
        }
        column.Children.Add(grid);
        column.Children.Add(Text("A drag replaces each From with its To; a right drag puts each To back to its From (Shift+drag, the game's cancel, has nothing to cancel in a blueprint). A From with no To takes its next upgrade, as in the game. Settings, wires and direction stay.", muted: true));
    }

    /// <summary>The slots in a part of a window, in order (for the dev flag --planner-pick).</summary>
    private static IEnumerable<System.Windows.Controls.Primitives.ToggleButton> FindSlots(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is System.Windows.Controls.Primitives.ToggleButton slot and not CheckBox) yield return slot;
            foreach (var inner in FindSlots(child)) yield return inner;
        }
    }

    /// <summary>A From or To slot's icon: the building's or the module's, with its quality's mark.</summary>
    private UIElement UpgradeIcon(string? type, string name, string? quality)
    {
        var grid = new Grid { Width = PickerGrid.SlotIcon, Height = PickerGrid.SlotIcon };
        grid.Children.Add(UpgradeItemIcon(type, name));
        if (quality is not null) grid.Children.Add(QualityIcon(null, quality));
        return grid;
    }

    /// <summary>The building's or the module's icon alone (Empty module slot's too), else its name.</summary>
    private UIElement UpgradeItemIcon(string? type, string name)
    {
        if (type == "item")
        {
            if (_prototypes?.SignalIcon("item", name) is { } layer) return LayerIcon(layer, PickerGrid.SlotIcon);
        }
        else if (_prototypes?.Find(name)?.Icon is { Count: > 0 } icon) return IconOf(icon, PickerGrid.SlotIcon);
        return new TextBlock { Text = Pretty(name), FontSize = 9, TextWrapping = TextWrapping.Wrap };
    }

    /// <summary>A module pair's From with its Entity filter's building small at the top left (§4.4).</summary>
    private UIElement UpgradeFromContent(UpgradeMapper m, ItemFilter from)
    {
        var content = FilterContent(UpgradeItemIcon(m.FromType, from.Name!), from);
        if (m.ModuleFilter is not { Name: { } building } || _prototypes?.Find(building)?.Icon is not { Count: > 0 } icon) return content;
        var grid = new Grid { Width = PickerGrid.SlotIcon, Height = PickerGrid.SlotIcon };
        grid.Children.Add(content);
        var small = IconOf(icon, PickerGrid.SlotIcon / 2);
        small.HorizontalAlignment = HorizontalAlignment.Left;
        small.VerticalAlignment = VerticalAlignment.Top;
        grid.Children.Add(small);
        return grid;
    }

    /// <summary>A module pair's To with its Count limit, ≤N, at the lower right (§4.3).</summary>
    private UIElement UpgradeToContent(UpgradeMapper m)
    {
        var content = UpgradeIcon(m.ToType, m.ToName!, m.ToQuality);
        if (m.ToType != "item" || m.ModuleLimit is not int limit) return content;
        var grid = new Grid { Width = PickerGrid.SlotIcon, Height = PickerGrid.SlotIcon };
        grid.Children.Add(content);
        grid.Children.Add(new TextBlock
        {
            Text = $"≤{limit}", FontSize = PickerGrid.SlotIcon * 0.36, FontWeight = FontWeights.Bold, Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 1, BlurRadius = 2, Opacity = 1, Color = Colors.Black },
        });
        return grid;
    }

    /// <summary>A slot's tooltip for a To.</summary>
    private string UpgradeToTip(UpgradeMapper? m)
    {
        if (m?.ToName is { } tt)
        {
            string text = Pretty(tt) + (m.ToQuality is { } tq ? $" ({tq})" : m.ToType == "item" || m.FromType != "item" ? " (normal)" : "");
            if (m.ModuleLimit is int n && m.ToType == "item") text += $", at most {n} in a building";
            if (m.ModuleSlots is { } slots)
                text += slots.All(s => s.Name is null) ? ", every module taken out"
                    : ", modules: " + string.Join(", ", slots.Select(s => s.Name is { } n2 ? Pretty(n2) + (s.Quality is { } q ? $" ({q})" : "") : "empty"));
            return text;
        }
        return m?.FromName is { } f && _prototypes?.Upgrades.NextUpgrade(f) is { } next ? $"To: none set, so its next upgrade, {Pretty(next)}, at its own quality" : "To: what replaces it";
    }

    /// <summary>The twelve modules, then Empty module slot, as the game's module pickers list them (§4.2), ten to a row;
    /// only those <paramref name="takes"/> allows when given.</summary>
    private IReadOnlyList<PickerGroup> ModuleGroups(Func<string, bool>? takes = null)
    {
        var entries = _prototypes!.Palette.SelectMany(g => g.Rows).SelectMany(r => r)
            .Where(p => p.Module && p.Item is not null && (takes?.Invoke(p.Item) ?? true))
            .DistinctBy(p => p.Item)
            .Select(p => new PickerEntry("item", p.Item!, p.Icon, Pretty(p.Item!)))
            .ToList();
        var empty = _prototypes.SignalIcon("item", UpgradeSettings.EmptyModuleSlot);
        entries.Add(new PickerEntry("item", UpgradeSettings.EmptyModuleSlot, empty is null ? [] : [empty], "Empty module slot"));
        var rows = entries.Chunk(10).Select(r => (IReadOnlyList<PickerEntry>)r.ToList()).ToList();
        var group = _prototypes.Palette.FirstOrDefault(g => g.Rows.Any(r => r.Any(p => p.Module)));
        return [new PickerGroup(group?.Name ?? "Modules", group?.Icon ?? [], rows)];
    }

    /// <summary>Every building with module slots, in the palette's groups: the Entity filter's picker (§4.4).</summary>
    private IReadOnlyList<PickerGroup> ModuleBuildingGroups()
    {
        var names = _prototypes!.WithModuleSlots.Select(e => e.Name).ToHashSet();
        var groups = new List<PickerGroup>();
        foreach (var group in _prototypes.Palette)
        {
            var rows = group.Rows
                .Select(r => (IReadOnlyList<PickerEntry>)r.Where(p => p.Tile is null && !p.Module && names.Contains(p.Entity))
                    .Select(p => new PickerEntry("entity", p.Entity, p.Icon, Pretty(p.Entity))).DistinctBy(p => p.Name).ToList())
                .Where(r => r.Count > 0).ToList();
            if (rows.Count > 0) groups.Add(new PickerGroup(group.Name, group.Icon, rows));
        }
        return groups;
    }

    /// <summary>Whether a building takes a module, by its own rules alone (no recipe is known in a planner, §4.5).</summary>
    private bool BuildingTakes(string building, string module) =>
        module == UpgradeSettings.EmptyModuleSlot
        || _prototypes?.Find(building)?.Machine is { } rules && _prototypes.Settings.Module(module) is { } m && MachineSettings.Takes(rules, m, null);

    private bool IsUpgradeModule(string? name) => name is not null && (name == UpgradeSettings.EmptyModuleSlot || _prototypes?.Settings.Module(name) is not null);

    /// <summary>
    /// The picker for one side of a mapper. From: "Set the filter" over the palette's buildings the game lets an upgrade
    /// planner take and the modules (Empty module slot last), or, with a To set, only what may map to it (§4.6); a module
    /// From has the Entity filter box (§4.4). To: "Select upgrade" over what the rule allows for the From (itself at
    /// another quality, and its group), with the Module slots box (§4.5), or for a module the modules, with the Count
    /// limit box (§4.3). A To at normal is written with no quality, which means normal.
    /// </summary>
    private void OpenUpgradePicker(PlannerView view, int index, string side, UpgradeMapper? mapper)
    {
        if (_prototypes is null) return;
        bool to = side == "to";
        if (to && mapper?.FromName is null) return;
        if (to) OpenUpgradeTo(view, index, mapper!);
        else OpenUpgradeFrom(view, index, mapper);
    }

    private void OpenUpgradeFrom(PlannerView view, int index, UpgradeMapper? mapper)
    {
        var rules = _prototypes!.Upgrades;
        bool moduleTo = mapper?.ToType == "item" && mapper.ToName is not null;
        string? buildingTo = mapper?.ToType != "item" ? mapper?.ToName : null;
        var groups = new List<PickerGroup>();
        if (moduleTo) groups.AddRange(ModuleGroups());
        else
        {
            foreach (var group in _prototypes.Palette)
            {
                var rows = group.Rows
                    .Select(r => (IReadOnlyList<PickerEntry>)r
                        .Where(p => p.Tile is null && (buildingTo is not null
                            ? !p.Module && rules.CanUpgrade(p.Entity) && rules.Allowed(p.Entity, buildingTo)
                            : p.Module || rules.CanUpgrade(p.Entity)))
                        .Select(p => p.Module ? new PickerEntry("item", p.Item, p.Icon, Pretty(p.Item)) : new PickerEntry("entity", p.Entity, p.Icon, Pretty(p.Entity)))
                        .DistinctBy(p => p.Name).ToList())
                    .Where(r => r.Count > 0).ToList();
                // Empty module slot after the modules (§4.2).
                if (buildingTo is null && rows.FindLastIndex(r => r.Any(e => e.Type == "item")) is int last and >= 0)
                {
                    var empty = _prototypes.SignalIcon("item", UpgradeSettings.EmptyModuleSlot);
                    rows[last] = [.. rows[last], new PickerEntry("item", UpgradeSettings.EmptyModuleSlot, empty is null ? [] : [empty], "Empty module slot")];
                }
                if (rows.Count > 0) groups.Add(new PickerGroup(group.Name, group.Icon, rows));
            }
        }
        if (groups.Count == 0)
        {
            Message("Nothing here can be upgraded.");
            return;
        }
        ItemFilter? held = mapper?.FromName is { } fn ? ItemFilter.Of(fn, mapper.FromQuality, mapper.FromComparator) : null;
        OpenUpgradeFromPicker(view, index, mapper, groups, held, null, mapper?.FromType ?? "entity", mapper?.ModuleFilter);
    }

    /// <summary>"Set the filter" for a From, with the Module settings box while a module is selected (§4.4).</summary>
    private void OpenUpgradeFromPicker(PlannerView view, int index, UpgradeMapper? mapper, List<PickerGroup> groups, ItemFilter? held,
        ItemFilter? start, string startType, ItemFilter? startFilter)
    {
        var rules = _prototypes!.Upgrades;
        ItemFilter? filter = startFilter;
        string? selected = (start ?? held)?.Name;
        StackPanel? content = null;
        ContentControl? slotHost = null;
        Action refresh = () => { };
        void Show()
        {
            if (content is null || slotHost is null) return;
            content.Visibility = IsUpgradeModule(selected) ? Visibility.Visible : Visibility.Collapsed;
            var slotContent = filter is { Name: { } b } f && _prototypes.Find(b)?.Icon is { Count: > 0 } icon ? FilterContent(IconOf(icon, PickerGrid.SlotIcon), f) : null;
            slotHost.Content = Slot(slotContent, true,
                _ =>
                {
                    PushPicker();
                    OpenItemFilterPicker(ModuleBuildingGroups(), "entity", filter, qualityOnly: false, (picked, _) =>
                    {
                        filter = picked;
                        Show();
                    });
                },
                () =>
                {
                    filter = null;
                    Show();
                },
                filter is { } ft ? $"Entity filter: {ItemFilters.Describe(ft, Pretty)}" : "Entity filter: any building");
            ResolvePaletteIcons();
            refresh();
        }
        var settings = new PickerSettings("", mark =>
            {
                refresh = mark;
                content = new StackPanel();
                content.Children.Add(new TextBlock { Text = "Module settings", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(new TextBlock
                {
                    Text = "Entity filter ⓘ", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0),
                    ToolTip = "Only change modules in this building.",
                });
                slotHost = new ContentControl();
                row.Children.Add(slotHost);
                content.Children.Add(row);
                Show();
                return content;
            },
            () => IsUpgradeModule(selected) && !ItemFilters.Unchanged(mapper?.ModuleFilter, filter),
            name =>
            {
                selected = name;
                Show();
            });
        OpenItemFilterPicker(groups, mapper?.FromType ?? "entity", held, qualityOnly: false, (picked, type) =>
            ChangePlanner(view, $"From: {ItemFilters.Describe(picked, Pretty)}", c =>
            {
                UpgradeSettings.SetSide(c, index, "from", type, picked.Name, picked.Quality, picked.Comparator);
                if (type == "item")
                {
                    // A filter whose building doesn't take the new module goes (§4.7).
                    var keep = filter is { Name: { } b } && picked.Name is { } module && BuildingTakes(b, module) ? filter : null;
                    UpgradeSettings.SetModuleFilter(c, index, keep);
                }
                // A new From whose To the rule no longer allows loses that To.
                if (UpgradeSettings.Read(c).Mappers.FirstOrDefault(m => m.Index == index) is { ToName: { } t } kept
                    && ((kept.ToType == "item") != (type == "item") || type == "entity" && !rules.Allowed(picked.Name!, t)))
                    UpgradeSettings.SetSide(c, index, "to", null, null, null);
            }),
            settings, start, startType);
    }

    private void OpenUpgradeTo(PlannerView view, int index, UpgradeMapper mapper)
    {
        var rules = _prototypes!.Upgrades;
        bool moduleFrom = mapper.FromType == "item";
        var current = mapper.ToName is { } tn ? (mapper.ToType ?? "entity", tn, mapper.ToQuality ?? "normal") : ((string, string, string)?)null;
        if (moduleFrom)
        {
            OpenPicker("Select upgrade", ModuleGroups(), current, null,
                (entry, quality) => ChangePlanner(view, $"To: {Pretty(entry.Name)}", c =>
                {
                    UpgradeSettings.SetSide(c, index, "to", "item", entry.Name, quality != "normal" ? quality : null);
                    UpgradeSettings.SetModuleLimit(c, index, _upgradeLimit);
                }),
                settings: CountLimitBox(mapper.ModuleLimit), start: current);
            return;
        }
        var targets = rules.TargetsFor(mapper.FromName!).ToHashSet();
        var groups = new List<PickerGroup>();
        foreach (var group in _prototypes.Palette)
        {
            var rows = group.Rows
                .Select(r => (IReadOnlyList<PickerEntry>)r.Where(p => p.Tile is null && !p.Module && targets.Contains(p.Entity))
                    .Select(p => new PickerEntry("entity", p.Entity, p.Icon, Pretty(p.Entity))).DistinctBy(p => p.Name).ToList())
                .Where(r => r.Count > 0).ToList();
            if (rows.Count > 0) groups.Add(new PickerGroup(group.Name, group.Icon, rows));
        }
        if (groups.Count == 0)
        {
            Message($"{Pretty(mapper.FromName!)} upgrades to nothing else: only its quality changes.");
            return;
        }
        var box = ModuleSlotsBox(mapper, mapper.ToName ?? mapper.FromName!);
        OpenPicker("Select upgrade", groups, current, null,
            (entry, quality) => ChangePlanner(view, $"To: {Pretty(entry.Name)}", c =>
            {
                UpgradeSettings.SetSide(c, index, "to", entry.Type, entry.Name, quality != "normal" ? quality : null);
                UpgradeSettings.SetModuleSlots(c, index, box.Slots(entry.Name));
            }),
            settings: box.Settings, start: current);
    }

    /// <summary>The Count limit the module To's box shows (null: unticked), read when the picker takes.</summary>
    private int? _upgradeLimit;

    /// <summary>A module To's Module settings box (§4.3): Count limit, a slider from 1 to the most module slots, at the
    /// most when first ticked, a number box.</summary>
    private PickerSettings CountLimitBox(int? limit)
    {
        _upgradeLimit = limit;
        int most = Math.Max(1, _prototypes!.MostModuleSlots);
        return new PickerSettings("", mark =>
        {
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock { Text = "Module settings", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
            var row = new DockPanel();
            var tick = new CheckBox
            {
                Content = "Count limit ⓘ", IsChecked = limit is not null, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0),
                ToolTip = "The maximum number of modules of this type in one machine.",
            };
            var number = new TextBox { Width = 60, Text = (limit ?? most).ToString(), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            var slider = new Slider
            {
                Minimum = 1, Maximum = most, Value = Math.Clamp(limit ?? most, 1, most), Width = 160, VerticalAlignment = VerticalAlignment.Center,
                IsSnapToTickEnabled = true, TickFrequency = 1, TickPlacement = System.Windows.Controls.Primitives.TickPlacement.TopLeft,
            };
            void Enable()
            {
                slider.IsEnabled = number.IsEnabled = tick.IsChecked == true;
            }
            tick.Click += (_, _) =>
            {
                _upgradeLimit = tick.IsChecked == true ? (int)slider.Value : null;
                Enable();
                mark();
            };
            slider.ValueChanged += (_, _) =>
            {
                number.Text = ((int)slider.Value).ToString();
                if (tick.IsChecked == true) _upgradeLimit = (int)slider.Value;
                mark();
            };
            number.TextChanged += (_, _) =>
            {
                if (int.TryParse(number.Text.Trim(), out int n) && n >= 1 && tick.IsChecked == true)
                {
                    _upgradeLimit = n;
                    if (n <= most) slider.Value = n;
                    mark();
                }
            };
            Enable();
            DockPanel.SetDock(tick, Dock.Left);
            DockPanel.SetDock(number, Dock.Right);
            row.Children.Add(tick);
            row.Children.Add(number);
            row.Children.Add(slider);
            panel.Children.Add(row);
            return panel;
        }, () => _upgradeLimit != limit);
    }

    /// <summary>A building To's Entity settings box (§4.5), and the slots it would write for a To.</summary>
    private sealed record SlotsBox(PickerSettings Settings, Func<string, IReadOnlyList<(string?, string?)>?> Slots);

    /// <summary>
    /// The Module slots box: the checkbox, then one slot for each of the selected To's module slots, each opening the
    /// module picker for what that building takes (Empty module slot last empties it; a right click too). Hidden for a
    /// To with no module slots. Picking a module ticks the box.
    /// </summary>
    private SlotsBox ModuleSlotsBox(UpgradeMapper mapper, string firstTo)
    {
        var original = mapper.ModuleSlots;
        bool ticked = original is not null;
        var slots = original?.ToList() ?? [];
        string to = firstTo;
        StackPanel? content = null;
        CheckBox? tick = null;
        WrapPanel? row = null;
        Action refresh = () => { };
        int Count(string name) => _prototypes?.Find(name) is { } info ? Prototypes.ModuleSlots(info) : 0;
        // Fitted to a To: cut or padded to its slots, and a module it refuses emptied (§4.7).
        List<(string?, string?)> Fit(string name)
        {
            int n = Count(name);
            var fitted = new List<(string?, string?)>();
            for (int k = 0; k < n; k++)
                fitted.Add(k < slots.Count && slots[k].Item1 is { } m && BuildingTakes(name, m) ? slots[k] : (null, null));
            return fitted;
        }
        void Show()
        {
            if (content is null || row is null || tick is null) return;
            int n = Count(to);
            content.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed;
            slots = Fit(to);
            tick.IsChecked = ticked;
            row.Children.Clear();
            for (int k = 0; k < n; k++)
            {
                int slot = k;
                var (name, quality) = slots[k];
                var icon = name is not null
                    ? UpgradeIcon("item", name, quality)
                    : _prototypes?.SignalIcon("item", UpgradeSettings.EmptyModuleSlot) is { } e ? LayerIcon(e, PickerGrid.SlotIcon) : null;
                row.Children.Add(Slot(icon, true,
                    _ =>
                    {
                        PushPicker();
                        var currentSlot = name is { } cn ? ("item", cn, quality ?? "normal") : ("item", UpgradeSettings.EmptyModuleSlot, "normal");
                        OpenPicker("Select a module", ModuleGroups(m => BuildingTakes(to, m)), currentSlot, null, (entry, q) =>
                        {
                            slots[slot] = entry.Name == UpgradeSettings.EmptyModuleSlot ? (null, null) : (entry.Name, q == "normal" ? null : q);
                            ticked = true;
                            Show();
                        }, selectFirst: true);
                    },
                    () =>
                    {
                        slots[slot] = (null, null);
                        Show();
                    },
                    name is null ? "Empty module slot" : Pretty(name) + (quality is { } tq ? $" ({tq})" : "")));
            }
            ResolvePaletteIcons();
            refresh();
        }
        var settings = new PickerSettings("", mark =>
            {
                refresh = mark;
                content = new StackPanel();
                content.Children.Add(new TextBlock { Text = "Entity settings", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
                tick = new CheckBox { Content = "Module slots ⓘ", ToolTip = "Set the modules installed in the upgraded entity.", Margin = new Thickness(0, 0, 0, 6) };
                tick.Click += (_, _) =>
                {
                    ticked = tick.IsChecked == true;
                    refresh();
                };
                content.Children.Add(tick);
                row = new WrapPanel();
                content.Children.Add(row);
                Show();
                return content;
            },
            () =>
            {
                var now = ticked && Count(to) > 0 ? Fit(to) : null;
                if ((now is null) != (original is null)) return true;
                return now is not null && !now.SequenceEqual(Fit2(original!, Count(to)));
            },
            name =>
            {
                if (name is null) return;
                to = name;
                Show();
            });
        static List<(string?, string?)> Fit2(IReadOnlyList<(string?, string?)> list, int n) =>
            Enumerable.Range(0, n).Select(k => k < list.Count ? list[k] : (null, null)).ToList();
        return new SlotsBox(settings, name => ticked && Count(name) > 0 ? Fit(name) : null);
    }
}
