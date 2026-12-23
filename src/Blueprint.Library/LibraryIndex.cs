using System.Text.Json;
using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.Library;

/// <summary>
/// What the library holds, read in the background (docs/mod-support.md §5.1): for every blueprint file, how many of each
/// building it has and every building with <c>tags</c>, in full. Kept in <c>learned.json</c> with each file's write time,
/// so the library is read in full only once; a refresh reads again only what changed. An index is a snapshot: a
/// refresh returns a new one, so the window can keep using the old one meanwhile.
/// </summary>
public sealed class LibraryIndex
{
    /// <summary>The index's format. An index of another format is thrown away and rebuilt.</summary>
    public const int Format = 1;

    /// <summary>One building with tags: its name and its <c>tags</c>.</summary>
    public sealed record Tagged(string Name, JsonObject Tags);

    /// <summary>One file: its write time (UTC ticks), its buildings by name, those of them with tags.</summary>
    public sealed record FileEntry(long WriteTime, IReadOnlyDictionary<string, int> Names, IReadOnlyList<Tagged> Tagged);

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
        void Walk(JsonNode? node)
        {
            switch (node)
            {
                case JsonObject o:
                    if (o["entities"] is JsonArray entities)
                        foreach (var e in entities)
                        {
                            if (e is not JsonObject entity || entity["name"] is not JsonValue v || v.GetValueKind() != JsonValueKind.String) continue;
                            string name = v.GetValue<string>();
                            names[name] = names.GetValueOrDefault(name) + 1;
                            if (entity["tags"] is JsonObject tags) tagged.Add(new Tagged(name, (JsonObject)tags.DeepClone()));
                        }
                    foreach (var (key, child) in o)
                        if (key != "entities") Walk(child);
                    break;
                case JsonArray a:
                    foreach (var child in a) Walk(child);
                    break;
            }
        }
        Walk(root);
        return new FileEntry(time, names, tagged);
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
                files[file] = new FileEntry(f["time"]!.GetValue<long>(), names, tagged);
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
            list[file] = new JsonObject { ["time"] = entry.WriteTime, ["names"] = names, ["tagged"] = tagged };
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
