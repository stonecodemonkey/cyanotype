using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Library;

namespace Blueprint.App;

/// <summary>
/// The blueprint item's own settings (docs/blueprint-setup.md §2, §3): "Blueprint item" for the open blueprint, edited
/// through its undo; "Blueprint book" for a book, saved at once; and the planners' "Deconstruction tool edit" and
/// "Upgrade tool edit", applied on Confirm. A panel over the canvas, which stays live while it is open.
/// </summary>
public partial class MainWindow
{
    private enum SetupKind { Blueprint, Book, Planner, NewBlueprint }

    /// <summary>What the panel edits. A planner's fields are a draft until Confirm.</summary>
    private sealed class SetupTarget(SetupKind kind)
    {
        public SetupKind Kind { get; } = kind;
        public string? BookPath { get; set; }
        public PlannerView? Planner { get; init; }
        public string? DraftLabel { get; set; }
        public string? DraftDescription { get; set; }
        public List<BlueprintIcon> DraftIcons { get; set; } = [];
    }

    /// <summary>A typed box: its text as last committed, and what writes it.</summary>
    private sealed class SetupField(TextBox box, Action<string> write)
    {
        public TextBox Box { get; } = box;
        public string Committed { get; set; } = box.Text;
        public Action<string> Write { get; } = write;
    }

    private SetupTarget? _setup;
    private SetupField? _setupPending;     // the box typed in and not yet committed
    private SetupField? _setupName, _setupDescription;
    private StackPanel? _setupIconRow;
    private Border? _setupBigIcon;
    private WrapPanel? _setupComponents;
    private CheckBox? _snapBox;
    private RadioButton? _absoluteRadio, _relativeRadio;
    private SetupField? _gridWidth, _gridHeight, _gridX, _gridY, _absoluteX, _absoluteY;
    private bool _setupLoading;            // the panel is writing its boxes: no typing to commit
    private Point? _setupDrag;
    private readonly List<(Image Image, IconLayer Layer, double Size)> _setupIcons = [];
    private List<(Image Image, IconLayer Layer, double Size)>? _iconSink; // where LayerIcon puts its images, when not the building window's
    private DefaultIconFollower? _iconFollower;

    private bool SetupOpen => SetupPanel.Visibility == Visibility.Visible;

    // ---- Default icons (§3.3) ----

    /// <summary>
    /// Fills and follows a blueprint's default icons inside each forward step: a blueprint with no icons gets them,
    /// and icons that are still the defaults of the contents before the step are worked out again after it.
    /// </summary>
    private sealed class DefaultIconFollower(MainWindow window) : IStepFollower
    {
        public object? Before(Format.Blueprint blueprint, IEdit? edit)
        {
            if (edit is SetKeys s && s.Sets("icons", out _) || window._prototypes is null) return null; // icons set by hand
            var icons = BlueprintSetup.Icons(blueprint.Json);
            return icons.Count == 0 || BlueprintSetup.SameIcons(icons, window.DefaultIconsOf(blueprint)) ? true : null;
        }

        public IEdit? After(Format.Blueprint blueprint, object? before, IEdit? edit)
        {
            if (before is null || window._prototypes is null) return null;
            var defaults = window.DefaultIconsOf(blueprint);
            return BlueprintSetup.SameIcons(BlueprintSetup.Icons(blueprint.Json), defaults)
                ? null : new SetKeys("Default icons", [("icons", BlueprintSetup.IconsNode(defaults))]);
        }
    }

    private IReadOnlyList<BlueprintIcon> DefaultIconsOf(Format.Blueprint blueprint) =>
        DefaultIconsOf(blueprint.Entities.Select(e => e.Name), blueprint.Tiles.Select(t => t.Name));

    private IReadOnlyList<BlueprintIcon> DefaultIconsOf(IEnumerable<JsonObject> entities, IEnumerable<BlueprintTile> tiles) =>
        DefaultIconsOf(entities.Select(e => e["name"] is JsonValue v && v.TryGetValue(out string? n) ? n : ""), tiles.Select(t => t.Name));

    private IReadOnlyList<BlueprintIcon> DefaultIconsOf(IEnumerable<string> entities, IEnumerable<string> tiles) =>
        _prototypes is null ? [] : DefaultIcons.For(entities, tiles, _prototypes).Select((item, i) => new BlueprintIcon(i + 1, new SignalId("item", item))).ToList();

    private void FollowDefaultIcons(EditHistory history) => history.Follower = _iconFollower ??= new DefaultIconFollower(this);

    // ---- Edits of the open blueprint ----

    private static bool InfoOnly(IEdit edit) => edit is SetKeys { InfoOnly: true } || edit is CombinedEdit c && c.Edits.All(InfoOnly);

    private static bool TouchesLabel(IEdit edit) => edit is SetKeys s && s.Sets("label", out _) || edit is CombinedEdit c && c.Edits.Any(TouchesLabel);

    /// <summary>The header's name: the label, or "Unnamed blueprint" in grey (§3.1).</summary>
    private void ShowHeaderName(Format.Blueprint blueprint)
    {
        bool named = blueprint.Label is { Length: > 0 };
        BlueprintNameText.Text = named ? blueprint.Label : "Unnamed blueprint";
        // A reference, not a copy: the header stays on screen through a theme switch (docs/theme.md §7).
        BlueprintNameText.SetResourceReference(TextBlock.ForegroundProperty, named ? "TextBrush" : "MutedForegroundBrush");
    }

    /// <summary>One key-level edit of the open blueprint, as one step of undo; one that changes nothing is not made.</summary>
    private bool SetBlueprintKeys(string description, params (string Key, JsonNode? Value)[] values)
    {
        if (_history is null) return false;
        var edit = new SetKeys(description, values);
        if (edit.ChangesNothing(_history.Blueprint)) return false;
        _history.EndGroup();
        _history.Apply(edit);
        UpdateUndoButtons();
        return true;
    }

    private void SetBlueprintLabel(string text) =>
        SetBlueprintKeys(text.Length == 0 ? "Took the name away" : $"Renamed the blueprint {text}", ("label", BlueprintSetup.TextNode(text, BlueprintSetup.LabelLimit)));

    /// <summary>
    /// After a label edit (or its undo or redo), a library blueprint's file takes the new name there and then:
    /// saved first, then moved, never rewritten (§3.1). Not inside a book string, nor for one outside the library.
    /// </summary>
    private void FollowEditedLabel()
    {
        if (_editPath is not { } path || _editFile is null || _editFile.IsBook || _history is null) return;
        SaveNow();
        try
        {
            string to = LibraryOperations.FollowLabel(path, _history.Blueprint.Label);
            if (string.Equals(to, path, StringComparison.Ordinal)) return;
            PathMoved(path, to);
            Run(RefreshLibraryAsync());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Message($"Renamed, but the file keeps its name: {e.Message}");
        }
    }

    /// <summary>A file or folder moved: every holder of its path, or of a path inside it, follows.</summary>
    private void PathMoved(string from, string to)
    {
        string? Follow(string? p) =>
            p is null ? null
            : string.Equals(p, from, StringComparison.OrdinalIgnoreCase) ? to
            : p.StartsWith(from + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? to + p[from.Length..]
            : p;
        EditedFileMoved(from, to);
        _shownPath = Follow(_shownPath);
        _shownNode = Follow(_shownNode);
        _selectedPath = Follow(_selectedPath);
        if (Follow(_settings.LastSelected) is var last && last != _settings.LastSelected)
        {
            _settings.LastSelected = last;
            _settings.Save();
        }
        if (_setup?.BookPath is { } book) _setup.BookPath = Follow(book);
        foreach (var view in new[] { _plannerView, _heldPlanner }) if (view is not null) view.Path = Follow(view.Path);
    }

    // ---- Opening and closing ----

    private void BlueprintEdit_Click(object sender, RoutedEventArgs e) => OpenBlueprintSetup();

    private void BlueprintName_MouseUp(object sender, MouseButtonEventArgs e) => OpenBlueprintSetup();

    private void OpenBlueprintSetup()
    {
        if (_history is null) return;
        OpenSetup(new SetupTarget(SetupKind.Blueprint));
    }

    private void OpenBookSetup(string path) => OpenSetup(new SetupTarget(SetupKind.Book) { BookPath = path });

    /// <summary>The pencil by a planner's name: the game's small edit dialog, a draft until Confirm.</summary>
    private void OpenPlannerSetup(PlannerView view)
    {
        var content = view.Content;
        var settings = content["settings"] as JsonObject ?? new JsonObject();
        OpenSetup(new SetupTarget(SetupKind.Planner)
        {
            Planner = view,
            DraftLabel = BlueprintSetup.Label(content),
            DraftDescription = BlueprintSetup.Description(settings),
            DraftIcons = [.. BlueprintSetup.Icons(settings)],
        });
    }

    private void OpenSetup(SetupTarget target)
    {
        CommitSetupText();
        _setup = target;
        SetupOffset.X = SetupOffset.Y = 0;
        // "Set up new blueprint" fills the canvas's area less 40 pixels, over a blocker, and doesn't drag (blueprint-tool §4.1).
        bool wide = target.Kind == SetupKind.NewBlueprint;
        SetupPanel.HorizontalAlignment = wide ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
        SetupPanel.VerticalAlignment = wide ? VerticalAlignment.Stretch : VerticalAlignment.Center;
        SetupPanel.Margin = new Thickness(wide ? 40 : 0);
        SetupBlocker.Visibility = wide ? Visibility.Visible : Visibility.Collapsed;
        // above the shortcut bar and the canvas's other overlays, as the game's window is above its hotbar
        Panel.SetZIndex(SetupBlocker, wide ? 10 : 0);
        Panel.SetZIndex(SetupPanel, wide ? 10 : 0);
        SetupPanel.Visibility = Visibility.Visible;
        ShowSetup();
        Keyboard.Focus(this);
    }

    private void CloseSetup(bool commit = true)
    {
        if (commit) CommitSetupText();
        _setupPending = null;
        if (PickerOpen) CloseAllPickers();
        _setup = null;
        SetupPanel.Visibility = Visibility.Collapsed;
        SetupBlocker.Visibility = Visibility.Collapsed;
        SetupHost.Content = null;
        _setupName = _setupDescription = null;
        _setupIconRow = null;
        _setupBigIcon = null;
        _setupComponents = null;
        _snapBox = null;
        _absoluteRadio = _relativeRadio = null;
        _gridWidth = _gridHeight = _gridX = _gridY = _absoluteX = _absoluteY = null;
        _setupIcons.Clear();
        ClearDraft();
    }

    private void SetupClose_Click(object sender, RoutedEventArgs e)
    {
        if (_setup?.Kind == SetupKind.NewBlueprint)
        {
            CloseDraft(keepTool: true); // × makes nothing; the blueprint tool comes back to the hand (blueprint-tool §4.1)
            return;
        }
        CloseSetup(commit: _setup?.Kind != SetupKind.Planner); // × discards a planner's draft
    }

    /// <summary>Typing not yet committed is committed now: before anything else starts a step or moves the history (§2).</summary>
    private void CommitSetupText()
    {
        if (_setupPending is not { } field) return;
        _setupPending = null;
        if (field.Box.Text == field.Committed) return;
        field.Committed = field.Box.Text;
        field.Write(field.Box.Text);
    }

    // ---- The panel ----

    private (string? Label, string? Description, IReadOnlyList<BlueprintIcon> Icons) SetupValues()
    {
        switch (_setup?.Kind)
        {
            case SetupKind.Blueprint when _history is not null:
                var json = _history.Blueprint.Json;
                return (BlueprintSetup.Label(json), BlueprintSetup.Description(json), BlueprintSetup.Icons(json));
            case SetupKind.Book when _setup.BookPath is { } path && BookFields(path) is { } book:
                return (BlueprintSetup.Label(book.Fields), BlueprintSetup.Description(book.Fields), BlueprintSetup.Icons(book.Fields));
            case SetupKind.Planner:
                return (_setup.DraftLabel, _setup.DraftDescription, _setup.DraftIcons);
            case SetupKind.NewBlueprint when _newDraft is { } draft:
                return (draft.Label, draft.Description, draft.Icons);
            default:
                return (null, null, []);
        }
    }

    private void ShowSetup()
    {
        if (_setup is not { } target) return;
        _setupIcons.Clear();
        _setupPending = null;
        var (label, description, _) = SetupValues();
        SetupTitle.Text = target.Kind switch
        {
            SetupKind.Blueprint => "Blueprint item",
            SetupKind.Book => "Blueprint book",
            SetupKind.NewBlueprint => "Set up new blueprint",
            _ => target.Planner!.IsUpgrade ? "Upgrade tool edit" : "Deconstruction tool edit",
        };
        var column = new StackPanel { Width = 400 };

        column.Children.Add(Caption("Name", 0));
        var name = new TextBox { Text = label ?? "", MaxLength = BlueprintSetup.LabelLimit, Margin = new Thickness(0, 2, 0, 0) };
        _setupName = TypedField(name, WriteLabel);
        if (target.Kind == SetupKind.NewBlueprint)
        {
            // No name yet: the game's header shows "<Unnamed blueprint>" (blueprint-tool §4.2).
            var hint = new TextBlock
            {
                Text = "<Unnamed blueprint>", IsHitTestVisible = false, Margin = new Thickness(6, 4, 0, 0),
                Foreground = (Brush)FindResource("MutedForegroundBrush"),
                Visibility = name.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed,
            };
            name.TextChanged += (_, _) => hint.Visibility = name.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            var both = new Grid();
            both.Children.Add(name);
            both.Children.Add(hint);
            column.Children.Add(both);
        }
        else column.Children.Add(name);

        column.Children.Add(Caption("Icons", 8));
        var icons = new DockPanel { Margin = new Thickness(0, 2, 0, 0) };
        _setupBigIcon = new Border
        {
            Width = 64, Height = 64, Margin = new Thickness(0, 0, 8, 0), BorderThickness = new Thickness(1),
            BorderBrush = (Brush)FindResource("NormalBorderBrush"), Background = (Brush)FindResource("WindowBackgroundBrush"),
        };
        DockPanel.SetDock(_setupBigIcon, Dock.Left);
        icons.Children.Add(_setupBigIcon);
        if (target.Kind is SetupKind.Blueprint or SetupKind.NewBlueprint)
        {
            var defaults = new Button
            {
                Content = "Default icons", Padding = new Thickness(8, 2, 8, 2), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0),
                ToolTip = "Fill the icons from the blueprint's contents, as the game picks them when a blueprint is made",
            };
            defaults.Click += (_, _) =>
            {
                CommitSetupText();
                if (_setup?.Kind == SetupKind.NewBlueprint && _newDraft is { } draft)
                {
                    draft.IconsByHand = false;
                    DraftChanged();
                }
                else if (_history is not null) SetIcons(DefaultIconsOf(_history.Blueprint), "Default icons");
            };
            DockPanel.SetDock(defaults, Dock.Right);
            icons.Children.Add(defaults);
        }
        _setupIconRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        icons.Children.Add(_setupIconRow);
        column.Children.Add(icons);

        var descriptionHead = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        var image = new Button
        {
            Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE91B", ToolTip = "Insert an icon: the game's rich-text tag, at the caret",
        };
        DockPanel.SetDock(image, Dock.Right);
        descriptionHead.Children.Add(image);
        descriptionHead.Children.Add(Caption("Description", 0));
        column.Children.Add(descriptionHead);
        var box = new TextBox
        {
            Text = description ?? "", MaxLength = BlueprintSetup.DescriptionLimit, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            Height = 110, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 2, 0, 0),
        };
        _setupDescription = TypedField(box, WriteDescription, multiLine: true);
        image.Click += (_, _) => InsertRichTag(box);
        column.Children.Add(box);

        if (target.Kind == SetupKind.Blueprint)
        {
            GridSection(column);
            var parametrise = new Button
            {
                Content = "Parametrise…", Padding = new Thickness(10, 3, 10, 3), HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 10, 0, 0), ToolTip = ParametriseTip,
            };
            parametrise.Click += (_, _) => OpenParametrise();
            column.Children.Add(parametrise);
            column.Children.Add(Caption("Components", 8));
            _setupComponents = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
            column.Children.Add(new ScrollViewer
            {
                Content = _setupComponents, MaxHeight = 180, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            });
        }
        if (target.Kind == SetupKind.NewBlueprint && _newDraft is { } newDraft)
        {
            GridSection(column);
            column.Children.Add(Caption("Components", 8));
            _setupComponents = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
            column.Children.Add(new ScrollViewer
            {
                Content = _setupComponents, MaxHeight = 180, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            });
            DraftFilters(column, newDraft);
            var create = new Button
            {
                Content = "Create blueprint", Style = (Style)FindResource("ConfirmButton"), HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 10, 0, 0),
            };
            create.Click += (_, _) => CreateBlueprint_Click();
            column.Children.Add(create);
        }
        if (target.Kind == SetupKind.Book)
            column.Children.Add(Caption("Changes are saved at once", 10, muted: true));
        if (target.Kind == SetupKind.Planner)
        {
            var confirm = new Button
            {
                Content = "Confirm", Style = (Style)FindResource("ConfirmButton"), HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 10, 0, 0),
            };
            confirm.Click += (_, _) => ConfirmPlannerSetup();
            column.Children.Add(confirm);
        }
        var fields = new Border { Style = (Style)FindResource("GameColumn"), Child = column };
        if (target.Kind == SetupKind.NewBlueprint)
        {
            // The game's layout: the fields on the left, scrolling; the Preview pane on the right (blueprint-tool §4.1).
            var both = new Grid();
            both.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            both.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var scroll = new ScrollViewer { Content = fields, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            both.Children.Add(scroll);
            var preview = new Border { Style = (Style)FindResource("GameColumn"), Child = DraftPreview(), Margin = new Thickness(8, 0, 0, 0) };
            Grid.SetColumn(preview, 1);
            both.Children.Add(preview);
            SetupHost.Content = both;
        }
        else SetupHost.Content = fields;
        RefreshSetup();
    }

    private TextBlock Caption(string text, double top, bool muted = false) => new()
    {
        Text = text, Margin = new Thickness(0, top, 0, 0), FontWeight = muted ? FontWeights.Normal : FontWeights.SemiBold,
        Foreground = (Brush)FindResource(muted ? "MutedForegroundBrush" : "TextBrush"),
    };

    /// <summary>
    /// A typed box: committed on Enter (one line) or when it loses focus; Esc puts back the committed text and leaves
    /// the box. Ctrl+Z in it is its own undo until then.
    /// </summary>
    private SetupField TypedField(TextBox box, Action<string> write, bool multiLine = false)
    {
        var field = new SetupField(box, write);
        box.TextChanged += (_, _) =>
        {
            if (!_setupLoading && box.Text != field.Committed) _setupPending = field;
        };
        box.LostKeyboardFocus += (_, _) =>
        {
            if (_setupPending == field) CommitSetupText();
        };
        box.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && !multiLine)
            {
                if (_setupPending == field) CommitSetupText();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                if (_setupPending == field) _setupPending = null;
                _setupLoading = true;
                box.Text = field.Committed;
                _setupLoading = false;
                Keyboard.Focus(this);
                e.Handled = true;
            }
        };
        return field;
    }

    /// <summary>Shows the panel's values afresh (after any edit, undo or redo), leaving a box being typed in alone.</summary>
    private void RefreshSetup()
    {
        if (!SetupOpen || _setup is not { } target) return;
        if (target.Kind == SetupKind.Blueprint && _history is null)
        {
            CloseSetup(commit: false);
            return;
        }
        var (label, description, icons) = SetupValues();
        _setupLoading = true;
        var grid = target.Kind == SetupKind.Blueprint && _history is not null ? BlueprintSetup.Grid(_history.Blueprint.Json)
            : target.Kind == SetupKind.NewBlueprint ? _newDraft?.Grid : null;
        var position = grid is null ? (0, 0)
            : target.Kind == SetupKind.NewBlueprint && _newDraft is { } d ? DraftGridPosition(d)
            : _history is not null ? GridPosition(_history.Blueprint) : (0, 0);
        if (_snapBox is not null)
        {
            _snapBox.IsChecked = grid is not null;
            foreach (var f in new[] { _gridWidth, _gridHeight, _gridX, _gridY }) if (f is not null) f.Box.IsEnabled = grid is not null;
            foreach (var f in new[] { _absoluteX, _absoluteY }) if (f is not null) f.Box.IsEnabled = grid is { Absolute: true };
            _absoluteRadio!.IsEnabled = _relativeRadio!.IsEnabled = grid is not null;
            _absoluteRadio.IsChecked = grid is { Absolute: true };
            _relativeRadio.IsChecked = grid is { Absolute: false };
        }
        string Number(int? n) => n?.ToString() ?? "";
        foreach (var (field, value) in new[]
                 {
                     (_setupName, label ?? ""), (_setupDescription, description ?? ""),
                     (_gridWidth, Number(grid?.Width)), (_gridHeight, Number(grid?.Height)),
                     (_gridX, grid is null ? "" : Number(position.Item1)), (_gridY, grid is null ? "" : Number(position.Item2)),
                     (_absoluteX, grid is { Absolute: true } ? Number(grid.OffsetX) : ""), (_absoluteY, grid is { Absolute: true } ? Number(grid.OffsetY) : ""),
                 })
        {
            if (field is null || _setupPending == field || field.Box.Text == value) continue;
            field.Box.Text = value;
            field.Committed = value;
        }
        _setupLoading = false;

        var sink = _iconSink;
        _iconSink = _setupIcons;
        try
        {
            if (_setupIconRow is { } row)
            {
                row.Children.Clear();
                for (int index = 1; index <= 4; index++)
                {
                    int slot = index;
                    var signal = icons.FirstOrDefault(i => i.Index == slot)?.Signal;
                    var button = Slot(SignalContent(signal), true,
                        _ => OpenSignalPicker(signal, NoWildcards, null, picked => SetIcon(slot, picked.Signal)),
                        () => SetIcon(slot, null), signal is null ? null : Pretty(signal.Name));
                    button.Margin = new Thickness(0, 0, 4, 0);
                    row.Children.Add(button);
                }
            }
            if (_setupBigIcon is { } big)
            {
                var shown = icons.Select(i => i.Signal).ToList();
                bool faint = false;
                if (shown.Count == 0 && target.Kind == SetupKind.Book && target.BookPath is { } path)
                {
                    shown = BookFallbackIcons(path);
                    faint = true;
                }
                big.Child = BigIcon(shown);
                big.Opacity = faint ? 0.45 : 1;
                big.ToolTip = faint && shown.Count > 0 ? "The book has no icons of its own: it shows its active blueprint's" : null;
            }
            if (_setupComponents is { } components && target.Kind == SetupKind.NewBlueprint && _newDraft is { } draftShown) ShowDraftComponents(components, draftShown);
            else if (_setupComponents is { } components2 && _history is not null) ShowComponents(components2, _history.Blueprint);
        }
        finally
        {
            _iconSink = sink;
        }
        ResolvePaletteIcons();
    }

    /// <summary>The combined icon, as the tree draws up to four, made larger: one fills it, more share it two by two.</summary>
    private UIElement BigIcon(IReadOnlyList<SignalId> signals)
    {
        if (signals.Count == 0) return new Grid();
        if (signals.Count == 1) return QualityIcon(_prototypes?.SignalIcon(signals[0].Type, signals[0].Name), signals[0].Quality, 56);
        var grid = new UniformGrid { Columns = 2, Rows = signals.Count == 2 ? 1 : 2, Margin = new Thickness(3) };
        foreach (var s in signals.Take(4)) grid.Children.Add(QualityIcon(_prototypes?.SignalIcon(s.Type, s.Name), s.Quality, 27));
        return grid;
    }

    /// <summary>What a book with no icons of its own shows: its active blueprint's icons.</summary>
    private List<SignalId> BookFallbackIcons(string path)
    {
        try
        {
            if (Directory.Exists(path))
                return LibraryOperations.ActiveItem(path) is { } active
                    ? LibraryOperations.ReadIcons(active).Select(i => new SignalId(i.Type ?? "item", i.Name, i.Quality ?? "normal")).ToList() : [];
            if (BookFields(path) is { } book && book.Fields["blueprints"] is JsonArray list)
            {
                int activeIndex = book.Fields["active_index"] is JsonValue v && v.TryGetValue(out int a) ? a : 0;
                var entry = list.OfType<JsonObject>().FirstOrDefault(o => o["index"] is JsonValue iv && iv.TryGetValue(out int i) && i == activeIndex)
                            ?? list.OfType<JsonObject>().FirstOrDefault();
                var item = entry?["blueprint"] as JsonObject ?? entry?["blueprint_book"] as JsonObject;
                return item is null ? [] : BlueprintSetup.Icons(item).Select(i => i.Signal).ToList();
            }
        }
        catch (Exception e) when (e is IOException or FormatException or System.Text.Json.JsonException or UnauthorizedAccessException or InvalidOperationException)
        {
        }
        return [];
    }

    /// <summary>Components (§3.5): each item with its count; Alt+Ctrl+right click takes every building or tile of that kind away.</summary>
    private void ShowComponents(WrapPanel panel, Format.Blueprint blueprint)
    {
        panel.Children.Clear();
        if (_prototypes is null) return;
        foreach (var component in Components.For(blueprint.Entities.Select(e => e.Json), blueprint.Tiles.Select(t => t.Name), _prototypes))
        {
            var cell = new Grid { Width = 40, Height = 40, Margin = new Thickness(0, 0, 2, 2), Background = (Brush)FindResource("WindowBackgroundBrush") };
            var icon = QualityIcon(_prototypes.SignalIcon("item", component.Item), component.Quality, 32);
            ((FrameworkElement)icon).HorizontalAlignment = HorizontalAlignment.Center;
            ((FrameworkElement)icon).VerticalAlignment = VerticalAlignment.Center;
            cell.Children.Add(icon);
            cell.Children.Add(new TextBlock
            {
                Text = ConstantText(component.Count), FontWeight = FontWeights.SemiBold, Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 2, 0),
                Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 1, BlurRadius = 2, Opacity = 0.9 },
            });
            string what = Pretty(component.Item) + (component.Quality is { } q ? $" ({Pretty(q)})" : "");
            cell.ToolTip = $"{what} × {component.Count:N0}\nAlt+Ctrl+right click: take every one away";
            var taken = component;
            cell.MouseRightButtonUp += (_, e) =>
            {
                if (Keyboard.Modifiers != (ModifierKeys.Alt | ModifierKeys.Control)) return;
                e.Handled = true;
                _altAlone = false;
                RemoveComponent(taken);
            };
            panel.Children.Add(cell);
        }
    }

    private void RemoveComponent(Component component)
    {
        if (_history is null || _prototypes is null) return;
        CommitSetupText();
        _history.EndGroup();
        string what = Pretty(component.Item);
        if (component.Tile)
        {
            var tiles = _history.Blueprint.Tiles.Where(t => _prototypes.Items.TileItem(t.Name) == component.Item).ToList();
            if (tiles.Count > 0) _history.Apply(new CombinedEdit($"Took away {tiles.Count:N0} {what}", new RemoveTiles(tiles)));
        }
        else
        {
            string quality = component.Quality ?? "normal";
            var entities = _history.Blueprint.Entities
                .Where(e => _prototypes.Blueprintable.TryGetValue(e.Name, out var item) && item == component.Item && e.Quality == quality).ToList();
            if (entities.Count == 0)
            {
                Message($"{what} is in the buildings' modules: take them out in each building's window.");
                return;
            }
            _history.Apply(new CombinedEdit($"Took away {entities.Count:N0} {what}", new RemoveEntities(entities)));
        }
        UpdateUndoButtons();
    }

    // ---- Snap to grid (§4.1) ----

    private void GridSection(StackPanel column)
    {
        _snapBox = new CheckBox
        {
            Content = "Snap to grid", Margin = new Thickness(0, 10, 0, 0), FontWeight = FontWeights.SemiBold,
            ToolTip = "Snapping the blueprint to a grid when being built.",
        };
        _snapBox.Click += (_, _) =>
        {
            CommitSetupText();
            SetSnap(_snapBox.IsChecked == true);
        };
        column.Children.Add(_snapBox);

        TextBox Small() => new() { Width = 56, MaxLength = 6, Margin = new Thickness(4, 0, 10, 0), VerticalContentAlignment = VerticalAlignment.Center };
        FrameworkElement Row(string label, string? tip, params (string Name, SetupField Field)[] fields)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 4, 0, 0), ToolTip = tip };
            row.Children.Add(new TextBlock { Text = label, Width = 92, VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("TextBrush") });
            foreach (var (name, field) in fields)
            {
                row.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("MutedForegroundBrush") });
                row.Children.Add(field.Box);
            }
            return row;
        }
        _gridWidth = TypedField(Small(), t => WriteGridSize(t, width: true));
        _gridHeight = TypedField(Small(), t => WriteGridSize(t, width: false));
        column.Children.Add(Row("Grid size", "Dimensions of building repetition pattern.", ("Width", _gridWidth), ("Height", _gridHeight)));
        _gridX = TypedField(Small(), t => WriteGridPosition(t, x: true));
        _gridY = TypedField(Small(), t => WriteGridPosition(t, x: false));
        column.Children.Add(Row("Grid position", "Shift + Left click on the canvas to change the grid position.", ("X", _gridX), ("Y", _gridY)));

        _absoluteRadio = new RadioButton
        {
            Content = "Absolute", Width = 92, VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "Snaps to global grid. The coordinates specify how the blueprint placement is positioned relative to the global grid.",
        };
        _absoluteRadio.Click += (_, _) =>
        {
            CommitSetupText();
            SetAbsolute(true);
        };
        _absoluteX = TypedField(Small(), t => WriteAbsolute(t, x: true));
        _absoluteY = TypedField(Small(), t => WriteAbsolute(t, x: false));
        var absolute = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 6, 0, 0) };
        absolute.Children.Add(_absoluteRadio);
        foreach (var (name, field) in new[] { ("X", _absoluteX), ("Y", _absoluteY) })
        {
            absolute.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("MutedForegroundBrush") });
            absolute.Children.Add(field.Box);
        }
        column.Children.Add(absolute);
        _relativeRadio = new RadioButton
        {
            Content = "Relative", Margin = new Thickness(18, 4, 0, 0),
            ToolTip = "Allows the blueprint to snap relatively to where the build by dragging started.",
        };
        _relativeRadio.Click += (_, _) =>
        {
            CommitSetupText();
            SetAbsolute(false);
        };
        column.Children.Add(_relativeRadio);
    }

    /// <summary>The grid a blueprint's contents move by: two tiles with rails or a cargo landing pad, else one.</summary>
    private int GridStep(Format.Blueprint blueprint) => blueprint.Entities.Any(e => _prototypes?.Find(e.Name) is { PasteGrid: 2 }) ? 2 : 1;

    /// <summary>Grid position: the cell's corner counted from the contents' outline, the negative of where they sit in it.</summary>
    private (int X, int Y) GridPosition(Format.Blueprint blueprint) =>
        ContentsBounds(blueprint.Entities, blueprint.Tiles) is { } r ? (-(int)r.Left, -(int)r.Top) : (0, 0);

    /// <summary>The open blueprint's cell on the canvas, or none.</summary>
    private void ShowGridCell(Format.Blueprint blueprint) =>
        Canvas.GridCell = BlueprintSetup.Grid(blueprint.Json) is { } g ? new Rect(0, 0, g.Width, g.Height) : null;

    private void ApplyStep(string description, params IEdit[] edits)
    {
        if (_history is null || edits.Length == 0) return;
        _history.EndGroup();
        _history.Apply(edits.Length == 1 ? edits[0] : new CombinedEdit(description, edits));
        UpdateUndoButtons();
    }

    /// <summary>
    /// Ticking takes the outline's size and Absolute, the offset where the contents stood, and moves them to the cell's
    /// corner, as the game does; clearing removes the three keys.
    /// </summary>
    private void SetSnap(bool on)
    {
        if (_setup?.Kind == SetupKind.NewBlueprint)
        {
            DraftSetSnap(on);
            return;
        }
        if (_history is null) return;
        var blueprint = _history.Blueprint;
        if (!on)
        {
            SetBlueprintKeys("Stopped snapping to a grid", BlueprintSetup.GridValues(null));
            return;
        }
        if (BlueprintSetup.Grid(blueprint.Json) is not null) return;
        int step = GridStep(blueprint);
        if (ContentsBounds(blueprint.Entities, blueprint.Tiles) is not { } outline)
        {
            SetBlueprintKeys("Snapped the blueprint to a grid", BlueprintSetup.GridValues(new GridSettings(step, step, true)));
            return;
        }
        int w = (int)outline.Width, h = (int)outline.Height, left = (int)outline.Left, top = (int)outline.Top;
        if (step == 2)
        {
            w += w % 2;
            h += h % 2;
        }
        var grid = new GridSettings(w, h, true, BlueprintSetup.Mod(left, w), BlueprintSetup.Mod(top, h));
        int dx = step == 2 ? -2 * (int)Math.Floor(left / 2.0) : -left, dy = step == 2 ? -2 * (int)Math.Floor(top / 2.0) : -top;
        var edits = new List<IEdit> { new SetKeys("Snap to grid", BlueprintSetup.GridValues(grid)) };
        if (dx != 0 || dy != 0) edits.Add(new MoveAll(dx, dy));
        ApplyStep($"Snapped the blueprint to a {w}×{h} grid", [.. edits]);
    }

    private static int? Whole(string text) => int.TryParse(text.Trim(), out int n) ? n : null;

    private void WriteGridSize(string text, bool width)
    {
        if (_setup?.Kind == SetupKind.NewBlueprint)
        {
            DraftGridSize(text, width);
            return;
        }
        if (_history is null || BlueprintSetup.Grid(_history.Blueprint.Json) is not { } grid) return;
        if (Whole(text) is not { } n || n < 1 || n > 1000)
            Message($"{text.Trim()} is an invalid snap to grid value.");
        else if (n % 2 == 1 && GridStep(_history.Blueprint) == 2)
            Message("Snap to grid value for this blueprint has to be multiple of 2.");
        else
        {
            SetBlueprintKeys("Changed the grid size", BlueprintSetup.GridValues(width ? grid with { Width = n } : grid with { Height = n }));
            return;
        }
        RefreshSetup(); // refused: the box shows the value kept
    }

    private void WriteGridPosition(string text, bool x)
    {
        if (_setup?.Kind == SetupKind.NewBlueprint)
        {
            DraftGridPositionTyped(text, x);
            return;
        }
        if (_history is null || BlueprintSetup.Grid(_history.Blueprint.Json) is null) return;
        if (Whole(text) is not { } n)
        {
            RefreshSetup();
            return;
        }
        var (px, py) = GridPosition(_history.Blueprint);
        MoveContents(x ? px - n : 0, x ? 0 : py - n);
    }

    /// <summary>Moves every building and tile (Grid position, or a Shift+click): refused by an odd number of tiles on the 2-tile grid.</summary>
    private void MoveContents(int dx, int dy)
    {
        if (_history is null) return;
        if ((dx % 2 != 0 || dy % 2 != 0) && GridStep(_history.Blueprint) == 2)
        {
            Message("Grid position value for this blueprint has to be multiple of 2.");
            RefreshSetup();
            return;
        }
        if (dx != 0 || dy != 0) ApplyStep("Moved the grid position", new MoveAll(dx, dy, "Moved the grid position"));
        else RefreshSetup();
    }

    /// <summary>A Shift+click on the canvas with the panel open: the cell's corner moves to the clicked tile, as in the game's preview.</summary>
    private bool ShiftClickGrid(Point world)
    {
        if (!SetupOpen || _setup?.Kind != SetupKind.Blueprint || _history is null || BlueprintSetup.Grid(_history.Blueprint.Json) is null
            || Keyboard.Modifiers != ModifierKeys.Shift || HandFull || _tool != Tool.None) return false;
        CommitSetupText();
        MoveContents(-(int)Math.Floor(world.X), -(int)Math.Floor(world.Y));
        return true;
    }

    private void SetAbsolute(bool absolute)
    {
        if (_setup?.Kind == SetupKind.NewBlueprint)
        {
            DraftSetAbsolute(absolute);
            return;
        }
        if (_history is null || BlueprintSetup.Grid(_history.Blueprint.Json) is not { } grid || grid.Absolute == absolute) return;
        if (!absolute)
        {
            SetBlueprintKeys("Snaps relative to the drag", BlueprintSetup.GridValues(grid with { Absolute = false, OffsetX = 0, OffsetY = 0 }));
            return;
        }
        var outline = ContentsBounds(_history.Blueprint.Entities, _history.Blueprint.Tiles);
        int ox = outline is { } o ? BlueprintSetup.Mod((int)o.Left, grid.Width) : 0, oy = outline is { } p ? BlueprintSetup.Mod((int)p.Top, grid.Height) : 0;
        SetBlueprintKeys("Snaps to the absolute grid", BlueprintSetup.GridValues(grid with { Absolute = true, OffsetX = ox, OffsetY = oy }));
    }

    private void WriteAbsolute(string text, bool x)
    {
        if (_setup?.Kind == SetupKind.NewBlueprint)
        {
            DraftAbsoluteTyped(text, x);
            return;
        }
        if (_history is null || BlueprintSetup.Grid(_history.Blueprint.Json) is not { Absolute: true } grid) return;
        if (Whole(text) is not { } n)
        {
            RefreshSetup();
            return;
        }
        SetBlueprintKeys("Moved the absolute grid", BlueprintSetup.GridValues(x ? grid with { OffsetX = n } : grid with { OffsetY = n }));
    }

    /// <summary>Ctrl+arrows with an absolute-gridded blueprint in hand move its grid a tile (the hand's only, §4.3).</summary>
    private bool MoveHandGrid(KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control || _print?.Grid is not { Absolute: true }) return false;
        (int dx, int dy) = e.Key switch { Key.Left => (-1, 0), Key.Right => (1, 0), Key.Up => (0, -1), Key.Down => (0, 1), _ => (0, 0) };
        if (dx == 0 && dy == 0) return false;
        _print.MoveAbsoluteGrid(dx, dy);
        UpdateGhost();
        Message($"Absolute grid at {_print.Grid!.OffsetX}, {_print.Grid.OffsetY} (in hand)");
        return true;
    }

    // ---- Writing ----

    private void WriteLabel(string text)
    {
        switch (_setup?.Kind)
        {
            case SetupKind.Blueprint: SetBlueprintLabel(text); break;
            case SetupKind.Book when _setup.BookPath is { } path: SetBookField(path, "label", BlueprintSetup.TextNode(text, BlueprintSetup.LabelLimit)); break;
            case SetupKind.Planner: _setup.DraftLabel = text.Length == 0 ? null : text; break;
            case SetupKind.NewBlueprint when _newDraft is { } draft: draft.Label = text.Length == 0 ? null : text; break;
        }
    }

    private void WriteDescription(string text)
    {
        var value = BlueprintSetup.TextNode(text, BlueprintSetup.DescriptionLimit);
        switch (_setup?.Kind)
        {
            case SetupKind.Blueprint: SetBlueprintKeys(text.Length == 0 ? "Took the description away" : "Changed the description", ("description", value)); break;
            case SetupKind.Book when _setup.BookPath is { } path: SetBookField(path, "description", value); break;
            case SetupKind.Planner: _setup.DraftDescription = text.Length == 0 ? null : text; break;
            case SetupKind.NewBlueprint when _newDraft is { } draft: draft.Description = text.Length == 0 ? null : text; break;
        }
    }

    private void SetIcon(int slot, SignalId? signal)
    {
        CommitSetupText();
        var icons = SetupValues().Icons.Where(i => i.Index != slot).ToList();
        if (signal is not null) icons.Add(new BlueprintIcon(slot, signal));
        SetIcons(icons.OrderBy(i => i.Index).ToList(), signal is null ? "Cleared an icon" : "Changed the icons");
    }

    /// <summary>
    /// Writes the icons. A blueprint with contents keeps at least one: clearing its last refills the defaults in the
    /// same step, with the game's message (§3.2).
    /// </summary>
    private void SetIcons(IReadOnlyList<BlueprintIcon> icons, string description)
    {
        switch (_setup?.Kind)
        {
            case SetupKind.Blueprint when _history is not null:
                bool refilled = false;
                if (icons.Count == 0 && DefaultIconsOf(_history.Blueprint) is { Count: > 0 } defaults)
                {
                    icons = defaults;
                    refilled = !BlueprintSetup.SameIcons(BlueprintSetup.Icons(_history.Blueprint.Json), defaults);
                    if (!refilled) Message("Blueprint has to have at least one icon.");
                }
                if (SetBlueprintKeys(description, ("icons", BlueprintSetup.IconsNode(icons))) && refilled)
                    Message("Blueprint has to have at least one icon. Its default icons are back.");
                break;
            case SetupKind.Book when _setup.BookPath is { } path:
                SetBookField(path, "icons", BlueprintSetup.IconsNode(icons));
                break;
            case SetupKind.Planner:
                _setup.DraftIcons = [.. icons];
                RefreshSetup();
                break;
            case SetupKind.NewBlueprint when _newDraft is { } draft:
                // At least one icon, as for a blueprint: clearing the last brings the defaults back (blueprint-setup §3.2).
                if (icons.Count == 0)
                {
                    draft.IconsByHand = false;
                    Message("Blueprint has to have at least one icon. Its default icons are back.");
                    DraftChanged();
                    break;
                }
                draft.Icons = [.. icons];
                draft.IconsByHand = true;
                RefreshSetup();
                break;
        }
    }

    /// <summary>The image button: Select a signal, then the game's rich-text tag at the caret.</summary>
    private void InsertRichTag(TextBox box)
    {
        int caret = box.CaretIndex;
        OpenSignalPicker(null, NoWildcards, null, picked =>
        {
            if (picked.Signal is not { } s) return;
            string type = s.Type switch { "virtual" => "virtual-signal", var t => t };
            string tag = $"[{type}={s.Name}" + (s.Quality != "normal" ? $",quality={s.Quality}" : "") + "]";
            if (box.Text.Length + tag.Length > box.MaxLength)
            {
                Message($"The description is limited to {box.MaxLength} characters, as the game's.");
                return;
            }
            caret = Math.Min(caret, box.Text.Length);
            box.Text = box.Text.Insert(caret, tag);
            box.Focus();
            box.CaretIndex = caret + tag.Length;
        });
    }

    // ---- Books ----

    /// <summary>
    /// A book's own fields and how to save them: a book folder's book.json, a book string's <c>blueprint_book</c>, or,
    /// for a book string open in the canvas, the open file's, saved with it (§2).
    /// </summary>
    private (JsonObject Fields, Action Save)? BookFields(string path)
    {
        if (_editFile is { IsBook: true } open && SamePath(_editPath, path) && open.Root["blueprint_book"] is JsonObject inMemory)
            return (inMemory, () =>
            {
                _saveTimer?.Stop();
                Library.Library.WriteAllTextSafely(path, open.Encode());
                _history?.MarkSaved();
            });
        if (Directory.Exists(path))
        {
            var file = LibraryOperations.ReadBookFile(path);
            if (file["book"] is not JsonObject fields) file["book"] = fields = new JsonObject();
            return (fields, () => LibraryOperations.WriteBookFile(path, file));
        }
        if (!File.Exists(path)) return null;
        var holder = Library.Library.Read(path);
        return holder["blueprint_book"] is JsonObject book ? (book, () => Library.Library.WriteAllTextSafely(path, BlueprintString.Encode(holder))) : null;
    }

    /// <summary>A book's field, saved at once (no undo); a new label renames its folder or file to match.</summary>
    private void SetBookField(string path, string key, JsonNode? value)
    {
        try
        {
            if (BookFields(path) is not { } book) return;
            if (JsonNode.DeepEquals(book.Fields[key], value) && (value is not null || !book.Fields.ContainsKey(key))) return;
            BlueprintSetup.Put(book.Fields, key, value, BlueprintSetup.BookOrder);
            book.Save();
            string to = path;
            if (key == "label" && BlueprintSetup.Label(book.Fields) is { } label)
                to = Directory.Exists(path) || !SamePath(_editPath, path) ? LibraryOperations.Rename(path, label) : LibraryOperations.FollowLabel(path, label);
            if (!string.Equals(to, path, StringComparison.Ordinal)) PathMoved(path, to);
            Message(key switch { "label" => "Renamed the book", "description" => "Changed the book's description", _ => "Changed the book's icons" });
            Run(RefreshLibraryAsync());
        }
        catch (Exception e) when (e is IOException or FormatException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            Message($"Couldn't change the book: {e.Message}");
        }
        RefreshSetup();
    }

    // ---- Planners ----

    /// <summary>Confirm: the dialog's fields as one step of the planner's undo, then its file follows its label.</summary>
    private void ConfirmPlannerSetup()
    {
        CommitSetupText();
        if (_setup is not { Kind: SetupKind.Planner, Planner: { } view } target) return;
        string? label = target.DraftLabel, description = target.DraftDescription;
        var icons = target.DraftIcons.ToList();
        CloseSetup(commit: false);
        ChangePlanner(view, "Edited the planner", c =>
        {
            BlueprintSetup.Put(c, "label", BlueprintSetup.TextNode(label, BlueprintSetup.LabelLimit), BlueprintSetup.PlannerOrder);
            void Fill(JsonObject settings)
            {
                BlueprintSetup.Put(settings, "description", BlueprintSetup.TextNode(description, BlueprintSetup.DescriptionLimit), BlueprintSetup.PlannerSettingsOrder);
                BlueprintSetup.Put(settings, "icons", BlueprintSetup.IconsNode(icons), BlueprintSetup.PlannerSettingsOrder);
            }
            if (c["settings"] is JsonObject existing)
            {
                Fill(existing);
                if (existing.Count == 0) c["settings"] = null; // the game writes a planner with no settings as null
                return;
            }
            var made = new JsonObject();
            Fill(made);
            if (made.Count == 0) return; // nothing before nor now: settings stays as it was
            if (c.ContainsKey("settings")) c["settings"] = made;
            else BlueprintSetup.Put(c, "settings", made, BlueprintSetup.PlannerOrder);
        });
        FollowPlannerLabel(view);
    }

    /// <summary>A library planner's file takes its label's name, as a blueprint's does (§3.1); a bar planner has no file.</summary>
    private void FollowPlannerLabel(PlannerView view)
    {
        if (view.Path is not { } path || !File.Exists(path)) return;
        try
        {
            string to = LibraryOperations.FollowLabel(path, BlueprintSetup.Label(view.Content));
            if (string.Equals(to, path, StringComparison.Ordinal)) return;
            PathMoved(path, to);
            view.Path = to;
            Run(RefreshLibraryAsync());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Message($"Renamed, but the file keeps its name: {e.Message}");
        }
    }

    // ---- The tree's menu ----

    /// <summary>"Edit label, description and icons…": a blueprint opens in the canvas first; a book or planner opens its own.</summary>
    private async void EditInfo_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedNode is not { } node) return;
        switch (node.Kind)
        {
            case ItemKind.Book:
                OpenBookSetup(node.Path);
                break;
            case ItemKind.DeconstructionPlanner or ItemKind.UpgradePlanner:
                if (await LoadPlannerAsync(node.Path) is { } view) OpenPlannerSetup(view);
                break;
            case ItemKind.Blueprint:
                if (!SamePath(_shownPath, node.Path) || _history is null) await ShowNodeAsync(node);
                if (SamePath(_shownPath, node.Path)) OpenBlueprintSetup();
                break;
        }
    }

    /// <summary>The tree's tooltip: the row's own, then its description with the game's rich-text icons drawn (§3.4).</summary>
    private void LibraryRow_ToolTipOpening(object sender, ToolTipEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: LibraryNode node } row) return;
        string? description = node.IsVirtual || node.IsEmptySlot ? null
            : node.IsDirectory ? node.Description
            : _learned is { } index && index.Files.TryGetValue(node.Path, out var entry) ? entry.Description : null;
        if (string.IsNullOrWhiteSpace(description))
        {
            row.ToolTip = node.ToolTip;
            return;
        }
        var icons = new List<(Image Image, IconLayer Layer, double Size)>();
        var sink = _iconSink;
        _iconSink = icons;
        TextBlock rich;
        try
        {
            rich = RichName(description);
        }
        finally
        {
            _iconSink = sink;
        }
        rich.TextWrapping = TextWrapping.Wrap;
        rich.Margin = new Thickness(0, 6, 0, 0);
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        foreach (var (image, layer, size) in icons) image.Source = Canvas.Icons?.Get(layer, size * scale);
        var panel = new StackPanel { MaxWidth = 420 };
        panel.Children.Add(new TextBlock { Text = node.ToolTip, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(rich);
        row.ToolTip = panel;
    }

    // ---- Dragging ----

    private void SetupTitle_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_setup?.Kind == SetupKind.NewBlueprint) return; // it fills the canvas's area and doesn't drag (blueprint-tool §4.1)
        if (e.OriginalSource is DependencyObject d && FindParent<ButtonBase>(d) is not null) return;
        _setupDrag = e.GetPosition(Canvas);
        SetupTitleBar.CaptureMouse();
        e.Handled = true;
    }

    private void SetupTitle_MouseMove(object sender, MouseEventArgs e)
    {
        if (_setupDrag is not { } from) return;
        var at = e.GetPosition(Canvas);
        SetupOffset.X += at.X - from.X;
        SetupOffset.Y += at.Y - from.Y;
        _setupDrag = at;
        KeepInside(SetupPanel, SetupOffset);
    }

    private void SetupTitle_MouseUp(object sender, MouseButtonEventArgs e)
    {
        _setupDrag = null;
        SetupTitleBar.ReleaseMouseCapture();
    }
}
