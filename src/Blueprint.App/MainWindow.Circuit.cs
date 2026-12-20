using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;
using Condition = Blueprint.Format.Condition;

namespace Blueprint.App;

/// <summary>
/// The circuit and logistic panels beside a building's window, and the pieces every later setting is made
/// of: a signal slot and the game's signal picker, a condition (signal, comparator, signal or constant), the
/// red and green networks of a part, and "Enable if". As in the game, the circuit panel is all there without
/// a wire but greyed out until one is attached; the logistic panel needs no wire.
/// </summary>
public partial class MainWindow
{
    private enum Side { None, Circuit, Logistic }

    private Side _side;                       // the panel open beside the window
    private string _pickQuality = "normal";   // the quality the picker gives the next signal
    private int _pickGroup;                   // the picker's tab

    private static readonly IReadOnlySet<string> EnableIfWildcards = new HashSet<string> { "signal-everything", "signal-anything" };
    private const double PickSlot = 34, PickTab = 46;

    private void CircuitButton_Click(object sender, RoutedEventArgs e)
    {
        _side = _side == Side.Circuit ? Side.None : Side.Circuit;
        ShowSettings();
    }

    private void LogisticButton_Click(object sender, RoutedEventArgs e)
    {
        _side = _side == Side.Logistic ? Side.None : Side.Logistic;
        ShowSettings();
    }

    /// <summary>The title bar's buttons and the panel beside the window, for the building shown.</summary>
    private void ShowSidePanel(BlueprintEntity entity, EntityInfo info)
    {
        var panel = CircuitPanel.For(info.Type, info.Name);
        CircuitButton.Visibility = panel is null ? Visibility.Collapsed : Visibility.Visible;
        LogisticButton.Visibility = panel is { Logistic: true } ? Visibility.Visible : Visibility.Collapsed;
        if (panel is null || _side == Side.Logistic && !panel.Logistic) _side = Side.None;
        CircuitButton.IsChecked = _side == Side.Circuit;
        LogisticButton.IsChecked = _side == Side.Logistic;
        SidePanelBody.Children.Clear();
        SidePanel.Visibility = _side == Side.None ? Visibility.Collapsed : Visibility.Visible;
        if (panel is null || _side == Side.None) return;
        if (_side == Side.Circuit) ShowCircuitPanel(entity, info, panel);
        else ShowLogisticPanel(entity);
    }

    private void ShowCircuitPanel(BlueprintEntity entity, EntityInfo info, CircuitPanel panel)
    {
        SidePanelTitle.Text = "Circuit connection";
        var (red, green) = WiresOn(entity);
        bool wired = red || green;
        if (!wired)
            SidePanelBody.Children.Add(Note("No red or green wire: attach one to change these, as in the game. Wiring by hand comes later; a wired blueprint from the library works now."));
        if (panel.Input)
        {
            SidePanelBody.Children.Add(PartHeader("Input", "input_networks", entity, wired, red, green));
            if (panel.EnableKey is { } key)
            {
                bool on = ControlBehavior.GetBool(entity, key);
                SidePanelBody.Children.Add(Check("Enable if", on, wired, v =>
                    Change(v ? $"Set {entity.Name} to work only when its condition holds" : $"Let {entity.Name} work whatever the network says",
                        e => ControlBehavior.SetBool(e, key, v))));
                SidePanelBody.Children.Add(ConditionEditor(ControlBehavior.GetCondition(entity), EnableIfWildcards, wired && on,
                    c => Change($"Changed {entity.Name}'s circuit condition", e => ControlBehavior.SetCondition(e, c))));
            }
            SidePanelBody.Children.Add(Note("Its other input settings come in a later step."));
        }
        if (panel.Output)
        {
            SidePanelBody.Children.Add(PartHeader("Output", "output_networks", entity, wired, red, green));
            SidePanelBody.Children.Add(Note("What it reads onto the network comes in a later step."));
        }
    }

    private void ShowLogisticPanel(BlueprintEntity entity)
    {
        SidePanelTitle.Text = "Logistic connection";
        bool on = ControlBehavior.GetBool(entity, "connect_to_logistic_network");
        SidePanelBody.Children.Add(Check("Connect to logistic network", on, true, v =>
            Change(v ? $"Connected {entity.Name} to the logistic network" : $"Disconnected {entity.Name} from the logistic network",
                e => ControlBehavior.SetBool(e, "connect_to_logistic_network", v))));
        SidePanelBody.Children.Add(new TextBlock { Text = "Enable if", Margin = new Thickness(0, 8, 0, 0), Opacity = on ? 1 : 0.45 });
        SidePanelBody.Children.Add(ConditionEditor(ControlBehavior.GetCondition(entity, "logistic_condition"), EnableIfWildcards, on,
            c => Change($"Changed {entity.Name}'s logistic condition", e => ControlBehavior.SetCondition(e, c, "logistic_condition"))));
        SidePanelBody.Children.Add(Note("The game offers this only within a roboport's reach; the designer can't tell which network a blueprint will stand in."));
    }

    /// <summary>Whether a red and a green wire reach the building (either side of a combinator counts).</summary>
    private (bool Red, bool Green) WiresOn(BlueprintEntity entity)
    {
        bool red = false, green = false;
        if (_history is null) return (red, green);
        int n = entity.EntityNumber;
        foreach (var w in _history.Blueprint.Wires)
            foreach (var (e, c) in new[] { (w.Entity1, w.Connector1), (w.Entity2, w.Connector2) })
                if (e == n)
                {
                    red |= c is 1 or 3;   // circuit red, and a combinator's red output
                    green |= c is 2 or 4;
                }
        return (red, green);
    }

    /// <summary>A part's header: its name and its red and green checkboxes (which wires it reads or writes).</summary>
    private FrameworkElement PartHeader(string title, string key, BlueprintEntity entity, bool wired, bool redWire, bool greenWire)
    {
        var networks = ControlBehavior.GetNetworks(entity, key);
        var bar = new DockPanel { Margin = new Thickness(0, 10, 0, 2), Opacity = wired ? 1 : 0.45 };
        var boxes = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(boxes, Dock.Right);
        CheckBox Box(string label, bool value, bool attached, Func<bool, Networks> with)
        {
            var box = new CheckBox
            {
                Content = label, IsChecked = value, IsEnabled = wired, Margin = new Thickness(8, 0, 0, 0),
                FontWeight = attached ? FontWeights.Bold : FontWeights.Normal,
                ToolTip = attached ? $"A {(label == "R" ? "red" : "green")} wire is attached" : null,
            };
            box.Click += (_, _) =>
            {
                var next = with(box.IsChecked == true);
                Change($"Set which wires {entity.Name}'s {title.ToLowerInvariant()} uses", e => ControlBehavior.SetNetworks(e, key, next));
            };
            return box;
        }
        boxes.Children.Add(Box("R", networks.Red, redWire, v => networks with { Red = v }));
        boxes.Children.Add(Box("G", networks.Green, greenWire, v => networks with { Green = v }));
        bar.Children.Add(boxes);
        bar.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        return bar;
    }

    private CheckBox Check(string label, bool value, bool enabled, Action<bool> set)
    {
        var box = new CheckBox { Content = label, IsChecked = value, IsEnabled = enabled, Margin = new Thickness(0, 6, 0, 0) };
        box.Click += (_, _) => set(box.IsChecked == true);
        return box;
    }

    private TextBlock Note(string text) => new()
    {
        Text = text, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap, FontSize = 11,
        Foreground = (Brush)FindResource("MutedForegroundBrush"),
    };

    /// <summary>
    /// A condition as the game lays it out: the first signal, the comparator (the game's list, in its order),
    /// and on the right a signal or a constant, picked from the same window.
    /// </summary>
    private FrameworkElement ConditionEditor(Condition condition, IReadOnlySet<string> wildcards, bool enabled, Action<Condition> set)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0), IsEnabled = enabled, Opacity = enabled ? 1 : 0.45 };
        line.Children.Add(SignalSlot(condition.First, wildcards, false, 0, pick => set(condition with { First = pick.Signal })));
        var comparator = new ComboBox { Width = 52, Margin = new Thickness(4, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
        foreach (var c in Condition.Comparators) comparator.Items.Add(c);
        comparator.SelectedItem = condition.Comparator;
        comparator.SelectionChanged += (_, _) =>
        {
            if (comparator.SelectedItem is string c && c != condition.Comparator) set(condition with { Comparator = c });
        };
        line.Children.Add(comparator);
        // The right side: a signal, or a constant when there is none (the game shows the number in the slot).
        line.Children.Add(SignalSlot(condition.Second, new HashSet<string>(), true, condition.Constant, pick =>
            set(pick.Signal is null ? condition with { Second = null, Constant = pick.Constant } : condition with { Second = pick.Signal })));
        return line;
    }

    /// <summary>What a slot was given: a signal, or none and a constant.</summary>
    private readonly record struct Picked(SignalId? Signal, int Constant);

    /// <summary>
    /// A signal slot: its icon with the quality's mark; a click opens the signal picker, a right click clears it
    /// (as in the game). A slot that takes a constant shows the number when it holds no signal.
    /// </summary>
    private ToggleButton SignalSlot(SignalId? signal, IReadOnlySet<string> wildcards, bool takesConstant, int constant, Action<Picked> pick)
    {
        var slot = new ToggleButton { Style = (Style)FindResource("PaletteSlot"), Focusable = false };
        if (signal is not null)
        {
            slot.Content = SignalIcon(signal);
            slot.ToolTip = Pretty(signal.Name) + (signal.Quality == "normal" ? "" : $" ({signal.Quality})") + ": right click to clear";
        }
        else if (takesConstant)
        {
            slot.Content = new TextBlock { Text = ConstantText(constant), FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
            slot.ToolTip = $"{constant}: click to set a constant or pick a signal";
            slot.MinWidth = 34;
            slot.Width = double.NaN;
        }
        else slot.ToolTip = "Click to pick a signal";
        slot.Click += (_, _) =>
        {
            slot.IsChecked = true;
            OpenSignalPicker(slot, wildcards, takesConstant ? constant : null, pick);
        };
        slot.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (signal is not null) pick(new Picked(null, takesConstant ? constant : 0));
        };
        return slot;
    }

    /// <summary>A constant as the game shows it in a slot: 1500 as 1.5k, and so on.</summary>
    private static string ConstantText(int value)
    {
        double a = Math.Abs((double)value);
        return a >= 1e9 ? $"{value / 1e9:0.#}G" : a >= 1e6 ? $"{value / 1e6:0.#}M" : a >= 1e4 ? $"{value / 1e3:0.#}k" : value.ToString();
    }

    private UIElement SignalIcon(SignalId signal)
    {
        var grid = new Grid { Width = SlotIcon, Height = SlotIcon };
        if (_prototypes!.SignalIcon(signal.Type, signal.Name) is { } icon) grid.Children.Add(Icon(icon, SlotIcon));
        else grid.Children.Add(new TextBlock { Text = "?", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        if (signal.Quality != "normal" && _prototypes.QualityIcon(signal.Quality) is { } q)
        {
            var mark = Icon(q, SlotIcon / 2);
            mark.HorizontalAlignment = HorizontalAlignment.Left;
            mark.VerticalAlignment = VerticalAlignment.Bottom;
            grid.Children.Add(mark);
        }
        return grid;
    }

    /// <summary>
    /// The game's "Select a signal": its tabs (item groups) and rows (subgroups), ten to a row; a search box;
    /// the quality the signal is picked at along the bottom. A slot that takes a constant has a box for it on top.
    /// </summary>
    private void OpenSignalPicker(ToggleButton target, IReadOnlySet<string> wildcards, int? constant, Action<Picked> pick)
    {
        if (_prototypes is null) return;
        var groups = _prototypes.Signals.GroupsFor(wildcards);
        if (groups.Count == 0) return;
        var popup = new Popup { PlacementTarget = target, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = false };
        popup.Closed += (_, _) => target.IsChecked = false;
        void Picked(Picked p)
        {
            popup.IsOpen = false;
            pick(p);
        }

        var body = new StackPanel { Width = PickSlot * 10 + 24 };
        var search = new TextBox { Margin = new Thickness(0, 0, 0, 6), ToolTip = "Search by name" };
        if (constant is { } k)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var set = new Button { Content = "Set", Margin = new Thickness(6, 0, 0, 0) };
            DockPanel.SetDock(set, Dock.Right);
            var box = new TextBox { Text = k.ToString(), VerticalContentAlignment = VerticalAlignment.Center };
            void SetConstant()
            {
                if (int.TryParse(box.Text.Trim(), out int v)) Picked(new Picked(null, v));
                else Message("A constant is a whole number from -2147483648 to 2147483647, as the game takes it.");
            }
            set.Click += (_, _) => SetConstant();
            box.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter) SetConstant();
            };
            row.Children.Add(set);
            row.Children.Add(new TextBlock { Text = "Constant", Width = 64, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(box);
            body.Children.Add(row);
        }
        body.Children.Add(search);
        var tabs = new WrapPanel { Width = PickTab * 6 + 2, HorizontalAlignment = HorizontalAlignment.Left };
        var grid = new StackPanel();
        var scroll = new ScrollViewer
        {
            Content = grid, Height = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(0, 6, 0, 6),
        };
        var qualities = new StackPanel { Orientation = Orientation.Horizontal };
        if (_pickGroup >= groups.Count) _pickGroup = 0;

        void ShowRows(IEnumerable<IReadOnlyList<SignalChoice>> rows)
        {
            grid.Children.Clear();
            foreach (var row in rows)
            {
                var panel = new WrapPanel { Width = PickSlot * 10 + 2 };
                foreach (var s in row)
                {
                    var slot = new ToggleButton
                    {
                        Style = (Style)FindResource("PaletteSlot"),
                        Content = s.Icon.Count > 0 ? Icon(s.Icon[0], SlotIcon) : new TextBlock { Text = "?" },
                        ToolTip = Pretty(s.Name) + (s.Type is "item" ? "" : $" ({s.Type})"),
                    };
                    var choice = s;
                    slot.Click += (_, _) => Picked(new Picked(new SignalId(choice.Type, choice.Name, _pickQuality), 0));
                    panel.Children.Add(slot);
                }
                grid.Children.Add(panel);
            }
            scroll.ScrollToTop();
            ResolvePaletteIcons();
        }
        void ShowTab()
        {
            for (int i = 0; i < tabs.Children.Count; i++) ((ToggleButton)tabs.Children[i]).IsChecked = i == _pickGroup;
            ShowRows(groups[_pickGroup].Rows);
        }
        for (int g = 0; g < groups.Count; g++)
        {
            int index = g;
            var tab = new ToggleButton { Style = (Style)FindResource("PaletteTab"), Content = IconImageFor(groups[g].Icon, TabIcon), ToolTip = Pretty(groups[g].Name) };
            tab.Click += (_, _) =>
            {
                _pickGroup = index;
                search.Text = "";
                ShowTab();
            };
            tabs.Children.Add(tab);
        }
        search.TextChanged += (_, _) =>
        {
            string text = search.Text.Trim().Replace(' ', '-');
            if (text.Length == 0)
            {
                ShowTab();
                return;
            }
            foreach (ToggleButton t in tabs.Children) t.IsChecked = false;
            var found = groups.SelectMany(g => g.Rows).SelectMany(r => r)
                .Where(s => s.Name.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();
            ShowRows(found.Chunk(10).Select(c => (IReadOnlyList<SignalChoice>)c));
        };

        void ShowQualities()
        {
            qualities.Children.Clear();
            foreach (var q in _prototypes.Settings.Qualities)
            {
                var button = new ToggleButton
                {
                    Style = (Style)FindResource("PaletteSlot"), IsChecked = q.Name == _pickQuality, ToolTip = Pretty(q.Name),
                    Content = q.Icon is { } qi ? Icon(qi, 22) : new TextBlock { Text = Pretty(q.Name)[..1] },
                };
                string name = q.Name;
                button.Click += (_, _) =>
                {
                    _pickQuality = name;
                    ShowQualities();
                };
                qualities.Children.Add(button);
            }
            ResolvePaletteIcons();
        }

        body.Children.Add(tabs);
        body.Children.Add(scroll);
        var bottom = new DockPanel();
        bottom.Children.Add(new TextBlock { Text = "Quality", Width = 64, VerticalAlignment = VerticalAlignment.Center });
        bottom.Children.Add(qualities);
        body.Children.Add(bottom);
        ShowQualities();
        ShowTab();

        popup.Child = new Border
        {
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = "Select a signal", FontSize = 14, Margin = new Thickness(0, 0, 0, 6) },
                    body,
                },
            },
            Padding = new Thickness(10), Background = (Brush)FindResource("NormalBrush"),
            BorderBrush = (Brush)FindResource("NormalBorderBrush"), BorderThickness = new Thickness(1),
        };
        popup.IsOpen = true;
        search.Focus();
    }
}
