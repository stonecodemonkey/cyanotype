using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Library;

namespace Blueprint.App;

/// <summary>
/// Fields (docs/mod-support.md §6): the building's window showing all of the entity's JSON as a tree. A mod's
/// building, and one the game data lacks, has only this view; a game building opens on its type's window, and the
/// <c>{ }</c> button in the title bar switches between the two. Fields under <c>tags</c> are edited here, each commit one
/// step of undo; every other field is the game's and is shown read-only, in the form a person reads (§6.2, §6.3).
/// </summary>
public partial class MainWindow
{
    private const double FieldLabelWidth = 150, FieldIndent = 16, FieldsMaxHeight = 520, FieldsWidth = 540;

    private bool _fieldsView;                              // the open window shows Fields, not its type's view
    private readonly HashSet<string> _fieldsClosed = [];   // branches closed by the user, by path (all open to start with)
    private double _fieldsScroll;                          // the tree's scroll position, kept across rebuilds
    private int _fieldsBuild;                              // counts rebuilds: a box from an older one commits nothing
    private readonly Dictionary<string, IReadOnlyDictionary<string, string>> _fieldLabels = []; // by mod (§6.4)
    private Dictionary<string, LearnedField> _fieldsLearned = []; // what the library shows of this building's tags, by path (§5.2)

    /// <summary>A mod's building (a mod's, or under Other mods) and one the game data lacks have only Fields (§6.1).</summary>
    private bool FieldsOnly(BlueprintEntity entity) =>
        _prototypes?.Find(entity.Name) is null
        || _modCatalog is { } catalog && (catalog.OwnerOf(entity.Name) is not null || catalog.OtherBuildings.Contains(entity.Name));

    /// <summary>The mod's title for a mod's building, "A mod" under Other mods; null for the game's.</summary>
    private string? ModTitleOf(string building)
    {
        if (_modCatalog is not { } catalog) return null;
        if (catalog.OwnerOf(building) is { } mod) return catalog.Find(mod)?.Title ?? mod;
        return catalog.OtherBuildings.Contains(building) ? "A mod" : null;
    }

    /// <summary>The <c>{ }</c> button: a game building's window between its type's view and Fields.</summary>
    private void FieldsButton_Click(object sender, RoutedEventArgs e)
    {
        if (PickerOpen) CloseAllPickers();
        CloseBuildingSearch();
        _fieldsView = FieldsButton.IsChecked == true;
        ShowSettings();
    }

    /// <summary>
    /// Builds the Fields view (mod-support §6, draft 9), all in one scroll: the picture, the mod's line (§6.5), then
    /// <b>Settings</b>, an editor for every field the library has learned for this building (§5.2) and every field it has
    /// under <c>tags</c>, set or not yet; then the game's fields, read-only, in a section closed to start with on a mod's
    /// building. Fill screen spreads it over the canvas.
    /// </summary>
    private void ShowFields(BlueprintEntity entity, EntityInfo? info)
    {
        // The field that had the focus keeps it across the rebuild (§6.3), found again by its path.
        string? focused = Keyboard.FocusedElement is FrameworkElement { Tag: string p } f && IsInFields(f) ? p : null;
        _fieldsBuild++;
        BuildingColumns.Children.Clear();
        _settingsIcons.Clear();
        _windowGrid = null;
        BuildingTitle.Text = Pretty(entity.Name);
        HubPowerButton.Visibility = HubPinButton.Visibility = Visibility.Collapsed;
        BuildingSearchButton.Visibility = Visibility.Collapsed;
        bool only = FieldsOnly(entity);
        FieldsButton.Visibility = only ? Visibility.Collapsed : Visibility.Visible;
        FieldsButton.IsChecked = true;
        FillButton.Visibility = Visibility.Visible;
        FillButton.IsChecked = _fieldsFill;
        if (!_fillHooked)
        {
            _fillHooked = true;
            Canvas.SizeChanged += (_, _) => { if (SettingsOpen && _fieldsView && _fieldsFill && _modView is null) ShowSettings(); };
        }

        _learned ??= LibraryIndex.Load(LearnedPath); // a blueprint opened without the library still learns from it
        _fieldsLearned = _learned.Learn(entity.Name).ToDictionary(f => f.Path, StringComparer.Ordinal);
        var labels = LabelsFor(entity.Name);
        double width = _fieldsFill ? Math.Max(FieldsWidth, Canvas.ActualWidth - 60) : FieldsWidth;
        double height = Math.Max(300, Canvas.ActualHeight - (_fieldsFill ? 90 : 160));
        _fieldsTextHeight = _fieldsFill ? Math.Max(260, height * 0.6) : 260;

        var column = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
        if (info is not null) column.Children.Add(Picture(entity, info, FieldsWidth));
        string? mod = ModTitleOf(entity.Name);
        if (mod is not null)
            column.Children.Add(Text($"{mod} keeps its own settings for this building. The designer shows and edits them as stored and can't check them. "
                + "In the game, the mod may show its own window, and may ignore or clear settings this window offers.", muted: true, top: 4));
        if (info is null)
            column.Children.Add(Text($"{entity.Name} isn't in the game data: it can't be drawn or checked, and comes back as it is on export.", muted: true, top: 4));

        var tags = entity.Json["tags"] as JsonObject;
        bool settings = entity.Json.ContainsKey("tags") || _fieldsLearned.Count > 0;
        if (mod is not null || info is null || settings)
        {
            column.Children.Add(Rule());
            column.Children.Add(Heading("Settings", top: 4));
            if (!settings)
                column.Children.Add(Text("None learned yet: no blueprint in your library has this building with settings of its mod. "
                    + "Set one up in the game, copy it into a blueprint and paste the string into the library (Ctrl+V); "
                    + "the designer learns its settings from there, and every building of this name gets an editor for them.", muted: true, top: 4));
            else if (tags is null && entity.Json.ContainsKey("tags")) column.Children.Add(FieldRow("Tags", ScalarText(entity.Json["tags"]), ["tags"], 0, editable: false));
            else SettingsEditor(column, tags, ["tags"], 0, labels);
        }

        column.Children.Add(Rule());
        var game = Collapsible(column, "Fields the game keeps (read-only)", null, "<game>", defaultOpen: mod is null && info is not null, depth: 0);
        foreach (var (key, value) in entity.Json)
            if (key != "tags") AddField(game, key, value, [key], 1, labels);

        var scroll = new ScrollViewer
        {
            Content = column, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        if (_fieldsFill) scroll.Height = height; else scroll.MaxHeight = height;
        double keep = _fieldsScroll;
        scroll.Loaded += (_, _) =>
        {
            scroll.ScrollToVerticalOffset(keep);
            if (focused is not null && FindTagged(column, focused) is { } box) box.Focus();
        };
        scroll.ScrollChanged += (_, e) => { if (scroll.IsLoaded) _fieldsScroll = e.VerticalOffset; };

        BuildingColumns.Children.Add(new Border { Style = (Style)FindResource("GameColumn"), Width = width, Child = scroll });
        ShowSidePanels(null, null);
        ResolvePaletteIcons();
    }

    private bool _fieldsFill;                              // Fill screen, remembered while the app runs
    private bool _fillHooked;
    private double _fieldsTextHeight = 260;                // the text editor's height in this build of the view
    private readonly HashSet<string> _fieldsOpened = [];   // sections closed to start with that the user opened

    private void FillButton_Click(object sender, RoutedEventArgs e)
    {
        _fieldsFill = FillButton.IsChecked == true;
        BuildingOffset.X = BuildingOffset.Y = 0;
        ShowSettings();
    }

    /// <summary>
    /// The settings editor for the object at <paramref name="path"/> under <c>tags</c>: the learned fields there, in the
    /// order first seen, then any others this building has. Each gets an editor by its kind; one not set yet shows "not
    /// set", and an edit sets it (making <c>tags</c> if need be).
    /// </summary>
    private void SettingsEditor(Panel parent, JsonObject? obj, List<object> path, int depth, IReadOnlyDictionary<string, string> labels)
    {
        string pathText = FieldEdits.Text(path);
        var keys = _fieldsLearned.Values.Where(f => f.Parent == pathText).Select(f => f.Key).ToList();
        if (obj is not null) keys.AddRange(obj.Select(p => p.Key).Where(k => !keys.Contains(k)));
        foreach (string key in keys)
        {
            List<object> at = [.. path, key];
            string atText = FieldEdits.Text(at);
            var learned = _fieldsLearned.GetValueOrDefault(atText);
            bool present = obj?.ContainsKey(key) == true;
            var value = present ? obj![key] : null;
            string kind = present ? LibraryIndex.KindOf(value) : LearnedKind(learned);
            if (kind == "text" && learned?.Kinds.Contains("multiline") == true) kind = "multiline";
            string label = Label(key, at, labels);
            switch (kind)
            {
                case "object":
                    var children = Collapsible(parent, label, present ? null : "not set", atText, defaultOpen: true, depth);
                    SettingsEditor(children, value as JsonObject, at, depth + 1, labels);
                    break;
                case "list" when present:
                    AddBranch(parent, label, value!, at, depth, labels);
                    break;
                case "list":
                    parent.Children.Add(FieldRow(label, ScalarText(null), at, depth, editable: true, present: false));
                    break;
                case "multiline":
                    parent.Children.Add(TextEditor(label, value, present, at, depth));
                    break;
                case "null":
                    parent.Children.Add(FieldRow(label, ScalarText(null), at, depth, editable: true));
                    break;
                default:
                    parent.Children.Add(FieldRow(label, EditorFor(kind, value, present, at), at, depth, editable: true, present));
                    break;
            }
        }
    }

    /// <summary>The kind an unset field's editor takes: text with line breaks when ever seen so, else the first seen.</summary>
    private static string LearnedKind(LearnedField? learned) =>
        learned is null ? "text"
        : learned.Kinds.Contains("multiline") ? "multiline"
        : learned.Kinds.FirstOrDefault(k => k != "null") ?? "null";

    /// <summary>
    /// A text editor big enough to work in: the label and its hint above, then a box the column's full width, in a fixed
    /// font, without wrapping, taller with Fill screen.
    /// </summary>
    private FrameworkElement TextEditor(string label, JsonNode? value, bool present, List<object> path, int depth)
    {
        string tag = FieldEdits.Text(path);
        var learned = _fieldsLearned.GetValueOrDefault(tag);
        var panel = new DockPanel { Margin = new Thickness(depth * FieldIndent + 14, 6, 0, 0), ToolTip = LearnedTip(tag, learned) };
        var head = new DockPanel();
        head.Children.Add(Hint(learned, present));
        head.Children.Add(new TextBlock { Text = label, Foreground = (Brush)FindResource("MutedForegroundBrush") });
        DockPanel.SetDock(head, Dock.Top);
        panel.Children.Add(head);
        string text = present && value?.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : "";
        var box = EditBox(text, multiline: true, tag, t => CommitField(path, JsonValue.Create(FieldEdits.Lf(t)), keep: present));
        box.MaxLines = int.MaxValue;
        box.Height = _fieldsTextHeight;
        box.VerticalContentAlignment = VerticalAlignment.Top;
        box.Margin = new Thickness(0, 3, 0, 0);
        panel.Children.Add(box);
        return panel;
    }

    /// <summary>"seen in N of M" (and "not set" for a field this building lacks), muted, at the end of a row.</summary>
    private TextBlock Hint(LearnedField? learned, bool present)
    {
        string text = (present ? "" : "not set") + (learned is null ? "" : $"{(present ? "" : "  ·  ")}seen in {learned.Seen} of {learned.Of}");
        var hint = new TextBlock
        {
            Text = text, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)FindResource("MutedForegroundBrush"), FontSize = 11,
        };
        DockPanel.SetDock(hint, Dock.Right);
        return hint;
    }

    /// <summary>A section or branch that opens and closes; its children go in the panel returned.</summary>
    private StackPanel Collapsible(Panel parent, string label, string? note, string key, bool defaultOpen, int depth)
    {
        bool open = defaultOpen ? !_fieldsClosed.Contains(key) : _fieldsOpened.Contains(key);
        var children = new StackPanel { Visibility = open ? Visibility.Visible : Visibility.Collapsed };
        var chevron = new TextBlock
        {
            Text = open ? "\uE70D" : "\uE76C", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 9,
            Width = 14, VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("MutedForegroundBrush"),
        };
        var header = new DockPanel { Margin = new Thickness(depth * FieldIndent, 4, 0, 0), Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = key.StartsWith('<') ? null : key };
        DockPanel.SetDock(chevron, Dock.Left);
        header.Children.Add(chevron);
        if (note is not null)
        {
            var noteBlock = new TextBlock { Text = note, Margin = new Thickness(8, 0, 0, 0), FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("MutedForegroundBrush") };
            DockPanel.SetDock(noteBlock, Dock.Right);
            header.Children.Add(noteBlock);
        }
        header.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("TextBrush") });
        header.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            bool nowOpen = children.Visibility != Visibility.Visible;
            children.Visibility = nowOpen ? Visibility.Visible : Visibility.Collapsed;
            chevron.Text = nowOpen ? "\uE70D" : "\uE76C";
            var set = defaultOpen ? _fieldsClosed : _fieldsOpened;
            if (nowOpen == defaultOpen) set.Remove(key); else set.Add(key);
        };
        parent.Children.Add(header);
        parent.Children.Add(children);
        return children;
    }

    private bool IsInFields(DependencyObject d)
    {
        for (var at = d; at is not null; at = VisualTreeHelper.GetParent(at))
            if (at == BuildingColumns) return true;
        return false;
    }

    private static FrameworkElement? FindTagged(DependencyObject root, string tag)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is FrameworkElement { Tag: string t } f && t == tag && f.Focusable) return f;
            if (FindTagged(child, tag) is { } found) return found;
        }
        return null;
    }

    /// <summary>The owning mod's labels for fields (§6.4), read once a mod; empty for the game's buildings.</summary>
    private IReadOnlyDictionary<string, string> LabelsFor(string building)
    {
        if (_modCatalog?.OwnerOf(building) is not { } name || _modCatalog.Find(name) is not { } mod) return new Dictionary<string, string>();
        if (!_fieldLabels.TryGetValue(name, out var labels))
            _fieldLabels[name] = labels = ModCatalog.FieldLabels(mod);
        return labels;
    }

    // ---- The tree ----

    /// <summary>One field: a branch for an object or a list (unless it has a form of its own), otherwise a row.</summary>
    private void AddField(Panel parent, string key, JsonNode? value, List<object> path, int depth, IReadOnlyDictionary<string, string> labels)
    {
        bool editable = FieldEdits.Editable(path);
        string label = Label(key, path, labels);
        if (!editable && path[0] is not "tags" && FieldForm(key, value) is { } form)
        {
            parent.Children.Add(FieldRow(label, form, path, depth, editable));
            return;
        }
        if (value is JsonObject or JsonArray)
        {
            AddBranch(parent, label, value, path, depth, labels);
            return;
        }
        parent.Children.Add(FieldRow(label, editable ? EditControl(value, path) : ScalarText(value), path, depth, editable));
    }

    private void AddBranch(Panel parent, string label, JsonNode value, List<object> path, int depth, IReadOnlyDictionary<string, string> labels)
    {
        int count = value is JsonArray a ? a.Count : ((JsonObject)value).Count;
        string countText = value is JsonArray ? $"{count} {(count == 1 ? "item" : "items")}" : $"{count} {(count == 1 ? "field" : "fields")}";
        var children = Collapsible(parent, label, countText, FieldEdits.Text(path), defaultOpen: true, depth);
        if (value is JsonObject o)
            foreach (var (key, child) in o) AddField(children, key, child, [.. path, key], depth + 1, labels);
        else if (value is JsonArray list)
            for (int i = 0; i < list.Count; i++) AddField(children, (i + 1).ToString(), list[i], [.. path, i], depth + 1, labels);
    }

    /// <summary>A row: the label in a column of its own, the value after it, a × for an editable field; the path in the tooltip.</summary>
    private FrameworkElement FieldRow(string label, UIElement value, List<object> path, int depth, bool editable, bool present = true)
    {
        string pathText = FieldEdits.Text(path);
        var learned = _fieldsLearned.GetValueOrDefault(pathText);
        var row = new DockPanel { Margin = new Thickness(depth * FieldIndent + 14, 3, 0, 0), ToolTip = LearnedTip(pathText, learned) };
        var name = new TextBlock
        {
            Text = label, Width = Math.Max(60, FieldLabelWidth - depth * FieldIndent), VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis, Foreground = (Brush)FindResource("MutedForegroundBrush"),
        };
        DockPanel.SetDock(name, Dock.Left);
        row.Children.Add(name);
        // A muted "seen in N of M": in how many of the library's buildings of this name the field appears (§6.3).
        if (editable && (learned is not null || !present)) row.Children.Add(Hint(learned, present));
        if (value is FrameworkElement f) f.HorizontalAlignment = value is TextBox ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
        row.Children.Add(value);
        return row;
    }

    /// <summary>
    /// A field's label: the mod's own text on an exact match (§6.4); otherwise its key as words
    /// (<c>control_behavior</c> reads "Control behavior"); a list's numbers as they are.
    /// </summary>
    private static string Label(string key, List<object> path, IReadOnlyDictionary<string, string> labels)
    {
        if (path.Count >= 2 && path[0] is "tags" && path[^1] is string && ModCatalog.LabelFor(labels, key) is { } text) return text;
        string words = key.Replace('_', ' ');
        return words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];
    }

    /// <summary>A scalar as its JSON value on one line, cut with "…"; text without its quotes; null as "empty".</summary>
    private TextBlock ScalarText(JsonNode? value)
    {
        string text;
        bool muted = false;
        if (value is null) { text = "empty"; muted = true; }
        else if (value.GetValueKind() == JsonValueKind.String)
        {
            string s = value.GetValue<string>();
            int line = s.IndexOfAny(['\r', '\n']);
            text = line < 0 ? s : s[..line] + " …";
            if (s.Length == 0) { text = "empty text"; muted = true; }
        }
        else text = value.ToJsonString();
        return new TextBlock
        {
            Text = text, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = (Brush)FindResource(muted ? "MutedForegroundBrush" : "TextBrush"),
        };
    }

    // ---- Editing tags (§6.3) ----

    /// <summary>The control for an editable value (a list's item), chosen by the value's own kind: an edit never changes it.</summary>
    private UIElement EditControl(JsonNode? value, List<object> path) => EditorFor(LibraryIndex.KindOf(value), value, present: true, path);

    /// <summary>
    /// The editor for a field of a kind (§6.3): a checkbox, a number box, a one-line box. A field not set yet starts
    /// unticked or empty, and its first commit sets it, rebuilding the view to show it set.
    /// </summary>
    private UIElement EditorFor(string kind, JsonNode? value, bool present, List<object> path)
    {
        string tag = FieldEdits.Text(path);
        switch (kind)
        {
            case "boolean":
            {
                var check = new CheckBox { IsChecked = present && value?.GetValueKind() == JsonValueKind.True, VerticalAlignment = VerticalAlignment.Center, Tag = tag };
                check.Click += (_, _) => CommitField(path, JsonValue.Create(check.IsChecked == true), keep: present);
                return check;
            }
            case "number":
            {
                bool whole = _fieldsLearned.GetValueOrDefault(tag)?.Whole == true; // learned as whole (§5.2): no decimals
                return EditBox(present ? value!.ToJsonString() : "", multiline: false, tag, text =>
                {
                    if (!FieldEdits.TryNumber(text, whole, out var number))
                    {
                        Message(whole && FieldEdits.TryNumber(text, false, out _)
                            ? $"{tag} takes whole numbers only (every value seen in the library is whole); it keeps its value."
                            : $"{tag}: \"{text}\" isn't a number; it keeps its value.");
                        return false;
                    }
                    return CommitField(path, number, keep: present);
                });
            }
            case "text" or "multiline":
            {
                string s = present && value?.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : "";
                return EditBox(s, multiline: kind == "multiline", tag,
                    text => CommitField(path, JsonValue.Create(FieldEdits.Lf(text)), keep: present));
            }
            default:
                return ScalarText(value); // null: "empty", unchanged
        }
    }

    /// <summary>The edit box with typing not yet committed: committed before the window closes (its close button takes no focus).</summary>
    private Action? _pendingField;

    /// <summary>Commits what is typed in an edit box and not yet committed (closing the window, say, leaves the focus where it is).</summary>
    private void CommitPendingField()
    {
        var commit = _pendingField;
        _pendingField = null;
        commit?.Invoke();
    }

    /// <summary>
    /// A box that commits when the focus leaves it, on Enter in a one-line box, or when the window closes; Esc puts back the value it had.
    /// <paramref name="commit"/> returns false to refuse the text, which puts the value back too.
    /// </summary>
    private TextBox EditBox(string text, bool multiline, string tag, Func<string, bool> commit)
    {
        int build = _fieldsBuild;
        string committed = text;
        var box = new TextBox
        {
            Text = text, Tag = tag, MinWidth = 120, VerticalAlignment = VerticalAlignment.Center,
            AcceptsReturn = multiline, TextWrapping = TextWrapping.NoWrap,
        };
        if (multiline)
        {
            box.MaxLines = 12;
            box.MinLines = 1;
            box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            box.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            box.FontFamily = new FontFamily("Cascadia Mono, Consolas");
        }
        void Commit()
        {
            if (_pendingField == Commit) _pendingField = null;
            // A box from a rebuild before this one (undo, redo) has lost its text: it commits nothing (§6.3).
            if (build != _fieldsBuild || FieldEdits.Lf(box.Text) == FieldEdits.Lf(committed)) return;
            if (commit(box.Text)) committed = box.Text;
            else box.Text = committed;
        }
        box.LostKeyboardFocus += (_, _) => Commit();
        box.TextChanged += (_, _) => { if (build == _fieldsBuild) _pendingField = Commit; };
        box.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                box.Text = committed;
                e.Handled = true;
                Keyboard.Focus(this);
            }
            else if (e.Key == Key.Enter && !multiline)
            {
                Commit();
                e.Handled = true;
            }
        };
        return box;
    }

    /// <summary>One commit, one step of undo. With <paramref name="keep"/>, the control already shows it: no rebuild.</summary>
    private bool CommitField(List<object> path, JsonNode? value, bool keep)
    {
        if (SettingsEntity is not { } entity) return false;
        _keepWindow = keep;
        try
        {
            Change(entity, $"Changed {FieldEdits.Text(path)} of {Pretty(entity.Name)}", e => FieldEdits.SetCreating(e.Json, path, value));
        }
        finally { _keepWindow = false; }
        return true;
    }

    /// <summary>A row's tooltip: its path, and what the library shows of it (§6.3, Hints).</summary>
    private static string LearnedTip(string path, LearnedField? learned)
    {
        if (learned is null) return path;
        var tip = new System.Text.StringBuilder(path);
        tip.Append($"\nSeen in {learned.Seen} of {learned.Of} in your library, as {string.Join(", ", learned.Kinds.Order())}");
        if (learned.Min is { } min && learned.Max is { } max) tip.Append(min == max ? $"; always {min}" : $"; from {min} to {max}");
        if (learned.Whole) tip.Append("; whole numbers only");
        foreach (var v in learned.Values) tip.Append("\n  ").Append(v.Replace("\r", "").Replace("\n", " ⏎ "));
        return tip.ToString();
    }

    // ---- Forms a person reads (§6.2) ----

    /// <summary>The field in the form a person reads, when it has one: position, direction, quality, recipe, a signal.</summary>
    private UIElement? FieldForm(string key, JsonNode? value)
    {
        switch (key)
        {
            case "position" when value is JsonObject p && Number(p["x"]) is { } x && Number(p["y"]) is { } y && p.Count == 2:
                return Plain($"X {x:0.###}, Y {y:0.###}");
            case "direction" when Number(value) is { } d && d == Math.Floor(d) && d is >= 0 and < 16:
                return Plain($"{Arrow((int)d)}  {(int)d}");
            case "quality" when TextOf(value) is { } q:
                return IconAndName(_prototypes?.QualityIcon(q), q);
            case "recipe" when TextOf(value) is { } r:
                return IconAndName(_prototypes?.SignalIcon("recipe", r), r);
        }
        // A signal or an item id: an object of a name and its type, quality and comparator only.
        if (value is JsonObject s && TextOf(s["name"]) is { } signal && s.All(f => f.Key is "name" or "type" or "quality" or "comparator"))
        {
            string type = TextOf(s["type"]) ?? "item";
            string? quality = TextOf(s["quality"]);
            var panel = new StackPanel { Orientation = Orientation.Horizontal };
            panel.Children.Add(QualityIcon(_prototypes?.SignalIcon(type, signal), quality, 20));
            panel.Children.Add(new TextBlock
            {
                Text = Pretty(signal) + (quality is null or "normal" ? "" : $" ({quality})") + (TextOf(s["comparator"]) is { } c ? $"  {c}" : ""),
                Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("TextBrush"),
            });
            return panel;
        }
        return null;
    }

    private UIElement IconAndName(IconLayer? icon, string name)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        if (icon is { } i) panel.Children.Add(LayerIcon(i, 20));
        panel.Children.Add(new TextBlock { Text = Pretty(name), Margin = new Thickness(icon is null ? 0 : 6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("TextBrush") });
        return panel;
    }

    private TextBlock Plain(string text) => new() { Text = text, VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)FindResource("TextBrush") };

    /// <summary>The game's 16 directions: an arrow for each of the eight main ones, a dot for the rest.</summary>
    private static string Arrow(int direction) => direction switch
    {
        0 => "↑", 2 => "↗", 4 => "→", 6 => "↘", 8 => "↓", 10 => "↙", 12 => "←", 14 => "↖", _ => "·",
    };

    private static double? Number(JsonNode? node) =>
        node is JsonValue v && v.GetValueKind() == JsonValueKind.Number ? v.GetValue<double>() : null;

    private static string? TextOf(JsonNode? node) =>
        node is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() : null;
}
