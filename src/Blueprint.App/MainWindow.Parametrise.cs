using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// "Blueprint parametrisation" (docs/blueprint-parameters.md §5): one row per value the blueprint holds; ticking makes
/// a placeholder, a new Value replaces the old one everywhere; Confirm applies it all as one step of undo.
/// </summary>
public partial class MainWindow
{
    private ParameterDraft? _draft;
    private readonly Dictionary<DraftRow, TextBlock> _draftErrors = [];
    private Button? _draftConfirm;
    private TextBlock? _draftStatus;
    private Point? _paramDrag;
    private StackPanel? _draftRowsPanel;
    private ScrollViewer? _draftScroll;
    private readonly List<(Image Image, IconLayer Layer, double Size)> _paramIcons = [];

    private bool ParamOpen => ParamPanel.Visibility == Visibility.Visible;

    /// <summary>The Parametrise… button's own words, the game's tooltip.</summary>
    private const string ParametriseTip = "Parametrise/reconfigure the blueprint.";

    private void OpenParametrise()
    {
        if (_history is null) return;
        CommitSetupText();
        _history.EndGroup();
        _draft = ParameterDraft.Open(_history.Blueprint, name => _prototypes?.Find(name) is { } info
            && WindowCoverage.For(info.Type, name).Kind != WindowKind.NoWindow);
        ParamOffset.X = ParamOffset.Y = 0;
        ParamPanel.Visibility = Visibility.Visible;
        ParamBlocker.Visibility = Visibility.Visible;
        ShowParametrise();
        Keyboard.Focus(this);
    }

    /// <summary>× and Esc close it without applying (§5.1, the designer's choice).</summary>
    private void CloseParametrise()
    {
        if (PickerOpen) CloseAllPickers();
        _draft = null;
        _draftRowsPanel = null;
        _draftScroll = null;
        _draftErrors.Clear();
        _paramIcons.Clear();
        ParamPanel.Visibility = Visibility.Collapsed;
        ParamBlocker.Visibility = Visibility.Collapsed;
        ParamHost.Content = null;
    }

    private void ParamClose_Click(object sender, RoutedEventArgs e) => CloseParametrise();

    private void ShowParametrise()
    {
        if (_draft is not { } draft) return;
        double scrolled = _draftScroll?.VerticalOffset ?? 0;
        _draftErrors.Clear();
        _paramIcons.Clear();
        var sink = _iconSink;
        _iconSink = _paramIcons;
        try
        {
            var column = new StackPanel { MinWidth = 560 };
            if (draft.Rows.Count == 0)
            {
                column.Children.Add(new TextBlock { Text = "Nothing to parametrise", Margin = new Thickness(0, 8, 0, 8) });
                ParamHost.Content = new Border { Style = (Style)FindResource("GameColumn"), Child = column };
                return;
            }
            var head = new TextBlock
            {
                Text = "Parameters are evaluated top to bottom.", Margin = new Thickness(0, 0, 0, 6),
                ToolTip = "Dependencies can only target parameters above them. Use the arrows to change the order.",
            };
            column.Children.Add(head);
            column.Children.Add(HeaderRow());
            var rows = new StackPanel();
            for (int i = 0; i < draft.Rows.Count; i++) rows.Children.Add(DraftRowView(draft, i));
            _draftRowsPanel = rows;
            _draftScroll = new ScrollViewer
            {
                Content = rows, MaxHeight = 520, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            };
            var scroll = _draftScroll;
            scroll.Loaded += (_, _) => scroll.ScrollToVerticalOffset(scrolled);
            column.Children.Add(scroll);

            var footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            _draftConfirm = new Button { Content = "Confirm", Style = (Style)FindResource("ConfirmButton") };
            _draftConfirm.Click += (_, _) => ConfirmParametrise();
            DockPanel.SetDock(_draftConfirm, Dock.Right);
            footer.Children.Add(_draftConfirm);
            _draftStatus = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("MutedForegroundBrush"), TextWrapping = TextWrapping.Wrap };
            footer.Children.Add(_draftStatus);
            column.Children.Add(footer);
            ParamHost.Content = new Border { Style = (Style)FindResource("GameColumn"), Child = column };
        }
        finally
        {
            _iconSink = sink;
        }
        ResolveParamIcons();
        RefreshDraftProblems();
    }

    private void ResolveParamIcons()
    {
        if (Canvas.Icons is not { } icons) return;
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        foreach (var (image, layer, size) in _paramIcons)
            if (image.Source is null && icons.Get(layer, size * scale) is { } source) image.Source = source;
    }

    private static Grid RowGrid()
    {
        var g = new Grid();
        foreach (double w in new double[] { 150, 52, 70, 300, 44 })
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) });
        return g;
    }

    private Grid HeaderRow()
    {
        var g = RowGrid();
        string[] words = ["Name", "Value", "Parameter", "Variable / Formula, or dependency"];
        for (int i = 0; i < words.Length; i++)
        {
            var t = new TextBlock { Text = words[i], FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 6, 4) };
            if (i == 3)
                t.ToolTip = "Variable: optional, when specified, this variable can be used in formulas below.\n"
                    + "Formula: can contain math expression with all the variables specified above.";
            Grid.SetColumn(t, i);
            g.Children.Add(t);
        }
        return g;
    }

    private UIElement DraftRowView(ParameterDraft draft, int index)
    {
        var row = draft.Rows[index];
        var outer = new StackPanel { Margin = new Thickness(0, 0, 0, 4) };
        var g = RowGrid();

        var name = new TextBox { Text = row.Name ?? "", Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        name.TextChanged += (_, _) =>
        {
            row.Name = name.Text;
            RefreshDraftProblems();
        };
        Grid.SetColumn(name, 0);
        g.Children.Add(name);

        var value = ValueControl(draft, row);
        Grid.SetColumn(value, 1);
        g.Children.Add(value);

        var tick = new CheckBox { IsChecked = row.Ticked, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) };
        if (!row.IsNumber && !row.Ticked && Parameters.LowestFree(draft.UsedNumbers()) < 0)
        {
            tick.IsEnabled = false;
            tick.ToolTip = "All ten parameters are used.";
        }
        if (!row.IsNumber && row.Sites.FirstOrDefault(s => s.Type is "virtual" or "space-location" or "quality" or "entity") is { } odd)
        {
            tick.IsEnabled = row.Ticked; // a stored tick can still be taken off
            tick.ToolTip = TypeWords(odd.Type!) + " parameters cannot be used here.";
        }
        tick.Click += (_, _) => TickDraftRow(row, tick.IsChecked == true);
        Grid.SetColumn(tick, 2);
        g.Children.Add(tick);
        AddRest();
        return outer;

        void AddRest()
        {
            var right = row.IsNumber ? NumberControls(draft, row) : DependencyControl(draft, row);
            Grid.SetColumn(right, 3);
            g.Children.Add(right);

            var arrows = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            arrows.Children.Add(MoveButton("\uE70E", "Move up", index > 0, () => MoveDraftRow(index, -1)));
            arrows.Children.Add(MoveButton("\uE70D", "Move down", index < draft.Rows.Count - 1, () => MoveDraftRow(index, 1)));
            Grid.SetColumn(arrows, 4);
            g.Children.Add(arrows);

            outer.Children.Add(g);
            var error = new TextBlock { Foreground = (Brush)FindResource("ErrorBrush"), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 2, 0, 0) };
            _draftErrors[row] = error;
            outer.Children.Add(error);
        }
    }

    /// <summary>Ticks or unticks a row, redrawing only the rows that changed (the user found a whole redraw slow, 2026-12-25).</summary>
    private void TickDraftRow(DraftRow row, bool ticked)
    {
        if (_draft is not { } draft) return;
        {
            var before = draft.Rows.Select(r => (r.Ticked, r.Parameter, r.IngredientOf)).ToList();
            bool fullBefore = Parameters.LowestFree(draft.UsedNumbers()) < 0;
            if (!draft.SetTicked(row, ticked) && _draftStatus is not null) _draftStatus.Text = "All ten parameters are used.";
            bool fullAfter = Parameters.LowestFree(draft.UsedNumbers()) < 0;
            if (fullBefore != fullAfter) ShowParametrise(); // every unticked row's checkbox turns on or off
            else
                for (int i = 0; i < draft.Rows.Count; i++)
                {
                    var r = draft.Rows[i];
                    if (before[i] != (r.Ticked, r.Parameter, r.IngredientOf)) RedrawDraftRow(i);
                }
            RefreshDraftProblems();
        }
    }

    /// <summary>Draws one row again in its place, as a tick changed it.</summary>
    private void RedrawDraftRow(int index)
    {
        if (_draft is not { } draft || _draftRowsPanel is not { } panel || index >= panel.Children.Count) return;
        _draftErrors.Remove(draft.Rows[index]);
        var sink = _iconSink;
        _iconSink = _paramIcons;
        try
        {
            var view = DraftRowView(draft, index); // WPF won't overwrite a child in place: take the old one out first
            panel.Children.RemoveAt(index);
            panel.Children.Insert(index, view);
        }
        finally
        {
            _iconSink = sink;
        }
        ResolveParamIcons();
    }

    private Button MoveButton(string glyph, string tip, bool enabled, Action move)
    {
        var b = new Button { Style = (Style)FindResource("PaletteTitleButton"), Content = glyph, ToolTip = tip, IsEnabled = enabled, Width = 20, Height = 22, FontSize = 10 };
        b.Click += (_, _) => move();
        return b;
    }

    private void MoveDraftRow(int index, int by)
    {
        if (_draft is not { } draft) return;
        int to = index + by;
        if (to < 0 || to >= draft.Rows.Count) return;
        (draft.Rows[index], draft.Rows[to]) = (draft.Rows[to], draft.Rows[index]);
        ShowParametrise();
    }

    private static string TypeWords(string type) => type switch
    {
        "virtual" => "Virtual signal",
        "space-location" => "Space location",
        "quality" => "Quality",
        "entity" => "Entity",
        _ => type,
    };

    /// <summary>The Value: an id's icon (a ticked row shows its placeholder) that opens a picker, or a number box (§5.2).</summary>
    private FrameworkElement ValueControl(ParameterDraft draft, DraftRow row)
    {
        string tip = SitesTip(row);
        if (row.IsNumber)
        {
            var box = new TextBox { Text = row.Value, Width = 44, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, ToolTip = tip };
            box.TextChanged += (_, _) =>
            {
                row.Value = box.Text.Trim();
                RefreshDraftProblems();
            };
            return box;
        }
        string shownName = row.Ticked && row.Parameter >= 0 ? Parameters.PlaceholderName(row.Parameter) : row.Value;
        string shownType = row.Ticked ? row.OriginalType : row.ValueType;
        // A ticked row shows its placeholder at full strength, as the game does; only an unticked row's value is picked.
        var slot = Slot(SignalContent(new SignalId(shownType, shownName)), true, _ =>
        {
            if (!row.Ticked) PickDraftValue(row);
            else ShowParametrise(); // undo the toggle look: nothing to pick
        }, null, tip);
        slot.HorizontalAlignment = HorizontalAlignment.Left;
        if (ParameterDraft.NeedsValue(row)) slot.Opacity = 0.45;
        return slot;
    }

    /// <summary>Where a value was found, one line per site in the game's context words with the building's name (§5.2).</summary>
    private static string SitesTip(DraftRow row)
    {
        if (row.NotFound) return "Not found in the blueprint";
        var lines = row.Sites.Take(12).Select(s => s.Context + ", " + (s.Owner is { } o ? Pretty(o.Name) : "Schedule")).ToList();
        if (row.Sites.Count > 12) lines.Add("… and " + (row.Sites.Count - 12) + " more");
        return string.Join("\n", lines);
    }

    /// <summary>A new value for an unticked id row: the picker of the kinds its sites take (§5.3).</summary>
    private void PickDraftValue(DraftRow row)
    {
        if (_prototypes is null) return;
        void Take(string type, string name)
        {
            row.Value = name;
            row.ValueType = type;
            ShowParametrise();
        }
        if (row.Sites.Count > 0 && row.Sites.All(s => s.Kind == SiteKind.Recipe)
            && row.Sites[0].Owner is { } machine && _prototypes.Find(machine.Name) is { } info)
        {
            OpenPicker("Select a recipe", RecipeGroups(info), ("recipe", row.Value, "normal"), null, (entry, _) => Take("recipe", entry.Name), selectFirst: true, quality: false);
            return;
        }
        if (row.Sites.Count > 0 && row.Sites.All(s => s.Kind is SiteKind.Item or SiteKind.Request))
        {
            OpenItemPicker("Select an item", row.Value, "normal", (name, _) => Take("item", name));
            return;
        }
        OpenSignalPicker(new SignalId(row.ValueType, row.Value), NoWildcards, null, picked =>
        {
            if (picked.Signal is { } s) Take(s.Type, s.Name);
        });
    }

    /// <summary>A ticked id row's dependency: Independent, or Ingredient of a ticked row above (§5.3, §3.1).</summary>
    private FrameworkElement DependencyControl(ParameterDraft draft, DraftRow row)
    {
        if (row.Stored?.OtherDependencies.FirstOrDefault() is { } other)
            return new TextBlock
            {
                Text = other + " " + row.Stored.Json[other], VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("MutedForegroundBrush"),
                ToolTip = "Kept as it is: the designer offers only Ingredient of",
            };
        var combo = new ComboBox { Width = 280, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, IsEnabled = row.Ticked };
        var sources = new List<int?>();
        bool filling = false;
        void Fill()
        {
            filling = true;
            combo.Items.Clear();
            sources.Clear();
            combo.Items.Add("Independent");
            sources.Add(null);
            foreach (var above in draft.Rows.TakeWhile(r => r != row))
                if (!above.IsNumber && above.Ticked && above.Parameter >= 0)
                {
                    combo.Items.Add("Ingredient of #" + above.Parameter + (above.Name is { Length: > 0 } n ? " (" + n + ")" : ""));
                    sources.Add(above.Parameter);
                }
            if (row.IngredientOf is int src && !sources.Contains(src))
            {
                combo.Items.Add("Ingredient of #" + src);
                sources.Add(src);
            }
            combo.SelectedIndex = Math.Max(0, sources.IndexOf(row.IngredientOf));
            filling = false;
        }
        Fill();
        combo.DropDownOpened += (_, _) => Fill();
        combo.SelectionChanged += (_, _) =>
        {
            if (filling || combo.SelectedIndex < 0) return;
            row.IngredientOf = sources[combo.SelectedIndex];
            RefreshDraftProblems();
        };
        return combo;
    }

    /// <summary>A number row's Variable, the Formula's checkbox and box, and ⓘ, the variables available there (§5.3).</summary>
    private FrameworkElement NumberControls(ParameterDraft draft, DraftRow row)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var variable = new TextBox { Text = row.Variable ?? "", Width = 60, Margin = new Thickness(0, 0, 8, 0), ToolTip = "Variable" };
        variable.TextChanged += (_, _) =>
        {
            row.Variable = variable.Text.Trim();
            RefreshDraftProblems();
        };
        panel.Children.Add(variable);
        var on = new CheckBox { IsChecked = row.FormulaOn, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Formula" };
        var formula = new TextBox { Text = row.Formula ?? "", Width = 150, IsEnabled = row.FormulaOn, Margin = new Thickness(4, 0, 4, 0) };
        on.Click += (_, _) =>
        {
            bool wasTicked = row.Ticked;
            ParameterDraft.SetFormula(row, on.IsChecked == true);
            formula.IsEnabled = row.FormulaOn;
            if (row.Ticked != wasTicked) RedrawDraftRow(draft.Rows.IndexOf(row)); // the formula ticked Parameter
            RefreshDraftProblems();
        };
        formula.TextChanged += (_, _) =>
        {
            row.Formula = formula.Text;
            RefreshDraftProblems();
        };
        panel.Children.Add(on);
        panel.Children.Add(formula);
        panel.Children.Add(new TextBlock
        {
            Text = "\uE946", FontFamily = new FontFamily("Segoe MDL2 Assets"), VerticalAlignment = VerticalAlignment.Center,
            ToolTip = AvailableVariables(draft, row), Cursor = Cursors.Help,
        });
        return panel;
    }

    /// <summary>The game's "Available variables" for a row: Variables above, and each ticked id row's built-ins (§5.3).</summary>
    private static string AvailableVariables(ParameterDraft draft, DraftRow row)
    {
        var lines = new List<string> { "Available variables" };
        foreach (var above in draft.Rows.TakeWhile(r => r != row))
        {
            if (above.IsNumber && above.Variable is { Length: > 0 } v) lines.Add(v + ": Number from above");
            if (!above.IsNumber && above.Ticked && above.Parameter >= 0)
            {
                int n = above.Parameter;
                lines.Add($"p{n}_s: Stack size of parameter {n}");
                lines.Add($"p{n}_t: Crafting time of parameter {n}");
                lines.Add($"p{n}_i1, p{n}_i2, …: Item count of ingredient 1, 2, … of parameter {n}.");
                lines.Add($"p{n}_r: Rocket capacity of parameter {n}");
            }
        }
        if (lines.Count == 1) lines.Add("None above this row.");
        return string.Join("\n", lines);
    }

    private void RefreshDraftProblems()
    {
        if (_draft is not { } draft) return;
        var problems = draft.Problems();
        foreach (var (row, block) in _draftErrors)
        {
            bool has = problems.TryGetValue(row, out string? text);
            block.Text = text ?? "";
            block.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
        }
        bool numbersRead = draft.Rows.Where(r => r.IsNumber).All(r => long.TryParse(r.Value, out _));
        if (_draftConfirm is not null) _draftConfirm.IsEnabled = problems.Count == 0 && numbersRead;
        if (_draftStatus is not null && !numbersRead) _draftStatus.Text = "A Value must be a whole number.";
        else if (_draftStatus is not null && _draftStatus.Text == "A Value must be a whole number.") _draftStatus.Text = "";
    }

    /// <summary>Confirm (§5.4): one step of undo, or none when nothing changed; refused sites counted in the status bar.</summary>
    private void ConfirmParametrise()
    {
        if (_draft is not { } draft || _history is null || draft.Problems().Count > 0) return;
        var edit = draft.Confirm(SiteAccepts, SiteRange, out int refused, out string? first);
        if (edit is not null) ApplyStep("Parametrised", edit);
        CloseParametrise();
        if (refused > 0) Message(refused + (refused == 1 ? " place" : " places") + " left as they were: " + first);
        else if (edit is null) Message("Nothing changed");
    }

    /// <summary>Whether a site takes a value: a recipe its machine can make (§5.3).</summary>
    private bool SiteAccepts(ParameterSite site, string type, string name)
    {
        if (site.Kind != SiteKind.Recipe) return true;
        if (_prototypes is null || site.Owner is not { } owner || _prototypes.Find(owner.Name)?.Machine is not { } machine) return true;
        return _prototypes.Settings.Recipe(name) is { } recipe && MachineSettings.Makes(machine, recipe);
    }

    /// <summary>A number site's range (§4.2).</summary>
    private (long Min, long Max)? SiteRange(ParameterSite site) => site.Key switch
    {
        "count" or "max_count" when site.Context == "Request" => (0, int.MaxValue),
        "manual_trains_limit" => (0, int.MaxValue),
        "priority" => (0, 255),
        "override_stack_size" => (1, Math.Max(1, site.Owner is { } o ? _prototypes?.Find(o.Name)?.Inserter?.MaxHandSize ?? 1 : 1)),
        "ticks" or "damage" => (0, int.MaxValue),
        _ => (int.MinValue, int.MaxValue),
    };

    // ---- Dragging ----

    private void ParamTitle_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && FindParent<System.Windows.Controls.Primitives.ButtonBase>(d) is not null) return;
        _paramDrag = e.GetPosition(Canvas);
        ParamTitleBar.CaptureMouse();
        e.Handled = true;
    }

    private void ParamTitle_MouseMove(object sender, MouseEventArgs e)
    {
        if (_paramDrag is not { } from) return;
        var at = e.GetPosition(Canvas);
        ParamOffset.X += at.X - from.X;
        ParamOffset.Y += at.Y - from.Y;
        _paramDrag = at;
        KeepInside(ParamPanel, ParamOffset);
    }

    private void ParamTitle_MouseUp(object sender, MouseButtonEventArgs e)
    {
        _paramDrag = null;
        ParamTitleBar.ReleaseMouseCapture();
    }
}
