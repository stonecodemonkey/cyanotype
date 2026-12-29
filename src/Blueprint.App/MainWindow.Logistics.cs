using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// Logistic requests in the building windows (m4-design §4.7, §5.5, §5.6): the section block with its headers,
/// request slots and "Add section"; the request editor ("Set request"); Change logistic group; the requester's and
/// buffer's checkboxes and trash slots; the storage chest's filter; the roboport's robot slots. A group is shared
/// within one blueprint: an edit to a grouped section's requests is written to every section with that name, as
/// one step of undo.
/// </summary>
public partial class MainWindow
{
    // ---- The parts of the chest's and roboport's columns ----

    /// <summary>The requester's and buffer's part (§5.5): Logistic requests, its checkboxes, the sections and trash slots.</summary>
    private void RequestChestPart(StackPanel column, BlueprintEntity entity, LogisticInfo logistic)
    {
        column.Children.Add(Rule());
        column.Children.Add(Heading("Logistic requests"));
        column.Children.Add(RequestFlag(entity, "Trash unrequested", "trash_not_requested"));
        if (logistic.Mode == "requester") column.Children.Add(RequestFlag(entity, "Request from buffer chests", "request_from_buffers"));
        column.Children.Add(SectionsBlock(entity, robotsOnly: false));
        if (logistic.TrashSlots > 0)
        {
            column.Children.Add(Heading("Trash slots", top: 10));
            column.Children.Add(StillSlots(logistic.TrashSlots, logistic.TrashSlots, "\uE74D"));
        }
    }

    /// <summary>The storage chest's part (§5.5): Logistic filters and its one filter slot, written as one section.</summary>
    private void StorageFilterPart(StackPanel column, BlueprintEntity entity, LogisticInfo logistic)
    {
        column.Children.Add(Rule());
        column.Children.Add(Heading("Logistic filters"));
        var filters = Requests.Read(entity.Json).FirstOrDefault()?.Filters ?? new Dictionary<int, RequestFilter>();
        var row = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        for (int slot = 1; slot <= Math.Max(1, logistic.FilterSlots); slot++)
        {
            int at = slot;
            var filter = filters.GetValueOrDefault(slot);
            row.Children.Add(Slot(filter is null ? null : QualityIcon(_prototypes?.SignalIcon("item", filter.Name), filter.Quality), true,
                _ => OpenItemPicker("Select an item", filter?.Name, filter?.Quality ?? "normal", selectFirst: true, pick: (name, quality) =>
                    Change(entity, $"Set {Pretty(entity.Name)}'s filter to {Pretty(name)}", e =>
                        Requests.SetFilter(e.Json, 0, at, name, quality, "=", 1, null, ImportFrom(name)))),
                () => { if (filter is not null) Change(entity, $"Cleared {Pretty(entity.Name)}'s filter", e => Requests.ClearFilter(e.Json, 0, at)); },
                filter is null ? "Filter" : Pretty(filter.Name)));
        }
        column.Children.Add(row);
    }

    /// <summary>The roboport's main column after its picture (§5.6): robot and repair-pack slots, still, then Robot requests.</summary>
    private void RoboportSections(StackPanel column, BlueprintEntity entity, LogisticInfo logistic)
    {
        column.Children.Add(StillSlots(PickerGrid.Columns, logistic.RobotSlots, null));
        column.Children.Add(Rule());
        column.Children.Add(StillSlots(PickerGrid.Columns, logistic.MaterialSlots, null));
        column.Children.Add(Rule());
        var heading = new StackPanel { Orientation = Orientation.Horizontal };
        heading.Children.Add(Heading("Robot requests", top: 0));
        heading.Children.Add(new TextBlock
        {
            Text = "\uE946", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 11, Margin = new Thickness(5, 2, 0, 0),
            Foreground = (Brush)FindResource("InfoBrush"), VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "Requests worker robots from other roboports to station in this roboport.",
        });
        column.Children.Add(heading);
        column.Children.Add(SectionsBlock(entity, robotsOnly: true));
    }

    private TextBlock Heading(string text, double top = 0) => new()
    {
        Text = text, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, top, 0, 4),
        Foreground = (Brush)FindResource("TextBrush"),
    };

    private FrameworkElement RequestFlag(BlueprintEntity entity, string label, string key)
    {
        var box = new CheckBox { Content = label, IsChecked = Requests.Flag(entity.Json, key), Margin = new Thickness(0, 2, 0, 2) };
        box.Click += (_, _) => Change(entity, $"{(box.IsChecked == true ? "Ticked" : "Cleared")} {label}", e => Requests.SetFlag(e.Json, key, box.IsChecked == true));
        return box;
    }

    /// <summary>A row of ten still slots, the first <paramref name="usable"/> plain and the rest greyed, with a faint glyph.</summary>
    private FrameworkElement StillSlots(int count, int usable, string? glyph)
    {
        var panel = new WrapPanel { Width = PickerGrid.Columns * PickerGrid.Slot, HorizontalAlignment = HorizontalAlignment.Left };
        for (int i = 0; i < count; i++)
            panel.Children.Add(new Border
            {
                Style = (Style)FindResource("PickerEmptySlot"), Opacity = i < usable ? 1 : 0.35,
                Child = glyph is null || i >= usable ? null : new TextBlock
                {
                    Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 14, Opacity = 0.35,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Foreground = (Brush)FindResource("TextBrush"),
                },
            });
        return panel;
    }

    // ---- §4.7 The section block ----

    /// <summary>
    /// The sections in their frame, with "Add section" under them. <paramref name="lead"/> sits at the top of the
    /// frame (the pad's "Controlled by circuit network", the hub's "Requests for construction"); <paramref name="orbital"/>
    /// opens the hub's "Set orbital request" in place of Set request.
    /// </summary>
    private FrameworkElement SectionsBlock(BlueprintEntity entity, bool robotsOnly, FrameworkElement? lead = null, bool orbital = false, bool signals = false,
        bool noneIsNone = false)
    {
        var sections = Requests.Read(entity.Json);
        // A building that came with none (an older blueprint) shows one empty section, written once a slot is set; a
        // vehicle with none had its sections deleted, and shows only Add section (vehicles.md §8.4).
        if (sections.Count == 0 && !noneIsNone) sections = [new RequestSection(0, null, 1, true, new Dictionary<int, RequestFilter>())];
        var block = new StackPanel();
        if (lead is not null) block.Children.Add(lead);
        foreach (var section in sections)
        {
            block.Children.Add(SectionHeader(entity, section));
            block.Children.Add(SectionSlots(entity, section, robotsOnly, orbital, signals));
        }
        var add = new Button { Content = "Add section", Margin = new Thickness(0, 4, 0, 0), Padding = new Thickness(6, 4, 6, 4), HorizontalAlignment = HorizontalAlignment.Stretch };
        add.Click += (_, _) => Change(entity, $"Added a section to {Pretty(entity.Name)}", e =>
        {
            if (signals && Requests.Sections(e.Json) is null) Requests.CombinatorSections(e.Json); // a combinator's go in its control_behavior
            if (!noneIsNone && Requests.Sections(e.Json) is not { Count: > 0 }) Requests.AddSection(e.Json); // the shown empty section becomes real first
            Requests.AddSection(e.Json);
        });
        block.Children.Add(add);
        return new Border { Style = (Style)FindResource("SectionsFrame"), Child = block, Width = PickerGrid.Columns * PickerGrid.Slot + 6, HorizontalAlignment = HorizontalAlignment.Left };
    }

    /// <summary>A section's header: active, "N × " and the group name (or "[No group assigned]"), the pencil, delete.</summary>
    private FrameworkElement SectionHeader(BlueprintEntity entity, RequestSection section)
    {
        var bar = new DockPanel();
        var active = new CheckBox { IsChecked = section.Active, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), ToolTip = "Active" };
        active.Click += (_, _) => Change(entity, $"{(active.IsChecked == true ? "Turned on" : "Turned off")} a section of {Pretty(entity.Name)}",
            e => Requests.SetActive(e.Json, section.Position, active.IsChecked == true));
        DockPanel.SetDock(active, Dock.Left);
        bar.Children.Add(active);

        var delete = new Button { Style = (Style)FindResource("DangerButton"), ToolTip = "Delete the section" };
        delete.Click += (_, _) => Change(entity, $"Deleted a section of {Pretty(entity.Name)}", e =>
        {
            if (Requests.Sections(e.Json) is null) Requests.AddSection(e.Json);
            Requests.DeleteSection(e.Json, section.Position);
        });
        DockPanel.SetDock(delete, Dock.Right);
        bar.Children.Add(delete);

        string prefix = section.Multiplier != 1 ? Requests.MultiplierText(section.Multiplier) + " × " : "";
        var name = RichName(prefix + (section.Group ?? "[No group assigned]"));
        name.FontWeight = FontWeights.SemiBold;
        var pencil = new Button { Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE70F", Width = 22, Height = 22, Margin = new Thickness(6, 0, 0, 0), ToolTip = "Change logistic group" };
        pencil.Click += (_, _) => OpenGroupWindow(pencil, entity, section);
        var title = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        title.Children.Add(name);
        title.Children.Add(pencil);
        bar.Children.Add(title);
        return new Border { Style = (Style)FindResource("SectionHeader"), Child = bar };
    }

    /// <summary>
    /// A section's slots, ten to a row: the rows its last request needs, one more when a request sits in a row's
    /// last slot, at least one. A click opens Set request; a right click clears the slot.
    /// </summary>
    private FrameworkElement SectionSlots(BlueprintEntity entity, RequestSection section, bool robotsOnly, bool orbital, bool signals = false)
    {
        int last = section.Filters.Count == 0 ? 0 : section.Filters.Keys.Max();
        int rows = Math.Max(1, (last + PickerGrid.Columns - 1) / PickerGrid.Columns + (last > 0 && last % PickerGrid.Columns == 0 ? 1 : 0));
        var panel = new WrapPanel { Width = PickerGrid.Columns * PickerGrid.Slot };
        for (int slot = 1; slot <= rows * PickerGrid.Columns; slot++)
        {
            int at = slot;
            var filter = section.Filters.GetValueOrDefault(slot);
            panel.Children.Add(Slot(filter is null ? null : RequestContent(filter), true,
                _ =>
                {
                    if (signals) ConstantSlotClicked(entity, section.Position, at, filter);
                    else OpenRequestEditor(entity, section.Position, at, filter, robotsOnly, orbital);
                },
                () => { if (filter is not null) ChangeSection(entity, section.Position, $"Cleared a request of {Pretty(entity.Name)}", json => Requests.ClearFilter(json, section.Position, at)); },
                filter is null ? null : RequestTip(filter)));
        }
        return panel;
    }

    /// <summary>A request in its slot: the item with its quality mark, the count at the bottom right, the maximum above it.</summary>
    private UIElement RequestContent(RequestFilter filter)
    {
        var grid = new Grid { Width = PickerGrid.SlotIcon, Height = PickerGrid.SlotIcon };
        // The marks by the filters' rule (quality-filters §5): the any-quality mark at Any quality, a comparator when not "=".
        var marks = new ItemFilter(filter.Name, filter.Comparator is null ? null : filter.Quality ?? "normal", filter.Comparator);
        grid.Children.Add(FilterContent(_prototypes?.SignalIcon(filter.Type, filter.Name) is { } icon ? LayerIcon(icon, PickerGrid.SlotIcon) : null, marks));
        var numbers = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, -3, -4) };
        if (filter.MaxCount is { } max) numbers.Children.Add(SlotNumber(ConstantText(max)));
        numbers.Children.Add(SlotNumber(ConstantText(filter.Count)));
        grid.Children.Add(numbers);
        return grid;
    }

    private static TextBlock SlotNumber(string text) => new()
    {
        Text = text, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right,
        LineHeight = 11, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 1, BlurRadius = 2, Opacity = 1, Color = Colors.Black },
    };

    private static string RequestTip(RequestFilter f) =>
        Pretty(f.Name) + (f.Comparator is null ? " (any quality)" : f.Quality is null or "normal" && f.Comparator == "=" ? "" : $" ({f.Comparator} {f.Quality})")
        + $": {f.Count}" + (f.MaxCount is { } m ? $" to {m}" : "") + (f.ImportFrom is { } p ? $", from {Pretty(p)}" : "");

    private string ImportFrom(string item) => _prototypes?.Settings.Item(item)?.ImportFrom ?? "nauvis";

    /// <summary>The blueprint's buildings that share this one's logistic groups: roboports' are apart from all others'.</summary>
    private List<BlueprintEntity> SharingGroups(BlueprintEntity entity) =>
        _history is null ? [] : LogisticGroups.SharedWith(_prototypes, _history.Blueprint.Entities, entity);

    /// <summary>
    /// One step of undo on a section's requests: the edit to this section, then, for a grouped one, its requests
    /// copied to every other section in the blueprint with that name (a group is shared within one blueprint).
    /// </summary>
    private void ChangeSection(BlueprintEntity entity, int position, string description, Action<JsonObject> edit)
    {
        if (_history is null) return;
        string? group = Requests.Read(entity.Json).FirstOrDefault(s => s.Position == position)?.Group;
        var others = group is null ? [] : SharingGroups(entity).Where(e => e.Json != entity.Json && Requests.InGroup([e.Json], group).Any()).ToList();
        var change = new ChangeEntities(description, [entity, .. others], KeepVehicleKeys(e =>
        {
            if (e.Json == entity.Json) edit(e.Json);
            if (group is null) return;
            var filters = Requests.FiltersOf(entity.Json, position);
            foreach (var (_, at) in Requests.InGroup([e.Json], group).ToList())
                if (!(e.Json == entity.Json && at == position)) Requests.SetFilters(e.Json, at, filters);
        }));
        if (!change.IsEmpty) _history.Apply(change);
    }

    // ---- Set request ----

    private const int RequestSteps = 10; // the slider's everyday range: 0 to 10 stacks; past the last, no maximum

    /// <summary>
    /// "Set request" (§4.7): the item grid (robots only on the roboport), the items already in the section tinted
    /// at the pressed quality, the quality comparator and quality row, then minimum, slider and maximum and the
    /// check. A click selects; the check writes the slot and closes (one step of undo; nothing when unchanged).
    /// </summary>
    private void OpenRequestEditor(BlueprintEntity entity, int position, int slot, RequestFilter? current, bool robotsOnly, bool orbital = false)
    {
        if (_prototypes is null) return;
        var settings = _prototypes.Settings;
        var section = Requests.Read(entity.Json).FirstOrDefault(s => s.Position == position);
        var taken = section?.Filters.Values.Where(f => f.Index != slot).Select(f => (f.Name, f.Comparator is null ? "*" : f.Quality ?? "normal")).ToHashSet() ?? [];
        string? selected = current?.Name;
        bool anyQuality = current is not null && current.Comparator is null && current.Quality is null;
        string comparator = current?.Comparator ?? "=";
        // The hub's rows (m4-design-space §3): custom minimum payload, import planet, request_from.
        string? importFrom = current?.ImportFrom;
        string requestFrom = current?.RequestFrom ?? "planet";

        _pickerIcons.Clear();
        var grid = new PickerGrid((icon, size) => PaletteIcon(icon, size, _pickerIcons), ResolvePaletteIcons, PickerGridRows, settings.Qualities, check: false)
        {
            Current = selected is null ? null : ("item", selected),
            Quality = current?.Quality ?? "normal",
            NoQuality = anyQuality, // at Any quality no quality is pressed, as "Set the filter" (quality-filters §3)
        };
        grid.Tinted = e => taken.Contains((e.Name, anyQuality ? "*" : grid.Quality));

        var comparators = ComparatorBox();
        var minBox = new TextBox { Width = 70, VerticalContentAlignment = VerticalAlignment.Center, Text = current?.Count.ToString(CultureInfo.InvariantCulture) ?? "" };
        var maxBox = new TextBox { Width = 70, VerticalContentAlignment = VerticalAlignment.Center, Text = current?.MaxCount?.ToString(CultureInfo.InvariantCulture) ?? "inf." };
        var check = new Button { Style = (Style)FindResource("PaletteCheck"), Content = "\uE73E", ToolTip = "Set the request", Margin = new Thickness(8, 0, 0, 0) };
        int Stack() => selected is null ? 1 : Math.Max(1, settings.Item(selected)?.StackSize ?? 1);
        int? Parse(string text) => int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v >= 0 ? v : null;
        var slider = new RangeSlider(RequestSteps + 1, 0, RequestSteps + 1) { Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };

        void FillComparators()
        {
            // While the minimum is above 0, only "=" and any quality (the API's LogisticFilter.min).
            bool limited = (Parse(minBox.Text) ?? 0) > 0;
            string[] allowed = limited ? ["="] : Comparators;
            if (!anyQuality && !allowed.Contains(comparator)) comparator = "=";
            FillComparatorBox(comparators, allowed, anyQuality ? null : comparator);
            comparators.ToolTip = limited
                ? "With a minimum above 0, the game allows only Any quality or \"=\" (no quality ranges). Set the minimum to 0 for the others."
                : "Quality comparator";
        }
        void SyncSlider()
        {
            int stack = Stack();
            int low = Math.Min(RequestSteps, (Parse(minBox.Text) ?? 0) / stack);
            int high = Parse(maxBox.Text) is { } m ? Math.Min(RequestSteps, (m + stack - 1) / stack) : RequestSteps + 1;
            slider.Set(low, high);
        }
        void Refresh()
        {
            check.IsEnabled = selected is not null;
            grid.Mark();
        }
        comparators.SelectionChanged += (_, _) =>
        {
            if (!TryChosenComparator(comparators, out string? c)) return;
            anyQuality = c is null;
            if (c is not null)
            {
                comparator = c;
                if (grid.NoQuality) grid.Quality = "normal"; // a comparator with no quality pressed presses normal
            }
            grid.NoQuality = anyQuality;
            Refresh();
        };
        slider.Moved += (low, high) =>
        {
            int stack = Stack();
            minBox.Text = (low * stack).ToString(CultureInfo.InvariantCulture);
            maxBox.Text = high > RequestSteps ? "inf." : (high * stack).ToString(CultureInfo.InvariantCulture);
        };
        slider.Committed += (_, _) => FillComparators();
        minBox.LostKeyboardFocus += (_, _) => { FillComparators(); SyncSlider(); };
        maxBox.LostKeyboardFocus += (_, _) => SyncSlider();
        grid.QualityPressed += _ =>
        {
            // Pressing a quality at Any quality chooses "=" with it, as "Set the filter" (quality-filters §3).
            if (anyQuality)
            {
                anyQuality = false;
                comparator = "=";
                FillComparators();
            }
            Refresh();
        };
        grid.Clicked += entry =>
        {
            bool changed = selected != entry.Name;
            selected = entry.Name;
            grid.Current = ("item", entry.Name);
            if (changed && (current is null || current.Name != entry.Name)) importFrom = ImportFrom(entry.Name);
            // A new request's minimum starts at a stack (the user, 2026-12-23).
            if (changed && current is null)
            {
                minBox.Text = Stack().ToString(CultureInfo.InvariantCulture);
                FillComparators();
            }
            SyncSlider();
            Refresh();
        };
        CheckBox? payload = null;
        TextBox? payloadBox = null;
        void Commit()
        {
            if (selected is null) return;
            int min = Parse(minBox.Text) ?? 0;
            int? max = Parse(maxBox.Text);
            if (max is { } m && m < min) max = min;
            string item = selected;
            var extras = orbital ? new OrbitalFields(payload?.IsChecked == true ? Parse(payloadBox!.Text) ?? 0 : null, importFrom ?? ImportFrom(item), requestFrom) : null;
            ChangeSection(entity, position, $"Requested {Pretty(item)} in {Pretty(entity.Name)}", json =>
                Requests.SetFilter(json, position, slot, item, anyQuality ? null : grid.Quality, anyQuality ? null : comparator, min, max, ImportFrom(item), extras));
            ClosePicker();
        }
        check.Click += (_, _) => Commit();
        foreach (var box in new[] { minBox, maxBox })
            box.KeyDown += (_, e) =>
            {
                if (e.Key != Key.Enter) return;
                e.Handled = true;
                Commit();
            };
        grid.SetQualityLead(comparators);

        var counts = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        DockPanel.SetDock(check, Dock.Right);
        DockPanel.SetDock(maxBox, Dock.Right);
        DockPanel.SetDock(minBox, Dock.Left);
        if (!orbital) counts.Children.Add(check);
        counts.Children.Add(maxBox);
        counts.Children.Add(minBox);
        counts.Children.Add(slider);
        var body = new DockPanel();
        if (orbital)
        {
            var extras = OrbitalRows(check, current, () => selected, Stack, () => importFrom, p => importFrom = p, () => requestFrom, r => requestFrom = r);
            payload = extras.Payload;
            payloadBox = extras.Box;
            DockPanel.SetDock(extras.Panel, Dock.Bottom);
            body.Children.Add(extras.Panel);
        }
        DockPanel.SetDock(counts, Dock.Bottom);
        body.Children.Add(counts);
        body.Children.Add(grid);

        _picker = grid;
        PickerHost.Content = body;
        PickerTitle.Text = orbital ? "Set orbital request" : "Set request";
        PickerOffset.X = PickerOffset.Y = 0;
        PickerSearchButton.IsChecked = false;
        PickerSearch.Visibility = Visibility.Collapsed;
        PickerSearch.Text = "";
        PickerPanel.Visibility = Visibility.Visible;
        grid.SetGroups(PickerGrid.From(_prototypes.Signals.Groups, s => s.Type == "item" && (!robotsOnly || settings.Item(s.Name)?.Robot == true)));
        FillComparators();
        SyncSlider();
        Refresh();
        Keyboard.Focus(this);
    }

    /// <summary>
    /// Set orbital request's rows under the counts (orbital-request.png): Custom minimum payload with its slider and
    /// box (<c>minimum_delivery_count</c>, written only while ticked), then Import from: the planet slot
    /// (<c>import_from</c>) and Planet / Platforms / All (<c>request_from</c>), with the check at the right.
    /// </summary>
    private (FrameworkElement Panel, CheckBox Payload, TextBox Box) OrbitalRows(Button check, RequestFilter? current, Func<string?> selected, Func<int> stack,
        Func<string?> getImport, Action<string?> setImport, Func<string> getFrom, Action<string> setFrom)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        var payload = new CheckBox { Content = "Custom minimum payload", IsChecked = current?.MinimumDelivery is not null };
        panel.Children.Add(payload);
        var box = new TextBox { Width = 70, VerticalContentAlignment = VerticalAlignment.Center, Text = (current?.MinimumDelivery ?? 0).ToString(CultureInfo.InvariantCulture) };
        var bar = new Slider { Minimum = 0, Maximum = RequestSteps, TickFrequency = 1, IsSnapToTickEnabled = true, TickPlacement = TickPlacement.BottomRight, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        bool syncing = false;
        void SyncBar()
        {
            syncing = true;
            bar.Value = int.TryParse(box.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? Math.Min(RequestSteps, v / Math.Max(1, stack())) : 0;
            syncing = false;
        }
        bar.ValueChanged += (_, _) => { if (!syncing) box.Text = ((int)bar.Value * stack()).ToString(CultureInfo.InvariantCulture); };
        box.LostKeyboardFocus += (_, _) => SyncBar();
        void Enable() => bar.IsEnabled = box.IsEnabled = payload.IsChecked == true;
        payload.Click += (_, _) => Enable();
        Enable();
        SyncBar();
        var payloadRow = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        DockPanel.SetDock(box, Dock.Right);
        payloadRow.Children.Add(box);
        payloadRow.Children.Add(bar);
        panel.Children.Add(payloadRow);

        var import = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        DockPanel.SetDock(check, Dock.Right);
        check.VerticalAlignment = VerticalAlignment.Bottom;
        import.Children.Add(check);
        ToggleButton? planet = null;
        UIElement? PlanetContent() => getImport() is { } p && _prototypes?.SignalIcon("space-location", p) is { } icon ? QualityIcon(icon, null) : null;
        planet = Slot(PlanetContent(), true, _ => OpenPlanetList(planet!, p =>
        {
            setImport(p);
            planet!.Content = PlanetContent();
            planet.ToolTip = PlanetTip();
            ResolvePaletteIcons();
        }));
        string PlanetTip() => getImport() is { } p ? "Import from " + (_prototypes?.FindSurface(p)?.Title ?? Pretty(p)) : "Import from";
        planet.ToolTip = PlanetTip();
        planet.VerticalAlignment = VerticalAlignment.Top;
        DockPanel.SetDock(planet, Dock.Left);
        import.Children.Add(planet);
        var right = new StackPanel { Margin = new Thickness(8, 0, 0, 0) };
        right.Children.Add(new TextBlock { Text = "Import from", Foreground = (Brush)FindResource("MutedForegroundBrush") });
        var radios = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
        string group = "request-from-" + Guid.NewGuid().ToString("N");
        foreach (var (label, value) in new[] { ("Planet", "planet"), ("Platforms", "platforms"), ("All", "all") })
        {
            var radio = new RadioButton { Content = label, GroupName = group, IsChecked = getFrom() == value, Margin = new Thickness(0, 0, 12, 0) };
            radio.Checked += (_, _) => setFrom(value);
            radios.Children.Add(radio);
        }
        right.Children.Add(radios);
        import.Children.Add(right);
        panel.Children.Add(import);
        return (panel, payload, box);
    }

    /// <summary>The planets, in the game's order, in a list beside the import slot; a click picks one.</summary>
    private void OpenPlanetList(FrameworkElement anchor, Action<string> pick)
    {
        if (_prototypes is null) return;
        var popup = new Popup { PlacementTarget = anchor, Placement = PlacementMode.Right, StaysOpen = false, AllowsTransparency = true, HorizontalOffset = 6 };
        var list = new StackPanel { Width = 200 };
        foreach (var surface in _prototypes.Surfaces.Where(s => !s.Platform))
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent, Cursor = Cursors.Hand };
            if (_prototypes.SignalIcon("space-location", surface.Name) is { } icon) row.Children.Add(LayerIcon(icon, 24));
            row.Children.Add(new TextBlock { Text = surface.Title, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            string name = surface.Name;
            row.MouseLeftButtonUp += (_, _) => { popup.IsOpen = false; pick(name); };
            row.MouseEnter += (_, _) => row.Background = (Brush)FindResource("HoverBrush");
            row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
            list.Children.Add(new Border { Padding = new Thickness(6, 3, 6, 3), Child = row });
        }
        var frame = new Border
        {
            Background = (Brush)FindResource("NormalBrush"), BorderBrush = (Brush)FindResource("NormalBorderBrush"), BorderThickness = new Thickness(1),
            Padding = new Thickness(0, 4, 0, 4), Child = list,
        };
        TextElement.SetFontFamily(frame, FontFamily);
        TextElement.SetFontSize(frame, FontSize);
        TextElement.SetForeground(frame, (Brush)FindResource("TextBrush"));
        popup.Child = frame;
        popup.IsOpen = true;
        ResolvePaletteIcons();
    }

    // ---- Change logistic group ----

    /// <summary>
    /// Change logistic group (§4.7), beside the pencil: the name box, × and the multiplier, Enter; then the list of
    /// the blueprint's groups, each with its count and delete. Enter writes the name and multiplier to this section;
    /// a name that exists joins that group, copying its requests from the first other section that has it.
    /// </summary>
    private void OpenGroupWindow(FrameworkElement anchor, BlueprintEntity entity, RequestSection section)
    {
        if (_history is null) return;
        var all = SharingGroups(entity).Select(e => e.Json).ToList();
        var groups = Requests.Groups(all);
        // The save's groups of this building's kind, not in this blueprint (docs/world-export.md §2).
        var world = CurrentWorld();
        var worlds = (world?.LogisticGroups ?? []).Where(g => g.Roboport == LogisticGroups.IsRoboport(_prototypes, entity) && !groups.Any(m => m.Name == g.Name))
            .DistinctBy(g => g.Name).OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        var popup = new Popup { PlacementTarget = anchor, Placement = PlacementMode.Right, StaysOpen = false, AllowsTransparency = true, HorizontalOffset = 8 };

        var name = new TextBox { Text = section.Group ?? "", Width = 190, VerticalContentAlignment = VerticalAlignment.Center };
        var times = new TextBox { Text = Requests.MultiplierText(section.Multiplier), Width = 46, VerticalContentAlignment = VerticalAlignment.Center };
        var enter = new Button { Style = (Style)FindResource("PaletteCheck"), Content = "\uE751", ToolTip = "Set the group", Margin = new Thickness(6, 0, 0, 0) };
        double Multiplier() => double.TryParse(times.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double m) && m > 0 ? m : section.Multiplier;

        void Join(string? group, double multiplier)
        {
            popup.IsOpen = false;
            var filters = Requests.JoinFilters(all, entity.Json, section.Position, group, worlds.FirstOrDefault(g => g.Name == group)?.Filters);
            Change(entity, string.IsNullOrEmpty(group) ? $"Took a section of {Pretty(entity.Name)} out of its group" : $"Put a section of {Pretty(entity.Name)} in {group}", e =>
            {
                if (Requests.Sections(e.Json) is null) Requests.AddSection(e.Json);
                Requests.SetGroup(e.Json, section.Position, string.IsNullOrEmpty(group) ? null : group, multiplier);
                if (filters is not null) Requests.SetFilters(e.Json, section.Position, filters);
            });
        }
        enter.Click += (_, _) => Join(name.Text.Trim(), Multiplier());

        var top = new DockPanel { Margin = new Thickness(8, 8, 8, 6) };
        DockPanel.SetDock(enter, Dock.Right);
        top.Children.Add(enter);
        DockPanel.SetDock(times, Dock.Right);
        top.Children.Add(times);
        var x = new TextBlock { Text = "×", Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(x, Dock.Right);
        top.Children.Add(x);
        top.Children.Add(name);

        var list = new StackPanel();
        FrameworkElement Row(string label, int? count, Action pick, Action? delete)
        {
            var row = new DockPanel { Background = Brushes.Transparent, Cursor = Cursors.Hand };
            if (delete is not null)
            {
                var del = new Button { Style = (Style)FindResource("DangerButton"), ToolTip = "Delete the group: its name comes off every section that has it" };
                del.Click += (_, e) => { e.Handled = true; delete(); };
                DockPanel.SetDock(del, Dock.Right);
                row.Children.Add(del);
            }
            if (count is { } n)
            {
                var c = new TextBlock { Text = n.ToString(CultureInfo.InvariantCulture), Margin = new Thickness(8, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(c, Dock.Right);
                row.Children.Add(c);
            }
            var text = RichName(label);
            text.Margin = new Thickness(8, 4, 0, 4);
            row.Children.Add(text);
            row.MouseLeftButtonUp += (_, _) => pick();
            row.MouseEnter += (_, _) => row.Background = (Brush)FindResource("HoverBrush");
            row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
            return new Border { BorderBrush = (Brush)FindResource("NormalBorderBrush"), BorderThickness = new Thickness(0, 0, 0, 1), Child = row };
        }
        void Delete(string group)
        {
            popup.IsOpen = false;
            var holders = SharingGroups(entity).Where(e => Requests.InGroup([e.Json], group).Any()).ToList();
            var change = new ChangeEntities($"Deleted the group {group}", holders, e =>
            {
                foreach (var (_, at) in Requests.InGroup([e.Json], group).ToList())
                    Requests.SetGroup(e.Json, at, null, Requests.Read(e.Json)[at].Multiplier);
            });
            if (!change.IsEmpty) _history.Apply(change);
        }
        void Fill(string filter)
        {
            list.Children.Clear();
            bool Shown(string text) => filter.Length == 0 || text.Contains(filter, StringComparison.CurrentCultureIgnoreCase);
            list.Children.Add(Row("[No group assigned]", null, () => Join(null, section.Multiplier), null));
            foreach (var (group, count) in groups.Where(g => Shown(g.Name)))
                list.Children.Add(Row(group, count, () => Join(group, Multiplier()), () => Delete(group)));
            var theirs = worlds.Where(g => Shown(g.Name)).ToList();
            if (theirs.Count > 0) list.Children.Add(WorldLine(world!));
            foreach (var group in theirs) list.Children.Add(Row(group.Name, null, () => Join(group.Name, Multiplier()), null));
        }
        Fill(""); // the box starts with the group's own name, so only typing filters
        name.TextChanged += (_, _) => Fill(name.Text.Trim());

        var title = new DockPanel { Margin = new Thickness(8, 6, 6, 0) };
        var close = new Button { Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE711", ToolTip = "Close" };
        close.Click += (_, _) => popup.IsOpen = false;
        DockPanel.SetDock(close, Dock.Right);
        title.Children.Add(close);
        title.Children.Add(new TextBlock { Text = "Change logistic group", FontWeight = FontWeights.SemiBold, FontSize = 15, VerticalAlignment = VerticalAlignment.Center });

        var body = new StackPanel { Width = 330 };
        body.Children.Add(title);
        body.Children.Add(top);
        body.Children.Add(new Border
        {
            Margin = new Thickness(8, 0, 8, 8), BorderBrush = (Brush)FindResource("NormalBorderBrush"), BorderThickness = new Thickness(1),
            Background = (Brush)FindResource("WindowBackgroundBrush"),
            Child = new ScrollViewer { MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list },
        });
        // A popup takes its text font from its anchor, here the pencil's icon font: it gets the window's own.
        var frame = new Border
        {
            Background = (Brush)FindResource("NormalBrush"), BorderBrush = (Brush)FindResource("NormalBorderBrush"), BorderThickness = new Thickness(1),
            Child = body,
        };
        TextElement.SetFontFamily(frame, FontFamily);
        TextElement.SetFontSize(frame, FontSize);
        TextElement.SetForeground(frame, (Brush)FindResource("TextBrush"));
        frame.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { popup.IsOpen = false; e.Handled = true; }
            else if (e.Key == Key.Enter) { Join(name.Text.Trim(), Multiplier()); e.Handled = true; }
        };
        popup.Child = frame;
        popup.IsOpen = true;
        ResolvePaletteIcons();
        name.Focus();
        name.SelectAll();
    }

    /// <summary>A name with the game's rich-text icons (<c>[item=construction-robot]</c>) drawn as icons.</summary>
    private TextBlock RichName(string text)
    {
        var block = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("TextBrush") };
        int at = 0;
        foreach (Match m in RichText.Tag.Matches(text))
        {
            if (m.Index > at) block.Inlines.Add(new Run(text[at..m.Index]));
            string type = RichText.TypeOf(m.Groups[1].Value);
            if (_prototypes?.SignalIcon(type, m.Groups[2].Value) is { } icon)
                block.Inlines.Add(new InlineUIContainer(LayerIcon(icon, 16)) { BaselineAlignment = BaselineAlignment.Center });
            else block.Inlines.Add(new Run(m.Value));
            at = m.Index + m.Length;
        }
        if (at < text.Length) block.Inlines.Add(new Run(text[at..]));
        return block;
    }
}
