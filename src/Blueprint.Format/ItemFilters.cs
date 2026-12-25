using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>
/// One item filter as the game reads it (docs/quality-filters.md §4): an item (null for a quality-only filter), a quality
/// (null for Any quality) and a comparator (null exactly when the quality is: Any quality has none; otherwise one of
/// <c>= &gt; &lt; ≥ ≤ ≠</c>, the ASCII forms read as these).
/// </summary>
public readonly record struct ItemFilter(string? Name, string? Quality, string? Comparator)
{
    /// <summary>A filter of this item at this quality with "=", or at Any quality when the quality is null.</summary>
    public static ItemFilter Of(string? name, string? quality, string? comparator = null) =>
        new(name, quality, quality is null ? null : ItemFilters.Normalize(comparator ?? "="));

    public bool AnyQuality => Quality is null;
    public bool QualityOnly => Name is null;
}

/// <summary>What a filter's slot and alt mode draw beside its item (§5's mark rule): the comparator, when drawn, and
/// the quality whose mark is drawn (normal included), or the any-quality mark.</summary>
public readonly record struct FilterMarks(string? Comparator, string? Quality, bool AnyQuality);

/// <summary>
/// Item filters (docs/quality-filters.md): the inserter's <c>filters</c>, the splitter's <c>filter</c>, a cargo wagon's
/// <c>inventory.filters</c> and a deconstruction planner's <c>entity_filters</c>, read by the API's rules and written
/// as the game writes them, keeping the keys the designer doesn't set in place.
/// </summary>
public static class ItemFilters
{
    /// <summary>The keys this class sets; every other key of a filter object is kept as it is.</summary>
    private static readonly string[] Managed = ["name", "quality", "comparator"];

    /// <summary>Key orders as the game writes them.</summary>
    public static readonly string[] Indexed = ["index", "name", "quality", "comparator"];
    public static readonly string[] Single = ["name", "quality", "comparator"];
    /// <summary>The deconstruction planner's: {name, index} at Any quality, {name, quality, comparator, index} with a quality
    /// (the game's export, tools/quality-filters-check, 2026-12-25).</summary>
    public static readonly string[] Deconstruction = ["name", "quality", "comparator", "index"];

    /// <summary>The ASCII comparators as the symbols the game shows.</summary>
    public static string Normalize(string comparator) => comparator switch
    {
        ">=" => "≥",
        "<=" => "≤",
        "!=" => "≠",
        _ => comparator,
    };

    /// <summary>
    /// A filter as the game reads it: a bare string is that item, normal, "="; in an object, no quality means Any
    /// quality whatever the comparator says, a quality with no comparator means "=", no name a quality-only filter.
    /// Null when the node is no filter (null, or an object naming neither an item nor a quality).
    /// </summary>
    public static ItemFilter? Read(JsonNode? node)
    {
        if (node is JsonValue v && v.TryGetValue(out string? bare) && bare.Length > 0) return new ItemFilter(bare, "normal", "=");
        if (node is not JsonObject o) return null;
        string? name = Str(o["name"]), quality = Str(o["quality"]);
        if (name is null && quality is null) return null;
        return new ItemFilter(name, quality, quality is null ? null : Normalize(Str(o["comparator"]) ?? "="));
    }

    /// <summary>A sparse list of filters with an <c>index</c> each, by index; entries that are no filter are skipped.</summary>
    public static SortedDictionary<int, ItemFilter> ReadList(JsonNode? list)
    {
        var result = new SortedDictionary<int, ItemFilter>();
        if (list is not JsonArray array) return result;
        foreach (var node in array)
            if (node is JsonObject o && Int(o["index"]) is int index && Read(o) is { } filter) result[index] = filter;
        return result;
    }

    /// <summary>
    /// Writes a filter into its object: <c>name</c> (left out for a quality-only filter), then <c>quality</c> and
    /// <c>comparator</c>, both always written, normal and "=" included, and neither at Any quality. The object's other
    /// keys stay where they were; the keys set here go where <paramref name="order"/> puts them among those present.
    /// </summary>
    public static void Set(JsonObject filter, ItemFilter value, string[] order)
    {
        var values = new Dictionary<string, JsonNode?>();
        if (value.Name is { } name) values["name"] = name;
        if (value.Quality is { } quality)
        {
            values["quality"] = quality;
            values["comparator"] = Normalize(value.Comparator ?? "=");
        }
        // Keys already there keep their places (with the new value, or go when the filter no longer has them).
        var keys = filter.Where(kv => !Managed.Contains(kv.Key) || values.ContainsKey(kv.Key))
            .Select(kv => (kv.Key, Value: Managed.Contains(kv.Key) ? values[kv.Key] : kv.Value?.DeepClone())).ToList();
        foreach (string key in order)
        {
            if (!values.TryGetValue(key, out var node) || keys.Any(p => p.Key == key)) continue;
            // After the nearest key that comes before it in the order and is present; first when none is.
            int at = 0;
            for (int k = Array.IndexOf(order, key) - 1; k >= 0; k--)
            {
                int found = keys.FindIndex(p => p.Key == order[k]);
                if (found >= 0)
                {
                    at = found + 1;
                    break;
                }
            }
            keys.Insert(at, (key, node));
        }
        filter.Clear();
        foreach (var (key, node) in keys) filter[key] = node;
    }

    /// <summary>
    /// Sets (or with null clears) the filter at <paramref name="index"/> of a sparse list kept in index order. A filter
    /// already there is written over in place, keeping its other keys; a new one goes in index order.
    /// </summary>
    public static void SetAt(JsonArray list, int index, ItemFilter? value, string[] order)
    {
        int found = -1;
        for (int k = 0; k < list.Count; k++)
            if (list[k] is JsonObject o && Int(o["index"]) == index)
            {
                found = k;
                break;
            }
        if (value is not { } filter)
        {
            if (found >= 0) list.RemoveAt(found);
            return;
        }
        if (found >= 0)
        {
            Set((JsonObject)list[found]!, filter, order);
            return;
        }
        var made = new JsonObject { ["index"] = index };
        Set(made, filter, order);
        int at = 0;
        while (at < list.Count && (Int(list[at]?["index"]) ?? 0) < index) at++;
        list.Insert(at, made);
    }

    /// <summary>
    /// §5's mark rule: the comparator is drawn when it is not "="; the quality's mark when the quality is not normal,
    /// when the comparator is drawn, or when the filter has no item; Any quality draws its own mark alone.
    /// </summary>
    public static FilterMarks Marks(bool hasItem, string? quality, string? comparator)
    {
        if (quality is null) return new FilterMarks(null, null, true);
        string c = Normalize(comparator ?? "=");
        string? shownComparator = c == "=" ? null : c;
        bool mark = quality != "normal" || shownComparator is not null || !hasItem;
        return new FilterMarks(shownComparator, mark ? quality : null, false);
    }

    /// <summary>§3's unchanged rule: the same item (or none), the same quality (or Any) and the same comparator.</summary>
    public static bool Unchanged(ItemFilter? before, ItemFilter? after)
    {
        if (before is not { } a || after is not { } b) return before is null && after is null;
        return a.Name == b.Name && a.Quality == b.Quality
            && (a.Quality is null || Normalize(a.Comparator ?? "=") == Normalize(b.Comparator ?? "="));
    }

    /// <summary>A tooltip's words: "Iron plate", "Iron plate (rare)", "Iron plate (≥ rare)", "Iron plate (any quality)",
    /// and "Any item (≥ rare)" for a quality-only filter; <paramref name="pretty"/> names items and qualities.</summary>
    public static string Describe(ItemFilter filter, Func<string, string> pretty)
    {
        string item = filter.Name is { } n ? pretty(n) : "Any item";
        if (filter.Quality is not { } q) return $"{item} (any quality)";
        string c = Normalize(filter.Comparator ?? "=");
        if (c == "=") return q == "normal" && filter.Name is not null ? item : $"{item} ({pretty(q).ToLowerInvariant()})";
        return $"{item} ({c} {pretty(q).ToLowerInvariant()})";
    }

    private static int? Int(JsonNode? node) => node is JsonValue v && v.TryGetValue(out int n) ? n : null;
    private static string? Str(JsonNode? node) => node is JsonValue v && v.TryGetValue(out string? s) && s.Length > 0 ? s : null;
}
