using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>
/// A working copy of a blueprint's <c>schedules</c>, for one edit to one owner's schedule (docs/m5-schedules.md §3.1,
/// §9): a train (its locomotives) or a hub. <see cref="Edit"/> gives the owner a schedule of its own to change;
/// <see cref="Finish"/> shares the change with the owner's train group and drops entries left empty; the result goes
/// into the blueprint through one <see cref="SetSchedules"/>, so the whole change is one step of undo.
/// </summary>
public sealed class ScheduleDraft
{
    private readonly bool _hadArray;
    private readonly bool _hadEmptyArray;
    private readonly List<int> _owners;
    private JsonObject? _entry;

    /// <summary>A copy of <paramref name="blueprint"/>'s schedules, for the owner made of <paramref name="owners"/>.</summary>
    /// <param name="owners">A train's locomotives (any order) or one hub's entity number.</param>
    public ScheduleDraft(JsonObject blueprint, IEnumerable<int> owners)
    {
        _hadArray = blueprint["schedules"] is JsonArray;
        _hadEmptyArray = blueprint["schedules"] is JsonArray { Count: 0 };
        All = blueprint["schedules"] is JsonArray a ? a.DeepClone().AsArray() : [];
        _owners = owners.Distinct().Order().ToList();
    }

    /// <summary>Every entry, as changed so far.</summary>
    public JsonArray All { get; }

    /// <summary>
    /// The entry shown for the owner (§3.1): taking its numbers in order, the first entry holding the first of them
    /// that any entry holds; null when it has none.
    /// </summary>
    public JsonObject? Shown
    {
        get
        {
            foreach (int n in _owners)
                if (Entries().FirstOrDefault(e => Trains.Numbers(e).Contains(n)) is { } found) return found;
            return null;
        }
    }

    /// <summary>The owner's schedule as shown (the entry's <c>schedule</c>), or null.</summary>
    public JsonObject? Schedule => Shown?["schedule"] as JsonObject;

    /// <summary>
    /// The owner's own schedule to change (§3.1, §9.2): made, at the end, when it has none; split off into a new
    /// entry when the one shown also holds other owners' numbers; otherwise the entry shown, given every number of
    /// the owner. Either way the owner's numbers leave every other entry, and an entry left with none goes.
    /// </summary>
    public JsonObject Edit()
    {
        if (_entry is not null) return (JsonObject)_entry["schedule"]!;
        var shown = Shown;
        JsonObject entry;
        if (shown is null)
        {
            entry = new JsonObject { ["locomotives"] = Numbers(_owners), ["schedule"] = new JsonObject() };
            All.Add(entry);
        }
        else if (Trains.Numbers(shown).Any(n => !_owners.Contains(n)))
        {
            entry = (JsonObject)shown.DeepClone();
            entry["locomotives"] = Numbers(_owners);
            All.Add(entry);
        }
        else
        {
            entry = shown;
            var all = Trains.Numbers(entry).Concat(_owners).Distinct().Order().ToList();
            if (!all.SequenceEqual(Trains.Numbers(entry))) entry["locomotives"] = Numbers(all);
        }
        for (int i = All.Count - 1; i >= 0; i--)
        {
            if (All[i] is not JsonObject other || ReferenceEquals(other, entry)) continue;
            var numbers = Trains.Numbers(other);
            var left = numbers.Where(n => !_owners.Contains(n)).ToList();
            if (left.Count == numbers.Count) continue;
            if (left.Count == 0) All.RemoveAt(i);
            else other["locomotives"] = Numbers(left);
        }
        if (entry["schedule"] is not JsonObject) entry["schedule"] = new JsonObject();
        _entry = entry;
        return (JsonObject)entry["schedule"]!;
    }

    /// <summary>
    /// Ends the edit: drops the owner's empty lists; shares the schedule with its train group (§8's copy rule); drops
    /// entries left with an empty schedule (§9.2). The result for <see cref="SetSchedules"/>: null removes the key.
    /// </summary>
    public JsonArray? Finish()
    {
        if (_entry?["schedule"] is JsonObject mine)
        {
            ScheduleEdits.Tidy(mine);
            if (ScheduleEdits.Group(mine) is { } group)
                foreach (var other in Entries())
                    if (!ReferenceEquals(other, _entry) && other["schedule"] is JsonObject theirs && ScheduleEdits.Group(theirs) == group)
                        ScheduleEdits.CopyShared(mine, theirs);
        }
        for (int i = All.Count - 1; i >= 0; i--)
            if (All[i] is JsonObject e && ReferenceEquals(e, _entry) && ScheduleEdits.IsEmpty(e["schedule"] as JsonObject))
                All.RemoveAt(i);
        if (All.Count == 0 && !_hadEmptyArray) return null;
        return All;
    }

    /// <summary>Whether the blueprint had a <c>schedules</c> key when read.</summary>
    public bool HadArray => _hadArray;

    private IEnumerable<JsonObject> Entries() => All.OfType<JsonObject>();

    private static JsonArray Numbers(IEnumerable<int> numbers) => new(numbers.Select(n => (JsonNode)n).ToArray());
}

/// <summary>Sets the blueprint's <c>schedules</c> as a whole, remembering what was there and where (§9.1).</summary>
public sealed class SetSchedules(string description, JsonArray? schedules) : IEdit
{
    private (int Index, JsonNode? Node) _before;

    public string Description { get; } = description;

    public void Do(Blueprint blueprint)
    {
        int index = blueprint.Json.IndexOf("schedules");
        _before = (index, blueprint.Json["schedules"]?.DeepClone());
        if (schedules is null)
        {
            blueprint.Json.Remove("schedules");
            return;
        }
        var value = schedules.DeepClone().AsArray();
        if (index >= 0) blueprint.Json["schedules"] = value;
        else
        {
            var made = blueprint.SchedulesArray();
            foreach (var n in value.ToList())
            {
                value.Remove(n);
                made.Add(n);
            }
        }
    }

    public void Undo(Blueprint blueprint)
    {
        blueprint.Json.Remove("schedules");
        if (_before.Node is null) return;
        blueprint.Json.Insert(Math.Clamp(_before.Index, 0, blueprint.Json.Count), "schedules", _before.Node.DeepClone());
    }
}

/// <summary>
/// Changes to one schedule's JSON, written as the game writes them (docs/m5-schedules.md §6, §7, §9.1, from the export
/// run E1): a schedule holds <c>records</c>, <c>group</c>, <c>interrupts</c>; a record <c>station</c>,
/// <c>wait_conditions</c>, <c>allows_unloading</c> (only <c>false</c>); a condition <c>type</c>, <c>compare_type</c>,
/// then its fields; an interrupt <c>name</c>, <c>conditions</c>, <c>targets</c>, <c>inside_interrupt</c>. Lists
/// left empty are removed. Each change touches only the nodes it changes, so keys it doesn't know stay as read.
/// </summary>
public static class ScheduleEdits
{
    public const string Records = "records";
    public const string Interrupts = "interrupts";
    public const string WaitConditions = "wait_conditions";
    public const string Conditions = "conditions";
    public const string Targets = "targets";

    private static readonly string[] ScheduleOrder = ["records", "group", "interrupts"];
    private static readonly string[] RecordOrder = ["station", "wait_conditions", "temporary", "created_by_interrupt", "allows_unloading"];
    private static readonly string[] InterruptOrder = ["name", "conditions", "targets", "inside_interrupt"];
    private static readonly string[] ConditionOrder = ["type", "compare_type", "ticks", "condition", "station", "planet", "damage"];

    // ---- Reading ----

    /// <summary>A list in <paramref name="owner"/> (records, interrupts, a record's conditions, ...); empty when absent.</summary>
    public static IReadOnlyList<JsonObject> List(JsonObject owner, string key) =>
        owner[key] is JsonArray a ? a.OfType<JsonObject>().ToList() : [];

    public static string? Group(JsonObject schedule) => Str(schedule["group"]);

    public static string? Name(JsonObject interrupt) => Str(interrupt["name"]);

    public static bool IsTemporary(JsonObject record) => record["temporary"] is JsonValue v && v.TryGetValue(out bool b) && b;

    /// <summary>Whether a schedule holds nothing: no records, interrupts or group, and no other key.</summary>
    public static bool IsEmpty(JsonObject? schedule) =>
        schedule is null || schedule.All(p => p.Value is JsonArray { Count: 0 } || (p.Key == "group" && p.Value is null));

    // ---- Lists ----

    /// <summary>The list <paramref name="key"/> of <paramref name="owner"/>, made where the game writes it when missing.</summary>
    public static JsonArray Array(JsonObject owner, string key)
    {
        if (owner[key] is JsonArray a) return a;
        var made = new JsonArray();
        Put(owner, key, made, OrderFor(key));
        return made;
    }

    /// <summary>Removes item <paramref name="index"/> of a list; the list goes when it is left empty.</summary>
    public static void RemoveAt(JsonObject owner, string key, int index)
    {
        if (owner[key] is not JsonArray a || index < 0 || index >= a.Count) return;
        a.RemoveAt(index);
        if (a.Count == 0) owner.Remove(key);
    }

    /// <summary>Moves item <paramref name="from"/> of a list to <paramref name="to"/> (its index after the move).</summary>
    public static void Move(JsonObject owner, string key, int from, int to)
    {
        if (owner[key] is not JsonArray a || from < 0 || from >= a.Count) return;
        to = Math.Clamp(to, 0, a.Count - 1);
        if (from == to) return;
        var node = a[from];
        a.RemoveAt(from);
        a.Insert(to, node);
    }

    // ---- Records ----

    /// <summary>Appends a record for <paramref name="station"/> with no conditions (§4: <c>{"station": "LOZEN"}</c>).</summary>
    public static JsonObject AddRecord(JsonObject owner, string key, string station)
    {
        var record = new JsonObject { ["station"] = station };
        Array(owner, key).Add(record);
        return record;
    }

    public static void SetStation(JsonObject record, string station) => Put(record, "station", station, RecordOrder);

    /// <summary>Unload (§4): <c>allows_unloading: false</c> when cleared; ticked removes the key (the game's default).</summary>
    public static void SetUnloading(JsonObject record, bool allow)
    {
        if (allow) record.Remove("allows_unloading");
        else Put(record, "allows_unloading", false, RecordOrder);
    }

    public static bool Unloads(JsonObject record) => record["allows_unloading"] is not JsonValue v || !v.TryGetValue(out bool b) || b;

    // ---- Conditions ----

    /// <summary>A condition of <paramref name="type"/> as the game adds it fresh (§6.3, E1).</summary>
    public static JsonObject NewCondition(string type)
    {
        var c = new JsonObject { ["type"] = type, ["compare_type"] = "and" };
        switch (type)
        {
            case "time": c["ticks"] = 1800; break;
            case "inactivity": c["ticks"] = 300; break;
            case "damage_taken": c["damage"] = 1000; break;
        }
        return c;
    }

    /// <summary>Appends a fresh condition of <paramref name="type"/> to a record (<c>wait_conditions</c>) or an interrupt (<c>conditions</c>).</summary>
    public static JsonObject AddCondition(JsonObject owner, string key, string type)
    {
        var c = NewCondition(type);
        Array(owner, key).Add(c);
        return c;
    }

    /// <summary>Swaps a condition's <c>compare_type</c> between <c>and</c> and <c>or</c>.</summary>
    public static void ToggleCompare(JsonObject condition) =>
        Put(condition, "compare_type", Str(condition["compare_type"]) == "or" ? "and" : "or", ConditionOrder);

    public static bool IsOr(JsonObject condition) => Str(condition["compare_type"]) == "or";

    /// <summary>Sets one of a condition's fields (<c>ticks</c>, <c>condition</c>, <c>station</c>, <c>planet</c>, <c>damage</c>); null removes it.</summary>
    public static void SetField(JsonObject condition, string field, JsonNode? value)
    {
        if (value is null) condition.Remove(field);
        else Put(condition, field, value, ConditionOrder);
    }

    /// <summary>Any planet import zero's planet, written as the game writes it: <c>{"name": "gleba"}</c> (E1).</summary>
    public static void SetPlanet(JsonObject condition, string? planet) =>
        SetField(condition, "planet", planet is null ? null : new JsonObject { ["name"] = planet });

    public static string? Planet(JsonObject condition) =>
        condition["planet"] switch { JsonObject o => Str(o["name"]), JsonValue v => Str(v), _ => null };

    /// <summary>
    /// Request satisfied's item: <c>condition</c> as <c>{name, quality}</c> (§6.2), the quality left out when normal, as
    /// the game exports it (the stage E check, 2026-12-25).
    /// </summary>
    public static void SetRequestItem(JsonObject condition, string? item, string? quality)
    {
        if (item is null)
        {
            SetField(condition, "condition", null);
            return;
        }
        var value = new JsonObject { ["name"] = item };
        if (quality is { } q && q != "normal") value["quality"] = q;
        SetField(condition, "condition", value);
    }

    // ---- Interrupts ----

    /// <summary>An interrupt as Add interrupt makes it with a new name (§7.1).</summary>
    public static JsonObject NewInterrupt(string name) => new() { ["name"] = name, ["inside_interrupt"] = false };

    /// <summary>
    /// Appends a copy of <paramref name="interrupt"/>; refused (false) when the schedule already has one of that name
    /// (the game's "This interrupt is already present in the schedule.").
    /// </summary>
    public static bool AddInterrupt(JsonObject schedule, JsonObject interrupt)
    {
        string? name = Name(interrupt);
        if (List(schedule, Interrupts).Any(i => Name(i) == name)) return false;
        Array(schedule, Interrupts).Add(interrupt.DeepClone());
        return true;
    }

    public static void SetInsideInterrupt(JsonObject interrupt, bool inside) => Put(interrupt, "inside_interrupt", inside, InterruptOrder);

    public static void Rename(JsonObject interrupt, string name) => Put(interrupt, "name", name, InterruptOrder);

    /// <summary>
    /// Save interrupt (§7.2): the edited interrupt <paramref name="saved"/>, first named <paramref name="oldName"/>,
    /// written over every interrupt of that name in the given schedules (this blueprint's of the same kind).
    /// </summary>
    public static void SaveInterrupt(IEnumerable<JsonObject> schedules, string oldName, JsonObject saved)
    {
        foreach (var schedule in schedules)
            if (schedule[Interrupts] is JsonArray list)
                for (int i = 0; i < list.Count; i++)
                    if (list[i] is JsonObject o && Name(o) == oldName) list[i] = saved.DeepClone();
    }

    // ---- Groups ----

    /// <summary>Sets or removes (null) a schedule's <c>group</c>, written between records and interrupts.</summary>
    public static void SetGroup(JsonObject schedule, string? group)
    {
        if (group is null) schedule.Remove("group");
        else Put(schedule, "group", group, ScheduleOrder);
    }

    /// <summary>
    /// Puts <paramref name="mine"/> in a group (§8): it takes the records and interrupts of the first other of the
    /// blueprint's <paramref name="schedules"/> in that group, else of <paramref name="outside"/> (the group in the
    /// user's save, docs/world-export.md §2), else keeps its own; its temporary records stay. One already in the group
    /// and alone in it is the blueprint's own copy, and stays as it is. A null group takes it out, keeping its records.
    /// </summary>
    public static void JoinGroup(IEnumerable<JsonObject> schedules, JsonObject mine, string? group, JsonObject? outside = null)
    {
        if (group is not null)
        {
            var source = schedules.FirstOrDefault(s => !ReferenceEquals(s, mine) && Group(s) == group) ?? (Group(mine) == group ? null : outside);
            if (source is not null) CopyShared(source, mine);
        }
        SetGroup(mine, group);
    }

    /// <summary>
    /// The copy rule (§8): <paramref name="to"/> takes <paramref name="from"/>'s records that are not temporary and its
    /// interrupts; its own temporary records keep their places, clamped to its new length.
    /// </summary>
    public static void CopyShared(JsonObject from, JsonObject to)
    {
        var temporary = new List<(int Index, JsonObject Record)>();
        var theirs = List(to, Records);
        for (int i = 0; i < theirs.Count; i++)
            if (IsTemporary(theirs[i])) temporary.Add((i, (JsonObject)theirs[i].DeepClone()));
        var records = List(from, Records).Where(r => !IsTemporary(r)).Select(r => (JsonNode)r.DeepClone()).ToList();
        foreach (var (index, record) in temporary) records.Insert(Math.Min(index, records.Count), record);
        if (records.Count > 0) Put(to, Records, new JsonArray(records.ToArray()), ScheduleOrder);
        else to.Remove(Records);
        if (from[Interrupts] is JsonArray interrupts && interrupts.Count > 0) Put(to, Interrupts, interrupts.DeepClone(), ScheduleOrder);
        else to.Remove(Interrupts);
    }

    /// <summary>
    /// Settings paste (§9.3): the target takes the source's schedule whole (records, interrupts, group); a source with
    /// none clears the target's. Works on the target's own schedule from <see cref="ScheduleDraft.Edit"/>.
    /// </summary>
    public static void Paste(JsonObject? source, JsonObject target)
    {
        foreach (var key in target.Select(p => p.Key).ToList()) target.Remove(key);
        if (source is null) return;
        foreach (var (key, value) in source) target[key] = value?.DeepClone();
    }

    /// <summary>Removes empty lists (records, interrupts) the editing left in a schedule.</summary>
    internal static void Tidy(JsonObject schedule)
    {
        foreach (var key in new[] { Records, Interrupts })
            if (schedule[key] is JsonArray { Count: 0 }) schedule.Remove(key);
    }

    // ---- Writing in the game's key order ----

    private static string[] OrderFor(string key) => key switch
    {
        Records or Interrupts => ScheduleOrder,
        WaitConditions => RecordOrder,
        Conditions or Targets => InterruptOrder,
        _ => [],
    };

    /// <summary>Sets <paramref name="key"/>, keeping its place when present, else inserting it where <paramref name="order"/> puts it.</summary>
    private static void Put(JsonObject o, string key, JsonNode? value, string[] order)
    {
        if (o.ContainsKey(key))
        {
            o[key] = value;
            return;
        }
        int rank = System.Array.IndexOf(order, key);
        int at = o.Count;
        if (rank >= 0)
            for (int i = 0; i < o.Count; i++)
            {
                int r = System.Array.IndexOf(order, o.GetAt(i).Key);
                if (r > rank) { at = i; break; }
            }
        o.Insert(at, key, value);
    }

    private static string? Str(JsonNode? node) => node is JsonValue v && v.TryGetValue(out string? s) ? s : null;
}
