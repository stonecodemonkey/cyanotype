using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// "Parametrised build" (docs/blueprint-parameters.md §6): a parametrised blueprint pasted with Ctrl+V asks for its
/// values over the canvas, the blueprint in hand redrawn with each pick; the check closes the panel and the hand
/// places with them; × puts the blueprint away.
/// </summary>
public partial class MainWindow
{
    private HeldBlueprint? _buildHeld;             // the blueprint the panel asks for
    private IReadOnlyList<BuildSlot> _buildSlots = [];
    private readonly Dictionary<int, BuildValue> _buildIds = [];
    private readonly Dictionary<int, long> _buildNumbers = [];
    private Point? _buildDrag;
    private readonly List<(Image Image, IconLayer Layer, double Size)> _buildIcons = [];

    private bool BuildOpen => BuildPanel.Visibility == Visibility.Visible;

    /// <summary>The game's facts the build reads (§6.2, §6.3), from the game data.</summary>
    private sealed class GameParameterFacts(MachineSettings settings) : IParameterFacts
    {
        public IReadOnlyList<(string Type, string Name, double Amount)>? Ingredients(string recipe) => settings.IngredientsInGameOrder(recipe);
        public string? DefaultRecipe(string type, string name) => settings.DefaultRecipe(type, name);
        public double? CraftingTime(string recipe) => settings.Recipe(recipe)?.Energy;
        public int? StackSize(string item) => settings.Item(item)?.StackSize;
        public int? RocketCapacity(string item) => settings.RocketCapacity(item);
    }

    /// <summary>Which buildings hold sites: the game's own, with a window (§4).</summary>
    private bool KnownForParameters(string name) =>
        _prototypes?.Find(name) is { } info && WindowCoverage.For(info.Type, name).Kind != WindowKind.NoWindow;

    /// <summary>
    /// A pasted blueprint with parameters (§6.1): with rows to ask, the panel opens and the hand shows the blueprint as
    /// resolved so far; with none, it goes straight into hand, its formulas worked out. False: no parameters, nothing done.
    /// </summary>
    private bool TakeParametrised(Format.Blueprint blueprint, HeldBlueprint held)
    {
        if (_prototypes is null || blueprint.Json["parameters"] is not JsonArray { Count: > 0 } rows) return false;
        held.KeepParameters(rows);
        _buildSlots = ParameterBuild.Slots(blueprint, KnownForParameters);
        _buildIds.Clear();
        _buildNumbers.Clear();
        var messages = ResolveBuild(held);
        TakePrint(held);
        if (_buildSlots.Count == 0)
        {
            Message((blueprint.Label ?? "Blueprint") + " in hand, its parameters worked out: click to place." + Tail(messages));
            return true;
        }
        _buildHeld = held;
        BuildOffset.X = BuildOffset.Y = 0;
        BuildPanel.Visibility = Visibility.Visible;
        ShowBuild();
        Message("Choose its values, then the check; × puts it away." + Tail(messages));
        return true;
    }

    private static string Tail(IReadOnlyList<string> messages) => messages.Count > 0 ? " " + messages[0] : "";

    /// <summary>Writes the values chosen so far into what is in hand (§6.2) and redraws it; returns what couldn't be worked out.</summary>
    private IReadOnlyList<string> ResolveBuild(HeldBlueprint held)
    {
        if (_prototypes is null || held.Unresolved() is not { } template) return [];
        var result = ParameterBuild.Resolve(template, _buildIds, _buildNumbers, new GameParameterFacts(_prototypes.Settings),
            KnownForParameters, SiteAccepts, SiteRange);
        held.TakeResolved(result.Blueprint);
        _printTurns++;
        UpdateGhost();
        return result.Messages;
    }

    private void CloseBuild()
    {
        if (PickerOpen) CloseAllPickers();
        _buildHeld = null;
        _buildIcons.Clear();
        BuildPanel.Visibility = Visibility.Collapsed;
        BuildHost.Content = null;
    }

    /// <summary>The check: the hand places with the values chosen (§6.1).</summary>
    private void ConfirmBuild()
    {
        CloseBuild();
        Canvas.Focus();
        Message("Click to place; R turns, H and V flip, Q puts it away.");
    }

    /// <summary>×: the blueprint is put away (§6.1).</summary>
    private void BuildClose_Click(object sender, RoutedEventArgs e)
    {
        CloseBuild();
        if (_print is not null)
        {
            _print = null;
            UpdateGhost();
        }
        Canvas.Focus();
    }

    /// <summary>Closes the panel when the blueprint it asks for is no longer in hand (Q, another building taken).</summary>
    private void KeepBuildWithHand()
    {
        if (BuildOpen && !ReferenceEquals(_print, _buildHeld)) CloseBuild();
    }

    private void ShowBuild()
    {
        _buildIcons.Clear();
        var sink = _iconSink;
        _iconSink = _buildIcons;
        try
        {
            var column = new StackPanel { MinWidth = 260 };
            foreach (var slot in _buildSlots) column.Children.Add(BuildSlotRow(slot));
            var check = new Button { Content = "\uE73E", FontFamily = new FontFamily("Segoe MDL2 Assets"), Style = (Style)FindResource("ConfirmButton"),
                ToolTip = "Place with these values", HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            check.Click += (_, _) => ConfirmBuild();
            column.Children.Add(check);
            BuildHost.Content = new Border { Style = (Style)FindResource("GameColumn"), Child = column };
        }
        finally
        {
            _iconSink = sink;
        }
        ResolvePaletteIcons(); // and again as icons arrive, as every window's
    }

    private UIElement BuildSlotRow(BuildSlot slot)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var label = new TextBlock { Text = slot.Label, VerticalAlignment = VerticalAlignment.Center, Width = 170, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = slot.Label };
        row.Children.Add(label);
        if (slot.IsNumber)
        {
            var box = new TextBox
            {
                Text = (_buildNumbers.TryGetValue(slot.Row, out long n) ? n : slot.Number).ToString(CultureInfo.InvariantCulture),
                Width = 70, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            };
            box.TextChanged += (_, _) =>
            {
                if (long.TryParse(box.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long v))
                {
                    _buildNumbers[slot.Row] = v;
                    box.ClearValue(TextBox.BorderBrushProperty);
                    if (_buildHeld is { } held) ShowMessages(ResolveBuild(held));
                }
                else box.BorderBrush = (Brush)FindResource("ErrorBrush"); // the theme's error colour (docs/theme.md §4)
            };
            row.Children.Add(box);
            return row;
        }
        var chosen = _buildIds.GetValueOrDefault(slot.Parameter);
        var shown = chosen is not null ? new SignalId(chosen.Type, chosen.Name, chosen.Quality)
            : new SignalId(slot.Sites.FirstOrDefault()?.Type ?? "item", Parameters.PlaceholderName(slot.Parameter));
        var button = Slot(SignalContent(shown), true, _ => PickBuildValue(slot), () => ClearBuildValue(slot),
            "Click to choose; right-click to clear");
        button.HorizontalAlignment = HorizontalAlignment.Left;
        if (chosen is null) button.Opacity = 0.6;
        row.Children.Add(button);
        return row;
    }

    private void ShowMessages(IReadOnlyList<string> messages)
    {
        if (messages.Count > 0) Message(messages[0]);
    }

    private void ClearBuildValue(BuildSlot slot)
    {
        if (!_buildIds.Remove(slot.Parameter) || _buildHeld is not { } held) return;
        ResolveBuild(held);
        ShowBuild();
    }

    /// <summary>A slot's picker, of the kinds its sites take (§6.1): recipes a machine of its sites makes, items, or any signal.</summary>
    private void PickBuildValue(BuildSlot slot)
    {
        if (_prototypes is null) return;
        var current = _buildIds.GetValueOrDefault(slot.Parameter);
        void Take(string type, string name, string quality)
        {
            _buildIds[slot.Parameter] = new BuildValue(type, name, quality);
            if (_buildHeld is { } held) ShowMessages(ResolveBuild(held));
            ShowBuild();
        }
        var sites = slot.Sites;
        if (sites.Count > 0 && sites.All(s => s.Kind == SiteKind.Recipe)
            && sites[0].Owner is { } machine && _prototypes.Find(machine.Name) is { } info)
        {
            OpenPicker("Select a recipe", RecipeGroups(info), current is { Type: "recipe" } ? ("recipe", current.Name, current.Quality) : null, null,
                (entry, quality) => Take("recipe", entry.Name, quality), selectFirst: true);
            return;
        }
        if (sites.Count > 0 && sites.All(s => s.Kind is SiteKind.Item or SiteKind.Request or SiteKind.Recipe))
        {
            OpenItemPicker("Select an item", current?.Name, current?.Quality ?? "normal", (name, quality) => Take("item", name, quality));
            return;
        }
        OpenSignalPicker(current is null ? null : new SignalId(current.Type, current.Name, current.Quality), NoWildcards, null, picked =>
        {
            if (picked.Signal is { } s) Take(s.Type, s.Name, s.Quality);
        });
    }

    // ---- Dragging ----

    private void BuildTitle_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && FindParent<System.Windows.Controls.Primitives.ButtonBase>(d) is not null) return;
        _buildDrag = e.GetPosition(Canvas);
        BuildTitleBar.CaptureMouse();
        e.Handled = true;
    }

    private void BuildTitle_MouseMove(object sender, MouseEventArgs e)
    {
        if (_buildDrag is not { } from) return;
        var at = e.GetPosition(Canvas);
        BuildOffset.X += at.X - from.X;
        BuildOffset.Y += at.Y - from.Y;
        _buildDrag = at;
        KeepInside(BuildPanel, BuildOffset);
    }

    private void BuildTitle_MouseUp(object sender, MouseButtonEventArgs e)
    {
        _buildDrag = null;
        BuildTitleBar.ReleaseMouseCapture();
    }
}
