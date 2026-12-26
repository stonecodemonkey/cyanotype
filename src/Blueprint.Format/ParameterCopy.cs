using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Blueprint.Format;

/// <summary>
/// Parameters in copies (docs/blueprint-parameters.md §7): the rows a copy takes with its buildings, and how a placed
/// copy's rows merge into the blueprint it lands in, renumbered so a placeholder never lands on another's number.
/// </summary>
public static class ParameterCopy
{
    private static readonly Regex Exact = new(@"^parameter-([0-9])$", RegexOptions.Compiled);
    private static readonly Regex BuiltIn = new(@"\bp([0-9])_(s|t|r|i[1-9][0-9]*)\b", RegexOptions.Compiled);
    private static readonly Regex Word = new(@"[A-Za-z_][A-Za-z0-9_]*", RegexOptions.Compiled);

    /// <summary>
    /// Every placeholder number held anywhere in a building or schedule: a value that is a placeholder, or a tag naming
    /// one. A building's own <c>name</c> (its prototype) is never one.
    /// </summary>
    public static void Placeholders(JsonNode? node, ISet<int> found, bool entity = false)
    {
        switch (node)
        {
            case JsonObject o:
                foreach (var (key, value) in o)
                    if (!(entity && key == "name")) Placeholders(value, found);
                break;
            case JsonArray a:
                foreach (var item in a) Placeholders(item, found);
                break;
            case JsonValue v when v.TryGetValue(out string? text):
                if (Exact.Match(text) is { Success: true } m) found.Add(m.Groups[1].Value[0] - '0');
                else if (text.Contains("parameter-", StringComparison.Ordinal))
                    foreach (Match t in RichText.Tag.Matches(text))
                        if (Parameters.PlaceholderNumber(t.Groups[2].Value) is int n and >= 0) found.Add(n);
                break;
        }
    }

    /// <summary>
    /// The rows a copy of these buildings and schedules takes from <paramref name="source"/> (§7): the id rows of the
    /// placeholders they hold, the number rows whose number one of their sites holds and that are ticked or have a
    /// formula, and every row those depend on or take a variable from, in the source's order; a placeholder with no
    /// row gets the bare row the game writes (§9). Null for none.
    /// </summary>
    public static JsonArray? Needed(JsonObject source, IReadOnlyList<JsonObject> entities, IReadOnlyList<JsonObject> schedules)
    {
        var rows = Parameters.Rows(source);
        var held = new HashSet<int>();
        foreach (var e in entities) Placeholders(e, held, entity: true);
        foreach (var s in schedules) Placeholders(s, held);
        if (rows.Count == 0 && held.Count == 0) return null;

        var numbers = new HashSet<long>();
        if (rows.Any(r => r.IsNumber))
        {
            var part = new JsonObject { ["entities"] = new JsonArray(entities.Select(e => (JsonNode)e.DeepClone()).ToArray()) };
            if (schedules.Count > 0) part["schedules"] = new JsonArray(schedules.Select(s => (JsonNode)s.DeepClone()).ToArray());
            foreach (var site in ParameterSites.Collect(new Blueprint(part)))
                if (site.Kind == SiteKind.Number) numbers.Add(site.Number);
        }

        var taken = new HashSet<int>();
        var placeholders = new HashSet<int>(held);
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            if (r.IsId && Parameters.PlaceholderNumber(r.Id) is int n and >= 0 && held.Contains(n) && FirstIdRow(rows, n) == i) taken.Add(i);
            if (r.IsNumber && (r.Ticked || r.Dependent) && long.TryParse(r.Number, NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) && numbers.Contains(v))
                taken.Add(i);
        }
        // What the rows taken need: their sources, the parameters their formulas read, the variables they use.
        for (bool grew = true; grew;)
        {
            grew = false;
            foreach (int i in taken.ToList())
            {
                var r = rows[i];
                var wanted = new List<int>();
                if (Parameters.PlaceholderNumber(r.IngredientOfSource) is int src and >= 0) wanted.Add(src);
                var variables = new HashSet<string>(StringComparer.Ordinal);
                if (r.IsNumber && r.Formula is { } formula)
                {
                    foreach (Match m in BuiltIn.Matches(formula)) wanted.Add(m.Groups[1].Value[0] - '0');
                    foreach (Match m in Word.Matches(formula)) variables.Add(m.Value);
                }
                foreach (int n in wanted)
                {
                    placeholders.Add(n);
                    if (FirstIdRow(rows, n) is int at and >= 0) grew |= taken.Add(at);
                }
                for (int j = 0; j < i; j++)
                    if (rows[j].IsNumber && rows[j].Variable is { } name && variables.Contains(name)) grew |= taken.Add(j);
            }
        }

        var list = new JsonArray();
        foreach (int i in taken.Order()) list.Add(rows[i].Json.DeepClone());
        foreach (int n in held.Order())
            if (FirstIdRow(rows, n) < 0) list.Add(new JsonObject { ["type"] = "id", ["id"] = Parameters.PlaceholderName(n) });
        return list.Count > 0 ? list : null;
    }

    private static int FirstIdRow(IReadOnlyList<ParameterRow> rows, int n)
    {
        string id = Parameters.PlaceholderName(n);
        for (int i = 0; i < rows.Count; i++)
            if (rows[i].IsId && rows[i].Id == id) return i;
        return -1;
    }

    /// <summary>A copy of a building, schedule or row with its placeholders renumbered by <paramref name="map"/>.</summary>
    public static JsonNode Renumbered(JsonNode node, IReadOnlyDictionary<int, int> map, bool entity = false)
    {
        var copy = node.DeepClone();
        if (map.All(p => p.Key == p.Value)) return copy;
        Rewrite(copy, map, entity);
        return copy;
    }

    private static string Rename(string id, IReadOnlyDictionary<int, int> map) =>
        Parameters.PlaceholderNumber(id) is int n and >= 0 && map.TryGetValue(n, out int to) ? Parameters.PlaceholderName(to) : id;

    private static void Rewrite(JsonNode node, IReadOnlyDictionary<int, int> map, bool entity)
    {
        switch (node)
        {
            case JsonObject o:
                foreach (var (key, value) in o.ToList())
                {
                    if (entity && key == "name") continue;
                    if (value is JsonValue v && v.TryGetValue(out string? text)) o[key] = RenameText(text, map);
                    else if (value is not null) Rewrite(value, map, false);
                }
                break;
            case JsonArray a:
                for (int i = 0; i < a.Count; i++)
                    if (a[i] is JsonValue v && v.TryGetValue(out string? text)) a[i] = RenameText(text, map);
                    else if (a[i] is { } item) Rewrite(item, map, false);
                break;
        }
    }

    private static string RenameText(string text, IReadOnlyDictionary<int, int> map)
    {
        if (Exact.IsMatch(text)) return Rename(text, map);
        if (!text.Contains("parameter-", StringComparison.Ordinal)) return text;
        return RichText.Tag.Replace(text, m => Parameters.IsPlaceholder(m.Groups[2].Value)
            ? m.Value.Replace(m.Groups[2].Value, Rename(m.Groups[2].Value, map)) : m.Value);
    }

    /// <summary>A formula with its built-ins renumbered and its variables renamed.</summary>
    public static string Formula(string formula, IReadOnlyDictionary<int, int> map, IReadOnlyDictionary<string, string> renamed) =>
        Word.Replace(formula, m =>
        {
            if (BuiltIn.Match(m.Value) is { Success: true } b && b.Index == 0 && b.Length == m.Length)
                return map.TryGetValue(b.Groups[1].Value[0] - '0', out int to) ? "p" + to + m.Value[2..] : m.Value;
            return renamed.TryGetValue(m.Value, out string? name) ? name : m.Value;
        });
}

/// <summary>
/// How a copy's rows go into the blueprint it is placed in (§7): the placeholder numbers mapped, old to new, and the
/// target's rows with the copy's added. Built before anything is written, so a renumber never lands on another of
/// the copy's own numbers.
/// </summary>
public sealed class ParameterMerge
{
    private ParameterMerge(Dictionary<int, int> map, Dictionary<string, string> renamed, JsonArray? rows)
    {
        Map = map;
        Renamed = renamed;
        Rows = rows;
    }

    /// <summary>Each incoming placeholder number's number in the target.</summary>
    public IReadOnlyDictionary<int, int> Map { get; }

    /// <summary>Incoming Variables renamed because the target uses the name for another row.</summary>
    public IReadOnlyDictionary<string, string> Renamed { get; }

    /// <summary>The target's <c>parameters</c> with the copy's rows added; null when the target's rows stay as they are.</summary>
    public JsonArray? Rows { get; }

    /// <summary>Whether the copy's buildings must be written with new numbers.</summary>
    public bool Renumbers => Map.Any(p => p.Key != p.Value);

    public const string TooMany = "The blueprint would need more than ten parameters.";

    /// <summary>
    /// The merge of a copy (<paramref name="rows"/>, the buildings and schedules it places) into <paramref name="target"/>;
    /// null when the copy holds no parameters. <paramref name="refusal"/> is set, and null returned, when more than ten would be needed.
    /// </summary>
    public static ParameterMerge? Plan(JsonObject target, JsonArray? rows, IEnumerable<JsonObject> entities, IEnumerable<JsonObject> schedules,
        out string? refusal)
    {
        refusal = null;
        var incomingRows = rows?.OfType<JsonObject>().Select(r => new ParameterRow(r)).ToList() ?? [];
        var incoming = new HashSet<int>();
        foreach (var e in entities) ParameterCopy.Placeholders(e, incoming, entity: true);
        foreach (var s in schedules) ParameterCopy.Placeholders(s, incoming);
        foreach (var r in incomingRows)
        {
            if (r.IsId && Parameters.PlaceholderNumber(r.Id) is int n and >= 0) incoming.Add(n);
            if (Parameters.PlaceholderNumber(r.IngredientOfSource) is int s and >= 0) incoming.Add(s);
        }
        if (incoming.Count == 0 && incomingRows.Count == 0) return null;

        var targetRows = Parameters.Rows(target);
        var used = new HashSet<int>();
        if (target["entities"] is JsonArray targetEntities)
            foreach (var e in targetEntities.OfType<JsonObject>()) ParameterCopy.Placeholders(e, used, entity: true);
        if (target["schedules"] is JsonArray targetSchedules) ParameterCopy.Placeholders(targetSchedules, used);
        foreach (var r in targetRows)
            if (r.IsId && Parameters.PlaceholderNumber(r.Id) is int n and >= 0) used.Add(n);

        JsonObject RowOf(int n) =>
            incomingRows.FirstOrDefault(r => r.IsId && r.Id == Parameters.PlaceholderName(n))?.Json
            ?? new JsonObject { ["type"] = "id", ["id"] = Parameters.PlaceholderName(n) };
        // The target's row of a number; a placeholder it holds with no row stands for the bare row (§9).
        JsonObject? TargetRowOf(int n) => targetRows.FirstOrDefault(r => r.IsId && r.Id == Parameters.PlaceholderName(n))?.Json
            ?? (used.Contains(n) ? new JsonObject { ["type"] = "id", ["id"] = Parameters.PlaceholderName(n) } : null);

        // Kept: the same row in the target. Then those free in the target keep their number; the rest take the lowest free.
        var map = new Dictionary<int, int>();
        foreach (int n in incoming)
            if (TargetRowOf(n) is { } t && JsonNode.DeepEquals(t, RowOf(n))) map[n] = n;
        var taken = new HashSet<int>(used);
        foreach (int n in incoming.Order())
            if (!map.ContainsKey(n) && !taken.Contains(n))
            {
                map[n] = n;
                taken.Add(n);
            }
        foreach (int n in incoming.Order())
        {
            if (map.ContainsKey(n)) continue;
            int free = Parameters.LowestFree(taken);
            if (free < 0)
            {
                refusal = TooMany;
                return null;
            }
            map[n] = free;
            taken.Add(free);
        }

        // Variables the target already uses for another row take a suffix.
        var targetVariables = new HashSet<string>(targetRows.Where(r => r.IsNumber && r.Variable is { Length: > 0 }).Select(r => r.Variable!), StringComparer.Ordinal);
        var renamed = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var r in incomingRows)
        {
            if (!r.IsNumber || r.Variable is not { Length: > 0 } v || !targetVariables.Contains(v) || renamed.ContainsKey(v)) continue;
            if (targetRows.Any(t => JsonNode.DeepEquals(t.Json, Mapped(r, map, renamed)))) continue; // the same row: nothing to add
            int k = 2;
            while (targetVariables.Contains(v + "_" + k) || incomingRows.Any(o => o.Variable == v + "_" + k)) k++;
            renamed[v] = v + "_" + k;
        }

        var added = new List<JsonObject>();
        var bare = new HashSet<int>(incoming);
        foreach (var r in incomingRows)
        {
            if (r.IsId && Parameters.PlaceholderNumber(r.Id) is int n and >= 0)
            {
                bare.Remove(n);
                if (map[n] == n && TargetRowOf(n) is { } same && JsonNode.DeepEquals(same, r.Json)) continue;
            }
            var mapped = Mapped(r, map, renamed);
            if (targetRows.Any(t => JsonNode.DeepEquals(t.Json, mapped)) || added.Any(a => JsonNode.DeepEquals(a, mapped))) continue;
            added.Add(mapped);
        }
        foreach (int n in bare.Order())
            if (TargetRowOf(map[n]) is null)
                added.Add(new JsonObject { ["type"] = "id", ["id"] = Parameters.PlaceholderName(map[n]) });

        JsonArray? merged = null;
        if (added.Count > 0)
        {
            merged = new JsonArray();
            foreach (var r in targetRows) merged.Add(r.Json.DeepClone());
            foreach (var a in added) merged.Add(a);
        }
        return new ParameterMerge(map, renamed, merged);
    }

    private static JsonObject Mapped(ParameterRow row, IReadOnlyDictionary<int, int> map, IReadOnlyDictionary<string, string> renamed)
    {
        var copy = new ParameterRow((JsonObject)ParameterCopy.Renumbered(row.Json, map));
        if (copy.IsNumber)
        {
            if (copy.Variable is { } v && renamed.TryGetValue(v, out string? nv)) copy.Put("variable", nv);
            if (copy.Formula is { } f) copy.Put("formula", ParameterCopy.Formula(f, map, renamed));
        }
        return copy.Json;
    }

    /// <summary>A building or schedule of the copy as it goes into the target.</summary>
    public JsonObject Place(JsonObject node, bool entity) => (JsonObject)ParameterCopy.Renumbered(node, Map, entity);
}
