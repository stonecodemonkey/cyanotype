using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Format;

namespace Blueprint.App;

/// <summary>
/// The platform's parts of the schedule editor (docs/m5-schedules.md §5.2, §6.5): its places, Add station's place
/// list, and Request satisfied's "Set the filter", which offers the hub's requests imported from the record's place.
/// </summary>
public partial class MainWindow
{
    /// <summary>
    /// The places a platform flies to (§5.2): the game data's planets and space locations that are not hidden, in the
    /// game's order, as the signal catalog lists them.
    /// </summary>
    private List<string> PlaceNames()
    {
        var names = new List<string>();
        if (_prototypes is null) return names;
        foreach (var group in _prototypes.Signals.Groups)
            foreach (var row in group.Rows)
                foreach (var s in row)
                    if (s.Type == "space-location" && !names.Contains(s.Name)) names.Add(s.Name);
        return names;
    }

    /// <summary>A place's title: the surface's (Nauvis), else its name made readable (Solar system edge).</summary>
    private string PlaceTitle(string name) => _prototypes?.FindSurface(name)?.Title ?? Pretty(name);

    /// <summary>Add station on a platform (§5.2): each place with its icon, with a search field; a click takes it.</summary>
    private void OpenPlacePicker(FrameworkElement anchor, string title, Action<string> pick)
    {
        var places = PlaceNames();
        var popup = new Popup { PlacementTarget = anchor, Placement = PlacementMode.Right, StaysOpen = false, AllowsTransparency = true, HorizontalOffset = 8 };
        var search = new TextBox { VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "Search" };
        var list = new StackPanel();
        void Fill()
        {
            list.Children.Clear();
            string filter = search.Text.Trim();
            foreach (var name in places)
            {
                string shown = PlaceTitle(name);
                if (filter.Length > 0 && !shown.Contains(filter, StringComparison.CurrentCultureIgnoreCase)) continue;
                var row = new DockPanel { Background = Brushes.Transparent, Cursor = Cursors.Hand };
                if (_prototypes?.SignalIcon("space-location", name) is { } icon)
                {
                    var image = LayerIcon(icon, 20);
                    image.Margin = new Thickness(8, 3, 0, 3);
                    row.Children.Add(Docked(image, Dock.Left));
                }
                row.Children.Add(new TextBlock { Text = shown, Margin = new Thickness(8, 4, 0, 4), VerticalAlignment = VerticalAlignment.Center });
                string take = name;
                row.MouseLeftButtonUp += (_, _) =>
                {
                    popup.IsOpen = false;
                    pick(take);
                };
                row.MouseEnter += (_, _) => row.Background = (Brush)FindResource("HoverBrush");
                row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
                list.Children.Add(new Border { BorderBrush = (Brush)FindResource("NormalBorderBrush"), BorderThickness = new Thickness(0, 0, 0, 1), Child = row });
            }
        }
        search.TextChanged += (_, _) => Fill();
        Fill();
        var body = FloatingBody(title, () => popup.IsOpen = false);
        body.Children.Add(new Border { Margin = new Thickness(8, 8, 8, 6), Child = search });
        body.Children.Add(ListFrame(list));
        var frame = PopupFrame(body);
        frame.KeyDown += (_, e) => { if (e.Key == Key.Escape) { popup.IsOpen = false; e.Handled = true; } };
        popup.Child = frame;
        popup.IsOpen = true;
        ResolvePaletteIcons();
        search.Focus();
    }

    /// <summary>
    /// Request satisfied's "Set the filter" (§6.5): the items the hub requests whose Import from is
    /// <paramref name="planet"/> (every request when null: an interrupt's conditions), each at its request's quality;
    /// "Nothing found" when none. A click takes one and closes; Shift+click adds another condition for it and stays.
    /// </summary>
    private void OpenRequestFilter(FrameworkElement anchor, ScheduleOwner owner, string? planet, Action<string, string, bool> pick)
    {
        var items = new List<(string Name, string Quality)>();
        foreach (var section in Requests.Read(owner.Entity.Json))
            foreach (var f in section.Filters.Values.OrderBy(f => f.Index))
                if ((planet is null || f.ImportFrom == planet) && f.Name.Length > 0 && !items.Contains((f.Name, f.Quality ?? "normal")))
                    items.Add((f.Name, f.Quality ?? "normal"));

        var popup = new Popup { PlacementTarget = anchor, Placement = PlacementMode.Right, StaysOpen = false, AllowsTransparency = true, HorizontalOffset = 8 };
        var body = FloatingBody("Set the filter", () => popup.IsOpen = false);
        body.Width = 440;
        body.Children.Add(new TextBlock
        {
            Text = "Shift + Left-click to fast-add wait conditions.", Margin = new Thickness(8, 6, 8, 6),
            Foreground = (Brush)FindResource("AccentBrush"),
        });
        var grid = new WrapPanel { Margin = new Thickness(4) };
        foreach (var (name, quality) in items)
        {
            var button = new Button
            {
                Width = 40, Height = 40, Margin = new Thickness(2), ToolTip = Pretty(name),
                Content = _prototypes?.SignalIcon("item", name) is { } icon ? QualityIcon(icon, quality) : new TextBlock { Text = name },
            };
            button.Click += (_, _) =>
            {
                bool more = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
                if (!more) popup.IsOpen = false;
                pick(name, quality, more);
            };
            grid.Children.Add(button);
        }
        if (items.Count == 0)
            body.Children.Add(new Border
            {
                Margin = new Thickness(8, 0, 8, 8), Padding = new Thickness(6), Background = new SolidColorBrush(Color.FromRgb(0x5A, 0x22, 0x22)),
                Child = new TextBlock { Text = "Nothing found", FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center },
            });
        else body.Children.Add(ListFrame(grid));
        var frame = PopupFrame(body);
        frame.KeyDown += (_, e) => { if (e.Key == Key.Escape) { popup.IsOpen = false; e.Handled = true; } };
        popup.Child = frame;
        popup.IsOpen = true;
        ResolvePaletteIcons();
    }
}
