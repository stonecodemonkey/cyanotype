using System.IO;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// The Ratio window (m4-design-step6 §5): the Ratio mod's program editor for its combinator and billboards, as the
/// mod's window shows a ghost (game-reference\windows\probe-6\ratio-ghost.png). Its words, script library and
/// reference are read from the user's own copy of the mod (<see cref="RatioMod"/>); the program is the entity's
/// <c>tags.ratio_source</c>, and Game alerts its <c>tags.ratio_game_alerts</c>.
/// </summary>
public partial class MainWindow
{
    private const double RatioBoxWidth = 560, RatioBoxHeight = 440, RatioRightWidth = 330;

    private RatioMod? _ratio;
    private bool _ratioLoaded;
    private JsonObject? _ratioOf;      // the building the draft belongs to
    private string _ratioDraft = "";   // the box's text, kept through the window's rebuilds (undo, redo)
    private string _ratioApplied = ""; // the program as last seen in the building
    private int _ratioCaret;
    private string? _ratioNote;        // the line under the box: the mod's last message, or its ghost note
    private bool _ratioReference;      // the right frame shows the reference, not the values
    private TextBox? _ratioBox;
    private TextBlock? _ratioNoteText;

    /// <summary>The user's Ratio mod, read once; null when it isn't installed.</summary>
    private RatioMod? Ratio
    {
        get
        {
            if (!_ratioLoaded && _install is not null)
            {
                _ratioLoaded = true;
                try { _ratio = RatioMod.Load(_install); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { _ratio = null; }
            }
            return _ratio;
        }
    }

    private static string RatioSource(BlueprintEntity entity) =>
        entity.Json["tags"] is JsonObject tags && tags["ratio_source"] is JsonValue v && v.TryGetValue(out string? s) ? s : "";

    private static bool RatioAlerts(BlueprintEntity entity) =>
        entity.Json["tags"] is JsonObject tags && tags["ratio_game_alerts"] is JsonValue v && v.TryGetValue(out bool b) && b;

    /// <summary>The box's text as the mod keeps it: line ends without <c>\r</c>.</summary>
    private static string RatioText(string text) => text.Replace("\r\n", "\n").Replace("\r", "\n");

    private bool RatioDirty => _ratioOf is not null && RatioText(_ratioDraft) != _ratioApplied;

    /// <summary>The window: a left frame (toolbar, program box, note), a right frame (values or reference), the footer.</summary>
    private void RatioColumns(BlueprintEntity entity, EntityInfo info, RatioMod mod)
    {
        // The draft follows the building unless it holds edits: an undone Apply shows the program undone.
        string applied = RatioSource(entity);
        if (_ratioOf != entity.Json)
        {
            _ratioOf = entity.Json;
            _ratioDraft = applied;
            _ratioCaret = 0;
            _ratioNote = null;
            _ratioReference = false;
        }
        else if (RatioText(_ratioDraft) == _ratioApplied && applied != _ratioApplied) _ratioDraft = applied;
        _ratioApplied = applied;

        bool board = entity.Name != RatioMod.Name;
        BuildingTitle.Text = mod.Text(board ? "ratio-gui.board-title" : "ratio-gui.title", entity.EntityNumber);

        // ---- Left frame ----
        var left = new StackPanel();
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        Button Bar(string key, double width, Action click)
        {
            var b = new Button { Content = mod.Text($"ratio-gui.{key}"), Width = width, Height = 30, Margin = new Thickness(0, 0, 8, 0), ToolTip = Tip(mod, $"ratio-gui.{key}-tooltip") };
            b.Click += (_, _) => click();
            return b;
        }
        toolbar.Children.Add(Bar("apply", 108, () => RatioApply(mod)));
        toolbar.Children.Add(Bar("revert", 108, () => RatioRevert(mod)));
        var pick = Slot(null, true, _ => RatioPickSignal(mod), () => { }, null);
        pick.ToolTip = Tip(mod, "ratio-gui.pick-tooltip");
        pick.Margin = new Thickness(0, 0, 8, 0);
        toolbar.Children.Add(pick);
        if (mod.Library.Count > 0)
        {
            var load = new Button
            {
                Width = 280, Height = 30, Margin = new Thickness(0, 0, 8, 0),
                ToolTip = Tip(mod, "ratio-gui.examples-tooltip"),
            };
            var face = new DockPanel { Width = 280 - 24 };
            var arrow = new TextBlock { Text = "\uE70D", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(arrow, Dock.Right);
            face.Children.Add(arrow);
            face.Children.Add(new TextBlock { Text = mod.Text("ratio-gui.examples"), VerticalAlignment = VerticalAlignment.Center });
            load.Content = face;
            var menu = new ContextMenu { PlacementTarget = load, Placement = PlacementMode.Bottom, MinWidth = 280 };
            foreach (var script in mod.Library)
            {
                var item = new MenuItem { Header = script.Title };
                item.Click += (_, _) => RatioLoad(mod, script);
                menu.Items.Add(item);
            }
            load.Click += (_, _) => menu.IsOpen = true;
            toolbar.Children.Add(load);
        }
        // A plain button, as the mod's: it switches the right frame, and stays as it is.
        var reference = new Button
        {
            Content = mod.Text("ratio-gui.reference"), Width = 108, Height = 30, Margin = new Thickness(0, 0, 8, 0),
            IsEnabled = mod.Builtins.Count > 0, ToolTip = Tip(mod, "ratio-gui.reference-tooltip"),
        };
        toolbar.Children.Add(reference);
        var alerts = new CheckBox
        {
            Content = mod.Text("ratio-gui.game-alerts"), IsChecked = RatioAlerts(entity), VerticalAlignment = VerticalAlignment.Center,
            ToolTip = Tip(mod, "ratio-gui.game-alerts-tooltip"),
        };
        alerts.Click += (_, _) => RatioGameAlerts(mod, alerts.IsChecked == true);
        toolbar.Children.Add(alerts);
        left.Children.Add(toolbar);

        var box = new TextBox
        {
            Text = _ratioDraft, Width = RatioBoxWidth, Height = RatioBoxHeight, HorizontalAlignment = HorizontalAlignment.Left,
            AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, VerticalContentAlignment = VerticalAlignment.Top,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            // The game's text box: light grey, dark text (ratio-ghost.png).
            Background = new SolidColorBrush(Color.FromRgb(131, 131, 131)), Foreground = new SolidColorBrush(Color.FromRgb(20, 20, 20)),
            CaretBrush = Brushes.Black, SelectionBrush = new SolidColorBrush(Color.FromRgb(255, 166, 50)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(45, 45, 45)), BorderThickness = new Thickness(1), Padding = new Thickness(3),
        };
        box.CaretIndex = Math.Min(_ratioCaret, box.Text.Length);
        box.TextChanged += (_, _) =>
        {
            _ratioDraft = box.Text;
            ShowRatioNote(mod);
        };
        box.SelectionChanged += (_, _) => _ratioCaret = box.CaretIndex;
        box.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { Keyboard.Focus(this); e.Handled = true; }
        };
        _ratioBox = box;
        left.Children.Add(box);
        _ratioNoteText = new TextBlock { Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = RatioBoxWidth + 300 };
        left.Children.Add(_ratioNoteText);
        ShowRatioNote(mod);

        // ---- Right frame ----
        var right = new Border { Style = (Style)FindResource("GameColumn"), Width = RatioRightWidth, Margin = new Thickness(10, 0, 0, 0) };
        right.Child = _ratioReference ? RatioReference(mod) : RatioValues(mod);
        reference.Click += (_, _) =>
        {
            _ratioReference = !_ratioReference;
            right.Child = _ratioReference ? RatioReference(mod) : RatioValues(mod);
        };

        var frames = new StackPanel { Orientation = Orientation.Horizontal };
        frames.Children.Add(new Border { Style = (Style)FindResource("GameColumn"), Child = left });
        frames.Children.Add(right);
        var whole = new StackPanel();
        whole.Children.Add(frames);
        whole.Children.Add(Text(mod.Text("ratio-status.ghost"), top: 8));
        BuildingColumns.Children.Add(whole);
    }

    /// <summary>A tooltip of the mod's, or none when the mod has no such word.</summary>
    private static object? Tip(RatioMod mod, string key) =>
        mod.Locale.Get(key) is null ? null : new TextBlock { Text = mod.Text(key), TextWrapping = TextWrapping.Wrap, MaxWidth = 360 };

    /// <summary>The line under the box: the mod's last message (the ghost note at first), and "unapplied changes" in yellow.</summary>
    private void ShowRatioNote(RatioMod mod)
    {
        if (_ratioNoteText is not { } note) return;
        note.Inlines.Clear();
        note.Inlines.Add(new System.Windows.Documents.Run(_ratioNote ?? mod.Text("ratio-gui.ghost-note")) { Foreground = (Brush)FindResource("MutedForegroundBrush") });
        if (RatioDirty)
            note.Inlines.Add(new System.Windows.Documents.Run("   " + StripRichText(mod.Text("ratio-gui.unapplied"))) { Foreground = new SolidColorBrush(Color.FromRgb(255, 222, 61)) });
    }

    /// <summary>A line of the game's rich text without its tags ("[color=yellow]...[/color]").</summary>
    private static string StripRichText(string text) => Regex.Replace(text, @"\[/?[a-z\-]+(=[^\]]*)?\]", "");

    /// <summary>Apply: the box's text, without <c>\r</c>, becomes the program, written even when empty. One step of undo.</summary>
    private void RatioApply(RatioMod mod)
    {
        string text = RatioText(_ratioDraft);
        _ratioNote = mod.Text("ratio-gui.ghost-applied");
        if (SettingsEntity is { } entity && RatioSource(entity) == text && entity.Json["tags"] is JsonObject t && t.ContainsKey("ratio_source"))
        {
            ShowRatioNote(mod);
            return;
        }
        _ratioApplied = text; // the rebuild after the edit keeps the box as it is
        Change(mod.Text("ratio-gui.apply") + " the program", e =>
        {
            var tags = e.Json["tags"] as JsonObject ?? new JsonObject();
            tags["ratio_source"] = text;
            e.Json["tags"] = tags;
        });
        FocusRatioBox();
    }

    /// <summary>Revert: the program as last applied, back in the box.</summary>
    private void RatioRevert(RatioMod mod)
    {
        _ratioNote = mod.Text("ratio-gui.reverted");
        if (_ratioBox is { } box) box.Text = _ratioApplied;
        else _ratioDraft = _ratioApplied;
        ShowRatioNote(mod);
        FocusRatioBox();
    }

    /// <summary>A script from the mod's library replaces the box's text, not yet applied.</summary>
    private void RatioLoad(RatioMod mod, RatioScript script)
    {
        _ratioNote = mod.Text("ratio-gui.example-loaded", script.Title);
        if (_ratioBox is { } box)
        {
            box.Text = script.Source;
            box.CaretIndex = 0;
            box.ScrollToHome();
        }
        else _ratioDraft = script.Source;
        ShowRatioNote(mod);
        FocusRatioBox();
    }

    /// <summary>
    /// The signal button: the picked signal's Ratio literal goes in at the caret. The mod adds it at the end because the
    /// game's text box can't tell it the caret (m4-design-step6 §5).
    /// </summary>
    private void RatioPickSignal(RatioMod mod)
    {
        OpenSignalPicker(null, NoWildcards, null, picked =>
        {
            if (picked.Signal is not { } s || _prototypes is not { } prototypes) return;
            string literal = RatioLiteral.Of(s.Type, s.Name, s.Quality, (t, n) => prototypes.SignalIcon(t, n) is not null);
            if (_ratioBox is { } box)
            {
                int at = Math.Min(_ratioCaret, box.Text.Length);
                if (box.SelectionLength > 0 && box.SelectionStart == at) box.SelectedText = "";
                box.Text = box.Text.Insert(at, literal);
                box.CaretIndex = at + literal.Length;
            }
            _ratioNote = null;
            ShowRatioNote(mod);
            FocusRatioBox();
        });
    }

    /// <summary>Game alerts takes effect at once: <c>tags.ratio_game_alerts</c>, removed when cleared. One step of undo.</summary>
    private void RatioGameAlerts(RatioMod mod, bool on)
    {
        _ratioNote = mod.Text(on ? "ratio-gui.game-alerts-on" : "ratio-gui.game-alerts-off");
        Change((on ? "Ticked " : "Cleared ") + mod.Text("ratio-gui.game-alerts"), e =>
        {
            var tags = e.Json["tags"] as JsonObject;
            if (on)
            {
                tags ??= new JsonObject();
                tags["ratio_game_alerts"] = true;
                e.Json["tags"] = tags;
            }
            else if (tags is not null)
            {
                tags.Remove("ratio_game_alerts");
                if (tags.Count == 0) e.Json.Remove("tags");
            }
        });
    }

    private void FocusRatioBox()
    {
        Dispatcher.BeginInvoke(() => { if (_ratioBox is { } box && box.IsVisible) Keyboard.Focus(box); }, System.Windows.Threading.DispatcherPriority.Input);
    }

    /// <summary>The values view, as a ghost shows it: the title and "No values yet".</summary>
    private FrameworkElement RatioValues(RatioMod mod)
    {
        var panel = new StackPanel();
        panel.Children.Add(Heading(mod.Text("ratio-gui.values")));
        panel.Children.Add(Text(mod.Text("ratio-gui.no-values"), muted: true, top: 0));
        return panel;
    }

    /// <summary>
    /// The reference: the built-ins by group, in the mod's order; one from a later milestone greyed with its number,
    /// its example as the tooltip. The script's own functions need the mod's compiler and are left out.
    /// </summary>
    private FrameworkElement RatioReference(RatioMod mod)
    {
        var panel = new StackPanel();
        panel.Children.Add(Heading(mod.Text("ratio-gui.reference")));
        var groups = mod.Groups.Concat(mod.Builtins.Select(b => b.Group).Where(g => !mod.Groups.Contains(g)).Distinct());
        foreach (string group in groups)
        {
            var entries = mod.Builtins.Where(b => b.Group == group).ToList();
            if (entries.Count == 0) continue;
            panel.Children.Add(Heading(group, 8));
            foreach (var b in entries)
            {
                bool later = b.Milestone > mod.Current;
                string signature = later ? mod.Text("ratio-gui.ref-later", b.Signature, b.Milestone) : b.Signature;
                var entry = new StackPanel { Margin = new Thickness(0, 0, 0, 5), Opacity = later ? 0.45 : 1, Background = Brushes.Transparent };
                entry.Children.Add(new TextBlock { Text = signature, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)FindResource("TextBrush") });
                if (b.Description.Length > 0)
                    entry.Children.Add(new TextBlock { Text = b.Description, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)FindResource("MutedForegroundBrush") });
                if (b.Example.Length > 0) entry.ToolTip = mod.Text("ratio-gui.ref-example", b.Example);
                panel.Children.Add(entry);
            }
        }
        return new ScrollViewer
        {
            Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxHeight = RatioBoxHeight + 50,
        };
    }

    /// <summary>
    /// Before the window closes: unapplied edits to a program are applied or discarded, as the user says. False keeps
    /// the window open (the question closed unanswered); <paramref name="mayStay"/> false discards instead.
    /// </summary>
    private bool RatioMayClose(bool mayStay = true)
    {
        if (_ratioOf is null) return true;
        if (RatioDirty && SettingsEntity is { } entity && Ratio is { } mod)
        {
            string name = mod.Text(entity.Name != RatioMod.Name ? "ratio-gui.board-title" : "ratio-gui.title", entity.EntityNumber);
            bool? apply = ChoiceDialog.Ask(this, name, $"{name} has edits to its program that aren't applied.",
                mod.Text("ratio-gui.apply"), "Discard");
            if (apply is null && mayStay) return false;
            if (apply == true) RatioApply(mod);
        }
        _ratioOf = null;
        _ratioBox = null;
        _ratioNoteText = null;
        return true;
    }
}
