using System.Globalization;
using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>
/// One request in a section (<c>BlueprintLogisticFilter</c>): an item, its quality and comparator (both null for
/// any quality), a minimum and an optional maximum, and the planet it is imported from; on the hub also the custom
/// minimum payload (<c>minimum_delivery_count</c>, null when absent) and where it comes from (<c>request_from</c>:
/// null for the planet, the default, else "platforms" or "all").
/// </summary>
public sealed record RequestFilter(int Index, string Name, string? Quality, string? Comparator, int Count, int? MaxCount, string? ImportFrom,
    int? MinimumDelivery = null, string? RequestFrom = null, string Type = "item")
{
    public static RequestFilter? Read(JsonNode? node)
    {
        if (node is not JsonObject o || o["name"] is not JsonValue n || !n.TryGetValue(out string? name)) return null;
        return new RequestFilter(Requests.Int(o["index"]) ?? 1, name, Requests.Str(o["quality"]), Requests.Str(o["comparator"]),
            Requests.Int(o["count"]) ?? 0, Requests.Int(o["max_count"]), Requests.Str(o["import_from"]),
            Requests.Int(o["minimum_delivery_count"]), Requests.Str(o["request_from"]), Requests.Str(o["type"]) ?? "item");
    }
}

/// <summary>
/// The hub's fields of a request, written by "Set orbital request" (m4-design-space §3): the custom minimum payload
/// (null: not written), the planet it is imported from, and <c>request_from</c> (null or "planet": not written).
/// </summary>
public sealed record OrbitalFields(int? MinimumDelivery, string? ImportFrom, string? RequestFrom);

/// <summary>A section as the window shows it: its place in the list, group, multiplier, whether active, and its requests by slot.</summary>
public sealed record RequestSection(int Position, string? Group, double Multiplier, bool Active, IReadOnlyDictionary<int, RequestFilter> Filters);

/// <summary>
/// A building's logistic sections (m4-design §4.7): <c>request_filters.sections</c> on requester and buffer chests,
/// the storage chest, the roboport, the landing pad and the hub; <c>control_behavior.sections.sections</c> on the
/// constant combinator (its group names are shared with the others). Written in the shape of the game's own export
/// (§7 B3): fields at their defaults left out, keys the designer doesn't know kept, and nothing written by an edit
/// that changes nothing. Sections are addressed by their place in the list, from 0.
/// </summary>
public static class Requests
{
    private static readonly string[] FilterOrder =
        ["index", "type", "name", "quality", "comparator", "count", "max_count", "minimum_delivery_count", "import_from", "request_from"];

    /// <summary>The sections of a building, or null when it has none.</summary>
    public static JsonArray? Sections(JsonObject entity) =>
        entity["request_filters"] is JsonObject rf && rf["sections"] is JsonArray a ? a
        : entity["control_behavior"] is JsonObject cb && cb["sections"] is JsonObject s && s["sections"] is JsonArray c ? c
        : null;

    /// <summary>The sections as the window shows them.</summary>
    public static IReadOnlyList<RequestSection> Read(JsonObject entity)
    {
        var list = new List<RequestSection>();
        if (Sections(entity) is not { } sections) return list;
        for (int i = 0; i < sections.Count; i++)
        {
            if (sections[i] is not JsonObject s) continue;
            var filters = new Dictionary<int, RequestFilter>();
            if (s["filters"] is JsonArray fs)
                foreach (var f in fs)
                    if (RequestFilter.Read(f) is { } filter) filters[filter.Index] = filter;
            list.Add(new RequestSection(i, Str(s["group"]), Double(s["multiplier"]) ?? 1, s["active"] is not JsonValue a || !a.TryGetValue(out bool on) || on, filters));
        }
        return list;
    }

    /// <summary>A flag beside the sections (<c>trash_not_requested</c>, <c>request_from_buffers</c>): false by default and written only when true.</summary>
    public static bool Flag(JsonObject entity, string key) =>
        entity["request_filters"] is JsonObject rf && rf[key] is JsonValue v && v.TryGetValue(out bool b) && b;

    public static void SetFlag(JsonObject entity, string key, bool value)
    {
        if (value)
        {
            RequestFilters(entity)[key] = true;
            EnabledLast(entity);
        }
        else if (entity["request_filters"] is JsonObject rf)
        {
            rf.Remove(key);
            Tidy(entity);
        }
    }

    /// <summary>
    /// A vehicle's "Vehicle logistics" (docs/vehicles.md §8.4): <c>request_filters.enabled</c>, true by default and
    /// written only when false, the opposite of the other flags.
    /// </summary>
    public static bool Enabled(JsonObject entity) =>
        entity["request_filters"] is not JsonObject rf || rf["enabled"] is not JsonValue v || !v.TryGetValue(out bool b) || b;

    /// <summary>Sets it; <c>enabled</c> always goes last in <c>request_filters</c>, as the game writes it whichever was set first.</summary>
    public static void SetEnabled(JsonObject entity, bool enabled)
    {
        if (!enabled)
        {
            RequestFilters(entity)["enabled"] = false;
            EnabledLast(entity);
        }
        else if (entity["request_filters"] is JsonObject rf)
        {
            rf.Remove("enabled");
            Tidy(entity);
        }
    }

    /// <summary>Moves <c>enabled</c> to the end of <c>request_filters</c> (after sections and trash_not_requested, the export run).</summary>
    private static void EnabledLast(JsonObject entity)
    {
        if (entity["request_filters"] is not JsonObject rf || !rf.ContainsKey("enabled") || rf.IndexOf("enabled") == rf.Count - 1) return;
        var node = rf["enabled"]?.DeepClone();
        rf.Remove("enabled");
        rf["enabled"] = node;
    }

    /// <summary>
    /// Sets a request in a slot. Only an edit writes: the same request again changes nothing. A filter already in
    /// the slot is edited in place, keeping its other keys; its <c>import_from</c> is kept while the item is the
    /// same (absent stays absent), else <paramref name="importFrom"/> (the new item's default; null for a constant
    /// combinator's signal, which has none). With no section yet (an older blueprint),
    /// the first is made. <paramref name="orbital"/>, from the hub's editor, sets its import planet, minimum payload
    /// and <c>request_from</c> as given. <paramref name="type"/> is a constant combinator's signal type ("virtual",
    /// "fluid", ...), written as the game writes it; null or "item" writes none.
    /// </summary>
    public static void SetFilter(JsonObject entity, int position, int slot, string name, string? quality, string? comparator,
        int count, int? maxCount, string? importFrom, OrbitalFields? orbital = null, string? type = null)
    {
        type = type is null or "item" ? null : type;
        string? requestFrom = orbital?.RequestFrom is null or "planet" ? null : orbital.RequestFrom;
        var section = Section(entity, position, create: true)!;
        var filters = section["filters"] as JsonArray;
        var old = filters?.OfType<JsonObject>().FirstOrDefault(f => Int(f["index"]) == slot);
        if (old is not null && RequestFilter.Read(old) is { } was && was.Name == name && was.Type == (type ?? "item") && was.Quality == quality
            && was.Comparator == comparator && was.Count == count && was.MaxCount == maxCount
            && (orbital is null || was.MinimumDelivery == orbital.MinimumDelivery && was.ImportFrom == orbital.ImportFrom && was.RequestFrom == requestFrom))
            return;
        bool sameItem = old is not null && Str(old["name"]) == name && Str(old["type"]) == type;
        var filter = old ?? new JsonObject();
        var kept = filter.Select(p => (p.Key, Node: p.Value?.DeepClone())).ToDictionary(p => p.Key, p => p.Node);
        string? import = orbital is not null ? orbital.ImportFrom : sameItem ? Str(filter["import_from"]) : importFrom;
        var values = new Dictionary<string, JsonNode?>(kept)
        {
            ["index"] = slot, ["name"] = name, ["count"] = count,
        };
        values.Remove("import_from");
        if (import is not null) values["import_from"] = import;
        values.Remove("type");
        if (type is not null) values["type"] = type;
        values.Remove("quality");
        values.Remove("comparator");
        values.Remove("max_count");
        if (quality is not null) values["quality"] = quality;
        if (comparator is not null) values["comparator"] = comparator;
        if (maxCount is { } max) values["max_count"] = max;
        if (orbital is not null)
        {
            values.Remove("minimum_delivery_count");
            values.Remove("request_from");
            if (orbital.MinimumDelivery is { } least) values["minimum_delivery_count"] = least;
            if (requestFrom is not null) values["request_from"] = requestFrom;
        }
        // The game's key order (the user's book): index, type, name, quality, comparator, count, max_count, the
        // pad's and hub's fields, import_from; keys the designer doesn't know follow, as they came.
        filter.Clear();
        foreach (var key in FilterOrder)
            if (values.Remove(key, out var node)) filter[key] = node;
        foreach (var (key, node) in kept)
            if (values.Remove(key, out var n)) filter[key] = n;
        if (old is null)
        {
            if (filters is null)
            {
                filters = [];
                PutFilters(section, filters);
            }
            int at = 0;
            while (at < filters.Count && Int(filters[at]?["index"]) is { } i && i < slot) at++;
            filters.Insert(at, filter);
        }
    }

    /// <summary>Clears a slot; a section left with no requests keeps only its other fields (<c>{ index: 1 }</c>).</summary>
    public static void ClearFilter(JsonObject entity, int position, int slot)
    {
        if (Section(entity, position, create: false) is not { } section || section["filters"] is not JsonArray filters) return;
        for (int k = filters.Count - 1; k >= 0; k--)
            if (Int(filters[k]?["index"]) == slot) filters.RemoveAt(k);
        if (filters.Count == 0) section.Remove("filters");
    }

    /// <summary>A constant combinator's sections list (<c>control_behavior.sections.sections</c>), made where missing, so edits go there.</summary>
    public static void CombinatorSections(JsonObject entity)
    {
        if (entity["control_behavior"] is not JsonObject cb) entity["control_behavior"] = cb = new JsonObject();
        if (cb["sections"] is not JsonObject s) cb["sections"] = s = new JsonObject();
        if (s["sections"] is not JsonArray) s["sections"] = new JsonArray();
    }

    /// <summary>"Add section": <c>{ index: N }</c> after the last.</summary>
    public static void AddSection(JsonObject entity)
    {
        var sections = SectionList(entity);
        sections.Add(new JsonObject { ["index"] = sections.Count + 1 });
    }

    /// <summary>
    /// Deletes a section and numbers the rest from 1, in order. With none left, <c>sections</c> is left out, and
    /// <c>request_filters</c> too when nothing else is in it (the game's export of 2026-12-23).
    /// </summary>
    public static void DeleteSection(JsonObject entity, int position)
    {
        if (Sections(entity) is not { } sections || position < 0 || position >= sections.Count) return;
        sections.RemoveAt(position);
        for (int i = 0; i < sections.Count; i++)
            if (sections[i] is JsonObject s) s["index"] = i + 1;
        if (sections.Count == 0)
        {
            if (entity["request_filters"] is JsonObject rf) rf.Remove("sections");
            else if (entity["control_behavior"] is JsonObject cb && cb["sections"] is JsonObject cs) cs.Remove("sections");
            Tidy(entity);
        }
    }

    /// <summary>The section's checkbox: <c>active</c>, true by default and then left out.</summary>
    public static void SetActive(JsonObject entity, int position, bool active)
    {
        if (Section(entity, position, create: true) is not { } s) return;
        if (active) s.Remove("active");
        else s["active"] = false;
    }

    /// <summary>
    /// The section's group and multiplier (Change logistic group): no name takes the group off; a multiplier of 1
    /// is left out. The game's key order: index, filters, group, multiplier, active.
    /// </summary>
    public static void SetGroup(JsonObject entity, int position, string? group, double multiplier)
    {
        if (Section(entity, position, create: true) is not { } s) return;
        var copy = s.Where(p => p.Key is not ("group" or "multiplier")).Select(p => (p.Key, Node: p.Value?.DeepClone())).ToList();
        s.Clear();
        foreach (var (key, node) in copy.Where(c => c.Key is "index" or "filters")) s[key] = node;
        if (!string.IsNullOrEmpty(group)) s["group"] = group;
        if (multiplier != 1) s["multiplier"] = multiplier == Math.Floor(multiplier) && Math.Abs(multiplier) < int.MaxValue ? (int)multiplier : multiplier;
        foreach (var (key, node) in copy.Where(c => c.Key is not ("index" or "filters"))) s[key] = node;
    }

    /// <summary>Puts a copy of <paramref name="filters"/> in a section (joining a group, or a grouped section's edit carried to the others).</summary>
    public static void SetFilters(JsonObject entity, int position, JsonArray? filters)
    {
        if (Section(entity, position, create: true) is not { } s) return;
        if (filters is null || filters.Count == 0) s.Remove("filters");
        else PutFilters(s, (JsonArray)filters.DeepClone());
    }

    /// <summary>Puts a filters list in a section right after its index, where the game writes it.</summary>
    private static void PutFilters(JsonObject section, JsonArray filters)
    {
        var copy = section.Where(p => p.Key != "filters").Select(p => (p.Key, Node: p.Value?.DeepClone())).ToList();
        section.Clear();
        bool put = false;
        foreach (var (key, node) in copy)
        {
            section[key] = node;
            if (key == "index")
            {
                section["filters"] = filters;
                put = true;
            }
        }
        if (!put) section["filters"] = filters;
    }

    /// <summary>The filters of a section, as stored (null when it has none).</summary>
    public static JsonArray? FiltersOf(JsonObject entity, int position) =>
        Sections(entity) is { } a && position >= 0 && position < a.Count && a[position] is JsonObject s ? s["filters"] as JsonArray : null;

    /// <summary>
    /// The requests a section takes on joining a group (docs/world-export.md §2): those of the first other section of
    /// the given buildings with that name, else <paramref name="outside"/> (the group in the user's save). Empty clears
    /// the section's. Null keeps them: a new group, or one it is already in and alone in, so that Enter on an unchanged
    /// name takes nothing from the save. The buildings must be of the group's kind, see <see cref="InGroup"/>.
    /// </summary>
    public static JsonArray? JoinFilters(IEnumerable<JsonObject> entities, JsonObject entity, int position, string? group, JsonArray? outside = null)
    {
        if (string.IsNullOrEmpty(group)) return null;
        var source = InGroup(entities, group).FirstOrDefault(s => !(s.Entity == entity && s.Position == position));
        if (source.Entity is not null) return FiltersOf(source.Entity, source.Position)?.DeepClone() as JsonArray ?? [];
        bool already = Sections(entity) is { } own && position >= 0 && position < own.Count && own[position] is JsonObject s && Str(s["group"]) == group;
        return already ? null : outside?.DeepClone() as JsonArray;
    }

    /// <summary>
    /// Every section of the given buildings with that group name, in building order, then section order. The game keeps
    /// roboports' groups apart from all others', so the caller gives buildings of one kind only.
    /// </summary>
    public static IEnumerable<(JsonObject Entity, int Position)> InGroup(IEnumerable<JsonObject> entities, string group)
    {
        foreach (var e in entities)
            if (Sections(e) is { } sections)
                for (int i = 0; i < sections.Count; i++)
                    if (sections[i] is JsonObject s && Str(s["group"]) == group) yield return (e, i);
    }

    /// <summary>The group names among the buildings (of one kind, as <see cref="InGroup"/>), each with the number of sections that have it, in first-seen order.</summary>
    public static IReadOnlyList<(string Name, int Count)> Groups(IEnumerable<JsonObject> entities)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (var e in entities)
            if (Sections(e) is { } sections)
                foreach (var s in sections.OfType<JsonObject>())
                    if (Str(s["group"]) is { Length: > 0 } g)
                    {
                        if (!counts.ContainsKey(g)) order.Add(g);
                        counts[g] = counts.GetValueOrDefault(g) + 1;
                    }
        return order.Select(g => (g, counts[g])).ToList();
    }

    /// <summary>The multiplier as the section header shows it: a whole number as is, a fraction with two decimals ("1.50").</summary>
    public static string MultiplierText(double multiplier) =>
        multiplier == Math.Floor(multiplier) ? multiplier.ToString("0", CultureInfo.InvariantCulture) : multiplier.ToString("0.00", CultureInfo.InvariantCulture);

    // ---- Helpers ----

    private static JsonObject RequestFilters(JsonObject entity)
    {
        if (entity["request_filters"] is JsonObject rf) return rf;
        var made = new JsonObject();
        entity["request_filters"] = made;
        return made;
    }

    /// <summary>The list to add to: the combinator's where it has one, else <c>request_filters.sections</c>, made if need be.</summary>
    private static JsonArray SectionList(JsonObject entity)
    {
        if (Sections(entity) is { } existing) return existing;
        var rf = RequestFilters(entity);
        var made = new JsonArray();
        // sections come first in request_filters, as the game writes them
        var rest = rf.Select(p => (p.Key, Node: p.Value?.DeepClone())).ToList();
        rf.Clear();
        rf["sections"] = made;
        foreach (var (key, node) in rest) rf[key] = node;
        return made;
    }

    private static JsonObject? Section(JsonObject entity, int position, bool create)
    {
        var sections = create ? SectionList(entity) : Sections(entity);
        if (sections is null || position < 0) return null;
        while (create && sections.Count <= position) sections.Add(new JsonObject { ["index"] = sections.Count + 1 });
        return position < sections.Count ? sections[position] as JsonObject : null;
    }

    /// <summary>Leaves out a <c>request_filters</c> with nothing in it, as a new building has none.</summary>
    private static void Tidy(JsonObject entity)
    {
        if (entity["request_filters"] is JsonObject { Count: 0 }) entity.Remove("request_filters");
    }

    internal static string? Str(JsonNode? node) => node is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    internal static int? Int(JsonNode? node) =>
        node is JsonValue v ? v.TryGetValue(out int i) ? i : v.TryGetValue(out double d) ? (int)d : null : null;

    private static double? Double(JsonNode? node) => node is JsonValue v && v.TryGetValue(out double d) ? d : null;
}
