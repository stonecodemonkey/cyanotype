using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>One choice in a picker: a signal, an item, a recipe.</summary>
/// <param name="Type">The signal type ("item", "fluid", "virtual", "recipe", ...).</param>
public sealed record PickerEntry(string Type, string Name, IReadOnlyList<IconLayer> Icon, string Tip);

/// <summary>A tab of a picker: an item group, its rows the subgroups.</summary>
public sealed record PickerGroup(string Name, IReadOnlyList<IconLayer> Icon, IReadOnlyList<IReadOnlyList<PickerEntry>> Rows);

/// <summary>
/// The game's picker grid (m4-design §4.2): tabs six to a row, then rows of ten slots, each subgroup starting a
/// row and padded with empty slots, the grid padded to its height; the quality row along the bottom, with an
/// optional label and green check. Used by every picker window, the "Select a recipe" window and Ghost cursor
/// selection. It shows; its owner decides what a click does.
/// </summary>
public sealed class PickerGrid : DockPanel
{
    public const double Slot = 40, SlotIcon = 32, TabIcon = 44, QualityIcon = 24;
    public const int Columns = 10, TabsPerRow = 6;

    private readonly Func<IReadOnlyList<IconLayer>, double, Image> _icon;
    private readonly Action _resolve;
    private readonly UniformGrid _tabs = new() { Margin = new Thickness(0, 0, 0, 6) };
    private readonly StackPanel _rows = new() { HorizontalAlignment = HorizontalAlignment.Left };
    private readonly ScrollViewer _scroll = new() { VerticalAlignment = VerticalAlignment.Top, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    private readonly StackPanel _qualities = new() { Orientation = Orientation.Horizontal };
    private readonly Button _check;
    private readonly DockPanel _qualityRow = new() { Margin = new Thickness(0, 6, 0, 0) };
    private static readonly Brush Taken = new SolidColorBrush(Color.FromRgb(0x5a, 0x1e, 0x1e));
    private readonly TextBlock _qualityLabel = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
    private readonly List<(ToggleButton Button, PickerEntry Entry)> _slots = [];
    private readonly List<(ToggleButton Button, string Quality)> _qualityButtons = [];
    private IReadOnlyList<PickerGroup> _groups = [];
    private int _group;
    private string _search = "";

    /// <param name="icon">Makes an image for an icon, filled in once it has loaded.</param>
    /// <param name="resolve">Fills in the images whose icons have loaded.</param>
    /// <param name="gridRows">The grid's height in rows.</param>
    /// <param name="qualities">The quality row; none (or only normal) hides it.</param>
    /// <param name="check">Whether the quality row has the green check.</param>
    public PickerGrid(Func<IReadOnlyList<IconLayer>, double, Image> icon, Action resolve, int gridRows,
        IReadOnlyList<QualityInfo> qualities, bool check, string? qualityLabel = null)
    {
        _icon = icon;
        _resolve = resolve;
        LastChildFill = true;
        SetDock(_tabs, Dock.Top);
        Children.Add(_tabs);

        var qualityRow = _qualityRow;
        _check = new Button { Style = (Style)Application.Current.FindResource("PaletteCheck"), Content = "\uE73E", ToolTip = "Confirm the quality" };
        _check.Click += (_, _) => CheckClicked?.Invoke();
        SetDock(_check, Dock.Right);
        if (check) qualityRow.Children.Add(_check);
        _qualityLabel.Text = qualityLabel ?? "";
        SetDock(_qualityLabel, Dock.Left);
        if (qualityLabel is not null) qualityRow.Children.Add(_qualityLabel);
        qualityRow.Children.Add(_qualities);
        SetDock(qualityRow, Dock.Bottom);
        if (qualities.Count > 1)
        {
            Children.Add(qualityRow);
            foreach (var q in qualities)
            {
                var button = new ToggleButton
                {
                    Style = (Style)Application.Current.FindResource("PaletteSlot"),
                    Content = q.Icon is { } qi ? _icon([qi], QualityIcon) : new TextBlock { Text = q.Name[..1].ToUpperInvariant() },
                    ToolTip = MainWindow.Pretty(q.Name),
                };
                string name = q.Name;
                button.Click += (_, _) =>
                {
                    Quality = name; // pressing a quality only presses it
                    NoQuality = false;
                    Mark();
                    QualityPressed?.Invoke(name);
                };
                button.MouseDoubleClick += (_, e) =>
                {
                    e.Handled = true;
                    QualityDoubleClicked?.Invoke(name);
                };
                _qualityButtons.Add((button, name));
                _qualities.Children.Add(button);
            }
        }

        _rows.Width = Columns * Slot;
        _scroll.Content = _rows;
        _scroll.Height = gridRows * Slot + 2;
        _scroll.Width = Columns * Slot + SystemParameters.VerticalScrollBarWidth;
        Children.Add(new Border
        {
            Background = (Brush)Application.Current.FindResource("WindowBackgroundBrush"),
            BorderBrush = (Brush)Application.Current.FindResource("NormalBorderBrush"),
            BorderThickness = new Thickness(1),
            Child = _scroll,
        });
        GridRows = gridRows;
    }

    public int GridRows { get; }

    /// <summary>The pressed quality; normal each time the picker opens.</summary>
    public string Quality { get; set; } = "normal";

    /// <summary>No quality pressed, the row still usable: a filter picker at Any quality (docs/quality-filters.md §3).
    /// Pressing a quality ends it.</summary>
    public bool NoQuality { get; set; }

    /// <summary>The entry shown highlighted: the slot's current choice, or the palette's selection.</summary>
    public (string Type, string Name)? Current { get; set; }

    /// <summary>Entries shown tinted dark red and not clickable: Set request's items already requested in the section (§4.7).</summary>
    public Func<PickerEntry, bool>? Tinted { get; set; }

    /// <summary>Takes the green check out of the quality row, for a settings box below to hold it (the upgrade planner's
    /// pickers, docs/upgrade-modules.md §4). It still greys by <see cref="CheckEnabled"/>.</summary>
    public Button DetachCheck()
    {
        if (_check.Parent is Panel panel) panel.Children.Remove(_check);
        return _check;
    }

    /// <summary>Puts a control at the left of the quality row (Set request's quality comparator).</summary>
    public void SetQualityLead(UIElement lead)
    {
        SetDock(lead, Dock.Left);
        _qualityRow.Children.Insert(0, lead);
    }

    /// <summary>Whether the check has something to confirm; it is greyed otherwise.</summary>
    public Func<bool> CheckEnabled { get; set; } = () => true;

    public event Action<PickerEntry>? Clicked;
    public event Action<PickerEntry>? DoubleClicked;
    public event Action? CheckClicked;
    public event Action<string>? QualityPressed;
    /// <summary>A double-click on a quality: in the windows that select first, it takes the selection at that quality.</summary>
    public event Action<string>? QualityDoubleClicked;

    /// <summary>The tabs and their rows; opens on the tab holding <see cref="Current"/>.</summary>
    public void SetGroups(IReadOnlyList<PickerGroup> groups)
    {
        _groups = groups;
        _group = 0;
        if (Current is { } c)
            for (int g = 0; g < groups.Count; g++)
                if (groups[g].Rows.Any(r => r.Any(e => e.Type == c.Type && e.Name == c.Name))) _group = g;
        _tabs.Children.Clear();
        _tabs.Columns = Math.Min(TabsPerRow, Math.Max(1, groups.Count));
        for (int i = 0; i < groups.Count; i++)
        {
            int index = i;
            var tab = new ToggleButton
            {
                Style = (Style)Application.Current.FindResource("PickerTab"),
                Content = _icon(groups[i].Icon, TabIcon),
                ToolTip = MainWindow.Pretty(groups[i].Name),
            };
            tab.Click += (_, _) =>
            {
                _group = index;
                Show();
            };
            _tabs.Children.Add(tab);
        }
        if (groups.Count > TabsPerRow)
            for (int k = groups.Count % TabsPerRow; k is > 0 and < TabsPerRow; k++)
                _tabs.Children.Add(new Border { Style = (Style)Application.Current.FindResource("PickerEmptySlot"), Width = double.NaN, Height = 64, Margin = new Thickness(0, 0, 1, 1) });
        Show();
    }

    /// <summary>Filters every tab by name (the title bar's search); empty shows the open tab again.</summary>
    public string Search
    {
        get => _search;
        set
        {
            _search = value.Trim();
            Show();
        }
    }

    public void Show()
    {
        _rows.Children.Clear();
        _slots.Clear();
        for (int i = 0; i < _groups.Count && i < _tabs.Children.Count; i++)
            ((ToggleButton)_tabs.Children[i]).IsChecked = _search.Length == 0 && i == _group;

        IEnumerable<IReadOnlyList<PickerEntry>> rows;
        if (_search.Length > 0)
        {
            var found = _groups.SelectMany(g => g.Rows).SelectMany(r => r)
                .Where(e => e.Tip.Contains(_search, StringComparison.OrdinalIgnoreCase) || e.Name.Contains(_search, StringComparison.OrdinalIgnoreCase))
                .ToList();
            rows = found.Count > 0 ? [found] : [];
        }
        else rows = _group < _groups.Count ? _groups[_group].Rows : [];

        int lines = 0;
        foreach (var row in rows)
            for (int start = 0; start < row.Count; start += Columns)
            {
                var line = new StackPanel { Orientation = Orientation.Horizontal };
                for (int k = start; k < start + Columns; k++)
                {
                    if (k >= row.Count)
                    {
                        line.Children.Add(Empty());
                        continue;
                    }
                    var entry = row[k];
                    var slot = new ToggleButton
                    {
                        Style = (Style)Application.Current.FindResource("PickerSlot"),
                        Content = _icon(entry.Icon, SlotIcon),
                        ToolTip = entry.Tip,
                    };
                    slot.Click += (_, _) =>
                    {
                        Clicked?.Invoke(entry);
                        Mark();
                    };
                    slot.MouseDoubleClick += (_, e) =>
                    {
                        e.Handled = true;
                        DoubleClicked?.Invoke(entry);
                    };
                    _slots.Add((slot, entry));
                    line.Children.Add(slot);
                }
                _rows.Children.Add(line);
                lines++;
            }
        if (_search.Length > 0 && lines == 0)
        {
            _rows.Children.Add(new TextBlock { Text = "Nothing by that name.", Opacity = 0.6, Margin = new Thickness(6, 6, 0, 6) });
            lines++;
        }
        for (; lines < GridRows; lines++)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            for (int k = 0; k < Columns; k++) line.Children.Add(Empty());
            _rows.Children.Add(line);
        }
        Mark();
        _resolve();
    }

    /// <summary>Shows the current entry, the pressed quality, and whether the check can be pressed.</summary>
    public void Mark()
    {
        foreach (var (button, entry) in _slots)
        {
            button.IsChecked = Current is { } c && c.Type == entry.Type && c.Name == entry.Name;
            bool taken = Tinted?.Invoke(entry) == true && button.IsChecked != true;
            if (taken) button.Background = Taken;
            else button.ClearValue(BackgroundProperty);
            button.IsHitTestVisible = !taken;
        }
        foreach (var (button, quality) in _qualityButtons) button.IsChecked = !NoQuality && quality == Quality;
        _check.IsEnabled = CheckEnabled();
    }

    /// <summary>The entry under the mouse (Q over a slot acts as a click, §4.9).</summary>
    public PickerEntry? EntryUnderMouse() => _slots.FirstOrDefault(s => s.Button.IsMouseOver).Entry;

    /// <summary>Q over a slot: acts as a click on it. True when the mouse was over one.</summary>
    public bool ClickUnderMouse()
    {
        if (EntryUnderMouse() is not { } entry) return false;
        Clicked?.Invoke(entry);
        Mark();
        return true;
    }

    private static Border Empty() => new() { Style = (Style)Application.Current.FindResource("PickerEmptySlot") };

    /// <summary>Signal groups as picker tabs.</summary>
    public static IReadOnlyList<PickerGroup> From(IEnumerable<SignalGroup> groups, Func<SignalChoice, bool>? keep = null) =>
        groups.Select(g => new PickerGroup(g.Name, g.Icon,
                g.Rows.Select(r => (IReadOnlyList<PickerEntry>)r.Where(s => keep?.Invoke(s) ?? true)
                        .Select(s => new PickerEntry(s.Type, s.Name, s.Icon, MainWindow.Pretty(s.Name))).ToList())
                    .Where(r => r.Count > 0).ToList()))
            .Where(g => g.Rows.Count > 0).ToList();
}
