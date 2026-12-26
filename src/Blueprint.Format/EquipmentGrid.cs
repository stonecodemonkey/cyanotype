using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>A piece of equipment in a vehicle's <c>grid</c>: its place in the list, equipment, quality (null for normal) and top-left cell.</summary>
public sealed record GridPiece(int Index, string Name, string? Quality, int X, int Y);

/// <summary>
/// A vehicle's equipment grid as a blueprint holds it (docs/vehicles.md §9.3): <c>grid</c>, the pieces in the order they
/// were placed, and their <c>items</c> entries, one per item and quality with its <c>grid_count</c>, in the game's menu
/// order. Pure JSON; the game data comes in through the delegates.
/// </summary>
public static class EquipmentGrid
{
    /// <summary>The pieces, in <c>grid</c>'s order; entries without an equipment name are skipped (their index still counts).</summary>
    public static IReadOnlyList<GridPiece> Pieces(JsonObject vehicle)
    {
        var list = new List<GridPiece>();
        if (vehicle["grid"] is not JsonArray grid) return list;
        for (int i = 0; i < grid.Count; i++)
        {
            if (grid[i] is not JsonObject piece || Str(piece["equipment"]?["name"]) is not { } name) continue;
            string? quality = Str(piece["equipment"]?["quality"]);
            list.Add(new GridPiece(i, name, quality is "normal" ? null : quality,
                Requests.Int(piece["position"]?["x"]) ?? 0, Requests.Int(piece["position"]?["y"]) ?? 0));
        }
        return list;
    }

    /// <summary>Adds a piece at the end of <c>grid</c> (made where missing), as the game writes one: normal quality left out.</summary>
    public static void Place(BlueprintEntity vehicle, string name, string? quality, int x, int y)
    {
        if (vehicle.Json["grid"] is not JsonArray grid) vehicle.Json["grid"] = grid = [];
        var equipment = new JsonObject { ["name"] = name };
        if (quality is not null and not "normal") equipment["quality"] = quality;
        grid.Add(new JsonObject { ["equipment"] = equipment, ["position"] = new JsonObject { ["x"] = x, ["y"] = y } });
    }

    /// <summary>Takes the piece at <paramref name="index"/> out; the last one out takes <c>grid</c> away.</summary>
    public static void Remove(BlueprintEntity vehicle, int index)
    {
        if (vehicle.Json["grid"] is not JsonArray grid || index < 0 || index >= grid.Count) return;
        grid.RemoveAt(index);
        if (grid.Count == 0) vehicle.Json.Remove("grid");
    }

    /// <summary>
    /// Rewrites <c>items</c> after a grid or fuel edit (§9.3): merges entries of one item and quality (the earlier one's
    /// places first); sets each equipment item's <c>grid_count</c> from <c>grid</c> (pieces whose equipment
    /// <paramref name="itemOf"/> doesn't know count for nothing, and entries of items that are no known equipment's keep
    /// theirs); drops empty lists and entries; sorts by <paramref name="menuKey"/>, then <paramref name="qualityLevel"/>
    /// (unknown ones after the known, in their order). An empty <c>items</c> goes.
    /// </summary>
    public static void SettleItems(BlueprintEntity vehicle, Func<string, string?> itemOf, Func<string, bool> isEquipmentItem,
        Func<string, string?> menuKey, Func<string, int?> qualityLevel)
    {
        var entries = new List<JsonObject>();
        if (vehicle.Json["items"] is JsonArray old)
            foreach (var node in old)
                if (node is JsonObject e) entries.Add((JsonObject)e.DeepClone());

        // Merge entries of one item and quality.
        var merged = new List<JsonObject>();
        var byKey = new Dictionary<(string, string?), JsonObject>();
        foreach (var e in entries)
        {
            var key = KeyOf(e);
            if (key.Name is null || !byKey.TryGetValue((key.Name, key.Quality), out var first))
            {
                merged.Add(e);
                if (key.Name is not null) byKey[(key.Name, key.Quality)] = e;
                continue;
            }
            if (first["items"] is not JsonObject into) first["items"] = into = new JsonObject();
            if (e["items"] is JsonObject from)
            {
                if (from["in_inventory"] is JsonArray more)
                {
                    if (into["in_inventory"] is not JsonArray list)
                    {
                        list = [];
                        into.Insert(0, "in_inventory", list);
                    }
                    foreach (var place in more.ToList())
                    {
                        more.Remove(place);
                        list.Add(place);
                    }
                }
                if (Requests.Int(from["grid_count"]) is { } n) into["grid_count"] = (Requests.Int(into["grid_count"]) ?? 0) + n;
            }
        }

        // Count the grid's pieces by item and quality.
        var counts = new Dictionary<(string, string?), int>();
        var order = new List<(string, string?)>();
        foreach (var piece in Pieces(vehicle.Json))
            if (itemOf(piece.Name) is { } item)
            {
                var key = (item, piece.Quality);
                if (!counts.ContainsKey(key)) order.Add(key);
                counts[key] = counts.GetValueOrDefault(key) + 1;
            }

        foreach (var e in merged)
        {
            var (name, quality) = KeyOf(e);
            if (name is null || !isEquipmentItem(name)) continue;
            if (e["items"] is not JsonObject items) e["items"] = items = new JsonObject();
            if (counts.Remove((name, quality), out int n)) items["grid_count"] = n;
            else items.Remove("grid_count");
        }
        foreach (var key in order)
            if (counts.TryGetValue(key, out int n))
            {
                var id = new JsonObject { ["name"] = key.Item1 };
                if (key.Item2 is not null) id["quality"] = key.Item2;
                merged.Add(new JsonObject { ["id"] = id, ["items"] = new JsonObject { ["grid_count"] = n } });
            }

        // Drop what is left empty.
        foreach (var e in merged)
            if (e["items"] is JsonObject items && items["in_inventory"] is JsonArray { Count: 0 }) items.Remove("in_inventory");
        merged.RemoveAll(e => e["items"] is JsonObject { Count: 0 });

        // The game's menu order, then quality; what the game data can't place keeps its order, after the rest.
        var sorted = merged.Select((e, i) => (Entry: e, Index: i, Key: KeyOf(e)))
            .OrderBy(x => x.Key.Name is { } n && menuKey(n) is not null ? 0 : 1)
            .ThenBy(x => x.Key.Name is { } n ? menuKey(n) ?? "" : "", StringComparer.Ordinal)
            .ThenBy(x => QualityRank(x.Key.Quality, qualityLevel))
            .ThenBy(x => x.Index)
            .Select(x => x.Entry)
            .ToList();

        if (sorted.Count == 0)
        {
            vehicle.Json.Remove("items");
            return;
        }
        var array = new JsonArray();
        foreach (var e in sorted) array.Add(e);
        if (vehicle.Json["items"] is JsonArray current && JsonNode.DeepEquals(current, array)) return;
        vehicle.Json["items"] = array;
    }

    private static int QualityRank(string? quality, Func<string, int?> level) =>
        quality is null ? 0 : level(quality) is { } l ? l : int.MaxValue;

    private static (string? Name, string? Quality) KeyOf(JsonObject entry)
    {
        string? quality = Str(entry["id"]?["quality"]);
        return (Str(entry["id"]?["name"]), quality is "normal" ? null : quality);
    }

    private static string? Str(JsonNode? node) => node is JsonValue v && v.TryGetValue(out string? s) ? s : null;
}
