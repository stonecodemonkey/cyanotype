using System.Text.Json.Nodes;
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
/// The windows of m4-design §5.10 (§9 step 5): the constant, arithmetic, decider and selector combinators, the
/// programmable speaker and the display panel. No side panels and no Ghost cursor selection: under the title the
/// connection bar, then the picture, then the settings, laid out from the game's own windows
/// (game-reference\windows\probe-5) and written as its exports show (tools/m4-probe-5).
/// </summary>
public partial class MainWindow
{
    private bool _descriptionOpen;                       // "Add description" pressed: the box shows while still empty
    private (int Position, int Slot)? _constantSlot;     // the constant combinator's selected slot, whose value shows

    private static readonly IReadOnlySet<string> EachWildcard = new HashSet<string> { "signal-each" };
    private static readonly IReadOnlySet<string> DeciderWildcards = new HashSet<string> { "signal-everything", "signal-anything", "signal-each" };
    private static readonly IReadOnlySet<string> DeciderOutputWildcards = new HashSet<string> { "signal-everything", "signal-each" };

    /// <summary>The width of a combinator's window: the arithmetic and decider have two halves side by side.</summary>
    private static double CombinatorWidth(WindowKind kind) => kind is WindowKind.ArithmeticCombinator or WindowKind.DeciderCombinator ? 2 * ColumnWidth : ColumnWidth;

    private static bool IsCombinatorWindow(WindowKind kind) => kind is WindowKind.ConstantCombinator or WindowKind.ArithmeticCombinator
        or WindowKind.DeciderCombinator or WindowKind.SelectorCombinator or WindowKind.Speaker or WindowKind.DisplayPanel;

    /// <summary>The whole window of a §5.10 building.</summary>
    private void CombinatorSections(StackPanel column, WindowKind kind, BlueprintEntity entity, EntityInfo info)
    {
        bool twoSided = kind is WindowKind.ArithmeticCombinator or WindowKind.DeciderCombinator or WindowKind.SelectorCombinator;
        column.Children.Add(ConnectionBar(entity, twoSided));
        column.Children.Add(Picture(entity, info, CombinatorWidth(kind)));
        var wires = WiresOn(entity);
        bool wired = wires.Red || wires.Green;
        switch (kind)
        {
            case WindowKind.ConstantCombinator:
                ConstantSections(column, entity);
                break;
            case WindowKind.ArithmeticCombinator:
                ArithmeticSections(column, entity);
                break;
            case WindowKind.DeciderCombinator:
                DeciderSections(column, entity);
                break;
            case WindowKind.SelectorCombinator:
                SelectorSections(column, entity);
                break;
            case WindowKind.Speaker:
                SpeakerSections(column, entity, wired);
                return; // the speaker has no description
            case WindowKind.DisplayPanel:
                DisplaySections(column, entity, wired);
                return;
        }
        column.Children.Add(Rule());
        column.Children.Add(DescriptionBlock(entity));
    }

    // ---- The frame: connection bar and description ----

    /// <summary>
    /// "Input: Connected / Not connected" and "Output: ..." (one line for a one-sided building). The game shows the
    /// network's number, which a blueprint doesn't have.
    /// </summary>
    private FrameworkElement ConnectionBar(BlueprintEntity entity, bool twoSided)
    {
        bool input = false, output = false;
        if (_history is not null)
            foreach (var w in _history.Blueprint.Wires)
            {
                int c = w.Entity1 == entity.EntityNumber ? w.Connector1 : w.Entity2 == entity.EntityNumber ? w.Connector2 : 0;
                if (c is 1 or 2) input = true;
                if (c is 3 or 4) output = true;
            }
        static string State(bool on) => on ? "Connected" : "Not connected";
        var bar = new DockPanel();
        if (twoSided)
        {
            var right = Labelled("Output:", State(output));
            DockPanel.SetDock(right, Dock.Right);
            bar.Children.Add(right);
            bar.Children.Add(Labelled("Input:", State(input)));
        }
        else bar.Children.Add(new TextBlock { Text = State(input || output), Foreground = (Brush)FindResource("TextBrush") });
        return new Border { Style = (Style)FindResource("PartHeader"), Child = bar, Margin = new Thickness(0, 0, 0, 6) };

        StackPanel Labelled(string label, string state)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            p.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 6, 0), Foreground = (Brush)FindResource("TextBrush") });
            p.Children.Add(new TextBlock { Text = state, Foreground = (Brush)FindResource("TextBrush") });
            return p;
        }
    }

    /// <summary>
    /// The description (<c>player_description</c>): "Add description" while there is none; then "Description" and its
    /// text, edited in place. Written when the box loses focus; emptied, it is left out.
    /// </summary>
    private FrameworkElement DescriptionBlock(BlueprintEntity entity)
    {
        string text = Str(entity.Json["player_description"]) ?? "";
        if (text.Length == 0 && !_descriptionOpen)
        {
            var add = new Button { Content = "Add description", HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 6, 0, 0) };
            add.Click += (_, _) =>
            {
                _descriptionOpen = true;
                ShowSettings();
            };
            return add;
        }
        var panel = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        panel.Children.Add(Heading("Description"));
        var box = new TextBox { Text = text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 48, MaxHeight = 160, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        box.LostKeyboardFocus += (_, _) =>
        {
            if (box.Text == text) return;
            _descriptionOpen = box.Text.Length > 0;
            Change(box.Text.Length == 0 ? "Took the description away" : "Set the description", e =>
            {
                if (box.Text.Length == 0) e.Json.Remove("player_description");
                else e.Json["player_description"] = box.Text;
            });
        };
        panel.Children.Add(box);
        return panel;
    }

    // ---- Constant combinator ----

    /// <summary>
    /// Output, Off ◯ On (<c>is_on</c>, written only when off); the sections, any signal (§4.7); under them the
    /// selected slot's signal and value.
    /// </summary>
    private void ConstantSections(StackPanel column, BlueprintEntity entity)
    {
        column.Children.Add(Heading("Output", 4));
        bool on = ControlBehavior.GetBool(entity, "is_on", true);
        column.Children.Add(Switch("Off", "On", on, true, toOn => ChangeBehavior(toOn ? "Switched the output on" : "Switched the output off",
            e => ControlBehavior.SetBool(e, "is_on", toOn, fallback: true))));
        column.Children.Add(Rule());
        column.Children.Add(SectionsBlock(entity, robotsOnly: false, signals: true));
        if (_constantSlot is { } at && Requests.Read(entity.Json).FirstOrDefault(s => s.Position == at.Position) is { } section
            && section.Filters.GetValueOrDefault(at.Slot) is { } filter)
        {
            var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            var signal = Slot(RequestContent(filter), true, _ => OpenConstantPicker(entity, at.Position, at.Slot, filter), null, "Change the signal");
            DockPanel.SetDock(signal, Dock.Left);
            row.Children.Add(signal);
            var label = new TextBlock { Text = "Value", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0), Foreground = (Brush)FindResource("TextBrush") };
            DockPanel.SetDock(label, Dock.Left);
            row.Children.Add(label);
            row.Children.Add(SliderBox(-100, 100, int.MinValue, int.MaxValue, filter.Count, true,
                v => WriteConstantSlot(entity, at.Position, at.Slot, filter.Type, filter.Name, filter.Quality ?? "normal", v)));
            column.Children.Add(row);
        }
    }

    /// <summary>A click on a constant combinator's slot: an empty one opens the signal picker; a filled one is selected, its value under the sections.</summary>
    private void ConstantSlotClicked(BlueprintEntity entity, int position, int slot, RequestFilter? filter)
    {
        if (filter is null)
        {
            OpenConstantPicker(entity, position, slot, null);
            return;
        }
        _constantSlot = (position, slot);
        ShowSettings();
    }

    /// <summary>"Select a signal" for a constant combinator's slot: any signal but the wildcards, at a quality. A new one starts at 1.</summary>
    private void OpenConstantPicker(BlueprintEntity entity, int position, int slot, RequestFilter? filter)
    {
        if (_prototypes is null) return;
        OpenPicker("Select a signal", PickerGrid.From(_prototypes.Signals.GroupsFor(NoWildcards)),
            filter is null ? null : (filter.Type, filter.Name, filter.Quality ?? "normal"), null,
            (entry, quality) =>
            {
                _constantSlot = (position, slot);
                WriteConstantSlot(entity, position, slot, entry.Type, entry.Name, quality, filter?.Count ?? 1);
            });
    }

    /// <summary>Writes a constant combinator's slot as the game does: type, name, quality and "=" always, and the value.</summary>
    private void WriteConstantSlot(BlueprintEntity entity, int position, int slot, string type, string name, string quality, int count) =>
        ChangeSection(entity, position, $"Set {Pretty(name)} to {count}", json =>
        {
            if (Requests.Sections(json) is null) Requests.CombinatorSections(json);
            Requests.SetFilter(json, position, slot, name, quality, "=", count, null, null, type: type);
        });

    // ---- Operands: R and G, a signal or a constant ----

    /// <summary>The game's R over G checkboxes beside an operand: which wires it reads.</summary>
    private FrameworkElement NetworkChecks(Networks networks, bool enabled, Action<Networks> set)
    {
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };
        CheckBox Box(string label, bool value, Func<bool, Networks> with)
        {
            var box = new CheckBox { Content = label, IsChecked = value, IsEnabled = enabled, FontSize = 11 };
            box.Click += (_, _) => set(with(box.IsChecked == true));
            return box;
        }
        panel.Children.Add(Box("R", networks.Red, v => networks with { Red = v }));
        panel.Children.Add(Box("G", networks.Green, v => networks with { Green = v }));
        return panel;
    }

    /// <summary>A slot that holds a signal or, where <paramref name="constants"/>, a constant ("Or set a constant", §4.4).</summary>
    private ToggleButton OperandSlot(SignalId? signal, int constant, bool constants, IReadOnlySet<string> wildcards, Action<SignalId?, int> set)
    {
        UIElement? content = signal is not null ? SignalContent(signal)
            : constants ? new TextBlock { Text = ConstantText(constant), FontSize = 15, Foreground = (Brush)FindResource("TextBrush") } : null;
        return Slot(content, true,
            _ => OpenSignalPicker(signal, wildcards, constants ? constant : null, picked => set(picked.Signal, picked.Signal is null ? picked.Constant : constant)),
            () => set(null, 0), signal is null ? null : Pretty(signal.Name));
    }

    private NotePlayer? _notes;

    /// <summary>Plays an instrument's note, as the game's window does when one is picked.</summary>
    private void PlayNote(SpeakerInstrument instrument, int note, double volume)
    {
        if (_install is null || note < 0 || note >= instrument.Sounds.Count) return;
        (_notes ??= new NotePlayer(_install)).Play(instrument.Sounds[note], volume);
    }

    private ComboBox Choices(IEnumerable<string> items, string selected, Action<string> set, double width = 56)
    {
        var box = new ComboBox { Width = width, Margin = new Thickness(4, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
        foreach (var i in items) box.Items.Add(i);
        box.SelectedItem = selected;
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedItem is string s && s != selected) set(s);
        };
        return box;
    }

    // ---- Arithmetic combinator ----

    /// <summary>Input (R G, first, operation, R G, second) and Output on the right; the live signal rows, still.</summary>
    private void ArithmeticSections(StackPanel column, BlueprintEntity entity)
    {
        var a = Arithmetic.Read(ControlBehavior.Of(entity)?["arithmetic_conditions"]);
        void Set(Arithmetic next, string what) => ChangeBehavior(what, e =>
        {
            if (ControlBehavior.Of(e) is not { } cb) e.SetControlBehavior(cb = new JsonObject());
            if (cb["arithmetic_conditions"] is not JsonObject o) cb["arithmetic_conditions"] = o = new JsonObject();
            next.WriteTo(o);
        });
        var halves = new Grid();
        halves.ColumnDefinitions.Add(new ColumnDefinition());
        halves.ColumnDefinitions.Add(new ColumnDefinition());
        var input = new StackPanel();
        input.Children.Add(Heading("Input", 4));
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(NetworkChecks(a.FirstNetworks, true, n => Set(a with { FirstNetworks = n }, "Set the first input's wires")));
        row.Children.Add(OperandSlot(a.First, a.FirstConstant, true, EachWildcard, (s, c) => Set(a with { First = s, FirstConstant = s is null ? c : 0 }, "Set the first input")));
        row.Children.Add(Choices(Arithmetic.Operations, a.Operation, op => Set(a with { Operation = op }, $"Set the operation to {op}"), 64));
        row.Children.Add(NetworkChecks(a.SecondNetworks, true, n => Set(a with { SecondNetworks = n }, "Set the second input's wires")));
        row.Children.Add(OperandSlot(a.Second, a.SecondConstant, true, EachWildcard, (s, c) => Set(a with { Second = s, SecondConstant = s is null ? c : 0 }, "Set the second input")));
        input.Children.Add(row);
        input.Children.Add(Heading("Input signals", 8));
        input.Children.Add(StillSlots(PickerGrid.Columns, PickerGrid.Columns, null));
        halves.Children.Add(input);
        var output = new StackPanel { Margin = new Thickness(12, 0, 0, 0) };
        output.Children.Add(Heading("Output", 4));
        var outputSlot = SignalSlot(a.Output, EachWildcard, true, s => Set(a with { Output = s }, "Set the output signal"));
        outputSlot.HorizontalAlignment = HorizontalAlignment.Left;
        output.Children.Add(outputSlot);
        output.Children.Add(Heading("Output signals", 8));
        output.Children.Add(StillSlots(PickerGrid.Columns, PickerGrid.Columns, null));
        Grid.SetColumn(output, 1);
        halves.Children.Add(output);
        column.Children.Add(halves);
    }

    // ---- Decider combinator ----

    /// <summary>
    /// Conditions on the left (each row R G, first, comparator, R G, second or constant, ×; rows after the first
    /// joined by OR or AND), Outputs and Else outputs on the right (each a signal, "1" or Input count with its
    /// wires, ×); "+ Add condition", "+ Add output", "+ Add else"; the live signal rows, still.
    /// </summary>
    private void DeciderSections(StackPanel column, BlueprintEntity entity)
    {
        var d = ControlBehavior.Of(entity)?["decider_conditions"] as JsonObject;
        JsonArray List(string key) => d?[key] as JsonArray ?? [];
        void Edit(string what, Action<JsonObject> edit) => ChangeBehavior(what, e =>
        {
            if (ControlBehavior.Of(e) is not { } cb) e.SetControlBehavior(cb = new JsonObject());
            edit(Combinators.Decider(cb));
        });

        var halves = new Grid();
        halves.ColumnDefinitions.Add(new ColumnDefinition());
        halves.ColumnDefinitions.Add(new ColumnDefinition());

        var left = new StackPanel();
        left.Children.Add(Heading("Conditions", 4));
        var conditions = List("conditions");
        for (int i = 0; i < conditions.Count; i++)
        {
            int at = i;
            var c = DeciderCondition.Read(conditions[i]);
            void Set(DeciderCondition next, string what) => Edit(what, dc =>
            {
                var list = (JsonArray)dc["conditions"]!;
                if (list[at] is not JsonObject o) list[at] = o = new JsonObject();
                next.WriteTo(o);
            });
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var join = new Button { Width = 44, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(0, 3, 0, 3) };
            if (at == 0) join.Visibility = Visibility.Hidden;
            else
            {
                join.Content = c.And ? "AND" : "OR";
                join.Click += (_, _) => Set(c with { And = !c.And }, c.And ? "Joined a condition with OR" : "Joined a condition with AND");
            }
            DockPanel.SetDock(join, Dock.Left);
            row.Children.Add(join);
            var delete = DeleteButton(() => Edit("Deleted a condition", dc => ((JsonArray)dc["conditions"]!).RemoveAt(at)));
            DockPanel.SetDock(delete, Dock.Right);
            row.Children.Add(delete);
            var cells = new StackPanel { Orientation = Orientation.Horizontal };
            cells.Children.Add(NetworkChecks(c.FirstNetworks, true, n => Set(c with { FirstNetworks = n }, "Set a condition's wires")));
            cells.Children.Add(SignalSlot(c.First, DeciderWildcards, true, s => Set(c with { First = s }, "Set a condition's signal")));
            cells.Children.Add(Choices(Condition.Comparators, c.Comparator, op => Set(c with { Comparator = op }, $"Set a condition's comparator to {op}")));
            cells.Children.Add(NetworkChecks(c.SecondNetworks, true, n => Set(c with { SecondNetworks = n }, "Set a condition's wires")));
            cells.Children.Add(OperandSlot(c.Second, c.Constant, true, NoWildcards, (s, k) => Set(c with { Second = s, Constant = s is null ? k : 0 }, "Set a condition's second operand")));
            row.Children.Add(cells);
            left.Children.Add(row);
        }
        left.Children.Add(AddButton("+ Add condition", () => Edit("Added a condition", dc => ((JsonArray)dc["conditions"]!).Add(new JsonObject()))));
        left.Children.Add(Heading("Input signals", 8));
        left.Children.Add(StillSlots(PickerGrid.Columns, PickerGrid.Columns, null));
        halves.Children.Add(left);

        var right = new StackPanel { Margin = new Thickness(12, 0, 0, 0) };
        right.Children.Add(Heading("Outputs", 4));
        OutputRows(right, List("outputs"), "outputs", Edit);
        right.Children.Add(AddButton("+ Add output", () => Edit("Added an output", dc => ((JsonArray)dc["outputs"]!).Add(new JsonObject()))));
        right.Children.Add(Heading("Else outputs", 8));
        OutputRows(right, List("else_outputs"), "else_outputs", Edit);
        right.Children.Add(AddButton("+ Add else", () => Edit("Added an else output", dc => ((JsonArray)dc["else_outputs"]!).Add(new JsonObject()))));
        right.Children.Add(Heading("Output signals", 8));
        right.Children.Add(StillSlots(PickerGrid.Columns, PickerGrid.Columns, null));
        Grid.SetColumn(right, 1);
        halves.Children.Add(right);
        column.Children.Add(halves);
    }

    /// <summary>A decider's output rows: the signal; "1" (a constant, its box beside it) or Input count with R and G; ×.</summary>
    private void OutputRows(StackPanel panel, JsonArray list, string key, Action<string, Action<JsonObject>> edit)
    {
        for (int i = 0; i < list.Count; i++)
        {
            int at = i;
            var o = DeciderOutput.Read(list[i]);
            void Set(DeciderOutput next, string what) => edit(what, dc =>
            {
                var l = (JsonArray)dc[key]!;
                if (l[at] is not JsonObject obj) l[at] = obj = new JsonObject();
                next.WriteTo(obj);
            });
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var signal = SignalSlot(o.Signal, DeciderOutputWildcards, true, s => Set(o with { Signal = s }, "Set an output's signal"));
            DockPanel.SetDock(signal, Dock.Left);
            row.Children.Add(signal);
            var delete = DeleteButton(() => edit("Deleted an output", dc => ((JsonArray)dc[key]!).RemoveAt(at)));
            DockPanel.SetDock(delete, Dock.Right);
            row.Children.Add(delete);
            var choice = new StackPanel { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            string group = Guid.NewGuid().ToString("N");
            var constantRow = new StackPanel { Orientation = Orientation.Horizontal };
            var constant = new RadioButton { GroupName = group, IsChecked = !o.CopyCount, VerticalAlignment = VerticalAlignment.Center };
            constant.Click += (_, _) => { if (o.CopyCount) Set(o with { CopyCount = false }, "Set an output to a constant"); };
            constantRow.Children.Add(constant);
            var box = new TextBox { Text = o.Constant.ToString(), Width = 60, Margin = new Thickness(4, 0, 0, 0), IsEnabled = !o.CopyCount };
            void Commit()
            {
                if (int.TryParse(box.Text.Trim(), out int v) && v != o.Constant) Set(o with { Constant = v }, $"Set an output's constant to {v}");
                else box.Text = o.Constant.ToString();
            }
            box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Commit(); e.Handled = true; } };
            box.LostKeyboardFocus += (_, _) => Commit();
            constantRow.Children.Add(box);
            choice.Children.Add(constantRow);
            var countRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
            var count = new RadioButton { GroupName = group, Content = "Input count", IsChecked = o.CopyCount, VerticalAlignment = VerticalAlignment.Center };
            count.Click += (_, _) => { if (!o.CopyCount) Set(o with { CopyCount = true }, "Set an output to the input count"); };
            countRow.Children.Add(count);
            var nets = NetworkChecks(o.Networks, o.CopyCount, n => Set(o with { Networks = n }, "Set an output's wires"));
            if (nets is StackPanel sp) sp.Orientation = Orientation.Horizontal;
            nets.Margin = new Thickness(8, 0, 0, 0);
            countRow.Children.Add(nets);
            choice.Children.Add(countRow);
            row.Children.Add(choice);
            panel.Children.Add(row);
        }
    }

    private Button DeleteButton(Action delete)
    {
        var button = new Button { Content = "×", Width = 22, Height = 22, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Delete" };
        button.Click += (_, _) => delete();
        return button;
    }

    private Button AddButton(string label, Action add)
    {
        var button = new Button { Content = label, Margin = new Thickness(0, 4, 0, 0), Padding = new Thickness(6, 4, 6, 4), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
        button.Click += (_, _) => add();
        return button;
    }

    // ---- Selector combinator ----

    /// <summary>The selector's modes: <c>operation</c>, the dropdown's label and the line explaining it, in the API's order.</summary>
    private static readonly (string Op, string Label, string Text)[] SelectorModes =
    [
        ("select", "Select input", "Selects a specific signal out of all input signals, based on criteria."),
        ("count", "Count inputs", "Outputs the number of distinct input signals."),
        ("random", "Random input", "Outputs a random signal from the input every tick."),
        ("quality-transfer", "Quality transfer", "Outputs the target signal with the specified quality and its original value."),
        ("rocket-capacity", "Rocket capacity", "Outputs the rocket capacity of the input signals."),
        ("stack-size", "Stack size", "Outputs the stack size of the input signals."),
        ("quality-filter", "Quality filter", "Outputs all input signals that pass the quality filter."),
        ("time", "Time", "Outputs the game tick, day time in ticks, and number of ticks through the current day."),
        ("quality-select", "Quality select", "For each input signal, only the highest or lowest quality one is passed through."),
    ];

    /// <summary>Every key a selector mode writes: a mode change takes the others' away.</summary>
    private static readonly string[] SelectorKeys =
    [
        "operation", "select_max", "index_signal", "index_constant", "index_comparator", "count_signal", "random_update_interval",
        "quality_filter", "select_quality_from_signal", "quality_source_static", "quality_source_signal", "quality_destination_signal",
        "game_tick_signal", "day_tick_signal", "day_length_signal", "select_highest_quality",
    ];

    /// <summary>Mode of operation, its explanation, then the mode's own rows (selector-*.png).</summary>
    private void SelectorSections(StackPanel column, BlueprintEntity entity)
    {
        var cb = ControlBehavior.Of(entity);
        string op = Str(cb?["operation"]) ?? "select";
        var mode = SelectorModes.FirstOrDefault(m => m.Op == op);
        var header = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        var label = new TextBlock { Text = "Mode of operation", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), Foreground = (Brush)FindResource("TextBrush") };
        DockPanel.SetDock(label, Dock.Left);
        header.Children.Add(label);
        header.Children.Add(Choices(SelectorModes.Select(m => m.Label), mode.Label ?? op, picked =>
        {
            var next = SelectorModes.First(m => m.Label == picked);
            SetSelector($"Set the mode to {next.Label.ToLowerInvariant()}", next.Op,
                next.Op == "select" ? [("select_max", true), ("index_constant", 0)] : []);
        }, 220));
        column.Children.Add(header);
        if (mode.Text is not null) column.Children.Add(Text(mode.Text));
        column.Children.Add(Rule());

        JsonNode? Get(string key) => cb?[key];
        bool Bool(string key, bool fallback) => Get(key) is JsonValue v && v.TryGetValue(out bool b) ? b : fallback;
        // Rewrites the mode's keys in the game's order, each pair given; a null value leaves the key out.
        void Keep(string what, params (string Key, JsonNode? Value)[] fields) => SetSelector(what, op, fields);

        switch (op)
        {
            case "select":
            {
                bool max = Bool("select_max", true);
                var index = SignalId.Read(Get("index_signal"));
                int constant = Int(Get("index_constant")) ?? 0;
                string comparator = Condition.Normalize(Str(Get("index_comparator")) ?? "=");
                (string, JsonNode?)[] Fields(bool m, SignalId? s, int k, string c) =>
                    [("select_max", m), s is null ? ("index_constant", k) : ("index_signal", s.ToJson()), ("index_comparator", c == "=" ? null : c)];
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
                row.Children.Add(new TextBlock { Text = "Index", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0), Foreground = (Brush)FindResource("TextBrush") });
                row.Children.Add(Choices(Condition.Comparators, comparator, c => Keep($"Set the index comparator to {c}", Fields(max, index, constant, c))));
                row.Children.Add(OperandSlot(index, constant, true, NoWildcards, (s, k) => Keep("Set the index", Fields(max, s, s is null ? k : 0, comparator))));
                column.Children.Add(row);
                column.Children.Add(Switch("Sort descending", "Sort ascending", !max, true, asc => Keep(asc ? "Sorted ascending" : "Sorted descending", Fields(!asc, index, constant, comparator))));
                break;
            }
            case "count":
                column.Children.Add(SelectorSignal("Count output signal", SignalId.Read(Get("count_signal")), s => Keep("Set the count signal", ("count_signal", s?.ToJson()))));
                break;
            case "random":
            {
                int interval = Int(Get("random_update_interval")) ?? 0;
                var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
                var l = new TextBlock { Text = "Update interval", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), Foreground = (Brush)FindResource("TextBrush") };
                DockPanel.SetDock(l, Dock.Left);
                row.Children.Add(l);
                row.Children.Add(SliderBox(0, 300, 0, int.MaxValue, interval, true, v => Keep($"Set the update interval to {v}", ("random_update_interval", v == 0 ? null : v))));
                column.Children.Add(row);
                break;
            }
            case "quality-filter":
            {
                var filter = Get("quality_filter") as JsonObject;
                string quality = Str(filter?["quality"]) ?? "normal";
                string comparator = Condition.Normalize(Str(filter?["comparator"]) ?? "=");
                JsonNode Filter(string q, string c) => new JsonObject { ["quality"] = q, ["comparator"] = c };
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
                row.Children.Add(Choices(Condition.Comparators, comparator, c => Keep($"Set the quality filter to {c} {quality}", ("quality_filter", Filter(quality, c)))));
                row.Children.Add(QualityButtons(quality, q => Keep($"Set the quality filter to {comparator} {q}", ("quality_filter", Filter(q, comparator)))));
                column.Children.Add(row);
                break;
            }
            case "quality-transfer":
            {
                bool fromSignal = Bool("select_quality_from_signal", false);
                var source = SignalId.Read(Get("quality_source_signal"));
                string fixedQuality = Str((Get("quality_source_static") as JsonObject)?["name"]) ?? "normal";
                var target = SignalId.Read(Get("quality_destination_signal"));
                (string, JsonNode?)[] Fields(bool f, string q, SignalId? s, SignalId? t) =>
                [
                    ("select_quality_from_signal", f ? true : null),
                    f ? ("quality_source_signal", s?.ToJson()) : ("quality_source_static", q == "normal" ? null : new JsonObject { ["name"] = q }),
                    ("quality_destination_signal", t?.ToJson()),
                ];
                string group = Guid.NewGuid().ToString("N");
                var direct = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
                var directRadio = new RadioButton { GroupName = group, Content = "Direct selection", IsChecked = !fromSignal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
                directRadio.Click += (_, _) => { if (fromSignal) Keep("Set the quality by direct selection", Fields(false, fixedQuality, source, target)); };
                direct.Children.Add(directRadio);
                var buttons = QualityButtons(fixedQuality, q => Keep($"Set the quality to {q}", Fields(false, q, source, target)));
                buttons.IsEnabled = !fromSignal;
                direct.Children.Add(buttons);
                column.Children.Add(direct);
                var bySignal = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
                var signalRadio = new RadioButton { GroupName = group, Content = "Select from signal", IsChecked = fromSignal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
                signalRadio.Click += (_, _) => { if (!fromSignal) Keep("Set the quality from a signal", Fields(true, fixedQuality, source, target)); };
                bySignal.Children.Add(signalRadio);
                var sourceSlot = SignalSlot(source, NoWildcards, fromSignal, s => Keep("Set the quality's signal", Fields(true, fixedQuality, s, target)));
                bySignal.Children.Add(sourceSlot);
                column.Children.Add(bySignal);
                column.Children.Add(SelectorSignal("Target signal", target, t => Keep("Set the target signal", Fields(fromSignal, fixedQuality, source, t))));
                break;
            }
            case "quality-select":
            {
                bool highest = Bool("select_highest_quality", true);
                column.Children.Add(Switch("Highest quality", "Lowest quality", !highest, true,
                    lowest => Keep(lowest ? "Selected the lowest quality" : "Selected the highest quality", ("select_highest_quality", lowest ? false : null))));
                break;
            }
            case "time":
            {
                var tick = SignalId.Read(Get("game_tick_signal"));
                var day = SignalId.Read(Get("day_tick_signal"));
                var length = SignalId.Read(Get("day_length_signal"));
                (string, JsonNode?)[] Fields(SignalId? a, SignalId? b, SignalId? c) =>
                    [("game_tick_signal", a?.ToJson()), ("day_tick_signal", b?.ToJson()), ("day_length_signal", c?.ToJson())];
                column.Children.Add(SelectorSignal("Game tick", tick, s => Keep("Set the game tick signal", Fields(s, day, length))));
                column.Children.Add(SelectorSignal("Day tick", day, s => Keep("Set the day tick signal", Fields(tick, s, length))));
                column.Children.Add(SelectorSignal("Day length", length, s => Keep("Set the day length signal", Fields(tick, day, s))));
                break;
            }
        }
    }

    /// <summary>A signal slot with its label to the right, as the selector shows its outputs.</summary>
    private FrameworkElement SelectorSignal(string label, SignalId? signal, Action<SignalId?> set)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        row.Children.Add(SignalSlot(signal, NoWildcards, true, set));
        row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), Foreground = (Brush)FindResource("TextBrush") });
        return row;
    }

    /// <summary>The selector's whole <c>control_behavior</c> for a mode: <c>operation</c> first, then its fields, then keys it doesn't know.</summary>
    private void SetSelector(string what, string op, IReadOnlyList<(string Key, JsonNode? Value)> fields) => ChangeBehavior(what, e =>
    {
        if (ControlBehavior.Of(e) is not { } cb) e.SetControlBehavior(cb = new JsonObject());
        var values = new List<(string, JsonNode)> { ("operation", op) };
        foreach (var (k, v) in fields)
            if (v is not null) values.Add((k, v));
        Combinators.Rewrite(cb, values, SelectorKeys);
    });

    /// <summary>A row of the qualities' buttons, the chosen one pressed.</summary>
    private StackPanel QualityButtons(string chosen, Action<string> set)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 0) };
        foreach (var q in _prototypes?.Settings.Qualities ?? [])
        {
            var button = new ToggleButton { Style = (Style)FindResource("PickerSlot"), IsChecked = q.Name == chosen, ToolTip = Pretty(q.Name), Width = 30, Height = 30 };
            if (q.Icon is { } icon) button.Content = LayerIcon(icon, 20);
            string name = q.Name;
            button.Click += (_, _) =>
            {
                button.IsChecked = name == chosen;
                if (name != chosen) set(name);
            };
            row.Children.Add(button);
        }
        return row;
    }

    // ---- Programmable speaker ----

    /// <summary>
    /// Circuit connection settings, Sound settings and the alert (speaker-*.png), all greyed until a wire is
    /// attached, as the game shows them. The game always writes <c>parameters</c> and <c>alert_parameters</c>, and
    /// <c>circuit_parameters</c> once wired; an edit writes the whole object in its order.
    /// </summary>
    private void SpeakerSections(StackPanel column, BlueprintEntity entity, bool on)
    {
        var sound = entity.Json["parameters"] as JsonObject ?? PlacedDefaults.SpeakerParameters();
        var alert = entity.Json["alert_parameters"] as JsonObject ?? PlacedDefaults.SpeakerAlert();
        var circuit = ControlBehavior.Of(entity)?["circuit_parameters"] as JsonObject ?? PlacedDefaults.SpeakerCircuit();
        bool B(JsonObject o, string k) => o[k] is JsonValue v && v.TryGetValue(out bool b) && b;
        void SetIn(string what, string where, string key, JsonNode? value) => Change(what, e =>
        {
            JsonObject target;
            if (where == "circuit_parameters")
            {
                if (ControlBehavior.Of(e) is not { } cb) e.SetControlBehavior(cb = new JsonObject());
                if (cb["circuit_parameters"] is not JsonObject cp) cb["circuit_parameters"] = cp = PlacedDefaults.SpeakerCircuit();
                target = cp;
            }
            else
            {
                if (e.Json[where] is not JsonObject t) e.Json[where] = t = where == "parameters" ? PlacedDefaults.SpeakerParameters() : PlacedDefaults.SpeakerAlert();
                target = t;
            }
            if (value is null) target.Remove(key);
            else target[key] = value;
        });

        var body = new StackPanel { IsEnabled = on, Opacity = on ? 1 : 0.55 };
        body.Children.Add(Heading("Circuit connection settings", 4));
        bool pitch = B(circuit, "signal_value_is_pitch");
        var condition = ControlBehavior.GetCondition(entity);
        if (pitch)
            body.Children.Add(AlignLeft(SignalSlot(condition.First, NoWildcards, on, s => ChangeBehavior("Set the speaker's signal", e => ControlBehavior.SetCondition(e, condition with { First = s })))));
        else
            body.Children.Add(ConditionRow(condition, ConditionWildcards, on, c => ChangeBehavior("Set the speaker's condition", e => ControlBehavior.SetCondition(e, c))));
        body.Children.Add(Check("Signal value is pitch", pitch, v => SetIn(v ? "Ticked Signal value is pitch" : "Cleared Signal value is pitch", "circuit_parameters", "signal_value_is_pitch", v)));
        body.Children.Add(Check("Stop playing sounds", B(circuit, "stop_playing_sounds"), v => SetIn(v ? "Ticked Stop playing sounds" : "Cleared Stop playing sounds", "circuit_parameters", "stop_playing_sounds", v)));
        body.Children.Add(Rule());
        body.Children.Add(AlignLeft(SignalSlot(SignalId.Read(sound["volume_signal_id"]), NoWildcards, on, s => SetIn("Set the volume signal", "parameters", "volume_signal_id", s?.ToJson()))));
        body.Children.Add(Check("Signal value is volume", B(sound, "volume_controlled_by_signal"), v => SetIn(v ? "Ticked Signal value is volume" : "Cleared Signal value is volume", "parameters", "volume_controlled_by_signal", v)));
        body.Children.Add(Rule());

        body.Children.Add(Heading("Sound settings", 4));
        double volume = sound["playback_volume"] is JsonValue vv && vv.TryGetValue(out double dv) ? dv : 1;
        var slider = new Slider { Minimum = 0, Maximum = 1, Value = volume, VerticalAlignment = VerticalAlignment.Center };
        slider.PreviewMouseLeftButtonUp += (_, _) =>
        {
            double v = Math.Round(slider.Value, 2);
            if (v != volume) SetIn($"Set the volume to {v:0.##}", "parameters", "playback_volume", v == Math.Floor(v) ? (int)v : v);
        };
        body.Children.Add(LabelledRow("Volume", new Border { Width = 260, Child = slider }, on));
        string playback = Str(sound["playback_mode"]) ?? "local";
        string[] modes = ["local", "surface", "global"];
        body.Children.Add(LabelledRow("Playback mode", RadioGroup(["Local", "Surface", "Universe"], Array.IndexOf(modes, playback), on,
            i => SetIn($"Set the playback mode to {modes[i]}", "parameters", "playback_mode", modes[i]), across: true), on));
        var instruments = _prototypes?.Instruments(entity.Name) ?? [];
        int instrument = Int(circuit["instrument_id"]) ?? 0, note = Int(circuit["note_id"]) ?? 0;
        if (instruments.Count > 0)
        {
            var names = instruments.Select(i => Pretty(i.Name)).ToList();
            body.Children.Add(LabelledRow("Category/Instrument", Choices(names, names[Math.Clamp(instrument, 0, names.Count - 1)], picked =>
                Change($"Set the instrument to {picked}", e =>
                {
                    if (ControlBehavior.Of(e) is not { } cb) e.SetControlBehavior(cb = new JsonObject());
                    if (cb["circuit_parameters"] is not JsonObject cp) cb["circuit_parameters"] = cp = PlacedDefaults.SpeakerCircuit();
                    cp["instrument_id"] = names.IndexOf(picked);
                    cp["note_id"] = 0;
                    PlayNote(instruments[names.IndexOf(picked)], 0, volume);
                }), 150), on));
            var notes = instruments[Math.Clamp(instrument, 0, instruments.Count - 1)].Notes.Select(Pretty).ToList();
            if (notes.Count > 0)
                body.Children.Add(LabelledRow("Sound/Note", Choices(notes, notes[Math.Clamp(note, 0, notes.Count - 1)], picked =>
                {
                    SetIn($"Set the note to {picked}", "circuit_parameters", "note_id", notes.IndexOf(picked));
                    PlayNote(instruments[Math.Clamp(instrument, 0, instruments.Count - 1)], notes.IndexOf(picked), volume);
                }, 150), on));
        }
        body.Children.Add(Check("Allow polyphony", B(sound, "allow_polyphony"), v => SetIn(v ? "Allowed polyphony" : "Stopped polyphony", "parameters", "allow_polyphony", v)));
        body.Children.Add(Rule());

        body.Children.Add(Check("Show alert", B(alert, "show_alert"), v => SetIn(v ? "Ticked Show alert" : "Cleared Show alert", "alert_parameters", "show_alert", v), bold: true));
        var alertRow = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        var icon = SignalSlot(SignalId.Read(alert["icon_signal_id"]), NoWildcards, on, s => SetIn("Set the alert's icon", "alert_parameters", "icon_signal_id", s?.ToJson()));
        DockPanel.SetDock(icon, Dock.Left);
        alertRow.Children.Add(icon);
        string message = Str(alert["alert_message"]) ?? "";
        var messageBox = new TextBox { Text = message, Margin = new Thickness(6, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
        messageBox.LostKeyboardFocus += (_, _) => { if (messageBox.Text != message) SetIn("Set the alert's message", "alert_parameters", "alert_message", messageBox.Text); };
        messageBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Keyboard.Focus(this); e.Handled = true; } };
        alertRow.Children.Add(messageBox);
        body.Children.Add(alertRow);
        body.Children.Add(Check("Show icon on map", B(alert, "show_on_map"), v => SetIn(v ? "Ticked Show icon on map" : "Cleared Show icon on map", "alert_parameters", "show_on_map", v)));
        column.Children.Add(body);
    }

    private static FrameworkElement AlignLeft(FrameworkElement e)
    {
        e.HorizontalAlignment = HorizontalAlignment.Left;
        return e;
    }

    private CheckBox Check(string label, bool value, Action<bool> set, bool bold = false)
    {
        var box = new CheckBox { Content = label, IsChecked = value, Margin = new Thickness(0, 4, 0, 0), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };
        box.Click += (_, _) => set(box.IsChecked == true);
        return box;
    }

    // ---- Display panel ----

    /// <summary>
    /// Always show in "Alt-mode" and Show tag in chart (<c>always_show</c>, <c>show_in_chart</c>, written only when
    /// ticked); then, not wired, its icon and text with the confirm button; wired, its messages
    /// (<c>control_behavior.parameters</c>: each a condition, icon and text) and "Add new message". The one window
    /// that changes with a wire, as the game's does.
    /// </summary>
    private void DisplaySections(StackPanel column, BlueprintEntity entity, bool wired)
    {
        column.Children.Add(TopCheck(entity, "Always show in \"Alt-mode\"", "always_show"));
        column.Children.Add(TopCheck(entity, "Show tag in chart", "show_in_chart"));
        if (!wired)
        {
            var iconRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 6) };
            iconRow.Children.Add(new TextBlock { Text = "Icon", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), Foreground = (Brush)FindResource("TextBrush") });
            iconRow.Children.Add(SignalSlot(SignalId.Read(entity.Json["icon"]), NoWildcards, true, s => Change("Set the display's icon", e =>
            {
                if (s is null) e.Json.Remove("icon");
                else e.Json["icon"] = s.ToJson();
            })));
            column.Children.Add(iconRow);
            string text = Str(entity.Json["text"]) ?? "";
            var box = new TextBox { Text = text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 160, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            column.Children.Add(box);
            var confirm = new Button { Style = (Style)FindResource("ConfirmButton"), Content = "✓", HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0), ToolTip = "Confirm" };
            void Commit()
            {
                if (box.Text == (Str(entity.Json["text"]) ?? "")) return;
                Change("Set the display's text", e =>
                {
                    if (box.Text.Length == 0) e.Json.Remove("text");
                    else e.Json["text"] = box.Text;
                });
            }
            confirm.Click += (_, _) => Commit();
            box.LostKeyboardFocus += (_, _) => Commit();
            column.Children.Add(confirm);
            return;
        }
        var messages = ControlBehavior.Of(entity)?["parameters"] as JsonArray ?? [];
        void Edit(string what, Action<JsonArray> edit) => ChangeBehavior(what, e =>
        {
            var list = ControlBehavior.Of(e)?["parameters"] is JsonArray a ? (JsonArray)a.DeepClone() : [];
            edit(list);
            ControlBehavior.SetNode(e, "parameters", list);
        });
        // Sets one key of a message in the game's order: condition, icon, text.
        void SetKey(int at, string key, JsonNode? value, string what) => Edit(what, list =>
        {
            var old = list[at] as JsonObject ?? new JsonObject();
            var next = new JsonObject();
            foreach (var k in new[] { "condition", "icon", "text" })
            {
                var v = k == key ? value : old[k]?.DeepClone();
                if (v is not null) next[k] = v;
            }
            foreach (var (k, v) in old.Where(p => p.Key is not ("condition" or "icon" or "text")).ToList()) next[k] = v?.DeepClone();
            list[at] = next;
        });
        for (int i = 0; i < messages.Count; i++)
        {
            int at = i;
            var m = messages[i] as JsonObject;
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            var icon = SignalSlot(SignalId.Read(m?["icon"]), NoWildcards, true, s => SetKey(at, "icon", s?.ToJson(), "Set a message's icon"));
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            var delete = DeleteButton(() => Edit("Deleted a message", list => list.RemoveAt(at)));
            DockPanel.SetDock(delete, Dock.Right);
            row.Children.Add(delete);
            var condition = ConditionRow(Condition.Read(m?["condition"]), ConditionWildcards, true, c => SetKey(at, "condition", c.ToJson(), "Set a message's condition"));
            condition.Margin = new Thickness(6, 0, 4, 0);
            DockPanel.SetDock(condition, Dock.Right);
            row.Children.Add(condition);
            string text = Str(m?["text"]) ?? "";
            var box = new TextBox { Text = text, Margin = new Thickness(6, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
            box.LostKeyboardFocus += (_, _) => { if (box.Text != text) SetKey(at, "text", box.Text.Length == 0 ? null : box.Text, "Set a message's text"); };
            box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Keyboard.Focus(this); e.Handled = true; } };
            row.Children.Add(box);
            column.Children.Add(row);
        }
        column.Children.Add(AddButton("Add new message", () => Edit("Added a message", list => list.Add(new JsonObject()))));
    }

    /// <summary>A checkbox for a top-level switch written only when on.</summary>
    private CheckBox TopCheck(BlueprintEntity entity, string label, string key)
    {
        bool value = entity.Json[key] is JsonValue v && v.TryGetValue(out bool b) && b;
        return Check(label, value, on => Change($"{(on ? "Ticked" : "Cleared")} {label}", e =>
        {
            if (on) e.Json[key] = true;
            else e.Json.Remove(key);
        }));
    }
}
