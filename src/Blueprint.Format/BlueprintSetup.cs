using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>One of an item's icons (<c>BlueprintSignalIcon</c>): its slot, 1 to 4, and its signal.</summary>
public sealed record BlueprintIcon(int Index, SignalId Signal);

/// <summary>
/// The blueprint item's own settings (docs/blueprint-setup.md §3): label, description and icons, for a blueprint, a
/// book's <c>book</c> object and a planner's <c>settings</c>, each written where the game's export puts it.
/// </summary>
public static class BlueprintSetup
{
    /// <summary>A blueprint's keys as the game exports them (§1; the check, 2026-12-25).</summary>
    public static readonly string[] BlueprintOrder =
    [
        "description", "snap-to-grid", "absolute-snapping", "position-relative-to-grid", "icons", "entities", "schedules",
        "stock_connections", "wires", "tiles", "parameters", "item", "label", "label_color", "version",
    ];

    /// <summary>A book's keys as the game exports them.</summary>
    public static readonly string[] BookOrder = ["blueprints", "item", "label", "label_color", "description", "icons", "active_index", "version"];

    /// <summary>A planner's own keys: <c>label</c> right after <c>item</c>.</summary>
    public static readonly string[] PlannerOrder = ["settings", "item", "label", "label_color", "version"];

    /// <summary>A planner's <c>settings</c>: its rules first, then <c>description</c> and <c>icons</c> last (the check).</summary>
    public static readonly string[] PlannerSettingsOrder =
    [
        "entity_filter_mode", "entity_filters", "trees_and_rocks_only", "tile_filter_mode", "tile_filters", "tile_selection_mode",
        "mappers", "description", "icons",
    ];

    /// <summary>The game's limits: a longer label is cut to 200 characters, a longer description to 500 (the check).</summary>
    public const int LabelLimit = 200;
    public const int DescriptionLimit = 500;

    /// <summary>The keys a label, description or icons edit touches: such an edit changes nothing drawn.</summary>
    public static readonly IReadOnlySet<string> InfoKeys = new HashSet<string>(StringComparer.Ordinal) { "label", "description", "icons" };

    public static string? Label(JsonObject holder) => Str(holder["label"]);

    public static string? Description(JsonObject holder) => Str(holder["description"]);

    /// <summary>The icons in slot order; entries with no signal are skipped.</summary>
    public static IReadOnlyList<BlueprintIcon> Icons(JsonObject holder)
    {
        var list = new List<BlueprintIcon>();
        if (holder["icons"] is not JsonArray array) return list;
        foreach (var node in array)
            if (node is JsonObject o && SignalId.Read(o["signal"]) is { } signal)
                list.Add(new BlueprintIcon(o["index"] is JsonValue v && v.TryGetValue(out int i) ? i : list.Count + 1, signal));
        return list.OrderBy(i => i.Index).ToList();
    }

    /// <summary>The <c>icons</c> value as the game writes it (<c>{signal, index}</c>, by index), or null for none.</summary>
    public static JsonArray? IconsNode(IEnumerable<BlueprintIcon> icons)
    {
        var list = icons.OrderBy(i => i.Index).ToList();
        if (list.Count == 0) return null;
        var array = new JsonArray();
        foreach (var icon in list) array.Add(new JsonObject { ["signal"] = icon.Signal.ToJson(), ["index"] = icon.Index });
        return array;
    }

    /// <summary>A label or description value: cut to its limit, null (the key removed) when empty.</summary>
    public static JsonNode? TextNode(string? text, int limit) =>
        string.IsNullOrEmpty(text) ? null : JsonValue.Create(text.Length > limit ? text[..limit] : text);

    /// <summary>Whether two icon lists are the same, slot for slot.</summary>
    public static bool SameIcons(IReadOnlyList<BlueprintIcon> a, IReadOnlyList<BlueprintIcon> b) => a.SequenceEqual(b);

    /// <summary>
    /// Sets a key, or removes it when <paramref name="value"/> is null. A key already there keeps its place; a new one
    /// goes after the nearest key before it in <paramref name="order"/> that is present, else before the nearest one
    /// after it, else at the end.
    /// </summary>
    public static void Put(JsonObject holder, string key, JsonNode? value, string[] order)
    {
        if (value is null)
        {
            holder.Remove(key);
            return;
        }
        int existing = holder.IndexOf(key);
        if (existing >= 0)
        {
            holder.RemoveAt(existing);
            holder.Insert(existing, key, value);
            return;
        }
        int at = Array.IndexOf(order, key);
        if (at >= 0)
        {
            for (int k = at - 1; k >= 0; k--)
                if (holder.IndexOf(order[k]) is int before and >= 0)
                {
                    holder.Insert(before + 1, key, value);
                    return;
                }
            for (int k = at + 1; k < order.Length; k++)
                if (holder.IndexOf(order[k]) is int after and >= 0)
                {
                    holder.Insert(after, key, value);
                    return;
                }
        }
        holder[key] = value;
    }

    private static string? Str(JsonNode? node) => node is JsonValue v && v.TryGetValue(out string? s) && s.Length > 0 ? s : null;
}

/// <summary>
/// Sets or removes some of a blueprint's own top-level keys (label, description, icons, the grid), undoing exactly
/// those keys, each back in its place. Unlike <see cref="ChangeJson"/> it copies nothing else, so it is cheap on a big
/// platform and leaves the objects the buildings wrap alone.
/// </summary>
public sealed class SetKeys : IEdit
{
    private readonly (string Key, JsonNode? Value)[] _values;
    private readonly string[] _order;
    private readonly List<(string Key, int Index, JsonNode? Old)> _before = [];

    public SetKeys(string description, IEnumerable<(string Key, JsonNode? Value)> values, string[]? order = null)
    {
        Description = description;
        _values = values.ToArray();
        _order = order ?? BlueprintSetup.BlueprintOrder;
    }

    public string Description { get; }

    public IEnumerable<string> Keys => _values.Select(v => v.Key);

    /// <summary>The value this edit sets for <paramref name="key"/> (null when it removes it), or false when it doesn't touch it.</summary>
    public bool Sets(string key, out JsonNode? value)
    {
        foreach (var (k, v) in _values)
            if (k == key)
            {
                value = v;
                return true;
            }
        value = null;
        return false;
    }

    /// <summary>Whether it touches only label, description and icons, which change nothing drawn.</summary>
    public bool InfoOnly => _values.All(v => BlueprintSetup.InfoKeys.Contains(v.Key));

    /// <summary>Whether doing it would change nothing (each key already holds that value).</summary>
    public bool ChangesNothing(Blueprint blueprint) =>
        _values.All(v => JsonNode.DeepEquals(blueprint.Json[v.Key], v.Value) && (v.Value is not null || !blueprint.Json.ContainsKey(v.Key)));

    public void Do(Blueprint blueprint)
    {
        var json = blueprint.Json;
        _before.Clear();
        foreach (var (key, value) in _values)
        {
            int index = json.IndexOf(key);
            _before.Add((key, index, index >= 0 ? json[key]?.DeepClone() : null));
            BlueprintSetup.Put(json, key, value?.DeepClone(), _order);
        }
    }

    public void Undo(Blueprint blueprint)
    {
        var json = blueprint.Json;
        for (int k = _before.Count - 1; k >= 0; k--)
        {
            var (key, index, old) = _before[k];
            json.Remove(key);
            if (index >= 0) json.Insert(Math.Min(index, json.Count), key, old?.DeepClone());
        }
    }
}
