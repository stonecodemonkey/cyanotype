using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>
/// A deconstruction planner's settings (docs/toolbar-design.md §3, from the planner export run): under the planner's
/// <c>settings</c>, which is null on a fresh one. Filter lists are sparse, [{name, index}] with indices from 0; an entity
/// filter may also carry a quality and comparator (docs/quality-filters.md §4), {name, quality, comparator, index}.
/// </summary>
public sealed class DeconstructionSettings
{
    /// <summary>The game's tile selection modes, in its numbers.</summary>
    public enum TileMode { Normal = 0, Always = 1, Never = 2, Only = 3 }

    /// <summary>How many filter slots each tab shows: three rows of ten, as the game's window.</summary>
    public const int FilterSlots = 30;

    public bool EntityBlacklist { get; init; }
    public IReadOnlyDictionary<int, ItemFilter> EntityFilters { get; init; } = new SortedDictionary<int, ItemFilter>();
    public bool TreesAndRocksOnly { get; init; }
    public bool TileBlacklist { get; init; }
    public IReadOnlyDictionary<int, string> TileFilters { get; init; } = new Dictionary<int, string>();
    public TileMode Tiles { get; init; }

    /// <summary>Reads a planner's content object (the one inside {"deconstruction_planner": …}).</summary>
    public static DeconstructionSettings Read(JsonObject? planner)
    {
        if (planner?["settings"] is not JsonObject s) return new DeconstructionSettings();
        return new DeconstructionSettings
        {
            EntityBlacklist = Int(s["entity_filter_mode"]) == 1,
            EntityFilters = ItemFilters.ReadList(s["entity_filters"]),
            TreesAndRocksOnly = s["trees_and_rocks_only"] is JsonValue t && t.TryGetValue(out bool b) && b,
            TileBlacklist = Int(s["tile_filter_mode"]) == 1,
            TileFilters = Filters(s["tile_filters"]),
            Tiles = Int(s["tile_selection_mode"]) is int m and >= 0 and <= 3 ? (TileMode)m : TileMode.Normal,
        };
    }

    private static Dictionary<int, string> Filters(JsonNode? node)
    {
        var result = new Dictionary<int, string>();
        if (node is JsonArray list)
            foreach (var f in list.OfType<JsonObject>())
                if (Int(f["index"]) is int i && f["name"] is JsonValue n && n.TryGetValue(out string? name)) result[i] = name;
        return result;
    }

    private static int? Int(JsonNode? node) => node is JsonValue v && v.TryGetValue(out int n) ? n : null;

    /// <summary>The kinds of entity Trees/rocks only keeps: trees (plants are trees) and rocks.</summary>
    private static readonly HashSet<string> TreesAndRocks = ["tree", "plant", "simple-entity"];

    /// <summary>
    /// Whether the planner takes a building of this name, prototype type and quality, by its entity filters: a filter
    /// lists it when it names it and its quality matches (<see cref="UpgradeSettings.QualityMatches"/>; Any quality
    /// matches every one). A filter naming no building is ignored (docs/quality-filters.md §4).
    /// </summary>
    public bool TakesEntity(string name, string? type, string quality, Func<string, int> level)
    {
        if (TreesAndRocksOnly && (type is null || !TreesAndRocks.Contains(type))) return false;
        var named = EntityFilters.Values.Where(f => f.Name is not null).ToList();
        bool listed = named.Any(f => f.Name == name && UpgradeSettings.QualityMatches(quality, f.Quality, f.Comparator, level));
        return EntityBlacklist ? !listed : named.Count == 0 || listed;
    }

    /// <summary>Whether the planner takes a tile of this name, by its tile filters.</summary>
    public bool TakesTile(string name)
    {
        bool listed = TileFilters.Values.Contains(name);
        return TileBlacklist ? !listed : TileFilters.Count == 0 || listed;
    }

    /// <summary>
    /// What a box takes, from the buildings and tiles it touches: the buildings its filters keep, and tiles by the tile
    /// selection mode (normal: only when no building is taken; always: tiles too; never: none; only: tiles alone).
    /// Trees/rocks only takes no tiles.
    /// </summary>
    public (List<T> Entities, List<BlueprintTile> Tiles) Choose<T>(IEnumerable<T> entities, Func<T, (string Name, string? Type, string Quality)> describe,
        IEnumerable<BlueprintTile> tiles, Func<string, int> level)
    {
        var taken = Tiles == TileMode.Only ? [] : entities.Where(e => describe(e) is var d && TakesEntity(d.Name, d.Type, d.Quality, level)).ToList();
        bool withTiles = !TreesAndRocksOnly && Tiles switch
        {
            TileMode.Never => false,
            TileMode.Normal => taken.Count == 0,
            _ => true,
        };
        return (taken, withTiles ? tiles.Where(t => TakesTile(t.Name)).ToList() : []);
    }

    // ---- Changing them (each through an edit of the planner's JSON) ----

    /// <summary>The planner's settings object, made when it had none (a fresh planner's is null).</summary>
    public static JsonObject SettingsOf(JsonObject planner)
    {
        if (planner["settings"] is JsonObject s) return s;
        s = new JsonObject();
        planner["settings"] = s;
        return s;
    }

    /// <summary>Settings left with nothing in them go back to null, as a fresh planner writes them.</summary>
    public static void Tidy(JsonObject planner)
    {
        if (planner["settings"] is JsonObject s && s.Count == 0) planner["settings"] = null;
    }

    /// <summary>Sets or clears one filter of a sparse [{name, index}] list (keeping index order); the list goes when emptied.</summary>
    public static void SetFilter(JsonObject planner, string key, int index, string? name)
    {
        var settings = SettingsOf(planner);
        var entries = (settings[key] as JsonArray ?? []).OfType<JsonObject>()
            .Where(o => Int(o["index"]) != index).Select(o => (JsonObject)o.DeepClone()).ToList();
        if (name is not null) entries.Add(new JsonObject { ["name"] = name, ["index"] = index });
        entries.Sort((a, b) => (Int(a["index"]) ?? 0).CompareTo(Int(b["index"]) ?? 0));
        if (entries.Count == 0) settings.Remove(key);
        else settings[key] = new JsonArray(entries.ToArray<JsonNode?>());
        Tidy(planner);
    }

    /// <summary>Sets or clears one entity filter (docs/quality-filters.md §4): {name, index} at Any quality, else
    /// {name, quality, comparator, index}, as the game writes it; a filter already there keeps its other keys. The list goes when emptied.</summary>
    public static void SetEntityFilter(JsonObject planner, int index, ItemFilter? filter)
    {
        var settings = SettingsOf(planner);
        var list = settings["entity_filters"] as JsonArray ?? [];
        ItemFilters.SetAt(list, index, filter, ItemFilters.Deconstruction);
        if (list.Count == 0) settings.Remove("entity_filters");
        else if (settings["entity_filters"] is null) settings["entity_filters"] = list;
        Tidy(planner);
    }

    /// <summary>Sets a whole-number setting, left out at its default (0), as the game writes it.</summary>
    public static void SetMode(JsonObject planner, string key, int value)
    {
        var settings = SettingsOf(planner);
        if (value == 0) settings.Remove(key);
        else settings[key] = value;
        Tidy(planner);
    }

    /// <summary>Sets Trees/rocks only, left out when off.</summary>
    public static void SetTreesAndRocksOnly(JsonObject planner, bool on)
    {
        var settings = SettingsOf(planner);
        if (on) settings["trees_and_rocks_only"] = true;
        else settings.Remove("trees_and_rocks_only");
        Tidy(planner);
    }
}

/// <summary>
/// Any change to an object's JSON (a planner's, whose history works on its content object), undone by putting the
/// whole object back as it was: the same keys in the same order. Redo puts back what the change made.
/// </summary>
public sealed class ChangeJson(string description, Action<JsonObject> change) : IEdit
{
    private JsonObject? _before, _after;

    public string Description => description;

    public void Do(Blueprint blueprint)
    {
        if (_after is not null)
        {
            Restore(blueprint.Json, _after);
            return;
        }
        _before = (JsonObject)blueprint.Json.DeepClone();
        change(blueprint.Json);
        _after = (JsonObject)blueprint.Json.DeepClone();
    }

    public void Undo(Blueprint blueprint)
    {
        if (_before is not null) Restore(blueprint.Json, _before);
    }

    /// <summary>Whether it changed nothing (compare after <see cref="Do"/>): such an edit needn't be kept.</summary>
    public bool ChangedNothing => _before is not null && _after is not null && JsonNode.DeepEquals(_before, _after);

    private static void Restore(JsonObject target, JsonObject state)
    {
        target.Clear();
        foreach (var (key, value) in state) target[key] = value?.DeepClone();
    }
}
