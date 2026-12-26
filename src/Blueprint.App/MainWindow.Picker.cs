using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// A picker window over the building's window (m4-design §4.2, §4.3): "Select a signal", "Select a recipe",
/// an item picker. A click writes the choice at the pressed quality and closes; the check confirms the quality
/// of the current choice; a click on the current choice at its own quality closes unchanged (the recipe picker
/// clears the recipe). Esc, E, close or a click outside close it unchanged. It opens centred, at normal quality,
/// and drags by its title bar.
/// </summary>
public partial class MainWindow
{
    private const int PickerGridRows = 12;

    private PickerGrid? _picker;
    private readonly List<(Image Image, IconLayer Layer, double Size)> _pickerIcons = [];
    private Point? _pickerDrag;

    /// <summary>Pickers under the one shown, each put back when the one above it closes (a picker opened from a picker's
    /// settings box: the upgrade planner's Entity filter and Module slots).</summary>
    private readonly Stack<(object? Content, string Title, PickerGrid? Grid, List<(Image, IconLayer, double)> Icons, Vector Offset)> _pickerStack = [];

    /// <summary>
    /// A settings box under a picker's grid (docs/upgrade-modules.md §4): its title, its content (given a call that
    /// re-marks the check, for when the box changes), whether the box changed (so the check may take the current choice
    /// unchanged), and a call when the selection changes (null: none yet). The picker's check moves into the box.
    /// </summary>
    private sealed record PickerSettings(string Title, Func<Action, FrameworkElement> Build, Func<bool> Changed, Action<string?>? Selected = null);

    /// <summary>What a slot was given: a signal, or none and a constant.</summary>
    private readonly record struct Picked(SignalId? Signal, int Constant);

    private bool PickerOpen => PickerPanel.Visibility == Visibility.Visible;

    /// <summary>
    /// Opens a picker. <paramref name="current"/> is the slot's choice, shown highlighted; <paramref name="pick"/>
    /// writes a choice at a quality; <paramref name="clickedCurrent"/> runs on a click on the current choice at its
    /// own quality (null: close unchanged). A <paramref name="constant"/> adds the "Or set a constant" panel.
    /// <paramref name="tinted"/> marks entries already taken (a turret's listed targets); <paramref name="quality"/>
    /// false hides the quality row (targets, chunks and technologies have none).
    /// </summary>
    private void OpenPicker(string title, IReadOnlyList<PickerGroup> groups, (string Type, string Name, string Quality)? current,
        string? qualityLabel, Action<PickerEntry, string> pick, Action? clickedCurrent = null, int? constant = null, Action<int>? setConstant = null,
        bool selectFirst = false, Func<PickerEntry, bool>? tinted = null, bool quality = true,
        PickerSettings? settings = null, (string Type, string Name, string Quality)? start = null)
    {
        _pickerIcons.Clear();
        if (settings is not null) selectFirst = true; // §4.8: a click selects, a double-click or the check takes
        var grid = new PickerGrid((icon, size) => PaletteIcon(icon, size, _pickerIcons), ResolvePaletteIcons, PickerGridRows,
            quality ? _prototypes?.Settings.Qualities ?? [] : [], check: true, qualityLabel)
        {
            Current = (start ?? current) is { } c ? (c.Type, c.Name) : null,
            Tinted = tinted,
        };
        if (start is { } st) grid.Quality = st.Quality;
        // Takes an entry at a quality: the current one at its own quality runs clickedCurrent (or closes unchanged),
        // unless the settings box changed.
        void Take(string type, string name, string quality)
        {
            if (current is { } c && c.Type == type && c.Name == name && c.Quality == quality && settings?.Changed() != true) clickedCurrent?.Invoke();
            else pick(new PickerEntry(type, name, [], Pretty(name)), quality);
            ClosePicker();
        }
        if (selectFirst)
        {
            // The recipe picker selects on a click and takes on a double-click (on the slot or a quality) or the
            // check, as the palette does (the user, 2026-12-22).
            grid.CheckEnabled = () => grid.Current is { } s && (!(current is { } c && c.Type == s.Type && c.Name == s.Name && c.Quality == grid.Quality) || settings?.Changed() == true);
            grid.Clicked += entry =>
            {
                grid.Current = (entry.Type, entry.Name);
                settings?.Selected?.Invoke(entry.Name);
                grid.Mark();
            };
            grid.DoubleClicked += entry => Take(entry.Type, entry.Name, grid.Quality);
            grid.QualityDoubleClicked += q =>
            {
                if (grid.Current is { } s) Take(s.Type, s.Name, q);
            };
            grid.CheckClicked += () =>
            {
                if (grid.Current is { } s) Take(s.Type, s.Name, grid.Quality);
            };
        }
        else
        {
            grid.CheckEnabled = () => current is { } c && c.Quality != grid.Quality;
            grid.Clicked += entry => Take(entry.Type, entry.Name, grid.Quality);
            grid.CheckClicked += () =>
            {
                if (current is { } c) Take(c.Type, c.Name, grid.Quality);
            };
        }
        _picker = grid;

        var body = new DockPanel();
        if (constant is { } value && setConstant is not null)
        {
            var panel = ConstantPanel(value, v =>
            {
                setConstant(v);
                ClosePicker();
            });
            DockPanel.SetDock(panel, Dock.Bottom);
            body.Children.Add(panel);
        }
        if (settings is not null)
        {
            var box = SettingsBox(settings, grid);
            DockPanel.SetDock(box, Dock.Bottom);
            body.Children.Add(box);
        }
        body.Children.Add(grid);
        PickerHost.Content = body;
        PickerTitle.Text = title;
        PickerOffset.X = PickerOffset.Y = 0;
        PickerSearchButton.IsChecked = false;
        PickerSearch.Visibility = Visibility.Collapsed;
        PickerSearch.Text = "";
        PickerPanel.Visibility = Visibility.Visible;
        grid.SetGroups(groups);
        settings?.Selected?.Invoke(grid.Current?.Name);
        grid.Mark();
        Keyboard.Focus(this);
    }

    /// <summary>A picker's settings box: its title, its content, and the picker's check at its lower right.</summary>
    private FrameworkElement SettingsBox(PickerSettings settings, PickerGrid grid)
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = settings.Title, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
        var row = new DockPanel { LastChildFill = true };
        var check = grid.DetachCheck();
        check.VerticalAlignment = VerticalAlignment.Bottom;
        check.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(check, Dock.Right);
        row.Children.Add(check);
        row.Children.Add(settings.Build(grid.Mark));
        panel.Children.Add(row);
        return new Border
        {
            Child = panel,
            Margin = new Thickness(0, 8, 0, 0),
            Padding = new Thickness(8),
            BorderThickness = new Thickness(1),
            BorderBrush = (Brush)FindResource("NormalBorderBrush"),
            Background = (Brush)FindResource("WindowBackgroundBrush"),
        };
    }

    /// <summary>Opens a picker over the one shown: closing it shows that one again, as it was.</summary>
    private void PushPicker()
    {
        if (!PickerOpen) return;
        _pickerStack.Push((PickerHost.Content, PickerTitle.Text, _picker, [.. _pickerIcons], new Vector(PickerOffset.X, PickerOffset.Y)));
        PickerHost.Content = null;
    }

    /// <summary>Closes every picker, those under the one shown too.</summary>
    private void CloseAllPickers()
    {
        _pickerStack.Clear();
        ClosePicker();
    }

    /// <summary>"Or set a constant" (§4.4): a slider, a number box and a green Set constant button; Enter sets it too.</summary>
    private FrameworkElement ConstantPanel(int value, Action<int> set)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        panel.Children.Add(new TextBlock { Text = "Or set a constant", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        var row = new DockPanel();
        var button = new Button { Content = "Set constant", Style = (Style)FindResource("ConfirmButton"), Margin = new Thickness(6, 0, 0, 0) };
        var box = new TextBox { Width = 90, Text = value.ToString(), VerticalContentAlignment = VerticalAlignment.Center };
        var slider = new Slider { Minimum = -100, Maximum = 100, Value = Math.Clamp(value, -100, 100), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), IsSnapToTickEnabled = true, TickFrequency = 1 };
        slider.ValueChanged += (_, _) => box.Text = ((int)slider.Value).ToString();
        void Commit()
        {
            if (int.TryParse(box.Text.Trim(), out int v)) set(v);
        }
        button.Click += (_, _) => Commit();
        box.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            Commit();
        };
        DockPanel.SetDock(button, Dock.Right);
        DockPanel.SetDock(box, Dock.Right);
        row.Children.Add(button);
        row.Children.Add(box);
        row.Children.Add(slider);
        panel.Children.Add(row);
        return panel;
    }

    /// <summary>"Select a signal", with the wildcards the use allows; a slot that takes a constant adds its panel.</summary>
    private void OpenSignalPicker(SignalId? current, IReadOnlySet<string> wildcards, int? constant, Action<Picked> pick)
    {
        if (_prototypes is null) return;
        OpenPicker("Select a signal", PickerGrid.From(_prototypes.Signals.GroupsFor(wildcards)),
            current is null ? null : (current.Type, current.Name, current.Quality), null,
            (entry, quality) => pick(new Picked(new SignalId(entry.Type, entry.Name, quality), 0)),
            constant: constant, setConstant: constant is null ? null : v => pick(new Picked(null, v)));
    }

    /// <summary>
    /// An item picker (§4.3): items only, with their quality. A click selects; a double-click or the check takes, as
    /// the recipe pickers (the user's test of step 3: the storage chest's filter, and so every item filter).
    /// </summary>
    private void OpenItemPicker(string title, string? current, string currentQuality, Action<string, string> pick, bool selectFirst = true)
    {
        if (_prototypes is null) return;
        OpenPicker(title, PickerGrid.From(_prototypes.Signals.Groups, s => s.Type == "item"),
            current is null ? null : ("item", current, currentQuality), null, (entry, quality) => pick(entry.Name, quality), selectFirst: selectFirst);
    }

    private void ClosePicker()
    {
        if (_pickerStack.TryPop(out var under))
        {
            PickerHost.Content = under.Content;
            PickerTitle.Text = under.Title;
            _picker = under.Grid;
            _pickerIcons.Clear();
            _pickerIcons.AddRange(under.Icons);
            PickerOffset.X = under.Offset.X;
            PickerOffset.Y = under.Offset.Y;
            PickerSearchButton.IsChecked = false;
            PickerSearch.Visibility = Visibility.Collapsed;
            PickerSearch.Text = "";
            _picker?.Mark();
            Keyboard.Focus(this);
            return;
        }
        PickerPanel.Visibility = Visibility.Collapsed;
        PickerHost.Content = null;
        _picker = null;
        _pickerIcons.Clear();
    }

    private void PickerClose_Click(object sender, RoutedEventArgs e) => ClosePicker();

    private void PickerSearch_Click(object sender, RoutedEventArgs e)
    {
        bool open = PickerSearchButton.IsChecked == true;
        PickerSearch.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (open) PickerSearch.Focus();
        else
        {
            PickerSearch.Text = "";
            Keyboard.Focus(this);
        }
    }

    private void PickerSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_picker is not null) _picker.Search = PickerSearch.Text;
    }

    /// <summary>Esc in the picker's search box closes the search first (as the palette's, §3).</summary>
    private bool ClosePickerSearch()
    {
        if (PickerSearch.Visibility != Visibility.Visible || Keyboard.FocusedElement != PickerSearch) return false;
        PickerSearchButton.IsChecked = false;
        PickerSearch.Visibility = Visibility.Collapsed;
        PickerSearch.Text = "";
        Keyboard.Focus(this);
        return true;
    }

    /// <summary>A click outside the picker closes it unchanged, and goes no further.</summary>
    private void PickerClickOutside(object sender, MouseButtonEventArgs e)
    {
        if (!PickerOpen || PickerPanel.IsMouseOver) return;
        ClosePicker();
        e.Handled = true;
    }

    private void PickerTitle_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && FindParent<ButtonBase>(d) is not null) return;
        _pickerDrag = e.GetPosition(Canvas);
        PickerTitleBar.CaptureMouse();
        e.Handled = true;
    }

    private void PickerTitle_MouseMove(object sender, MouseEventArgs e)
    {
        if (_pickerDrag is not { } from) return;
        var at = e.GetPosition(Canvas);
        PickerOffset.X += at.X - from.X;
        PickerOffset.Y += at.Y - from.Y;
        _pickerDrag = at;
        KeepInside(PickerPanel, PickerOffset);
    }

    private void PickerTitle_MouseUp(object sender, MouseButtonEventArgs e)
    {
        _pickerDrag = null;
        PickerTitleBar.ReleaseMouseCapture();
    }

    /// <summary>Keeps a centred window inside the canvas area: its offset moves it from the centre.</summary>
    private void KeepInside(FrameworkElement panel, TranslateTransform offset)
    {
        double roomX = Math.Max(0, (Canvas.ActualWidth - panel.ActualWidth) / 2);
        double roomY = Math.Max(0, (Canvas.ActualHeight - panel.ActualHeight) / 2);
        offset.X = Math.Clamp(offset.X, -roomX, roomX);
        offset.Y = Math.Clamp(offset.Y, -roomY, roomY);
    }
}
