using System.Text.Json;
using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.Library;

/// <summary>
/// What the library holds, read in the background (docs/mod-support.md §5.1): for every blueprint file, how many of each
/// building it has and every building with <c>tags</c>, in full; and for the library's search (docs/library-search.md
/// §8), its description and, in a book string, the label and description of every item inside it. Kept in <c>learned.json</c> with each file's write time,
/// so the library is read in full only once; a refresh reads again only what changed. An index is a snapshot: a
/// refresh returns a new one, so the window can keep using the old one meanwhile.
/// </summary>
public sealed class LibraryIndex
{
    /// <summary>
    /// The index's format. An index of another format is thrown away and rebuilt (2: descriptions and books' items;
    /// 3: station names, train groups and interrupts, for the schedule editor, docs/m5-schedules.md §5.1, §7.1, §8).
    /// </summary>
    public const int Format = 3;

    /// <summary>One interrupt in a blueprint's <c>schedules</c>: whether a hub's (a platform's) or a train's, and the interrupt.</summary>
    public sealed record LearnedInterrupt(bool Platform, JsonObject Interrupt)
    {
        public string Name => Interrupt["name"] is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() : "";
    }

    /// <summary>One building with tags: its name and its <c>tags</c>.</summary>
    public sealed record Tagged(string Name, JsonObject Tags);

    /// <summary>
    /// One item inside a book string: its place as the chain of slot indexes from the outer book, the labels of the
    /// books it sits in below the outer one (<paramref name="Trail"/>), its own label and description.
    /// </summary>
    public sealed record InnerEntry(IReadOnlyList<int> Place, IReadOnlyList<string> Trail, string? Label, string? Description);

    /// <summary>
    /// One file: its write time (UTC ticks), its buildings by name, those of them with tags, its description, and for a
    /// book string the items inside it, depth first.
    /// </summary>
    public sealed record FileEntry(long WriteTime, IReadOnlyDictionary<string, int> Names, IReadOnlyList<Tagged> Tagged,
        string? Description = null, IReadOnlyList<InnerEntry>? Inner = null, IReadOnlyList<string>? StationNames = null,
        IReadOnlyList<string>? GroupNames = null, IReadOnlyList<LearnedInterrupt>? InterruptList = null)
    {
        public IReadOnlyList<InnerEntry> Items => Inner ?? [];
        /// <summary>Its train stops' station names, each once, in the order first found.</summary>
        public IReadOnlyList<string> Stations => StationNames ?? [];
        /// <summary>Its trains' schedule groups, each once.</summary>
        public IReadOnlyList<string> Groups => GroupNames ?? [];
        /// <summary>Its schedules' interrupts, the first of each name and kind.</summary>
        public IReadOnlyList<LearnedInterrupt> Interrupts => InterruptList ?? [];
    }

    public IReadOnlyDictionary<string, FileEntry> Files { get; }

    public LibraryIndex(IReadOnlyDictionary<string, FileEntry> files) => Files = files;

    public static LibraryIndex Empty { get; } = new(new Dictionary<string, FileEntry>(StringComparer.OrdinalIgnoreCase));

    // ---- Refresh ----

    /// <summary>
    /// The index of the library at <paramref name="root"/>: files whose write time is unchanged keep their entry, the
    /// rest are read again; files gone (deleted, moved, renamed, or outside this library) lose theirs. A file that
    /// can't be read counts as holding nothing. <paramref name="changed"/> says whether anything differs from the old.
    /// </summary>
    public static LibraryIndex Refresh(LibraryIndex old, string root, out bool changed)
    {
        var files = new Dictionary<string, FileEntry>(StringComparer.OrdinalIgnoreCase);
        changed = false;
        IEnumerable<string> paths;
        try { paths = Directory.EnumerateFiles(root, "*" + Library.BlueprintExtension, SearchOption.AllDirectories).ToList(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { paths = []; }
        foreach (string path in paths)
        {
            long time;
            try { time = File.GetLastWriteTimeUtc(path).Ticks; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
            if (old.Files.TryGetValue(path, out var entry) && entry.WriteTime == time)
            {
                files[path] = entry;
                continue;
            }
            files[path] = ReadFile(path, time);
            changed = true;
        }
        if (files.Count != old.Files.Count) changed = true;
        return new LibraryIndex(files);
    }

    /// <summary>A file's entry: every entity list in it, books' too, counted.</summary>
    public static FileEntry ReadFile(string path, long time)
    {
        try { return Entry(BlueprintString.Decode(File.ReadAllText(path)), time); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException or JsonException or InvalidDataException)
        {
            return new FileEntry(time, new Dictionary<string, int>(), []);
        }
    }

    /// <summary>The entry for a decoded blueprint string.</summary>
    public static FileEntry Entry(JsonNode? root, long time)
    {
        var names = new Dictionary<string, int>(StringComparer.Ordinal);
        var tagged = new List<Tagged>();
        var stations = new List<string>();
        var groups = new List<string>();
        var interrupts = new List<LearnedInterrupt>();
        void Walk(JsonNode? node)
        {
            switch (node)
            {
                case JsonObject o:
                    var hubs = new HashSet<int>();
                    if (o["entities"] is JsonArray entities)
                        foreach (var e in entities)
                        {
                            if (e is not JsonObject entity || entity["name"] is not JsonValue v || v.GetValueKind() != JsonValueKind.String) continue;
                            string name = v.GetValue<string>();
                            names[name] = names.GetValueOrDefault(name) + 1;
                            if (entity["tags"] is JsonObject tags) tagged.Add(new Tagged(name, (JsonObject)tags.DeepClone()));
                            // Only train stops write `station`; a hub owns a platform's schedule (the index knows no prototypes).
                            if (Text(entity["station"]) is { } station && !stations.Contains(station)) stations.Add(station);
                            if (name == "space-platform-hub" && entity["entity_number"] is JsonValue nv && nv.TryGetValue(out int number)) hubs.Add(number);
                        }
                    if (o["schedules"] is JsonArray schedules)
                        foreach (var item in schedules.OfType<JsonObject>())
                        {
                            bool platform = item["locomotives"] is JsonArray owners
                                && owners.Any(n => n is JsonValue nv && nv.TryGetValue(out int number) && hubs.Contains(number));
                            if (item["schedule"] is not JsonObject schedule) continue;
                            if (!platform && Text(schedule["group"]) is { } group && !groups.Contains(group)) groups.Add(group);
                            if (schedule["interrupts"] is JsonArray list)
                                foreach (var interrupt in list.OfType<JsonObject>())
                                {
                                    var learned = new LearnedInterrupt(platform, (JsonObject)interrupt.DeepClone());
                                    if (learned.Name.Length > 0 && !interrupts.Any(i => i.Platform == platform && i.Name == learned.Name)) interrupts.Add(learned);
                                }
                        }
                    foreach (var (key, child) in o)
                        if (key is not ("entities" or "schedules")) Walk(child);
                    break;
                case JsonArray a:
                    foreach (var child in a) Walk(child);
                    break;
            }
        }
        Walk(root);
        var (description, inner) = Described(root);
        return new FileEntry(time, names, tagged, description, inner,
            stations.Count > 0 ? stations : null, groups.Count > 0 ? groups : null, interrupts.Count > 0 ? interrupts : null);
    }

    /// <summary>The kinds of library item a string can hold, by their key.</summary>
    private static readonly string[] Kinds = ["blueprint", "blueprint_book", "deconstruction_planner", "upgrade_planner"];

    /// <summary>
    /// The item an object holds (its kind's key and object) and that item's label and description. A planner keeps its
    /// description in <c>settings</c>; the others at the top of the item.
    /// </summary>
    private static (string? Kind, JsonObject? Item, string? Label, string? Description) ItemOf(JsonNode? node)
    {
        if (node is not JsonObject o) return (null, null, null, null);
        foreach (string kind in Kinds)
        {
            if (o[kind] is not JsonObject item) continue;
            string? label = Text(item["label"]);
            string? description = kind.EndsWith("_planner") ? Text(item["settings"]?["description"]) ?? Text(item["description"]) : Text(item["description"]);
            return (kind, item, label, description);
        }
        return (null, null, null, null);
    }

    private static string? Text(JsonNode? node) =>
        node is JsonValue v && v.GetValueKind() == JsonValueKind.String && v.GetValue<string>() is { Length: > 0 } s ? s : null;

    /// <summary>A string's description, and for a book every item inside it, depth first, nested books included.</summary>
    public static (string? Description, IReadOnlyList<InnerEntry>? Inner) Described(JsonNode? root)
    {
        var (kind, item, _, description) = ItemOf(root);
        if (kind != "blueprint_book") return (description, null);
        var inner = new List<InnerEntry>();
        void Walk(JsonObject book, List<int> place, List<string> trail)
        {
            if (book["blueprints"] is not JsonArray slots) return;
            int position = 0;
            foreach (var slot in slots)
            {
                int index = slot is JsonObject so && so["index"] is JsonValue iv && iv.GetValueKind() == JsonValueKind.Number ? iv.GetValue<int>() : position;
                position++;
                var (k, it, label, desc) = ItemOf(slot);
                if (k is null) continue;
                List<int> at = [.. place, index];
                inner.Add(new InnerEntry(at, trail.ToList(), label, desc));
                if (k == "blueprint_book") Walk(it!, at, [.. trail, label ?? ""]);
            }
        }
        Walk(item!, [], []);
        return (description, inner);
    }

    // ---- learned.json ----

    /// <summary>The index kept at <paramref name="path"/>; empty when there is none, it can't be read, or it is of another format.</summary>
    public static LibraryIndex Load(string path)
    {
        try
        {
            if (!File.Exists(path) || JsonNode.Parse(File.ReadAllText(path)) is not JsonObject root) return Empty;
            if (root["format"]?.GetValue<int>() != Format || root["files"] is not JsonObject list) return Empty;
            var files = new Dictionary<string, FileEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var (file, node) in list)
            {
                if (node is not JsonObject f) continue;
                var names = new Dictionary<string, int>(StringComparer.Ordinal);
                if (f["names"] is JsonObject n)
                    foreach (var (name, count) in n) names[name] = count!.GetValue<int>();
                var tagged = new List<Tagged>();
                if (f["tagged"] is JsonArray t)
                    foreach (var item in t)
                        if (item?["name"]?.GetValue<string>() is { } name && item["tags"] is JsonObject tags)
                            tagged.Add(new Tagged(name, (JsonObject)tags.DeepClone()));
                List<InnerEntry>? inner = null;
                if (f["inner"] is JsonArray items)
                {
                    inner = [];
                    foreach (var item in items)
                    {
                        if (item is not JsonObject i) continue;
                        var place = (i["place"] as JsonArray ?? []).Select(x => x!.GetValue<int>()).ToList();
                        var trail = (i["trail"] as JsonArray ?? []).Select(x => x!.GetValue<string>()).ToList();
                        inner.Add(new InnerEntry(place, trail, i["label"]?.GetValue<string>(), i["description"]?.GetValue<string>()));
                    }
                }
                var stations = (f["stations"] as JsonArray)?.Select(x => x!.GetValue<string>()).ToList();
                var groups = (f["groups"] as JsonArray)?.Select(x => x!.GetValue<string>()).ToList();
                var interrupts = (f["interrupts"] as JsonArray)?.OfType<JsonObject>()
                    .Select(i => new LearnedInterrupt(i["platform"]?.GetValue<bool>() == true, (JsonObject)i["interrupt"]!.DeepClone())).ToList();
                files[file] = new FileEntry(f["time"]!.GetValue<long>(), names, tagged, f["description"]?.GetValue<string>(), inner,
                    stations, groups, interrupts);
            }
            return new LibraryIndex(files);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or FormatException or NullReferenceException)
        {
            return Empty;
        }
    }

    public void Save(string path)
    {
        var list = new JsonObject();
        foreach (var (file, entry) in Files.OrderBy(f => f.Key, StringComparer.OrdinalIgnoreCase))
        {
            var names = new JsonObject();
            foreach (var (name, count) in entry.Names.OrderBy(n => n.Key, StringComparer.Ordinal)) names[name] = count;
            var tagged = new JsonArray();
            foreach (var t in entry.Tagged) tagged.Add(new JsonObject { ["name"] = t.Name, ["tags"] = t.Tags.DeepClone() });
            var item = new JsonObject { ["time"] = entry.WriteTime, ["names"] = names, ["tagged"] = tagged };
            if (entry.Description is { } description) item["description"] = description;
            if (entry.Inner is { } inner)
            {
                var items = new JsonArray();
                foreach (var i in inner)
                {
                    var o = new JsonObject { ["place"] = new JsonArray([.. i.Place.Select(p => (JsonNode)p)]), ["trail"] = new JsonArray([.. i.Trail.Select(t => (JsonNode)t)]) };
                    if (i.Label is { } label) o["label"] = label;
                    if (i.Description is { } d) o["description"] = d;
                    items.Add(o);
                }
                item["inner"] = items;
            }
            if (entry.StationNames is { } stations) item["stations"] = new JsonArray([.. stations.Select(n => (JsonNode)n)]);
            if (entry.GroupNames is { } groups) item["groups"] = new JsonArray([.. groups.Select(n => (JsonNode)n)]);
            if (entry.InterruptList is { } interrupts)
                item["interrupts"] = new JsonArray([.. interrupts.Select(i => (JsonNode)new JsonObject { ["platform"] = i.Platform, ["interrupt"] = i.Interrupt.DeepClone() })]);
            list[file] = item;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Library.WriteAllTextSafely(path, new JsonObject { ["format"] = Format, ["files"] = list }.ToJsonString());
    }

    // ---- What is learned (§5.2) ----

    /// <summary>How many buildings of each name the library holds, and in how many blueprint files.</summary>
    public IReadOnlyDictionary<string, (int Buildings, int Files)> NameCounts()
    {
        var counts = new Dictionary<string, (int Buildings, int Files)>(StringComparer.Ordinal);
        foreach (var entry in Files.Values)
            foreach (var (name, n) in entry.Names)
            {
                var (b, f) = counts.GetValueOrDefault(name);
                counts[name] = (b + n, f + 1);
            }
        return counts;
    }

    /// <summary>The files in the library tree's order (by path), for "the first found" (m5-schedules §7.1).</summary>
    private IEnumerable<FileEntry> InTreeOrder => Files.OrderBy(f => f.Key, StringComparer.OrdinalIgnoreCase).Select(f => f.Value);

    /// <summary>Every train stop's station name in the library, each once.</summary>
    public IReadOnlyList<string> StationNames() => InTreeOrder.SelectMany(f => f.Stations).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>Every train schedule group in the library, each once.</summary>
    public IReadOnlyList<string> GroupNames() => InTreeOrder.SelectMany(f => f.Groups).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>The library's interrupts of one kind (a hub's or a train's), the first found of each name.</summary>
    public IReadOnlyList<LearnedInterrupt> Interrupts(bool platform)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        return InTreeOrder.SelectMany(f => f.Interrupts).Where(i => i.Platform == platform && seen.Add(i.Name)).ToList();
    }

    /// <summary>
    /// The fields learned under <c>tags</c> for buildings of one name: every path into nested objects (a list is a
    /// field of its own, not looked into), with the kinds, how often and the values seen.
    /// </summary>
    public IReadOnlyList<LearnedField> Learn(string building)
    {
        int of = Files.Values.Sum(f => f.Names.GetValueOrDefault(building));
        var fields = new Dictionary<string, FieldTally>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (var t in Files.Values.SelectMany(f => f.Tagged).Where(t => t.Name == building))
            Tally(t.Tags, ["tags"], fields, order);
        return order.Select(p => fields[p].Learned(p, Math.Max(of, fields[p].Seen))).ToList();
    }

    private static void Tally(JsonObject obj, List<string> path, Dictionary<string, FieldTally> fields, List<string> order)
    {
        foreach (var (key, value) in obj)
        {
            List<string> at = [.. path, key];
            string text = string.Join('.', at);
            if (!fields.TryGetValue(text, out var tally))
            {
                fields[text] = tally = new FieldTally(at);
                order.Add(text);
            }
            tally.Add(value);
            if (value is JsonObject child) Tally(child, at, fields, order);
        }
    }

    private sealed class FieldTally(List<string> segments)
    {
        public int Seen;
        private readonly HashSet<string> _kinds = [];
        private double? _min, _max;
        private int _numbers;
        private bool _allWhole = true;
        private readonly Dictionary<string, (int Count, JsonNode? Value)> _values = new(StringComparer.Ordinal);

        public void Add(JsonNode? value)
        {
            Seen++;
            string kind = KindOf(value);
            _kinds.Add(kind);
            if (kind == "number")
            {
                double d = value!.GetValue<double>();
                _min = _min is { } m ? Math.Min(m, d) : d;
                _max = _max is { } x ? Math.Max(x, d) : d;
                _numbers++;
                if (d != Math.Floor(d)) _allWhole = false;
            }
            string key = value?.ToJsonString() ?? "null";
            var (count, first) = _values.GetValueOrDefault(key);
            _values[key] = (count + 1, count == 0 ? value?.DeepClone() : first);
        }

        public LearnedField Learned(string path, int of)
        {
            var common = _values.OrderByDescending(v => v.Value.Count).ThenBy(v => v.Key, StringComparer.Ordinal).ToList();
            var hints = common.Where(v => v.Value.Value is JsonValue jv && jv.GetValueKind() is JsonValueKind.String or JsonValueKind.Number)
                .Take(5).Select(v => Cut(v.Value.Value!.GetValueKind() == JsonValueKind.String ? v.Value.Value.GetValue<string>() : v.Key)).ToList();
            return new LearnedField(path, segments, _kinds, Seen, of, _min, _max,
                Whole: _numbers >= 3 && _allWhole && _kinds.SetEquals(["number"]), hints, common.FirstOrDefault().Value.Value?.DeepClone());
        }

        private static string Cut(string s) => s.Length <= 200 ? s : s[..200] + "…";
    }

    /// <summary>A value's kind as learned: text, multiline (text with line breaks), boolean, number, object, list, null.</summary>
    public static string KindOf(JsonNode? value) => value?.GetValueKind() switch
    {
        JsonValueKind.String => value.GetValue<string>().AsSpan().IndexOfAny('\r', '\n') >= 0 ? "multiline" : "text",
        JsonValueKind.True or JsonValueKind.False => "boolean",
        JsonValueKind.Number => "number",
        JsonValueKind.Object => "object",
        JsonValueKind.Array => "list",
        _ => "null",
    };
}

/// <summary>
/// A field learned under <c>tags</c> (§5.2). <paramref name="Path"/> reads <c>tags.a.b</c>; <paramref name="Seen"/> is in
/// how many buildings it appears, <paramref name="Of"/> how many of that name the library holds. <paramref name="Whole"/>:
/// a number seen at least 3 times, always whole. <paramref name="Values"/>: up to five, the most common first, for hints;
/// <paramref name="Common"/>: the most common value in full, for Add field.
/// </summary>
public sealed record LearnedField(string Path, IReadOnlyList<string> Segments, IReadOnlySet<string> Kinds, int Seen, int Of,
    double? Min, double? Max, bool Whole, IReadOnlyList<string> Values, JsonNode? Common)
{
    /// <summary>The path of the object the field sits in, such as <c>tags</c>.</summary>
    public string Parent => string.Join('.', Segments.Take(Segments.Count - 1));

    public string Key => Segments[^1];
}
