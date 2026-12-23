using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Blueprint.Library.Import;

/// <summary>
/// "The same, or different" (docs/library-import.md §3.3): blueprints and planners compared once normalised, so a game
/// update's new <c>version</c>, renumbered or reordered entities and wires, key order and <c>1</c> against <c>1.0</c>
/// don't count as a difference. Entities compare as a multiset keyed by name, position and direction; everything that
/// refers to an entity by number compares through those keys.
/// </summary>
public static class ImportCompare
{
    /// <summary>
    /// The normalised form of a blueprint's or planner's content (the object inside its holder): equal strings mean the
    /// same blueprint. A strict comparison of the JSON is the fast path; this runs when it fails.
    /// </summary>
    public static string Normal(JsonObject content)
    {
        var copy = (JsonObject)content.DeepClone();
        copy.Remove("version");
        var keys = EntityKeys(copy);
        if (copy["entities"] is JsonArray entities)
        {
            var list = new List<string>();
            foreach (var e in entities)
            {
                if (e is not JsonObject entity) { list.Add(Canonical(e)); continue; }
                var c = (JsonObject)entity.DeepClone();
                c.Remove("entity_number");
                RemapOldConnections(c, keys);
                list.Add(Canonical(c));
            }
            list.Sort(StringComparer.Ordinal);
            copy["entities"] = JsonValue.Create(string.Join("\u0001", list));
        }
        if (copy["wires"] is JsonArray wires)
        {
            var list = new List<string>();
            foreach (var w in wires)
            {
                if (w is not JsonArray wire || wire.Count != 4) { list.Add(Canonical(w)); continue; }
                string a = Key(wire[0], keys) + "/" + Canonical(wire[1]), b = Key(wire[2], keys) + "/" + Canonical(wire[3]);
                list.Add(string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a);
            }
            list.Sort(StringComparer.Ordinal);
            copy["wires"] = JsonValue.Create(string.Join("\u0001", list));
        }
        if (copy["schedules"] is JsonArray schedules)
            foreach (var s in schedules.OfType<JsonObject>())
                if (s["locomotives"] is JsonArray locos)
                {
                    var mapped = locos.Select(l => Key(l, keys)).Order(StringComparer.Ordinal).ToList();
                    s["locomotives"] = JsonValue.Create(string.Join("\u0001", mapped));
                }
        if (copy["stock_connections"] is JsonArray stock)
        {
            var list = new List<string>();
            foreach (var c in stock.OfType<JsonObject>())
            {
                var m = new JsonObject();
                foreach (var (k, v) in c) m[k] = k is "stock" or "front" or "back" ? JsonValue.Create(Key(v, keys)) : v?.DeepClone();
                list.Add(Canonical(m));
            }
            list.Sort(StringComparer.Ordinal);
            copy["stock_connections"] = JsonValue.Create(string.Join("\u0001", list));
        }
        if (copy["tiles"] is JsonArray tiles)
        {
            var list = tiles.Select(Canonical).Order(StringComparer.Ordinal).ToList();
            copy["tiles"] = JsonValue.Create(string.Join("\u0001", list));
        }
        return Canonical(copy);
    }

    /// <summary>A book's own fields, normalised: everything but its contents, <c>version</c> and <c>active_index</c>.</summary>
    public static string BookOwn(JsonObject book)
    {
        var copy = new JsonObject();
        foreach (var (k, v) in book)
            if (k is not ("blueprints" or "version" or "active_index")) copy[k] = v?.DeepClone();
        return Canonical(copy);
    }

    /// <summary>Whether two blueprints' or planners' contents are the same (§3.3): strictly equal, or equal once normalised.</summary>
    public static bool Same(JsonObject a, JsonObject b) => JsonNode.DeepEquals(a, b) || Normal(a) == Normal(b);

    // ---- What differs, in a line (§4.2) ----

    /// <summary>
    /// What differs between the user's and the game's version, in a line: entities added, removed and changed (matched by
    /// name and position), wires and tiles added and removed, other fields by name.
    /// </summary>
    public static string Differences(JsonObject mine, JsonObject game)
    {
        var parts = new List<string>();
        var (added, removed, changed) = EntityChanges(mine, game);
        if (added + removed + changed > 0)
            parts.Add("entities " + string.Join(", ", new[] { (added, "added"), (removed, "removed"), (changed, "changed") }
                .Where(p => p.Item1 > 0).Select(p => $"{p.Item1} {p.Item2}")));
        var (wa, wr) = MultisetChanges(Wires(mine), Wires(game));
        if (wa + wr > 0) parts.Add("wires " + string.Join(", ", new[] { (wa, "added"), (wr, "removed") }.Where(p => p.Item1 > 0).Select(p => $"{p.Item1} {p.Item2}")));
        var (ta, tr) = MultisetChanges(Tiles(mine), Tiles(game));
        if (ta + tr > 0) parts.Add("tiles " + string.Join(", ", new[] { (ta, "added"), (tr, "removed") }.Where(p => p.Item1 > 0).Select(p => $"{p.Item1} {p.Item2}")));
        var fields = mine.Select(p => p.Key).Union(game.Select(p => p.Key))
            .Where(k => k is not ("entities" or "wires" or "tiles" or "version"))
            .Where(k => Canonical(mine[k]) != Canonical(game[k])).ToList();
        if (fields.Count > 0) parts.Add(string.Join(", ", fields));
        return parts.Count == 0 ? "only in ways that don't show (entity numbers or order)" : string.Join("; ", parts);
    }

    private static (int Added, int Removed, int Changed) EntityChanges(JsonObject mine, JsonObject game)
    {
        Dictionary<string, List<string>> ByPlace(JsonObject content)
        {
            var keys = EntityKeys(content);
            var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var e in (content["entities"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var c = (JsonObject)e.DeepClone();
                c.Remove("entity_number");
                RemapOldConnections(c, keys);
                string place = (e["name"]?.ToJsonString() ?? "") + "@" + Canonical(e["position"]);
                if (!result.TryGetValue(place, out var list)) result[place] = list = [];
                list.Add(Canonical(c));
            }
            return result;
        }
        var a = ByPlace(mine);
        var b = ByPlace(game);
        int added = 0, removed = 0, changed = 0;
        foreach (var place in a.Keys.Union(b.Keys))
        {
            var x = a.GetValueOrDefault(place) ?? [];
            var y = b.GetValueOrDefault(place) ?? [];
            var (onlyY, onlyX) = MultisetChanges(x, y);
            int both = Math.Min(onlyX, onlyY);
            changed += both;
            added += onlyY - both;
            removed += onlyX - both;
        }
        return (added, removed, changed);
    }

    private static List<string> Wires(JsonObject content)
    {
        var keys = EntityKeys(content);
        return (content["wires"] as JsonArray ?? []).OfType<JsonArray>().Where(w => w.Count == 4).Select(w =>
        {
            string a = Key(w[0], keys) + "/" + Canonical(w[1]), b = Key(w[2], keys) + "/" + Canonical(w[3]);
            return string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;
        }).ToList();
    }

    private static List<string> Tiles(JsonObject content) => (content["tiles"] as JsonArray ?? []).Select(Canonical).ToList();

    /// <summary>How many of <paramref name="b"/> aren't in <paramref name="a"/>, and the other way, counting repeats.</summary>
    private static (int Added, int Removed) MultisetChanges(IEnumerable<string> a, IEnumerable<string> b)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var x in a) counts[x] = counts.GetValueOrDefault(x) + 1;
        int added = 0;
        foreach (var y in b)
        {
            if (counts.GetValueOrDefault(y) > 0) counts[y]--;
            else added++;
        }
        return (added, counts.Values.Sum());
    }

    // ---- Entity keys ----

    /// <summary>Each entity's key by its number: its name, position and direction (two rails can share a position).</summary>
    private static Dictionary<string, string> EntityKeys(JsonObject content)
    {
        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var e in (content["entities"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (e["entity_number"] is not JsonValue n) continue;
            keys[Canonical(n)] = (e["name"]?.ToJsonString() ?? "") + "@" + Canonical(e["position"]) + "@" + (e["direction"] is { } d ? Canonical(d) : "0");
        }
        return keys;
    }

    private static string Key(JsonNode? number, Dictionary<string, string> keys) =>
        number is null ? "null" : keys.TryGetValue(Canonical(number), out var key) ? key : "#" + Canonical(number);

    /// <summary>Old 1.x strings: <c>neighbours</c> and <c>connections</c> name other entities by number; compare them by key.</summary>
    private static void RemapOldConnections(JsonObject entity, Dictionary<string, string> keys)
    {
        if (entity["neighbours"] is JsonArray neighbours)
            entity["neighbours"] = JsonValue.Create(string.Join("\u0001", neighbours.Select(n => Key(n, keys)).Order(StringComparer.Ordinal)));
        if (entity["connections"] is JsonNode connections) Remap(connections);

        void Remap(JsonNode node)
        {
            switch (node)
            {
                case JsonObject o:
                    if (o["entity_id"] is JsonNode id) o["entity_id"] = JsonValue.Create(Key(id, keys));
                    foreach (var (_, v) in o.ToList()) if (v is not null) Remap(v);
                    break;
                case JsonArray list:
                    foreach (var v in list) if (v is not null) Remap(v);
                    // A list of connection points compares as a set: the game may order them differently.
                    var items = list.Select(Canonical).Order(StringComparer.Ordinal).ToList();
                    if (list.Parent is JsonObject parent && parent.FirstOrDefault(p => p.Value == list).Key is { } k)
                        parent[k] = JsonValue.Create(string.Join("\u0001", items));
                    break;
            }
        }
    }

    // ---- Canonical JSON ----

    /// <summary>JSON with every object's keys sorted and numbers by value, so equal content gives an equal string.</summary>
    public static string Canonical(JsonNode? node)
    {
        var sb = new StringBuilder();
        Write(node, sb);
        return sb.ToString();
    }

    private static void Write(JsonNode? node, StringBuilder sb)
    {
        switch (node)
        {
            case null:
                sb.Append("null");
                break;
            case JsonObject o:
                sb.Append('{');
                bool first = true;
                foreach (var (k, v) in o.OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append(JsonSerializer.Serialize(k)).Append(':');
                    Write(v, sb);
                }
                sb.Append('}');
                break;
            case JsonArray a:
                sb.Append('[');
                for (int i = 0; i < a.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    Write(a[i], sb);
                }
                sb.Append(']');
                break;
            case JsonValue v when v.GetValueKind() == JsonValueKind.Number:
                string raw = v.ToJsonString();
                sb.Append(double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)
                    ? d.ToString("R", CultureInfo.InvariantCulture) : raw);
                break;
            default:
                sb.Append(node.ToJsonString());
                break;
        }
    }
}
