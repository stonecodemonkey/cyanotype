using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// Interrupts and train groups in the schedule editor (docs/m5-schedules.md §7, §8): Add interrupt, Edit interrupt (a
/// column beside the window, edited as a draft and written by Save interrupt as one step of undo, shared by name), and
/// Change train group (counts, joining a group's schedule, Control+Enter renaming the whole group).
/// </summary>
public partial class MainWindow
{
    /// <summary>An interrupt open in Edit interrupt: whose, the name it had, the draft and the JSON it started from.</summary>
    private sealed class InterruptEdit(ScheduleOwner owner, string oldName, JsonObject draft)
    {
        public ScheduleOwner Owner { get; } = owner;
        public string OldName { get; } = oldName;
        public JsonObject Draft { get; } = draft;
        public string Original { get; } = draft.ToJsonString();
        public bool Renaming { get; set; }
        public string? Message { get; set; }
        public bool Dirty => Draft.ToJsonString() != Original;
    }

    private InterruptEdit? _interruptEdit;

    // ---- Which interrupts and groups are known ----

    /// <summary>Whether an entry of <c>schedules</c> is a train's or a platform's, by its first number's building.</summary>
    private ScheduleKind KindOf(JsonObject entry)
    {
        if (_history is null || _prototypes is null) return ScheduleKind.Train;
        int first = Trains.Numbers(entry).FirstOrDefault();
        var e = _history.Blueprint.Entities.FirstOrDefault(x => x.EntityNumber == first);
        return e is not null && _prototypes.Find(e.Name)?.Type == "space-platform-hub" ? ScheduleKind.Platform : ScheduleKind.Train;
    }

    /// <summary>The interrupts in this blueprint's schedules of a kind, by name: the first found of each (§7.1).</summary>
    private List<(string Name, JsonObject Interrupt)> KnownInterrupts(ScheduleKind kind)
    {
        var known = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        if (_history?.Blueprint.Json["schedules"] is JsonArray all)
            foreach (var entry in all.OfType<JsonObject>())
                if (KindOf(entry) == kind && entry["schedule"] is JsonObject s)
                    foreach (var i in ScheduleEdits.List(s, ScheduleEdits.Interrupts))
                        if (ScheduleEdits.Name(i) is { } n) known.TryAdd(n, i);
        return known.OrderBy(p => p.Key, StringComparer.CurrentCultureIgnoreCase).Select(p => (p.Key, p.Value)).ToList();
    }

    /// <summary>The save's interrupts not in this blueprint (docs/world-export.md §2); the export holds only trains'.</summary>
    private List<(string Name, JsonObject Interrupt)> WorldInterrupts(ScheduleKind kind, WorldSave? world)
    {
        if (world is null || kind != ScheduleKind.Train) return [];
        var mine = KnownInterrupts(kind).Select(k => k.Name).ToHashSet(StringComparer.Ordinal);
        return world.Interrupts.Where(i => !mine.Contains(i.Key))
            .OrderBy(i => i.Key, StringComparer.CurrentCultureIgnoreCase).Select(i => (i.Key, i.Value)).ToList();
    }

    /// <summary>The rest of the library's interrupts of a kind, not in this blueprint, the first found of each name (§7.1).</summary>
    private List<(string Name, JsonObject Interrupt)> LibraryInterrupts(ScheduleKind kind)
    {
        var mine = KnownInterrupts(kind).Select(k => k.Name).ToHashSet(StringComparer.Ordinal);
        return Learned.Interrupts(kind == ScheduleKind.Platform).Where(i => !mine.Contains(i.Name))
            .OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).Select(i => (i.Name, i.Interrupt)).ToList();
    }

    /// <summary>Why a name can't be an interrupt's (§7.1), or null: empty, or another interrupt's of the same kind.</summary>
    private string? InterruptNameError(string name, ScheduleKind kind, string? except = null)
    {
        if (name.Length == 0) return Words("gui-interrupts", "name-cant-be-empty", "Interrupt name cannot be empty.");
        if (name != except && KnownInterrupts(kind).Any(k => k.Name == name)) return Words("gui-interrupts", "name-already-used", "Interrupt names must be unique.");
        return null;
    }

    // ---- Add interrupt (§7.1) ----

    /// <summary>
    /// Add interrupt: a name field with Enter, then the known interrupts by name; those already in this schedule last,
    /// greyed. A pick adds a copy; Enter with a new name adds an empty one and opens Edit interrupt on it.
    /// </summary>
    private void OpenAddInterrupt(FrameworkElement anchor, ScheduleOwner owner)
    {
        if (_history is null) return;
        var present = (new ScheduleDraft(_history.Blueprint.Json, owner.Numbers).Schedule is { } s ? ScheduleEdits.List(s, ScheduleEdits.Interrupts) : [])
            .Select(ScheduleEdits.Name).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var known = KnownInterrupts(owner.Kind);
        var world = CurrentWorld();
        var worlds = WorldInterrupts(owner.Kind, world);
        var library = LibraryInterrupts(owner.Kind).Where(l => !worlds.Any(w => w.Name == l.Name)).ToList();
        var popup = new Popup { PlacementTarget = anchor, Placement = PlacementMode.Right, StaysOpen = false, AllowsTransparency = true, HorizontalOffset = 8 };
        var box = new TextBox { Width = 240, VerticalContentAlignment = VerticalAlignment.Center };
        var enter = new Button { Style = (Style)FindResource("PaletteCheck"), Content = "\uE751", Margin = new Thickness(6, 0, 0, 0), ToolTip = "Add a new interrupt of this name" };
        var message = new TextBlock { Foreground = (Brush)FindResource("ErrorBrush"), Margin = new Thickness(8, 0, 8, 6), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
        void Say(string text)
        {
            message.Text = text;
            message.Visibility = Visibility.Visible;
        }
        void Pick(string name, JsonObject interrupt)
        {
            popup.IsOpen = false;
            EditSchedule(owner, $"Added the interrupt {name}", s => ScheduleEdits.AddInterrupt(s, interrupt));
        }
        void New()
        {
            string name = box.Text.Trim();
            // A name only the save or the library knows is a pick of its copy, the save's first (§7.1, world-export §2).
            if (worlds.Concat(library).FirstOrDefault(l => l.Name == name) is { Interrupt: { } copy } && !present.Contains(name))
            {
                Pick(name, copy);
                return;
            }
            if (InterruptNameError(name, owner.Kind) is { } error)
            {
                Say(error);
                return;
            }
            popup.IsOpen = false;
            EditSchedule(owner, $"Added the interrupt {name}", s => ScheduleEdits.AddInterrupt(s, ScheduleEdits.NewInterrupt(name)));
            if (_history is not null && new ScheduleDraft(_history.Blueprint.Json, owner.Numbers).Schedule is { } after)
                OpenInterruptEditor(owner, ScheduleEdits.List(after, ScheduleEdits.Interrupts).Count - 1);
        }
        enter.Click += (_, _) => New();
        var list = new StackPanel();
        void Fill()
        {
            list.Children.Clear();
            string filter = box.Text.Trim();
            var shown = known.Where(k => filter.Length == 0 || k.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase)).ToList();
            foreach (var (name, interrupt) in shown.Where(k => !present.Contains(k.Name)))
                list.Children.Add(ListRow(name, null, false, () => Pick(name, interrupt)));
            foreach (var (name, _) in shown.Where(k => present.Contains(k.Name)))
                list.Children.Add(ListRow(name, null, true, () => Say(Words("gui-interrupts", "already-used", "This interrupt is already present in the schedule."))));
            var theirs = worlds.Where(k => filter.Length == 0 || k.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase)).ToList();
            if (theirs.Count > 0) list.Children.Add(WorldLine(world!));
            foreach (var (name, interrupt) in theirs) list.Children.Add(ListRow(name, null, false, () => Pick(name, interrupt)));
            var others = library.Where(k => filter.Length == 0 || k.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase)).ToList();
            if (others.Count > 0 && list.Children.Count > 0) list.Children.Add(LibraryRule());
            foreach (var (name, interrupt) in others) list.Children.Add(ListRow(name, null, false, () => Pick(name, interrupt)));
            if (list.Children.Count == 0)
                list.Children.Add(new TextBlock { Text = Words("gui-interrupts", "no-interrupts", "No interrupts found."), Margin = new Thickness(8, 6, 8, 6), Foreground = (Brush)FindResource("MutedForegroundBrush") });
        }
        box.TextChanged += (_, _) =>
        {
            message.Visibility = Visibility.Collapsed;
            Fill();
        };
        Fill();
        var top = new DockPanel { Margin = new Thickness(8, 8, 8, 6) };
        top.Children.Add(Docked(enter, Dock.Right));
        top.Children.Add(box);
        var body = FloatingBody(Words("gui-interrupts", "title", "Add interrupt"), () => popup.IsOpen = false);
        body.Children.Add(top);
        body.Children.Add(message);
        body.Children.Add(ListFrame(list));
        var frame = PopupFrame(body);
        frame.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { popup.IsOpen = false; e.Handled = true; }
            else if (e.Key == Key.Enter) { New(); e.Handled = true; }
        };
        popup.Child = frame;
        popup.IsOpen = true;
        box.Focus();
    }

    // ---- Edit interrupt (§7.2) ----

    /// <summary>Opens Edit interrupt on the owner's interrupt at <paramref name="index"/>, as a draft.</summary>
    private void OpenInterruptEditor(ScheduleOwner owner, int index)
    {
        if (_history is null || new ScheduleDraft(_history.Blueprint.Json, owner.Numbers).Schedule is not { } s) return;
        var list = ScheduleEdits.List(s, ScheduleEdits.Interrupts);
        if (index < 0 || index >= list.Count) return;
        _interruptEdit = new InterruptEdit(owner with { Draft = null }, ScheduleEdits.Name(list[index]) ?? "", (JsonObject)list[index].DeepClone());
        ShowSettings();
    }

    /// <summary>The Edit interrupt column for the open window, or null when none is open for this building.</summary>
    private FrameworkElement? InterruptColumnFor(BlueprintEntity entity)
    {
        if (_interruptEdit is not { } edit) return null;
        if (edit.Owner.Entity.EntityNumber != entity.EntityNumber)
        {
            _interruptEdit = null;
            return null;
        }
        return TallBorder(Scrolling(InterruptColumn(edit)));
    }

    /// <summary>
    /// Edit interrupt: its name with the pencil, Allow interrupting other interrupts, Conditions with + Add interrupt
    /// condition, Targets (headers without ▶ or pencil) with + Add interrupt station, and Save interrupt.
    /// </summary>
    private FrameworkElement InterruptColumn(InterruptEdit edit)
    {
        var owner = edit.Owner with { Draft = edit.Draft };
        var panel = new StackPanel();
        string I(string key, string fallback) => Words("gui-interrupts", key, fallback);

        var title = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var close = new Button { Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE711", ToolTip = "Close" };
        close.Click += (_, _) => CloseInterruptEditor(close);
        title.Children.Add(Docked(close, Dock.Right));
        title.Children.Add(new TextBlock { Text = I("edit-interrupt", "Edit interrupt"), FontWeight = FontWeights.SemiBold, FontSize = 15, VerticalAlignment = VerticalAlignment.Center });
        panel.Children.Add(title);

        // The name, with its pencil: a box and the check while renaming.
        var nameBar = new DockPanel();
        string name = ScheduleEdits.Name(edit.Draft) ?? "";
        if (edit.Renaming)
        {
            var box = new TextBox { Text = name, VerticalContentAlignment = VerticalAlignment.Center };
            var check = new Button { Style = (Style)FindResource("PaletteCheck"), Content = "\uE73E", Margin = new Thickness(6, 0, 0, 0), ToolTip = I("save-interrupt-name", "Save new interrupt name") };
            void Commit()
            {
                string typed = box.Text.Trim();
                if (InterruptNameError(typed, owner.Kind, edit.OldName) is { } error)
                {
                    edit.Message = error;
                    ShowSettings();
                    return;
                }
                ScheduleEdits.Rename(edit.Draft, typed);
                edit.Renaming = false;
                edit.Message = null;
                ShowSettings();
            }
            check.Click += (_, _) => Commit();
            box.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter) { Commit(); e.Handled = true; }
                else if (e.Key == Key.Escape) { edit.Renaming = false; edit.Message = null; ShowSettings(); e.Handled = true; }
            };
            box.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
            nameBar.Children.Add(Docked(check, Dock.Right));
            nameBar.Children.Add(box);
        }
        else
        {
            var text = RichName(name);
            text.FontWeight = FontWeights.SemiBold;
            var pencil = new Button { Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE70F", Width = 22, Height = 22, Margin = new Thickness(6, 0, 0, 0), ToolTip = I("edit-interrupt-name", "Edit interrupt name") };
            pencil.Click += (_, _) => { edit.Renaming = true; ShowSettings(); };
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            line.Children.Add(text);
            line.Children.Add(pencil);
            nameBar.Children.Add(line);
        }
        panel.Children.Add(new Border { Style = (Style)FindResource("SectionHeader"), Child = nameBar });
        if (edit.Message is { } said)
            panel.Children.Add(new TextBlock { Text = said, Foreground = (Brush)FindResource("ErrorBrush"), Margin = new Thickness(4, 4, 0, 0), TextWrapping = TextWrapping.Wrap });

        bool inside = edit.Draft["inside_interrupt"] is JsonValue v && v.TryGetValue(out bool b) && b;
        var insideBox = new CheckBox
        {
            Content = I("inside-interrupt", "Allow interrupting other interrupts") + " \u24D8", IsChecked = inside, Margin = new Thickness(4, 8, 0, 8),
            ToolTip = I("inside-interrupt-tooltip", "By default, an interrupt cannot trigger while another interrupt is being executed."),
        };
        insideBox.Click += (_, _) => EditSchedule(owner, "", d => ScheduleEdits.SetInsideInterrupt(d, insideBox.IsChecked == true));
        panel.Children.Add(insideBox);

        // Conditions.
        panel.Children.Add(new TextBlock { Text = I("conditions", "Conditions") + " \u24D8", FontWeight = FontWeights.SemiBold, ToolTip = I("conditions-tooltip", "When the conditions are met, the interrupt will activate and append all the targets to the schedule as temporary stops.") });
        var conditionsPlace = new ListPlace(d => d, ScheduleEdits.Conditions, "interrupt/conditions");
        var conditions = new StackPanel();
        conditions.Children.Add(ConditionRows(owner, conditionsPlace, ScheduleEdits.List(edit.Draft, ScheduleEdits.Conditions)));
        var addCondition = PlanButton(Words("gui-train", "add-interrupt-condition", "+ Add interrupt condition"));
        addCondition.Margin = new Thickness(ConditionIndent, 2, 0, 0);
        addCondition.Click += (_, _) => OpenConditionList(addCondition, TypesFor(owner.Kind, interrupt: true), type =>
            EditSchedule(owner, "", d => ScheduleEdits.AddCondition(d, ScheduleEdits.Conditions, type)));
        conditions.Children.Add(addCondition);
        panel.Children.Add(new Border { Style = (Style)FindResource("SectionsFrame"), Child = conditions, Margin = new Thickness(0, 4, 0, 8) });

        // Targets.
        panel.Children.Add(new TextBlock { Text = I("targets", "Targets") + " \u24D8", FontWeight = FontWeights.SemiBold, ToolTip = I("targets-tooltip", "The target stops of this interrupt.") });
        var targetsPlace = new ListPlace(d => d, ScheduleEdits.Targets, "interrupt/targets");
        var targets = new StackPanel();
        var targetList = ScheduleEdits.List(edit.Draft, ScheduleEdits.Targets);
        for (int i = 0; i < targetList.Count; i++) targets.Children.Add(RecordBlock(owner, targetsPlace, i, targetList[i], target: true));
        var addTarget = PlanButton(Words("gui-train", "add-interrupt-station", "+ Add interrupt station"));
        addTarget.Click += (_, _) => OpenStationPicker(addTarget, owner, Words("gui-train", "add-station-title", "Add station"), station =>
            EditSchedule(owner, "", d => ScheduleEdits.AddRecord(d, ScheduleEdits.Targets, station)));
        targets.Children.Add(addTarget);
        panel.Children.Add(new Border { Style = (Style)FindResource("SectionsFrame"), Child = targets, Margin = new Thickness(0, 4, 0, 8) });

        var save = new Button { Content = I("save-changes", "Save interrupt"), Style = (Style)FindResource("ConfirmButton"), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 4, 0, 0) };
        save.Click += (_, _) => SaveInterrupt();
        panel.Children.Add(save);
        return panel;
    }

    /// <summary>
    /// Save interrupt (§7.2): the draft written over every interrupt of its old name in this blueprint's schedules of
    /// the same kind, as one step of undo.
    /// </summary>
    private void SaveInterrupt()
    {
        if (_interruptEdit is not { } edit) return;
        if (edit.Renaming)
        {
            edit.Message = "Save the new name first (the check by the name).";
            ShowSettings();
            return;
        }
        _interruptEdit = null;
        var saved = edit.Draft;
        string name = ScheduleEdits.Name(saved) ?? "";
        EditSchedules(edit.Owner, $"Saved the interrupt {name}", (draft, _) =>
        {
            var schedules = draft.All.OfType<JsonObject>().Where(e => KindOf(e) == edit.Owner.Kind).Select(e => e["schedule"]).OfType<JsonObject>();
            ScheduleEdits.SaveInterrupt(schedules, edit.OldName, saved);
        });
        ShowSettings();
    }

    /// <summary>Close on Edit interrupt: at once with no edits; with edits, the game's Confirmation first (Back, Discard changes).</summary>
    private void CloseInterruptEditor(FrameworkElement anchor)
    {
        if (_interruptEdit is not { Dirty: true })
        {
            _interruptEdit = null;
            ShowSettings();
            return;
        }
        var popup = new Popup { PlacementTarget = anchor, Placement = PlacementMode.Left, StaysOpen = false, AllowsTransparency = true, HorizontalOffset = -8 };
        var body = new StackPanel { Width = 300, Margin = new Thickness(10) };
        body.Children.Add(new TextBlock { Text = "Confirmation", FontWeight = FontWeights.SemiBold, FontSize = 15, Margin = new Thickness(0, 0, 0, 8) });
        body.Children.Add(new TextBlock { Text = "There are unconfirmed changes.", Margin = new Thickness(0, 0, 0, 10) });
        var buttons = new DockPanel();
        var back = new Button { Content = "Back", Padding = new Thickness(16, 4, 16, 4) };
        back.Click += (_, _) => popup.IsOpen = false;
        var discard = new Button { Content = "Discard changes", Padding = new Thickness(16, 4, 16, 4), Background = (Brush)FindResource("ErrorBrush"), Foreground = Brushes.White };
        discard.Click += (_, _) =>
        {
            popup.IsOpen = false;
            _interruptEdit = null;
            ShowSettings();
        };
        buttons.Children.Add(Docked(discard, Dock.Right));
        buttons.Children.Add(back);
        body.Children.Add(buttons);
        var frame = PopupFrame(body);
        frame.KeyDown += (_, e) => { if (e.Key == Key.Escape) { popup.IsOpen = false; e.Handled = true; } };
        popup.Child = frame;
        popup.IsOpen = true;
    }

    // ---- Train groups (§8) ----

    /// <summary>
    /// The blueprint's trains by group (§8): each train counted once, in the group of the schedule it shows; the key
    /// "" counts the trains with none.
    /// </summary>
    private Dictionary<string, int> TrainGroups()
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        if (_history is null || _prototypes is null) return counts;
        var seen = new HashSet<int>();
        foreach (var e in _history.Blueprint.Entities)
        {
            if (seen.Contains(e.EntityNumber) || _prototypes.Find(e.Name) is not { Type: "locomotive", Train: { } train }) continue;
            var owner = TrainOwner(e, train);
            seen.UnionWith(owner.Numbers);
            string group = new ScheduleDraft(_history.Blueprint.Json, owner.Numbers).Schedule is { } s ? ScheduleEdits.Group(s) ?? "" : "";
            counts[group] = counts.GetValueOrDefault(group) + 1;
        }
        return counts;
    }

    /// <summary>The header's group: "[No group assigned]" or the name and its train count, and the pencil opening Change train group.</summary>
    private FrameworkElement GroupHeader(ScheduleOwner owner, string? group)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var text = RichName(group ?? Words("gui-train", "empty-train-group", "[No group assigned]"));
        text.FontWeight = FontWeights.Bold;
        line.Children.Add(text);
        if (group is not null)
            line.Children.Add(new TextBlock
            {
                Text = $" [{TrainGroups().GetValueOrDefault(group)}]", FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("AccentBrush"),
                VerticalAlignment = VerticalAlignment.Center, ToolTip = Words("gui-train", "trains-in-this-group", "Number of trains in this train group."),
            });
        var pencil = new Button { Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE70F", Width = 22, Height = 22, Margin = new Thickness(6, 0, 0, 0), ToolTip = "Change train group" };
        pencil.Click += (_, _) => OpenGroupPicker(pencil, owner, group);
        line.Children.Add(pencil);
        return line;
    }

    /// <summary>
    /// Change train group (§8): a name field with Enter (Control+Enter renames the whole group), "[No group assigned]"
    /// and the blueprint's groups, each with its count of trains; then the save's (docs/world-export.md §2) and the rest
    /// of the library's. Typing filters the list.
    /// </summary>
    private void OpenGroupPicker(FrameworkElement anchor, ScheduleOwner owner, string? current)
    {
        var groups = TrainGroups();
        var popup = new Popup { PlacementTarget = anchor, Placement = PlacementMode.Right, StaysOpen = false, AllowsTransparency = true, HorizontalOffset = 8 };
        var box = new TextBox { Text = current ?? "", Width = 240, VerticalContentAlignment = VerticalAlignment.Center };
        var enter = new Button
        {
            Style = (Style)FindResource("PaletteCheck"), Content = "\uE751", Margin = new Thickness(6, 0, 0, 0),
            ToolTip = "Apply change\nHold Control while submitting to rename the entire group.",
        };
        void Submit()
        {
            string name = box.Text.Trim();
            popup.IsOpen = false;
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && current is not null && name.Length > 0 && name != current)
                RenameGroup(owner, current, name);
            else SetTrainGroup(owner, name.Length == 0 ? null : name);
        }
        enter.Click += (_, _) => Submit();
        // The save's groups bring their schedule; the rest of the library's only their name, there is no schedule here to take (§8).
        var world = CurrentWorld();
        var worlds = (world?.TrainGroups ?? []).Where(g => !groups.ContainsKey(g)).Order(StringComparer.Ordinal).ToList();
        var library = Learned.GroupNames().Where(g => !groups.ContainsKey(g) && !worlds.Contains(g)).Order(StringComparer.Ordinal).ToList();
        var list = new StackPanel();
        void Fill(string filter)
        {
            list.Children.Clear();
            bool Shown(string name) => filter.Length == 0 || name.Contains(filter, StringComparison.CurrentCultureIgnoreCase);
            void Add(string label, int? count, string? group) => list.Children.Add(ListRow(label, count, false, () =>
            {
                popup.IsOpen = false;
                SetTrainGroup(owner, group);
            }));
            Add(Words("gui-train", "empty-train-group", "[No group assigned]"), groups.GetValueOrDefault(""), null);
            foreach (var (group, count) in groups.Where(g => g.Key.Length > 0 && Shown(g.Key)).OrderBy(g => g.Key, StringComparer.Ordinal)) Add(group, count, group);
            var theirs = worlds.Where(Shown).ToList();
            if (theirs.Count > 0) list.Children.Add(WorldLine(world!));
            foreach (var group in theirs) Add(group, null, group);
            var others = library.Where(Shown).ToList();
            if (others.Count > 0) list.Children.Add(LibraryRule());
            foreach (var group in others) Add(group, null, group);
        }
        Fill(""); // the box starts with the group's own name, so only typing filters
        box.TextChanged += (_, _) => Fill(box.Text.Trim());
        var top = new DockPanel { Margin = new Thickness(8, 8, 8, 6) };
        top.Children.Add(Docked(enter, Dock.Right));
        top.Children.Add(box);
        var body = FloatingBody(Words("gui-rename", "rename-train", "Change train group"), () => popup.IsOpen = false);
        body.Children.Add(top);
        body.Children.Add(ListFrame(list));
        var frame = PopupFrame(body);
        frame.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { popup.IsOpen = false; e.Handled = true; }
            else if (e.Key == Key.Enter) { Submit(); e.Handled = true; }
        };
        popup.Child = frame;
        popup.IsOpen = true;
        box.Focus();
        box.SelectAll();
    }

    /// <summary>
    /// Puts the train in a group (§8): it takes the schedule of the first other train in that group, else the group's in
    /// the save (its interrupts this blueprint's own where it has the name), keeping its own temporary records; null
    /// takes it out, keeping its records.
    /// </summary>
    private void SetTrainGroup(ScheduleOwner owner, string? group) =>
        EditSchedules(owner, group is null ? "Took the train out of its group" : $"Put the train in the group {group}", (draft, mine) =>
        {
            var known = KnownInterrupts(ScheduleKind.Train);
            var outside = group is null ? null : CurrentWorld()?.Schedule(group, name => known.FirstOrDefault(k => k.Name == name).Interrupt);
            ScheduleEdits.JoinGroup(draft.All.OfType<JsonObject>().Select(e => e["schedule"]).OfType<JsonObject>(), mine, group, outside);
        });

    /// <summary>Control+Enter (§8): the group renamed in every schedule of this blueprint that has it.</summary>
    private void RenameGroup(ScheduleOwner owner, string from, string to) =>
        EditSchedules(owner, $"Renamed the group {from} to {to}", (draft, _) =>
        {
            foreach (var s in draft.All.OfType<JsonObject>().Select(e => e["schedule"]).OfType<JsonObject>())
                if (ScheduleEdits.Group(s) == from) ScheduleEdits.SetGroup(s, to);
        });
}
