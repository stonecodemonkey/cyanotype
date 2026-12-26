using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// Item filters with a quality comparator (docs/quality-filters.md): the shared comparator dropdown, a filter's slot
/// with its marks, and "Set the filter", the picker for the inserter's, splitter's and wagon's filters and the
/// planners' (§3).
/// </summary>
public partial class MainWindow
{
    /// <summary>The comparators in the game's order, after Any quality.</summary>
    private static readonly string[] Comparators = [">", "<", "=", "≥", "≤", "≠"];

    private const string AnyQualityTag = "any";

    /// <summary>One choice of the comparator dropdown: its tag ("any" or a comparator), its words, and for Any quality an
    /// image kept out of view whose picture the template shows (so the list and the closed box each draw their own).</summary>
    private sealed record ComparatorChoice(string Tag, string Label, Image? Holder);

    /// <summary>
    /// The quality comparator dropdown (Set request's, §4.7, and every filter picker's): Any quality, shown as the
    /// game's multi-coloured quality icon, then the comparators. Filled by <see cref="FillComparatorBox"/>. Its items
    /// are data drawn by a template: an element as an item's content would move into the closed box when chosen and
    /// leave the list's copy empty.
    /// </summary>
    private ComboBox ComparatorBox()
    {
        var row = new FrameworkElementFactory(typeof(StackPanel));
        row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        var image = new FrameworkElementFactory(typeof(Image));
        image.SetValue(FrameworkElement.HeightProperty, 18.0);
        image.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        image.SetValue(RenderOptions.BitmapScalingModeProperty, BitmapScalingMode.HighQuality);
        image.SetBinding(Image.SourceProperty, new System.Windows.Data.Binding("Holder.Source"));
        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetValue(TextBlock.FontSizeProperty, 14.0);
        text.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 0, 0, 0));
        text.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Label"));
        row.AppendChild(image);
        row.AppendChild(text);
        return new ComboBox
        {
            Width = 70, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Quality comparator",
            ItemTemplate = new DataTemplate { VisualTree = row },
        };
    }

    /// <summary>Fills the dropdown with Any quality and <paramref name="comparators"/>, choosing <paramref name="chosen"/>
    /// (null: Any quality).</summary>
    private void FillComparatorBox(ComboBox box, IEnumerable<string> comparators, string? chosen)
    {
        box.Items.Clear();
        var icon = _prototypes?.AnyQuality;
        var any = new ComparatorChoice(AnyQualityTag, icon is null ? "Any" : "", icon is null ? null : LayerIcon(icon, 18));
        box.Items.Add(any);
        foreach (string c in comparators) box.Items.Add(new ComparatorChoice(c, c, null));
        box.SelectedItem = chosen is null ? any : box.Items.OfType<ComparatorChoice>().FirstOrDefault(i => i.Tag == chosen) ?? any;
        // The icon was made after the window's last fill-in pass: fill it in now, or it stays blank.
        ResolvePaletteIcons();
    }

    /// <summary>The dropdown's choice: false while nothing is chosen (during a refill); a null comparator is Any quality.</summary>
    private static bool TryChosenComparator(ComboBox box, out string? comparator)
    {
        comparator = null;
        if (box.SelectedItem is not ComparatorChoice choice) return false;
        comparator = choice.Tag == AnyQualityTag ? null : choice.Tag;
        return true;
    }

    /// <summary>
    /// A filter in its slot (§5): the item's icon (none for a quality-only filter) and, at its bottom left, the
    /// comparator then the quality's mark by the mark rule (<see cref="ItemFilters.Marks"/>): nothing for "=" normal,
    /// normal's grey dot beside any other comparator, the any-quality mark alone for Any quality.
    /// </summary>
    private UIElement FilterContent(UIElement? item, ItemFilter filter, double size = PickerGrid.SlotIcon)
    {
        var grid = new Grid { Width = size, Height = size };
        if (item is not null) grid.Children.Add(item);
        var marks = ItemFilters.Marks(filter.Name is not null, filter.Quality, filter.Comparator);
        var corner = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
        };
        if (marks.Comparator is { } c)
            corner.Children.Add(new TextBlock
            {
                Text = c, FontSize = size * 0.34, FontWeight = FontWeights.Bold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 1, 0),
                Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 1, BlurRadius = 2, Opacity = 1, Color = Colors.Black },
            });
        var mark = marks.AnyQuality ? _prototypes?.AnyQuality : marks.Quality is { } q ? _prototypes?.QualityMark(q) : null;
        if (mark is not null) corner.Children.Add(LayerIcon(mark, marks.Comparator is null && item is not null ? size / 2 : size * 0.4));
        if (corner.Children.Count > 0) grid.Children.Add(corner);
        return grid;
    }

    /// <summary>An item filter's slot content: the item's icon with the marks.</summary>
    private UIElement ItemFilterContent(ItemFilter filter) =>
        FilterContent(filter.Name is { } n && _prototypes?.SignalIcon("item", n) is { } icon ? LayerIcon(icon, PickerGrid.SlotIcon) : null, filter);

    /// <summary>The items, by the game's groups, for an item filter's picker.</summary>
    private IReadOnlyList<PickerGroup> ItemGroups() => PickerGrid.From(_prototypes!.Signals.Groups, s => s.Type == "item");

    /// <summary>
    /// "Set the filter" (§3): the grid, the comparator dropdown left of the quality row, the green check. Opens at the
    /// slot's filter, or on an empty slot at Any quality with no quality pressed and nothing selected. A click on an
    /// item selects it (at Any quality it switches to "=" and presses normal); a double-click or the check takes. There
    /// is no deselect. Pressing a quality at Any quality sets "="; choosing a comparator with no quality pressed presses
    /// normal. The check needs an item, or, where <paramref name="qualityOnly"/>, a quality. An unchanged filter
    /// closes and writes nothing. <paramref name="take"/> gets the filter and the chosen entry's type. A
    /// <paramref name="settings"/> box goes under the grid and holds the check; a change in it lets the check take an
    /// unchanged filter. <paramref name="start"/> opens at a filter other than the slot's (a picker put back).
    /// </summary>
    private void OpenItemFilterPicker(IReadOnlyList<PickerGroup> groups, string type, ItemFilter? current, bool qualityOnly, Action<ItemFilter, string> take,
        PickerSettings? settings = null, ItemFilter? start = null, string? startType = null)
    {
        _pickerIcons.Clear();
        var grid = new PickerGrid((icon, size) => PaletteIcon(icon, size, _pickerIcons), ResolvePaletteIcons, PickerGridRows,
            _prototypes?.Settings.Qualities ?? [], check: true);
        // An item the grid doesn't offer (a parameter-N, a mod's item) stays the selection, unseen in the grid.
        var opening = start ?? current;
        string? selected = opening?.Name;
        string selectedType = startType ?? type;
        bool any = opening is not { Quality: not null };
        string comparator = opening?.Comparator ?? "=";
        grid.Current = selected is null ? null : (selectedType, selected);
        grid.Quality = opening?.Quality ?? "normal";
        grid.NoQuality = any;

        var box = ComparatorBox();
        bool filling = false;
        void Sync()
        {
            filling = true;
            FillComparatorBox(box, Comparators, any ? null : comparator);
            filling = false;
            grid.Mark();
        }
        bool CanTake() => selected is not null || qualityOnly && !any;
        void Take()
        {
            if (!CanTake()) return;
            var result = ItemFilter.Of(selected, any ? null : grid.Quality, comparator);
            if (!ItemFilters.Unchanged(current, result) || settings?.Changed() == true) take(result, selectedType);
            ClosePicker();
        }
        void Select(PickerEntry entry)
        {
            selected = entry.Name;
            selectedType = entry.Type;
            grid.Current = (entry.Type, entry.Name);
            settings?.Selected?.Invoke(entry.Name);
            if (any)
            {
                // filter-picker-after-item.png: an item picked at Any quality switches to "=" normal.
                any = false;
                comparator = "=";
                grid.Quality = "normal";
                grid.NoQuality = false;
            }
            Sync();
        }
        grid.CheckEnabled = CanTake;
        grid.Clicked += Select;
        grid.DoubleClicked += entry =>
        {
            Select(entry);
            Take();
        };
        grid.QualityPressed += _ =>
        {
            if (any)
            {
                any = false;
                comparator = "=";
            }
            Sync();
        };
        grid.CheckClicked += Take;
        box.SelectionChanged += (_, _) =>
        {
            if (filling || !TryChosenComparator(box, out string? chosen)) return;
            if (chosen is null)
            {
                any = true;
                grid.NoQuality = true;
            }
            else
            {
                any = false;
                comparator = chosen;
                if (grid.NoQuality) grid.Quality = "normal"; // a comparator with no quality pressed presses normal
                grid.NoQuality = false;
            }
            grid.Mark();
        };
        grid.SetQualityLead(box);
        _picker = grid;
        if (settings is null) PickerHost.Content = grid;
        else
        {
            var body = new DockPanel();
            var settingsBox = SettingsBox(settings, grid);
            DockPanel.SetDock(settingsBox, Dock.Bottom);
            body.Children.Add(settingsBox);
            body.Children.Add(grid);
            PickerHost.Content = body;
        }
        PickerTitle.Text = "Set the filter";
        PickerOffset.X = PickerOffset.Y = 0;
        PickerSearchButton.IsChecked = false;
        PickerSearch.Visibility = Visibility.Collapsed;
        PickerSearch.Text = "";
        PickerPanel.Visibility = Visibility.Visible;
        grid.SetGroups(groups);
        settings?.Selected?.Invoke(selected);
        Sync();
        Keyboard.Focus(this);
    }
}
