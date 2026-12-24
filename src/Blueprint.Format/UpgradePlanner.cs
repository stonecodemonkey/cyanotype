using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>One mapper of an upgrade planner: From becomes To. A From with no quality matches every quality; a To
/// with none keeps the building's own.</summary>
public sealed record UpgradeMapper(int Index, string? FromType, string? FromName, string? FromQuality, string? FromComparator,
    string? ToType, string? ToName, string? ToQuality);

/// <summary>
/// An upgrade planner's settings (docs/toolbar-design.md §3, from the planner export run): under <c>settings</c>, null on
/// a fresh one; <c>mappers</c> a sparse list of {from, to, index} with indices from 0. From is {type, name, quality?,
/// comparator?} and To {type, name, quality?}; modules map as type "item". Fields the designer doesn't use
/// (<c>module_filter</c>, <c>module_limit</c>, <c>module_slots</c>) are kept as they are.
/// </summary>
public sealed class UpgradeSettings
{
    public IReadOnlyList<UpgradeMapper> Mappers { get; init; } = [];

    public static UpgradeSettings Read(JsonObject? planner)
    {
        if (planner?["settings"] is not JsonObject s || s["mappers"] is not JsonArray list) return new UpgradeSettings();
        var mappers = new List<UpgradeMapper>();
        foreach (var m in list.OfType<JsonObject>())
        {
            if (Int(m["index"]) is not int index) continue;
            var from = m["from"] as JsonObject;
            var to = m["to"] as JsonObject;
            mappers.Add(new UpgradeMapper(index, Str(from?["type"]), Str(from?["name"]), Str(from?["quality"]), Str(from?["comparator"]),
                Str(to?["type"]), Str(to?["name"]), Str(to?["quality"])));
        }
        return new UpgradeSettings { Mappers = mappers.OrderBy(m => m.Index).ToList() };
    }

    private static int? Int(JsonNode? node) => node is JsonValue v && v.TryGetValue(out int n) ? n : null;
    private static string? Str(JsonNode? node) => node is JsonValue v && v.TryGetValue(out string? s) && s.Length > 0 ? s : null;

    /// <summary>Whether a quality matches a From's: any when it names none; else by its comparator ("=" when it names none).</summary>
    public static bool QualityMatches(string quality, string? fromQuality, string? comparator, Func<string, int> level)
    {
        if (fromQuality is null) return true;
        int a = level(quality), b = level(fromQuality);
        return (comparator ?? "=") switch
        {
            "!=" or "≠" => a != b,
            ">" => a > b,
            ">=" or "≥" => a >= b,
            "<" => a < b,
            "<=" or "≤" => a <= b,
            _ => a == b,
        };
    }

    /// <summary>
    /// What a building becomes under the box (the first mapper, by index, whose From it matches and whose pair the rule
    /// allows): its new name and quality, or null when no mapper takes it or nothing would change. A From with no To
    /// follows the building's <c>next_upgrade</c>.
    /// </summary>
    public (string Name, string Quality)? Upgrade(string name, string quality, Func<string, int> level,
        Func<string, string, bool> allowed, Func<string, string?> nextUpgrade)
    {
        foreach (var m in Mappers)
        {
            if (m.FromType is not (null or "entity") || m.FromName != name || !QualityMatches(quality, m.FromQuality, m.FromComparator, level)) continue;
            string? to = m.ToName ?? nextUpgrade(name);
            if (to is null || !allowed(name, to)) continue;
            var result = (to, m.ToQuality ?? quality);
            if (result == (name, quality)) continue;
            return result;
        }
        return null;
    }

    /// <summary>
    /// What a building becomes under Shift+drag, the game's downgrade: a building a mapper's To names (at its quality,
    /// when it names one) goes back to the From (at the From's quality when it names one with "=", else its own).
    /// </summary>
    public (string Name, string Quality)? Downgrade(string name, string quality, Func<string, string, bool> allowed, Func<string, string?> nextUpgrade)
    {
        foreach (var m in Mappers)
        {
            if (m.FromType is not (null or "entity") || m.FromName is not { } from) continue;
            string? to = m.ToName ?? nextUpgrade(from);
            if (to != name || m.ToQuality is { } tq && tq != quality || !allowed(from, to)) continue;
            string back = m.FromQuality is { } fq && (m.FromComparator ?? "=") == "=" ? fq : quality;
            if ((from, back) == (name, quality)) continue;
            return (from, back);
        }
        return null;
    }

    /// <summary>Module mappers (type "item"): what a module in a building becomes, as <see cref="Upgrade"/> does for buildings.</summary>
    public (string Name, string Quality)? UpgradeModule(string name, string quality, Func<string, int> level)
    {
        foreach (var m in Mappers)
            if (m.FromType == "item" && m.FromName == name && m.ToName is { } to && QualityMatches(quality, m.FromQuality, m.FromComparator, level)
                && (to, m.ToQuality ?? quality) is var result && result != (name, quality))
                return result;
        return null;
    }

    /// <summary>Module mappers backwards, for Shift+drag.</summary>
    public (string Name, string Quality)? DowngradeModule(string name, string quality)
    {
        foreach (var m in Mappers)
            if (m.FromType == "item" && m.ToName == name && m.FromName is { } from && (m.ToQuality is null || m.ToQuality == quality))
            {
                string back = m.FromQuality is { } fq && (m.FromComparator ?? "=") == "=" ? fq : quality;
                if ((from, back) != (name, quality)) return (from, back);
            }
        return null;
    }

    // ---- Changing them (each through an edit of the planner's JSON) ----

    /// <summary>Sets one side ("from" or "to") of mapper <paramref name="index"/>, or clears it (name null); a mapper with
    /// neither side goes. The rest of that side (module_filter, module_limit, ...) is kept.</summary>
    public static void SetSide(JsonObject planner, int index, string side, string? type, string? name, string? quality, string? comparator = null)
    {
        var settings = DeconstructionSettings.SettingsOf(planner);
        var list = settings["mappers"] as JsonArray;
        if (list is null)
        {
            list = [];
            settings["mappers"] = list;
        }
        var mapper = list.OfType<JsonObject>().FirstOrDefault(m => Int(m["index"]) == index);
        if (mapper is null)
        {
            if (name is null)
            {
                Tidy(planner);
                return;
            }
            mapper = new JsonObject { ["index"] = index };
            int at = list.Count(n => n is JsonObject o && (Int(o["index"]) ?? 0) < index);
            list.Insert(at, mapper);
        }
        if (name is null) mapper.Remove(side);
        else
        {
            var part = mapper[side] as JsonObject ?? new JsonObject();
            var kept = part.Where(kv => kv.Key is not ("type" or "name" or "quality" or "comparator")).Select(kv => (kv.Key, kv.Value?.DeepClone())).ToList();
            part = new JsonObject { ["type"] = type ?? "entity", ["name"] = name };
            if (quality is not null)
            {
                part["quality"] = quality;
                if (side == "from") part["comparator"] = comparator ?? "=";
            }
            foreach (var (key, value) in kept) part[key] = value;
            mapper[side] = part;
            // The game's order: from, to, index, then anything else.
            var ordered = new[] { "from", "to", "index" }.Where(mapper.ContainsKey).Select(k => (k, mapper[k]?.DeepClone()))
                .Concat(mapper.Where(kv => kv.Key is not ("from" or "to" or "index")).Select(kv => (kv.Key, kv.Value?.DeepClone()))).ToList();
            mapper.Clear();
            foreach (var (key, value) in ordered) mapper[key] = value;
        }
        if (!mapper.ContainsKey("from") && !mapper.ContainsKey("to")) list.Remove(mapper);
        Tidy(planner);
    }

    private static void Tidy(JsonObject planner)
    {
        if (planner["settings"] is JsonObject s && s["mappers"] is JsonArray { Count: 0 }) s.Remove("mappers");
        DeconstructionSettings.Tidy(planner);
    }
}

/// <summary>
/// Buildings changed in place by an upgrade planner: name and quality, and modules in them; everything else (position,
/// direction, settings, wires, entity number) stays, as the game's upgrade keeps them. Undo puts each back as it was.
/// </summary>
public sealed class UpgradeEntities : IEdit
{
    private readonly List<(JsonObject Entity, string Name, string Quality, IReadOnlyDictionary<(string, string), (string, string)> Modules)> _changes;
    private readonly List<(JsonObject Entity, JsonObject Before, JsonObject After)> _done = [];

    /// <param name="changes">Each building, what it becomes, and its modules' changes by (name, quality).</param>
    public UpgradeEntities(string description,
        IEnumerable<(BlueprintEntity Entity, string Name, string Quality, IReadOnlyDictionary<(string, string), (string, string)> Modules)> changes)
    {
        Description = description;
        _changes = changes.Select(c => (c.Entity.Json, c.Name, c.Quality, c.Modules)).ToList();
    }

    public string Description { get; }

    public void Do(Blueprint blueprint)
    {
        if (_done.Count > 0)
        {
            foreach (var (entity, _, after) in _done) Restore(entity, after);
            return;
        }
        foreach (var (json, name, quality, modules) in _changes)
        {
            var before = (JsonObject)json.DeepClone();
            var entity = new BlueprintEntity(json);
            if (json["name"]?.GetValue<string>() != name) json["name"] = name;
            entity.Quality = quality;
            if (modules.Count > 0 && json["items"] is JsonArray items)
                foreach (var item in items.OfType<JsonObject>())
                    if (item["id"] is JsonObject id && id["name"] is JsonValue n && n.TryGetValue(out string? mod))
                    {
                        string q = id["quality"] is JsonValue qv && qv.TryGetValue(out string? qs) ? qs : "normal";
                        if (!modules.TryGetValue((mod, q), out var to)) continue;
                        id["name"] = to.Item1;
                        if (to.Item2 == "normal") id.Remove("quality");
                        else id["quality"] = to.Item2;
                    }
            _done.Add((json, before, (JsonObject)json.DeepClone()));
        }
    }

    public void Undo(Blueprint blueprint)
    {
        foreach (var (entity, before, _) in _done) Restore(entity, before);
    }

    private static void Restore(JsonObject target, JsonObject state)
    {
        target.Clear();
        foreach (var (key, value) in state) target[key] = value?.DeepClone();
    }
}
