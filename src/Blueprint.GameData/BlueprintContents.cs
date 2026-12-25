using System.Text.Json;
using System.Text.Json.Nodes;

namespace Blueprint.GameData;

/// <summary>
/// What the blueprint setup window needs to know of items (docs/blueprint-setup.md §3.3, §3.5): every item's place in
/// the game's order (group, subgroup, item), the item that lays each tile, and how many items each building takes to
/// place (a curved rail takes several rails).
/// </summary>
public sealed class ItemCatalog
{
    private readonly Dictionary<string, int> _rank;
    private readonly Dictionary<string, string> _tileItems;
    private readonly Dictionary<string, int> _placeCounts;

    private ItemCatalog(Dictionary<string, int> rank, Dictionary<string, string> tileItems, Dictionary<string, int> placeCounts)
    {
        _rank = rank;
        _tileItems = tileItems;
        _placeCounts = placeCounts;
    }

    public static readonly ItemCatalog Empty = new([], [], []);

    /// <summary>The item's place in the game's order (lower first); unknown items come last.</summary>
    public int Rank(string item) => _rank.TryGetValue(item, out int r) ? r : int.MaxValue;

    /// <summary>The item that lays a tile, or null.</summary>
    public string? TileItem(string tile) => _tileItems.GetValueOrDefault(tile);

    /// <summary>How many of its item a building takes to place (its <c>placeable_by</c> count), 1 by default.</summary>
    public int PlaceCount(string entity) => _placeCounts.GetValueOrDefault(entity, 1);

    public static ItemCatalog Read(JsonElement raw)
    {
        static string Str(JsonElement e, string key, string fallback = "") =>
            e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : fallback;
        static bool Hidden(JsonElement e) => e.TryGetProperty("hidden", out var h) && h.ValueKind == JsonValueKind.True;

        var groups = new Dictionary<string, string>(StringComparer.Ordinal);
        if (raw.TryGetProperty("item-group", out var ig) && ig.ValueKind == JsonValueKind.Object)
            foreach (var g in ig.EnumerateObject()) groups[g.Name] = Str(g.Value, "order");
        var subgroups = new Dictionary<string, (string Group, string Order)>(StringComparer.Ordinal);
        if (raw.TryGetProperty("item-subgroup", out var isg) && isg.ValueKind == JsonValueKind.Object)
            foreach (var s in isg.EnumerateObject()) subgroups[s.Name] = (Str(s.Value, "group", "other"), Str(s.Value, "order"));

        var keys = new List<(string GroupOrder, string Group, string SubOrder, string Sub, string Order, string Name)>();
        var tileItems = new Dictionary<string, string>(StringComparer.Ordinal);
        var placeCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var type in raw.EnumerateObject())
        {
            if (type.Value.ValueKind != JsonValueKind.Object) continue;
            foreach (var proto in type.Value.EnumerateObject())
            {
                var p = proto.Value;
                if (p.ValueKind != JsonValueKind.Object) continue;
                if (p.TryGetProperty("stack_size", out _) && seen.Add(proto.Name))
                {
                    string sub = Str(p, "subgroup", "other");
                    var (group, subOrder) = subgroups.TryGetValue(sub, out var sg) ? sg : ("other", "");
                    keys.Add((groups.GetValueOrDefault(group, ""), group, subOrder, sub, Str(p, "order"), proto.Name));
                    if (!Hidden(p) && p.TryGetProperty("place_as_tile", out var tile) && tile.ValueKind == JsonValueKind.Object
                        && tile.TryGetProperty("result", out var result) && result.ValueKind == JsonValueKind.String)
                        tileItems.TryAdd(result.GetString()!, proto.Name);
                }
                if (p.TryGetProperty("collision_box", out _) && p.TryGetProperty("placeable_by", out var by))
                {
                    var first = by.ValueKind == JsonValueKind.Array ? by.EnumerateArray().FirstOrDefault() : by;
                    if (first.ValueKind == JsonValueKind.Object && first.TryGetProperty("count", out var c) && c.TryGetInt32(out int count) && count > 1)
                        placeCounts.TryAdd(proto.Name, count);
                }
            }
        }
        var rank = new Dictionary<string, int>(StringComparer.Ordinal);
        int n = 0;
        foreach (var k in keys.OrderBy(k => k.GroupOrder, StringComparer.Ordinal).ThenBy(k => k.Group, StringComparer.Ordinal)
                     .ThenBy(k => k.SubOrder, StringComparer.Ordinal).ThenBy(k => k.Sub, StringComparer.Ordinal)
                     .ThenBy(k => k.Order, StringComparer.Ordinal).ThenBy(k => k.Name, StringComparer.Ordinal))
            rank[k.Name] = n++;
        return new ItemCatalog(rank, tileItems, placeCounts);
    }
}

/// <summary>
/// The icons the game gives a blueprint for its contents (<c>default_icons</c>; docs/blueprint-setup.md §3.3, settled by
/// tools/blueprint-setup-check): each building scores its collision box's area for the item that places it; the best
/// item, and the second when it scores more than 0.38 of the best; ties by item order. Tiles only when there are no
/// buildings, by count.
/// </summary>
public static class DefaultIcons
{
    public const double SecondShare = 0.38;

    /// <summary>The icons' items, best first (none, one or two), for a blueprint's buildings and tiles by name.</summary>
    public static IReadOnlyList<string> For(IEnumerable<string> entities, IEnumerable<string> tiles, Prototypes prototypes)
    {
        var scores = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (string entity in entities)
        {
            if (!prototypes.Blueprintable.TryGetValue(entity, out var item) || prototypes.Find(entity) is not { } info) continue;
            var box = info.CollisionBox;
            scores[item] = scores.GetValueOrDefault(item) + (box.Right - box.Left) * (box.Bottom - box.Top);
        }
        if (scores.Count == 0)
            foreach (string tile in tiles)
                if (prototypes.Items.TileItem(tile) is { } item) scores[item] = scores.GetValueOrDefault(item) + 1;
        var ranked = scores.Where(kv => kv.Value > 0)
            .OrderByDescending(kv => kv.Value).ThenBy(kv => prototypes.Items.Rank(kv.Key)).ThenBy(kv => kv.Key, StringComparer.Ordinal).ToList();
        var icons = new List<string>();
        if (ranked.Count == 0) return icons;
        icons.Add(ranked[0].Key);
        if (ranked.Count > 1 && ranked[1].Value > SecondShare * ranked[0].Value) icons.Add(ranked[1].Key);
        return icons;
    }
}

/// <summary>One line of the setup window's Components: an item, its quality (null for normal), and how many.</summary>
public sealed record Component(string Item, string? Quality, int Count, bool Tile);

/// <summary>
/// The setup window's Components (docs/blueprint-setup.md §3.5): the items the blueprint needs, buildings and the
/// modules in their insert plans together, by count (high first) then item order; tiles after them the same way.
/// </summary>
public static class Components
{
    /// <summary>For a blueprint's buildings (each one's JSON) and tiles by name.</summary>
    public static IReadOnlyList<Component> For(IEnumerable<JsonObject> entities, IEnumerable<string> tileNames, Prototypes prototypes)
    {
        var things = new Dictionary<(string, string?), int>();
        foreach (var entity in entities)
        {
            string name0 = entity["name"] is JsonValue nv && nv.TryGetValue(out string? en) ? en : "";
            if (prototypes.Blueprintable.TryGetValue(name0, out var item))
            {
                var key = (item, Quality(entity["quality"]));
                things[key] = things.GetValueOrDefault(key) + prototypes.Items.PlaceCount(name0);
            }
            if (entity["items"] is not JsonArray plans) continue;
            foreach (var plan in plans)
            {
                if (plan?["id"] is not JsonObject id || id["name"] is not JsonValue n || !n.TryGetValue(out string? name)) continue;
                int count = 0;
                if (plan["items"]?["in_inventory"] is JsonArray places)
                    foreach (var place in places)
                        count += place?["count"] is JsonValue c && c.TryGetValue(out int k) ? k : 1;
                if (count == 0) continue;
                var key = (name, Quality(id["quality"]));
                things[key] = things.GetValueOrDefault(key) + count;
            }
        }
        var tiles = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (string tile in tileNames)
            if (prototypes.Items.TileItem(tile) is { } item) tiles[item] = tiles.GetValueOrDefault(item) + 1;
        var list = things.OrderByDescending(kv => kv.Value).ThenBy(kv => prototypes.Items.Rank(kv.Key.Item1)).ThenBy(kv => kv.Key.Item1, StringComparer.Ordinal)
            .Select(kv => new Component(kv.Key.Item1, kv.Key.Item2, kv.Value, false)).ToList();
        list.AddRange(tiles.OrderByDescending(kv => kv.Value).ThenBy(kv => prototypes.Items.Rank(kv.Key)).ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => new Component(kv.Key, null, kv.Value, true)));
        return list;
    }

    private static string? Quality(JsonNode? node) => node is JsonValue v && v.TryGetValue(out string? q) && q != "normal" ? q : null;
}
