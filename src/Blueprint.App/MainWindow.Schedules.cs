using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Library;
using Condition = Blueprint.Format.Condition;

namespace Blueprint.App;

/// <summary>
/// The schedule editor (docs/m5-schedules.md): one control for a locomotive's Schedule tab and, from step 4, a hub's
/// route plan. Records with their wait conditions, the and/or column, the time editor, Add station, dragging; every
/// change one step of undo through <see cref="ScheduleDraft"/> and <see cref="SetSchedules"/>.
/// </summary>
public partial class MainWindow
{
    private enum ScheduleKind { Train, Platform }

    /// <summary>Whose schedule: a train (its locomotives) or a hub, and the entity whose window shows it.</summary>
    /// <remarks>With a <c>Draft</c>, edits go to that JSON (an interrupt being edited, §7.2), not to the blueprint.</remarks>
    private sealed record ScheduleOwner(ScheduleKind Kind, BlueprintEntity Entity, IReadOnlyList<int> Numbers, RollingStockArt? Train, JsonObject? Draft = null);

    /// <summary>Where a list lives in a schedule: the object holding it, found afresh in each draft, and its key.</summary>
    private sealed record ListPlace(Func<JsonObject, JsonObject?> Owner, string Key, string Id);

    private double _scheduleScroll;

    // ---- The condition types (§6.1) ----

    private static readonly string[] TrainStationTypes =
    [
        "circuit", "empty", "fluid_count", "fuel_item_count_all", "fuel_item_count_any", "full", "fuel_full", "not_empty", "inactivity",
        "item_count", "passenger_not_present", "passenger_present", "specific_destination_full", "specific_destination_not_full", "time",
    ];
    private static readonly string[] TrainInterruptTypes =
    [
        "at_station", "circuit", "destination_full_or_no_path", "empty", "fluid_count", "fuel_item_count_all", "fuel_item_count_any", "full",
        "fuel_full", "not_empty", "item_count", "not_at_station", "passenger_not_present", "passenger_present", "specific_destination_full",
        "specific_destination_not_full",
    ];
    private static readonly string[] PlatformStationTypes =
    [
        "all_requests_satisfied", "any_request_not_satisfied", "any_request_zero", "circuit", "damage_taken", "inactivity", "item_count",
        "passenger_not_present", "passenger_present", "request_not_satisfied", "request_satisfied", "time",
    ];
    private static readonly string[] PlatformInterruptTypes =
    [
        "all_requests_satisfied", "any_planet_import_zero", "any_request_not_satisfied", "any_request_zero", "circuit", "damage_taken",
        "item_count", "passenger_not_present", "passenger_present", "request_not_satisfied", "request_satisfied",
    ];

    private static readonly Dictionary<string, string> ConditionLabels = new()
    {
        ["time"] = "Time passed", ["full"] = "Full cargo", ["empty"] = "Empty cargo", ["not_empty"] = "Has cargo", ["robots_inactive"] = "Robots inactive",
        ["item_count"] = "Item count", ["fuel_item_count_all"] = "Fuel (all locomotives)", ["fuel_item_count_any"] = "Fuel (any locomotive)",
        ["fuel_full"] = "Full fuel", ["circuit"] = "Circuit condition", ["inactivity"] = "Inactivity", ["fluid_count"] = "Fluid count",
        ["destination_full_or_no_path"] = "Destination full or no path", ["request_satisfied"] = "Request satisfied",
        ["request_not_satisfied"] = "Request not satisfied", ["all_requests_satisfied"] = "All requests satisfied",
        ["any_request_not_satisfied"] = "Any request not satisfied", ["any_request_zero"] = "Any request zero",
        ["any_planet_import_zero"] = "Any planet import zero", ["specific_destination_full"] = "Station is full",
        ["specific_destination_not_full"] = "Station is not full", ["at_station"] = "At specified station",
        ["not_at_station"] = "Not at specified station", ["damage_taken"] = "Damage taken",
        ["passenger_present"] = "Passenger present", ["passenger_not_present"] = "Passenger not present",
    };

    /// <summary>The game's words for a key, from its locale (§1), or the English fallback.</summary>
    private string Words(string section, string key, string fallback)
    {
        if (_locale is null && _install is not null) _locale = GameLocale.Load(_install);
        return _locale?.Get(section, key) ?? fallback;
    }

    /// <summary>A condition type's label in the lists (<c>[gui-train] add-TYPE-condition</c>).</summary>
    private string ConditionLabel(string type) =>
        Words("gui-train", "add-" + type.Replace('_', '-') + "-condition", ConditionLabels.GetValueOrDefault(type) ?? Pretty(type.Replace('_', '-')));

    private static string[] TypesFor(ScheduleKind kind, bool interrupt) => (kind, interrupt) switch
    {
        (ScheduleKind.Train, false) => TrainStationTypes,
        (ScheduleKind.Train, true) => TrainInterruptTypes,
        (ScheduleKind.Platform, false) => PlatformStationTypes,
        _ => PlatformInterruptTypes,
    };

    // ---- Owner and edits ----

    /// <summary>The train holding this locomotive, as the schedule's owner: every locomotive of it by number (§3.1).</summary>
    private ScheduleOwner TrainOwner(BlueprintEntity locomotive, RollingStockArt train) =>
        new(ScheduleKind.Train, locomotive, TrainNumbers(locomotive), train);

    /// <summary>A schedule's owner numbers for a locomotive (its train's locomotives) or a hub (itself); null for anything else.</summary>
    private (ScheduleKind Kind, List<int> Numbers)? ScheduleNumbers(BlueprintEntity entity) => _prototypes?.Find(entity.Name)?.Type switch
    {
        "locomotive" => (ScheduleKind.Train, TrainNumbers(entity)),
        "space-platform-hub" => (ScheduleKind.Platform, [entity.EntityNumber]),
        _ => null,
    };

    private List<int> TrainNumbers(BlueprintEntity locomotive)
    {
        var numbers = new List<int> { locomotive.EntityNumber };
        if (_history is { } h && _prototypes is { } p)
        {
            var byNumber = h.Blueprint.Entities.GroupBy(e => e.EntityNumber).ToDictionary(g => g.Key, g => g.First());
            numbers = Trains.TrainOf(Trains.Links(h.Blueprint.Json), locomotive.EntityNumber)
                .Where(n => byNumber.TryGetValue(n, out var e) && p.Find(e.Name)?.Type == "locomotive").Order().ToList();
            if (numbers.Count == 0) numbers.Add(locomotive.EntityNumber);
        }
        return numbers;
    }

    /// <summary>One change to the owner's schedule, as one step of undo; nothing when it changes nothing.</summary>
    private void EditSchedule(ScheduleOwner owner, string description, Action<JsonObject> change)
    {
        if (owner.Draft is { } interrupt)
        {
            change(interrupt);
            ShowSettings();
            return;
        }
        EditSchedules(owner, description, (_, s) => change(s));
    }

    /// <summary>Like <see cref="EditSchedule"/>, with the whole draft at hand (groups and shared interrupts reach other entries).</summary>
    private void EditSchedules(ScheduleOwner owner, string description, Action<ScheduleDraft, JsonObject> change)
    {
        if (_history is null) return;
        var draft = new ScheduleDraft(_history.Blueprint.Json, owner.Numbers);
        change(draft, draft.Edit());
        var result = draft.Finish();
        if ((result?.ToJsonString() ?? "") == (_history.Blueprint.Json["schedules"]?.ToJsonString() ?? "")) return;
        _history.Apply(new SetSchedules(description, result));
    }

    /// <summary>Edits the list at <paramref name="place"/> in the owner's schedule.</summary>
    private void EditList(ScheduleOwner owner, ListPlace place, string description, Action<JsonObject> change) =>
        EditSchedule(owner, description, s =>
        {
            if (place.Owner(s) is { } holder) change(holder);
        });

    private static ListPlace RecordsPlace => new(s => s, ScheduleEdits.Records, "records");

    private static ListPlace ConditionsPlace(ListPlace records, int record) =>
        new(s => records.Owner(s) is { } o && ScheduleEdits.List(o, records.Key) is var l && record < l.Count ? l[record] : null,
            ScheduleEdits.WaitConditions, $"{records.Id}/{record}/conditions");

    // ---- The editor ----

    /// <summary>The schedule (§4): its records, + Add station, Interrupts, + Add interrupt; scrolled in place across rebuilds.</summary>
    private FrameworkElement ScheduleEditor(ScheduleOwner owner, bool scroll = true)
    {
        var draft = _history is null ? null : new ScheduleDraft(_history.Blueprint.Json, owner.Numbers);
        var schedule = draft?.Schedule;
        var panel = new StackPanel();
        if (owner.Kind == ScheduleKind.Train && schedule is not null && ScheduleEdits.Group(schedule) is not null)
            panel.Children.Add(new TextBlock
            {
                Text = Words("gui-train", "train-group-note", "Train is in a group") + " \u24D8", FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 2, 0, 6),
                ToolTip = Words("gui-train", "train-group-note-tooltip", "Any changes made to this schedule will be applied to all trains in the train group (ignoring any temporary stops)."),
            });

        var records = new StackPanel();
        var list = schedule is null ? [] : ScheduleEdits.List(schedule, ScheduleEdits.Records);
        for (int i = 0; i < list.Count; i++) records.Children.Add(RecordBlock(owner, RecordsPlace, i, list[i], target: false));
        var add = PlanButton(Words("gui-train", "add-station", "+ Add station"));
        add.Click += (_, _) => OpenStationPicker(add, owner, Words("gui-train", "add-station-title", "Add station"), station =>
            EditList(owner, RecordsPlace, $"Added {station} to the schedule", s => ScheduleEdits.AddRecord(s, ScheduleEdits.Records, station)));
        records.Children.Add(add);
        panel.Children.Add(new Border { Style = (Style)FindResource("SectionsFrame"), Child = records });

        var interrupts = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        interrupts.Children.Add(new Border
        {
            Style = (Style)FindResource("SectionHeader"),
            Child = new TextBlock
            {
                Text = Words("gui-interrupts", "interrupt-header", "Interrupts") + " \u24D8", FontWeight = FontWeights.SemiBold,
                ToolTip = Words("gui-interrupts", "interrupt-header-tooltip", "Interrupts are conditions that can be added to schedules."),
            },
        });
        var interruptList = schedule is null ? [] : ScheduleEdits.List(schedule, ScheduleEdits.Interrupts);
        var interruptsPlace = new ListPlace(s => s, ScheduleEdits.Interrupts, "interrupts");
        for (int i = 0; i < interruptList.Count; i++)
        {
            int at = i;
            string name = ScheduleEdits.Name(interruptList[i]) ?? "";
            var bar = new DockPanel();
            bar.Children.Add(Docked(CloseX($"Remove the interrupt {name}", () =>
                EditList(owner, interruptsPlace, $"Removed the interrupt {name}", s => ScheduleEdits.RemoveAt(s, ScheduleEdits.Interrupts, at))), Dock.Right));
            bar.Children.Add(Docked(Grip(interruptsPlace, at), Dock.Right));
            var edit = new Button
            {
                Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE70F", Width = 26, Height = 26,
                ToolTip = Words("gui-interrupts", "edit-interrupt", "Edit interrupt"),
            };
            edit.Click += (_, _) => OpenInterruptEditor(owner, at);
            bar.Children.Add(Docked(edit, Dock.Right));
            bar.Children.Add(Docked(Play(), Dock.Left));
            var text = RichName(name);
            text.Margin = new Thickness(6, 0, 0, 0);
            bar.Children.Add(text);
            interrupts.Children.Add(DropTarget(PlanRow(bar), interruptsPlace, at, owner));
        }
        var addInterrupt = PlanButton(Words("gui-train", "add-interrupt", "+ Add interrupt"));
        addInterrupt.Click += (_, _) => OpenAddInterrupt(addInterrupt, owner);
        interrupts.Children.Add(addInterrupt);
        panel.Children.Add(interrupts);

        if (!scroll) return panel;
        var viewer = new ScrollViewer { Content = panel, MaxHeight = 560, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        double restore = _scheduleScroll;
        viewer.Loaded += (_, _) => viewer.ScrollToVerticalOffset(restore);
        viewer.ScrollChanged += (_, e) => { if (viewer.IsLoaded) _scheduleScroll = e.VerticalOffset; };
        return viewer;
    }

    /// <summary>
    /// A record (§4): the header (▶ still, the place, the pencil, grip and ×), its conditions with the and/or column,
    /// and + Add wait condition. A temporary record has no pencil; an interrupt's target (§7.2) has neither ▶ nor pencil.
    /// </summary>
    private FrameworkElement RecordBlock(ScheduleOwner owner, ListPlace records, int index, JsonObject record, bool target)
    {
        var block = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
        string? station = Str(record["station"]);
        bool temporary = ScheduleEdits.IsTemporary(record);
        string shown = station ?? Words("gui-train", "no-station-specified", "(Not specified)");
        if (temporary) shown = Words("gui-train", "temporary", "Temporary: __1__").Replace("__1__", shown);

        var bar = new DockPanel();
        bar.Children.Add(Docked(CloseX($"Remove {station}", () =>
            EditList(owner, records, $"Removed {station} from the schedule", s => ScheduleEdits.RemoveAt(s, records.Key, index))), Dock.Right));
        bar.Children.Add(Docked(Grip(records, index), Dock.Right));
        if (!target) bar.Children.Add(Docked(Play(), Dock.Left));
        var place = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
        if (owner.Kind == ScheduleKind.Platform)
        {
            // A platform's stop is a place (§5.2): its icon and title; Unload (allows_unloading, only false written).
            var unload = new CheckBox
            {
                Content = Words("gui-train", "unload", "Unload") + " \u24D8", IsChecked = ScheduleEdits.Unloads(record), VerticalAlignment = VerticalAlignment.Center,
                ToolTip = Words("gui-train", "unload-description", "Allow unloading cargo at this stop."), Margin = new Thickness(6, 0, 4, 0),
            };
            unload.Click += (_, _) => EditList(owner, records, unload.IsChecked == true ? $"Set {station} to unload" : $"Set {station} not to unload", s =>
            {
                if (ScheduleEdits.List(s, records.Key) is var l && index < l.Count) ScheduleEdits.SetUnloading(l[index], unload.IsChecked == true);
            });
            bar.Children.Add(Docked(unload, Dock.Right));
            if (station is not null && _prototypes?.SignalIcon("space-location", station) is { } icon) place.Children.Add(LayerIcon(icon, 20));
            if (station is not null && !temporary) shown = PlaceTitle(station);
        }
        var name = RichName(shown);
        if (owner.Kind == ScheduleKind.Platform && station is not null && !PlaceNames().Contains(station))
        {
            name.Foreground = (Brush)FindResource("ErrorBrush");
            name.ToolTip = "Not in the game data (a mod not installed?); kept as it is.";
        }
        if (owner.Kind == ScheduleKind.Train && station is not null && !StopNames().ContainsKey(station))
        {
            name.Foreground = (Brush)FindResource("ErrorBrush");
            name.ToolTip = Words("gui-train", "station-not-present", "No stops with this name exist.") + " (in this blueprint)";
        }
        place.Children.Add(name);
        if (!temporary && !target)
        {
            var pencil = new Button { Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE70F", Width = 22, Height = 22, Margin = new Thickness(6, 0, 0, 0) };
            pencil.ToolTip = Words("gui-train", "change-station-title", "Change station");
            pencil.Click += (_, _) => OpenStationPicker(pencil, owner, Words("gui-train", "change-station-title", "Change station"), picked =>
                EditList(owner, records, $"Changed {station} to {picked}", s =>
                {
                    if (ScheduleEdits.List(s, records.Key) is var l && index < l.Count) ScheduleEdits.SetStation(l[index], picked);
                }));
            place.Children.Add(pencil);
        }
        bar.Children.Add(place);
        block.Children.Add(DropTarget(new Border { Style = (Style)FindResource("SectionHeader"), Child = bar }, records, index, owner));

        block.Children.Add(ConditionRows(owner, ConditionsPlace(records, index), ScheduleEdits.List(record, ScheduleEdits.WaitConditions), station));
        var add = PlanButton(Words("gui-train", "add-wait-condition", "+ Add wait condition"));
        add.Margin = new Thickness(ConditionIndent, 2, 0, 0);
        var conditions = ConditionsPlace(records, index);
        add.Click += (_, _) => OpenConditionList(add, TypesFor(owner.Kind, interrupt: false), type =>
            EditList(owner, conditions, $"Added {ConditionLabel(type)} to {station}", r => ScheduleEdits.AddCondition(r, ScheduleEdits.WaitConditions, type)));
        block.Children.Add(add);
        return block;
    }

    private const double AndOrWidth = 50, BracketWidth = 8, ConditionIndent = AndOrWidth * 2 + BracketWidth;

    /// <summary>
    /// The conditions with the and/or column (§4): two columns, AND in the inner one and OR in the outer one, a click
    /// swapping it; a bracket joins the rows of each OR group of more than one row when there is an OR.
    /// </summary>
    /// <param name="planet">The record's place, for Request satisfied's filter (§6.5); null in an interrupt's conditions.</param>
    private FrameworkElement ConditionRows(ScheduleOwner owner, ListPlace place, IReadOnlyList<JsonObject> conditions, string? planet = null)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(AndOrWidth) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(AndOrWidth) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(BracketWidth) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        bool anyOr = conditions.Skip(1).Any(ScheduleEdits.IsOr);
        int groupStart = 0;
        for (int i = 0; i < conditions.Count; i++)
        {
            int at = i;
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            if (i > 0)
            {
                bool or = ScheduleEdits.IsOr(conditions[i]);
                var button = new Button
                {
                    Content = or ? Words("gui-train-wait-condition-description", "or", "OR") : Words("gui-train-wait-condition-description", "and", "AND"),
                    Width = AndOrWidth - 6, Height = 26, Margin = new Thickness(3, 4, 3, 0), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center,
                };
                button.Click += (_, _) => EditList(owner, place, or ? "Joined the condition with AND" : "Joined the condition with OR", r =>
                {
                    if (ScheduleEdits.List(r, place.Key) is var l && at < l.Count) ScheduleEdits.ToggleCompare(l[at]);
                });
                Grid.SetRow(button, i);
                Grid.SetColumn(button, or ? 0 : 1);
                grid.Children.Add(button);
            }
            var row = DropTarget(ConditionRow(owner, place, at, conditions[at], planet), place, at, owner);
            Grid.SetRow(row, i);
            Grid.SetColumn(row, 3);
            grid.Children.Add(row);
            bool groupEnds = i == conditions.Count - 1 || ScheduleEdits.IsOr(conditions[i + 1]);
            if (groupEnds)
            {
                if (anyOr && i > groupStart) AddBracket(grid, groupStart, i - groupStart + 1);
                groupStart = i + 1;
            }
        }
        return grid;
    }

    private void AddBracket(Grid grid, int row, int span)
    {
        var bracket = new Border
        {
            BorderBrush = (Brush)FindResource("TextBrush"), BorderThickness = new Thickness(2, 2, 0, 2), Margin = new Thickness(2, 6, 0, 4), Opacity = 0.8,
        };
        Grid.SetRow(bracket, row);
        Grid.SetRowSpan(bracket, span);
        Grid.SetColumn(bracket, 2);
        grid.Children.Add(bracket);
    }

    /// <summary>One condition's row (§6.2): its words and fields, then its grip and ×.</summary>
    private FrameworkElement ConditionRow(ScheduleOwner owner, ListPlace place, int index, JsonObject condition, string? planet)
    {
        string type = Str(condition["type"]) ?? "";
        var bar = new DockPanel();
        bar.Children.Add(Docked(CloseX("Remove the condition", () =>
            EditList(owner, place, $"Removed {ConditionLabel(type)}", r => ScheduleEdits.RemoveAt(r, place.Key, index))), Dock.Right));
        bar.Children.Add(Docked(Grip(place, index), Dock.Right));
        var content = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        bar.Children.Add(content);

        void Change(string description, Action<JsonObject> change) => EditList(owner, place, description, r =>
        {
            if (ScheduleEdits.List(r, place.Key) is var l && index < l.Count) change(l[index]);
        });
        void Words_(string text) => content.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        string Desc(string key, string fallback) => Words("gui-train-wait-condition-description", key, fallback);

        switch (type)
        {
            case "time":
            case "inactivity":
            {
                int ticks = Int(condition["ticks"]) ?? 0;
                var button = NumberButton(SecondsText(ticks));
                button.Click += (_, _) => OpenNumberStrip(button, ticks / 60.0, 120, " s", seconds =>
                    Change($"Set {ConditionLabel(type)} to {SecondsText((int)Math.Round(seconds * 60))}", c => ScheduleEdits.SetField(c, "ticks", (int)Math.Round(seconds * 60))));
                content.Children.Add(button);
                Words_(type == "time" ? Words("gui-train", "passed", "passed") : Words("gui-train", "of-inactivity", "of inactivity"));
                break;
            }
            case "damage_taken":
            {
                int damage = Int(condition["damage"]) ?? 0;
                var button = NumberButton(damage.ToString(CultureInfo.InvariantCulture));
                button.Click += (_, _) => OpenNumberStrip(button, damage, 1000, "", value =>
                    Change($"Set Damage taken to {Math.Round(value)}", c => ScheduleEdits.SetField(c, "damage", (int)Math.Clamp(Math.Round(value), 0, int.MaxValue))));
                content.Children.Add(button);
                Words_(Desc("damage-taken", "Damage taken"));
                break;
            }
            case "circuit":
            case "item_count":
            case "fluid_count":
            case "fuel_item_count_all":
            case "fuel_item_count_any":
            {
                string label = type switch
                {
                    "circuit" => Words("gui-train", "circuit", "Circuit"),
                    "item_count" => Words("gui-train", "cargo-condition", "Cargo"),
                    "fluid_count" => Words("gui-train", "fluid", "Fluid"),
                    "fuel_item_count_all" => Words("gui-train", "fuel-condition-all", "Fuel (all)"),
                    _ => Words("gui-train", "fuel-condition-any", "Fuel (any)"),
                };
                Words_(label);
                Func<SignalChoice, bool>? keep = type switch
                {
                    "item_count" => s => s.Type == "item",
                    "fluid_count" => s => s.Type == "fluid",
                    "fuel_item_count_all" or "fuel_item_count_any" when owner.Train is { } t && FuelsFor(t.FuelCategories) is var fuels => s => s.Type == "item" && fuels.Contains(s.Name),
                    _ => null,
                };
                var read = Condition.Read(condition["condition"]);
                content.Children.Add(ScheduleCondition(read, keep, picked =>
                    Change($"Set the {label} condition", c => ScheduleEdits.SetField(c, "condition", picked.ToJson()))));
                break;
            }
            case "specific_destination_full":
            case "specific_destination_not_full":
            case "at_station":
            case "not_at_station":
            {
                string target = Str(condition["station"]) ?? Words("gui-train", "no-station-specified", "(Not specified)");
                var pencil = new Button { Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE70F", Width = 24, Height = 24, Margin = new Thickness(0, 0, 8, 0) };
                pencil.Click += (_, _) => OpenStationPicker(pencil, owner, Words("gui-train", "change-station-title", "Change station"), picked =>
                    Change($"Set {ConditionLabel(type)} to {picked}", c => ScheduleEdits.SetField(c, "station", picked)));
                content.Children.Add(pencil);
                string key = type.Replace('_', '-');
                string fallback = type switch
                {
                    "specific_destination_full" => "__1__ is full",
                    "specific_destination_not_full" => "__1__ is not full",
                    "at_station" => "At __1__",
                    _ => "Not at __1__",
                };
                content.Children.Add(RichName(Desc(key, fallback).Replace("__1__", target)));
                break;
            }
            case "full": Words_(Desc("full-condition", "Full cargo inventory")); break;
            case "empty": Words_(Desc("empty-condition", "Empty cargo inventory")); break;
            case "not_empty": Words_(Desc("not-empty-condition", "Has cargo in inventory")); break;
            case "fuel_full": Words_(Desc("fuel-full", "All locomotives fully fueled")); break;
            case "robots_inactive": Words_(Desc("robots-inactive-condition", "No robots are deployed")); break;
            case "passenger_present": Words_(Desc("passenger-present", "Passenger present")); break;
            case "passenger_not_present": Words_(Desc("passenger-not-present", "Passenger not present")); break;
            case "destination_full_or_no_path": Words_(Desc("destination-full-or-no-path", "Destination full or no path")); break;
            case "all_requests_satisfied": Words_(Desc("all-requests-satisfied", "All requests satisfied")); break;
            case "any_request_not_satisfied": Words_(Desc("any-request-not-satisfied", "Any request not satisfied")); break;
            case "any_request_zero": Words_(Desc("any-request-zero", "Any request zero")); break;
            case "request_satisfied":
            case "request_not_satisfied":
            {
                Words_(type == "request_satisfied" ? Words("gui-train", "request-satisfied-condition", "Request satisfied") : Words("gui-train", "request-not-satisfied-condition", "Request not satisfied"));
                string? item = condition["condition"] is JsonObject o ? Str(o["name"]) : null;
                string quality = condition["condition"] is JsonObject q ? Str(q["quality"]) ?? "normal" : "normal";
                UIElement? icon = item is not null && _prototypes?.SignalIcon("item", item) is { } i ? QualityIcon(i, quality) : null;
                ToggleButton? slot = null;
                slot = Slot(icon, true, _ => OpenRequestFilter(slot!, owner, planet, (name, q2, more) =>
                {
                    if (more) EditList(owner, place, $"Added {ConditionLabel(type)} for {Pretty(name)}", r =>
                        ScheduleEdits.SetRequestItem(ScheduleEdits.AddCondition(r, place.Key, type), name, q2));
                    else Change($"Set {ConditionLabel(type)} to {Pretty(name)}", c => ScheduleEdits.SetRequestItem(c, name, q2));
                }), () => Change($"Cleared {ConditionLabel(type)}", c => ScheduleEdits.SetRequestItem(c, null, null)), item is null ? null : Pretty(item));
                content.Children.Add(slot);
                break;
            }
            case "any_planet_import_zero":
            {
                Words_(Desc("any-planet-import-zero", "Any planet import zero"));
                string? chosen = ScheduleEdits.Planet(condition);
                UIElement? icon = chosen is not null && _prototypes?.SignalIcon("space-location", chosen) is { } i ? LayerIcon(i, PickerGrid.SlotIcon) : null;
                content.Children.Add(Slot(icon, true, _ =>
                {
                    if (_prototypes is null) return;
                    OpenPicker("Set the filter", PickerGrid.From(_prototypes.Signals.Groups, sig => sig.Type == "space-location" && _prototypes.FindSurface(sig.Name) is { Platform: false }),
                        chosen is null ? null : ("space-location", chosen, "normal"), null,
                        (entry, _) => Change($"Set Any planet import zero to {PlaceTitle(entry.Name)}", c => ScheduleEdits.SetPlanet(c, entry.Name)), quality: false);
                }, () => Change("Cleared Any planet import zero", c => ScheduleEdits.SetPlanet(c, null)), chosen is null ? null : PlaceTitle(chosen)));
                break;
            }
            default:
                // A type the designer doesn't know is drawn by its name and kept.
                Words_(ConditionLabels.ContainsKey(type) ? ConditionLabel(type) : Pretty(type.Replace('_', '-')));
                break;
        }
        return PlanRow(bar);
    }

    /// <summary>A schedule's circuit condition (§6.2): M4's row with no wildcards, the first slot limited to <paramref name="keep"/>.</summary>
    private FrameworkElement ScheduleCondition(Condition condition, Func<SignalChoice, bool>? keep, Action<Condition> set)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Slot(SignalContent(condition.First), true, _ =>
        {
            if (_prototypes is null) return;
            OpenPicker("Select a signal", PickerGrid.From(_prototypes.Signals.GroupsFor(NoWildcards), keep),
                condition.First is { } f ? (f.Type, f.Name, f.Quality) : null, null,
                (entry, quality) => set(condition with { First = new SignalId(entry.Type, entry.Name, quality) }));
        }, () => set(condition with { First = null }), condition.First is null ? null : Pretty(condition.First.Name)));
        var comparator = new ComboBox { Width = 56, Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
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
        row.Children.Add(Slot(second, true,
            _ => OpenSignalPicker(condition.Second, NoWildcards, condition.Constant,
                picked => set(condition with { Second = picked.Signal, Constant = picked.Signal is null ? picked.Constant : condition.Constant })),
            () => set(condition with { Second = null, Constant = 0 })));
        return row;
    }

    private static string SecondsText(int ticks) => (ticks / 60.0).ToString("0.##", CultureInfo.InvariantCulture) + " s";

    private Button NumberButton(string text) => new()
    {
        Content = text, MinWidth = 70, Height = 26, Margin = new Thickness(0, 0, 8, 0), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>
    /// The time editor (§6.4), and Damage taken's: under the row, a slider (0 to <paramref name="max"/>), a number box
    /// and a green check; the check or Enter writes, Esc or a click elsewhere closes unchanged.
    /// </summary>
    private void OpenNumberStrip(FrameworkElement anchor, double value, double max, string unit, Action<double> set)
    {
        var popup = new Popup { PlacementTarget = anchor, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, VerticalOffset = 2 };
        var box = new TextBox { Width = 80, Text = value.ToString("0.##", CultureInfo.InvariantCulture), VerticalContentAlignment = VerticalAlignment.Center };
        var slider = new Slider { Minimum = 0, Maximum = max, Value = Math.Clamp(value, 0, max), Width = 170, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        slider.ValueChanged += (_, _) => box.Text = Math.Round(slider.Value).ToString(CultureInfo.InvariantCulture);
        var check = new Button { Style = (Style)FindResource("PaletteCheck"), Content = "\uE73E", Margin = new Thickness(6, 0, 0, 0), ToolTip = "Set" };
        void Commit()
        {
            if (!double.TryParse(box.Text.Trim().TrimEnd('s', ' '), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) || v < 0) return;
            popup.IsOpen = false;
            set(v);
        }
        check.Click += (_, _) => Commit();
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8) };
        row.Children.Add(slider);
        row.Children.Add(box);
        if (unit.Length > 0) row.Children.Add(new TextBlock { Text = unit, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) });
        row.Children.Add(check);
        var frame = PopupFrame(row);
        frame.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { Commit(); e.Handled = true; }
            else if (e.Key == Key.Escape) { popup.IsOpen = false; e.Handled = true; }
        };
        popup.Child = frame;
        popup.IsOpen = true;
        box.Focus();
        box.SelectAll();
    }

    // ---- Lists that drop down or float ----

    /// <summary>The dropdown under + Add wait condition (§6.1): the kind's types, alphabetical by their label.</summary>
    private void OpenConditionList(FrameworkElement anchor, IEnumerable<string> types, Action<string> pick)
    {
        var popup = new Popup { PlacementTarget = anchor, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true };
        var list = new StackPanel { MinWidth = Math.Max(240, anchor.ActualWidth) };
        foreach (var (type, label) in types.Select(t => (t, ConditionLabel(t))).OrderBy(p => p.Item2, StringComparer.CurrentCultureIgnoreCase))
            list.Children.Add(ListRow(label, null, false, () =>
            {
                popup.IsOpen = false;
                pick(type);
            }));
        var frame = PopupFrame(list);
        frame.KeyDown += (_, e) => { if (e.Key == Key.Escape) { popup.IsOpen = false; e.Handled = true; } };
        popup.Child = frame;
        popup.IsOpen = true;
    }

    /// <summary>The blueprint's train stops by name, with how many share each (§5.1).</summary>
    private Dictionary<string, int> StopNames()
    {
        var names = new Dictionary<string, int>(StringComparer.Ordinal);
        if (_history is null || _prototypes is null) return names;
        foreach (var e in _history.Blueprint.Entities)
            if (Str(e.Json["station"]) is { } n && _prototypes.Find(e.Name)?.Type == "train-stop")
                names[n] = names.GetValueOrDefault(n) + 1;
        return names;
    }

    /// <summary>
    /// Add station (§5.1): the blueprint's stops by name, sorted case-insensitively, with their counts; a name field on
    /// top (the designer's difference from the game, §10) that filters the list and takes a name with Enter.
    /// </summary>
    private void OpenStationPicker(FrameworkElement anchor, ScheduleOwner owner, string title, Action<string> pick)
    {
        if (owner.Kind == ScheduleKind.Platform) OpenPlacePicker(anchor, title, pick);
        else OpenStopPicker(anchor, title, "Add the name typed", pick);
    }

    /// <summary>
    /// The list of train stops' names: the blueprint's, then the save's (docs/world-export.md §2), then the rest of the
    /// library's, each name once. Also behind a train stop's own pencil.
    /// </summary>
    private void OpenStopPicker(FrameworkElement anchor, string title, string enterTip, Action<string> pick)
    {
        var names = StopNames().OrderBy(p => p.Key, StringComparer.CurrentCultureIgnoreCase).ToList();
        var mine = names.Select(p => p.Key).ToHashSet(StringComparer.Ordinal);
        var world = CurrentWorld();
        var worldNames = (world?.Stations ?? []).Where(n => !mine.Contains(n)).Order(StringComparer.CurrentCultureIgnoreCase).ToList();
        mine.UnionWith(worldNames);
        var library = Learned.StationNames().Where(n => !mine.Contains(n)).Order(StringComparer.CurrentCultureIgnoreCase).ToList();
        var popup = new Popup { PlacementTarget = anchor, Placement = PlacementMode.Right, StaysOpen = false, AllowsTransparency = true, HorizontalOffset = 8 };
        var box = new TextBox { Width = 240, VerticalContentAlignment = VerticalAlignment.Center };
        var enter = new Button { Style = (Style)FindResource("PaletteCheck"), Content = "\uE751", Margin = new Thickness(6, 0, 0, 0), ToolTip = enterTip };
        void Take(string name)
        {
            if (name.Length == 0) return;
            popup.IsOpen = false;
            pick(name);
        }
        enter.Click += (_, _) => Take(box.Text.Trim());
        var list = new StackPanel();
        void Fill()
        {
            list.Children.Clear();
            string filter = box.Text.Trim();
            foreach (var (name, count) in names)
                if (filter.Length == 0 || name.Contains(filter, StringComparison.CurrentCultureIgnoreCase))
                    list.Children.Add(ListRow(name, count > 1 ? count : null, false, () => Take(name)));
            var theirs = worldNames.Where(n => filter.Length == 0 || n.Contains(filter, StringComparison.CurrentCultureIgnoreCase)).ToList();
            if (theirs.Count > 0) list.Children.Add(WorldLine(world!));
            foreach (var name in theirs) list.Children.Add(ListRow(name, null, false, () => Take(name)));
            var others = library.Where(n => filter.Length == 0 || n.Contains(filter, StringComparison.CurrentCultureIgnoreCase)).ToList();
            if (others.Count > 0 && list.Children.Count > 0) list.Children.Add(LibraryRule());
            foreach (var name in others) list.Children.Add(ListRow(name, null, false, () => Take(name)));
            if (list.Children.Count == 0)
                list.Children.Add(new TextBlock { Text = mine.Count == 0 && library.Count == 0 ? "This blueprint has no train stops: type a name." : "No stop matches.", Margin = new Thickness(8, 6, 8, 6), Foreground = (Brush)FindResource("MutedForegroundBrush") });
        }
        box.TextChanged += (_, _) => Fill();
        Fill();
        var top = new DockPanel { Margin = new Thickness(8, 8, 8, 6) };
        top.Children.Add(Docked(enter, Dock.Right));
        top.Children.Add(box);
        var body = FloatingBody(title, () => popup.IsOpen = false);
        body.Children.Add(top);
        body.Children.Add(ListFrame(list));
        var frame = PopupFrame(body);
        frame.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { popup.IsOpen = false; e.Handled = true; }
            else if (e.Key == Key.Enter) { Take(box.Text.Trim()); e.Handled = true; }
        };
        popup.Child = frame;
        popup.IsOpen = true;
        box.Focus();
    }

    // ---- Small parts ----

    private StackPanel FloatingBody(string title, Action close)
    {
        var body = new StackPanel { Width = 320 };
        var bar = new DockPanel { Margin = new Thickness(8, 6, 6, 0) };
        var x = new Button { Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE711", ToolTip = "Close" };
        x.Click += (_, _) => close();
        bar.Children.Add(Docked(x, Dock.Right));
        bar.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 15, VerticalAlignment = VerticalAlignment.Center });
        body.Children.Add(bar);
        return body;
    }

    private Border ListFrame(UIElement list) => new()
    {
        Margin = new Thickness(8, 0, 8, 8), BorderBrush = (Brush)FindResource("NormalBorderBrush"), BorderThickness = new Thickness(1),
        Background = (Brush)FindResource("WindowBackgroundBrush"),
        Child = new ScrollViewer { MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list },
    };

    /// <summary>A popup's frame, with the window's own font (a popup takes its anchor's otherwise).</summary>
    private Border PopupFrame(UIElement child)
    {
        var frame = new Border
        {
            Background = (Brush)FindResource("NormalBrush"), BorderBrush = (Brush)FindResource("NormalBorderBrush"), BorderThickness = new Thickness(1), Child = child,
        };
        TextElement.SetFontFamily(frame, FontFamily);
        TextElement.SetFontSize(frame, FontSize);
        TextElement.SetForeground(frame, (Brush)FindResource("TextBrush"));
        return frame;
    }

    /// <summary>What the library holds (learned.json; mod-support §5), for the names of the rest of the library (§5.1, §7.1, §8).</summary>
    private LibraryIndex Learned => _learned ??= LibraryIndex.Load(LearnedPath);

    /// <summary>The thin rule between this blueprint's names and the rest of the library's (§5.1).</summary>
    private FrameworkElement LibraryRule() => new Border
    {
        Height = 1, Margin = new Thickness(8, 6, 8, 6), Background = (Brush)FindResource("MutedForegroundBrush"), Opacity = 0.6,
        ToolTip = "Below: from the rest of your library",
    };

    /// <summary>A row of a list: its name (rich text drawn), a count on the right, greyed when it can't be picked.</summary>
    private FrameworkElement ListRow(string label, int? count, bool greyed, Action pick)
    {
        var row = new DockPanel { Background = Brushes.Transparent, Cursor = greyed ? null : Cursors.Hand, Opacity = greyed ? 0.5 : 1 };
        if (count is { } n)
            row.Children.Add(Docked(new TextBlock { Text = n.ToString(CultureInfo.InvariantCulture), Margin = new Thickness(8, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center }, Dock.Right));
        var text = RichName(label);
        text.Margin = new Thickness(8, 4, 0, 4);
        row.Children.Add(text);
        row.MouseLeftButtonUp += (_, _) => pick();
        row.MouseEnter += (_, _) => row.Background = (Brush)FindResource("HoverBrush");
        row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
        return new Border { BorderBrush = (Brush)FindResource("NormalBorderBrush"), BorderThickness = new Thickness(0, 0, 0, 1), Child = row };
    }

    private static T Docked<T>(T element, Dock dock) where T : UIElement
    {
        DockPanel.SetDock(element, dock);
        return element;
    }

    /// <summary>▶, the game's "go now": live, so drawn still (§2).</summary>
    private FrameworkElement Play() => new TextBlock
    {
        Text = "\u25B6", Width = 22, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.45, ToolTip = "Live in the game",
    };

    private Button CloseX(string tip, Action remove)
    {
        var x = new Button { Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE711", Width = 24, Height = 24, ToolTip = tip, Margin = new Thickness(4, 0, 0, 0) };
        x.Click += (_, _) => remove();
        return x;
    }

    // ---- Dragging (§4) ----

    private sealed record ScheduleDrag(string ListId, int Index);

    /// <summary>A grip: dragging it moves its row within its own list.</summary>
    private FrameworkElement Grip(ListPlace place, int index)
    {
        var grip = new TextBlock
        {
            Text = "\u2261", FontSize = 18, Width = 18, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.SizeNS, Opacity = 0.6, ToolTip = "Drag to move", Margin = new Thickness(4, 0, 0, 0),
        };
        grip.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            DragDrop.DoDragDrop(grip, new DataObject(typeof(ScheduleDrag), new ScheduleDrag(place.Id, index)), DragDropEffects.Move);
        };
        return grip;
    }

    /// <summary>A row that takes a drop from its own list: a line over or under it shows where; the drop moves the row.</summary>
    private FrameworkElement DropTarget(FrameworkElement row, ListPlace place, int index, ScheduleOwner owner)
    {
        var wrap = new Border { Child = row, AllowDrop = true, BorderThickness = new Thickness(0, 2, 0, 2), BorderBrush = Brushes.Transparent };
        bool Before(DragEventArgs e) => e.GetPosition(wrap).Y < wrap.ActualHeight / 2;
        ScheduleDrag? Payload(DragEventArgs e) => e.Data.GetData(typeof(ScheduleDrag)) is ScheduleDrag d && d.ListId == place.Id ? d : null;
        wrap.DragOver += (_, e) =>
        {
            var d = Payload(e);
            e.Effects = d is null ? DragDropEffects.None : DragDropEffects.Move;
            var accent = (Brush)FindResource("AccentBrush");
            wrap.BorderBrush = Brushes.Transparent;
            if (d is not null)
                wrap.BorderBrush = new LinearGradientBrush(new GradientStopCollection
                {
                    new(Before(e) ? ((SolidColorBrush)accent).Color : Colors.Transparent, 0), new(Colors.Transparent, 0.1),
                    new(Colors.Transparent, 0.9), new(Before(e) ? Colors.Transparent : ((SolidColorBrush)accent).Color, 1),
                }, 90);
            e.Handled = true;
        };
        wrap.DragLeave += (_, _) => wrap.BorderBrush = Brushes.Transparent;
        wrap.Drop += (_, e) =>
        {
            wrap.BorderBrush = Brushes.Transparent;
            if (Payload(e) is not { } d) return;
            int to = Before(e) ? index : index + 1;
            if (d.Index < to) to--;
            if (to == d.Index) return;
            e.Handled = true;
            EditList(owner, place, "Moved a row of the schedule", holder => ScheduleEdits.Move(holder, place.Key, d.Index, to));
        };
        return wrap;
    }
}
