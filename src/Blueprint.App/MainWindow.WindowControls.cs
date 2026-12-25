using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Blueprint.Format;
using Blueprint.GameData;
using Condition = Blueprint.Format.Condition;

namespace Blueprint.App;

/// <summary>
/// The shared controls of the building windows (m4-design §4): the slot, the condition, a part's header, and
/// the checkbox row, switch, radio group, slider with its number box, and rule. Each is one control here,
/// used by every window that has it. A disabled control is drawn faint and ignores clicks.
/// </summary>
public partial class MainWindow
{
    /// <summary>Which wildcards a signal slot offers (§4.2's table).</summary>
    private static readonly IReadOnlySet<string> NoWildcards = new HashSet<string>();
    private static readonly IReadOnlySet<string> ConditionWildcards = new HashSet<string> { "signal-everything", "signal-anything" };

    // ---- §4.1 Slot ----

    /// <summary>
    /// A slot: the game's 40 px square, holding an icon, a number, or nothing. Left click and right click (which
    /// clears it, as in the game) go to the caller. Disabled: faint, no hover, clicks ignored.
    /// </summary>
    private ToggleButton Slot(UIElement? content, bool enabled, Action<bool>? left, Action? right = null, string? tip = null)
    {
        var slot = new ToggleButton
        {
            Style = (Style)FindResource("PickerSlot"),
            Content = content,
            IsEnabled = enabled,
            ToolTip = tip,
            Opacity = enabled ? 1 : 0.45,
        };
        ToolTipService.SetShowOnDisabled(slot, true);
        slot.Click += (_, _) =>
        {
            slot.IsChecked = false;
            left?.Invoke(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
        };
        slot.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            right?.Invoke();
        };
        return slot;
    }

    /// <summary>An icon with its quality's mark in the lower-left quarter (none for normal), as the game draws a slot.</summary>
    private UIElement QualityIcon(IconLayer? icon, string? quality, double size = PickerGrid.SlotIcon)
    {
        var grid = new Grid { Width = size, Height = size };
        if (icon is { } i) grid.Children.Add(LayerIcon(i, size));
        if (quality is not null and not "normal" && _prototypes?.QualityIcon(quality) is { } q)
        {
            var mark = LayerIcon(q, size / 2);
            mark.HorizontalAlignment = HorizontalAlignment.Left;
            mark.VerticalAlignment = VerticalAlignment.Bottom;
            grid.Children.Add(mark);
        }
        return grid;
    }

    private UIElement? SignalContent(SignalId? signal) =>
        signal is null ? null : QualityIcon(_prototypes?.SignalIcon(signal.Type, signal.Name), signal.Quality);

    /// <summary>A constant as the game shows it in a slot: 1500 as 1.5k, and so on.</summary>
    private static string ConstantText(int value)
    {
        long a = Math.Abs((long)value);
        string sign = value < 0 ? "-" : "";
        if (a >= 1_000_000_000) return sign + Short(a / 1e9) + "G";
        if (a >= 1_000_000) return sign + Short(a / 1e6) + "M";
        if (a >= 1_000) return sign + Short(a / 1e3) + "k";
        return value.ToString();
        static string Short(double v) => v >= 100 ? Math.Floor(v).ToString() : (Math.Floor(v * 10) / 10).ToString("0.#");
    }

    /// <summary>
    /// A signal slot: a click opens "Select a signal" with the wildcards its use allows; a right click clears it.
    /// </summary>
    private ToggleButton SignalSlot(SignalId? signal, IReadOnlySet<string> wildcards, bool enabled, Action<SignalId?> set, string? tip = null) =>
        Slot(SignalContent(signal), enabled,
            _ => OpenSignalPicker(signal, wildcards, null, picked => set(picked.Signal)),
            () => set(null), tip ?? (signal is null ? null : Pretty(signal.Name)));

    // ---- §4.4 Condition ----

    /// <summary>The game's condition row: the first signal, the comparator, and a signal or a constant.</summary>
    private FrameworkElement ConditionRow(Condition condition, IReadOnlySet<string> wildcards, bool enabled, Action<Condition> set)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
        row.Children.Add(SignalSlot(condition.First, wildcards, enabled, s => set(condition with { First = s })));
        var comparator = new ComboBox { Width = 56, Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, IsEnabled = enabled };
        foreach (var c in Condition.Comparators) comparator.Items.Add(c);
        comparator.SelectedItem = Condition.Normalize(condition.Comparator);
        comparator.SelectionChanged += (_, _) =>
        {
            if (comparator.SelectedItem is string c && c != condition.Comparator) set(condition with { Comparator = c });
        };
        row.Children.Add(comparator);
        UIElement second = condition.Second is { } s2
            ? SignalContent(s2)!
            : new TextBlock { Text = ConstantText(condition.Constant), FontSize = 15, Foreground = (Brush)FindResource("TextBrush") };
        row.Children.Add(Slot(second, enabled,
            _ => OpenSignalPicker(condition.Second, NoWildcards, condition.Constant,
                picked => set(condition with { Second = picked.Signal, Constant = picked.Signal is null ? picked.Constant : condition.Constant })),
            () => set(condition with { Second = null, Constant = 0 })));
        return row;
    }

    // ---- §4.5 Part header ----

    /// <summary>A part of a circuit panel: its name, and R and G (which wires it uses), the wire's own colour lit.</summary>
    private FrameworkElement PartHeader(string title, Networks networks, (bool Red, bool Green) wires, bool enabled, Action<Networks> set)
    {
        var bar = new DockPanel();
        var boxes = new StackPanel { Orientation = Orientation.Horizontal };
        CheckBox Box(string label, bool value, bool lit, Func<bool, Networks> with)
        {
            var text = new TextBlock { Text = label };
            if (lit) text.Foreground = new SolidColorBrush(Color.FromRgb(0xF0, 0xA0, 0x30)); // the game's orange for an attached wire
            var box = new CheckBox { Content = text, IsChecked = value, IsEnabled = enabled, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            box.Click += (_, _) => set(with(box.IsChecked == true));
            return box;
        }
        boxes.Children.Add(Box("R", networks.Red, wires.Red, v => networks with { Red = v }));
        boxes.Children.Add(Box("G", networks.Green, wires.Green, v => networks with { Green = v }));
        DockPanel.SetDock(boxes, Dock.Right);
        bar.Children.Add(boxes);
        bar.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        return new Border { Style = (Style)FindResource("PartHeader"), Child = bar };
    }

    // ---- §4.6 Checkbox row, switch, radio group, slider, rule ----

    /// <summary>A checkbox and its label; what it governs sits under it, indented, greyed until it is ticked.</summary>
    private FrameworkElement CheckRow(string label, bool value, bool enabled, Action<bool> set, params Func<bool, UIElement>[] governed)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        var box = new CheckBox { Content = label, IsChecked = value, IsEnabled = enabled, FontWeight = FontWeights.SemiBold };
        box.Click += (_, _) => set(box.IsChecked == true);
        panel.Children.Add(box);
        foreach (var make in governed)
        {
            var child = make(enabled && value);
            if (child is FrameworkElement f) f.Margin = new Thickness(20, f.Margin.Top, f.Margin.Right, f.Margin.Bottom);
            panel.Children.Add(child);
        }
        return panel;
    }

    /// <summary>The game's two-position switch, a word on each side; the chosen word bright.</summary>
    private FrameworkElement Switch(string left, string right, bool isRight, bool enabled, Action<bool> set)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0), IsEnabled = enabled };
        Brush bright = (Brush)FindResource("TextBrush"), dim = (Brush)FindResource("MutedForegroundBrush");
        row.Children.Add(new TextBlock { Text = left, FontWeight = isRight ? FontWeights.Normal : FontWeights.SemiBold, Foreground = isRight ? dim : bright, VerticalAlignment = VerticalAlignment.Center });
        var track = new Border
        {
            Width = 32, Height = 16, CornerRadius = new CornerRadius(8), Margin = new Thickness(6, 0, 6, 0),
            Background = (Brush)FindResource("NormalBorderBrush"), Cursor = enabled ? Cursors.Hand : null,
            Child = new Ellipse
            {
                Width = 12, Height = 12, Fill = bright, Margin = new Thickness(2, 0, 2, 0),
                HorizontalAlignment = isRight ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            },
        };
        track.MouseLeftButtonUp += (_, _) => { if (enabled) set(!isRight); };
        row.Children.Add(track);
        row.Children.Add(new TextBlock { Text = right, FontWeight = isRight ? FontWeights.SemiBold : FontWeights.Normal, Foreground = isRight ? bright : dim, VerticalAlignment = VerticalAlignment.Center });
        row.Opacity = enabled ? 1 : 0.45;
        return row;
    }

    /// <summary>One radio per choice, as the game lists them; none chosen where the game shows none (<paramref name="chosen"/> -1).</summary>
    private FrameworkElement RadioGroup(IReadOnlyList<string> choices, int chosen, bool enabled, Action<int> set, bool across = false)
    {
        var panel = new StackPanel { Orientation = across ? Orientation.Horizontal : Orientation.Vertical, Margin = new Thickness(0, 4, 0, 0) };
        string group = Guid.NewGuid().ToString("N");
        for (int i = 0; i < choices.Count; i++)
        {
            int at = i;
            var radio = new RadioButton
            {
                Content = choices[i], GroupName = group, IsChecked = i == chosen, IsEnabled = enabled,
                Margin = across ? new Thickness(0, 0, 14, 0) : new Thickness(0, 2, 0, 2),
            };
            radio.Click += (_, _) => { if (at != chosen) set(at); };
            panel.Children.Add(radio);
        }
        return panel;
    }

    /// <summary>
    /// A slider over the game's everyday range and a box that takes any value the field holds, typed. A value
    /// beyond the slider's end leaves it at its end. The box writes on Enter or when it loses focus.
    /// </summary>
    private FrameworkElement SliderBox(int sliderMin, int sliderMax, int min, int max, int value, bool enabled, Action<int> set)
    {
        var row = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        var box = new TextBox { Width = 70, Text = value.ToString(), IsEnabled = enabled, Margin = new Thickness(8, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
        var slider = new Slider
        {
            Minimum = sliderMin, Maximum = sliderMax, Value = Math.Clamp(value, sliderMin, sliderMax), IsEnabled = enabled,
            TickFrequency = 1, IsSnapToTickEnabled = true, TickPlacement = TickPlacement.BottomRight, VerticalAlignment = VerticalAlignment.Center,
        };
        slider.PreviewMouseLeftButtonUp += (_, _) => { if ((int)slider.Value != value) set((int)slider.Value); };
        slider.ValueChanged += (_, _) => box.Text = ((int)slider.Value).ToString();
        void Commit()
        {
            if (int.TryParse(box.Text.Trim(), out int typed) && Math.Clamp(typed, min, max) is var v && v != value) set(v);
            else box.Text = value.ToString();
        }
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { Commit(); e.Handled = true; }
            else if (e.Key == Key.Escape) { box.Text = value.ToString(); Keyboard.Focus(this); e.Handled = true; } // Esc undoes the typing, not the window
        };
        box.LostKeyboardFocus += (_, _) => Commit();
        DockPanel.SetDock(box, Dock.Right);
        row.Children.Add(box);
        row.Children.Add(slider);
        return row;
    }

    private Border Rule() => new() { Style = (Style)FindResource("GameRule") };

    /// <summary>A plain line of text in a window, as the game labels a row.</summary>
    private TextBlock Text(string text, bool muted = false, double top = 6) => new()
    {
        Text = text, Margin = new Thickness(0, top, 0, 0), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
        Foreground = (Brush)FindResource(muted ? "MutedForegroundBrush" : "TextBrush"),
    };

    /// <summary>A label on the left and a control on the right, as the game's "Control signal [S]".</summary>
    private FrameworkElement LabelledRow(string label, UIElement control, bool enabled)
    {
        var row = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        DockPanel.SetDock(control, Dock.Right);
        row.Children.Add(control);
        row.Children.Add(new TextBlock
        {
            Text = label, VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)FindResource(enabled ? "TextBrush" : "MutedForegroundBrush"),
        });
        return row;
    }

    private Image LayerIcon(IconLayer layer, double size)
    {
        var image = new Image { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        (_iconSink ?? _settingsIcons).Add((image, layer, size));
        return image;
    }

    private Image IconOf(IReadOnlyList<IconLayer> icon, double size) => PaletteIcon(icon, size, _settingsIcons);
}
