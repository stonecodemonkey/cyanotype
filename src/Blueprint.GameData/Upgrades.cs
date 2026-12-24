using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// Which building an upgrade planner may map to which (docs/toolbar-design.md §3, "Which To is allowed"), worked out
/// from the game data as the API's UpgradeItemPrototype page states the rule, so mods' buildings follow it:
/// <list type="bullet">
/// <item>a From is minable, has no <c>not-upgradable</c> flag, isn't hidden, and mines into no hidden item;</item>
/// <item>a To is built by at least one item that isn't hidden;</item>
/// <item>From and To share the <c>fast_replaceable_group</c>, the <c>collision_box</c> and the <c>collision_mask</c> (a mask
/// left out is the type's default); an underground belt and a belt never map to each other;</item>
/// <item>any building also maps to itself, at another quality.</item>
/// </list>
/// The automatic upgrade (a From with no To) is the building's <c>next_upgrade</c>.
/// </summary>
public sealed class UpgradeRules
{
    private sealed record Entry(bool Source, bool Target, string? Group, string? Next);

    private readonly Dictionary<string, Entry> _entries;
    private readonly Dictionary<string, List<string>> _groups;

    private UpgradeRules(Dictionary<string, Entry> entries)
    {
        _entries = entries;
        _groups = entries.Where(e => e.Value.Group is not null && e.Value.Target)
            .GroupBy(e => e.Value.Group!).ToDictionary(g => g.Key, g => g.Select(e => e.Key).ToList(), StringComparer.Ordinal);
    }

    /// <summary>No rules: nothing maps (game data not read).</summary>
    public static UpgradeRules Empty { get; } = new([]);

    /// <summary>Whether an upgrade planner may name this building as a From.</summary>
    public bool CanUpgrade(string from) => _entries.TryGetValue(from, out var e) && e.Source;

    /// <summary>Whether a mapper from <paramref name="from"/> to <paramref name="to"/> is one the game's window allows.</summary>
    public bool Allowed(string from, string to)
    {
        if (!_entries.TryGetValue(from, out var f) || !f.Source || !_entries.TryGetValue(to, out var t) || !t.Target) return false;
        return from == to || f.Group is not null && f.Group == t.Group;
    }

    /// <summary>What a From may map to: itself (another quality) and the rest of its group.</summary>
    public IReadOnlyList<string> TargetsFor(string from)
    {
        if (!_entries.TryGetValue(from, out var f) || !f.Source) return [];
        if (f.Group is null || !_groups.TryGetValue(f.Group, out var group)) return f.Target ? [from] : [];
        return group.Contains(from) ? group : [from, .. group];
    }

    /// <summary>The building's <c>next_upgrade</c>, what a From with no To becomes; null when it has none.</summary>
    public string? NextUpgrade(string from) => _entries.TryGetValue(from, out var e) ? e.Next : null;

    internal static UpgradeRules Read(JsonElement raw, CollisionLayers layers, IReadOnlyDictionary<string, CollisionMask> defaultMasks)
    {
        static bool Flag(JsonElement e, string flag) =>
            e.TryGetProperty("flags", out var f) && f.ValueKind == JsonValueKind.Array
            && f.EnumerateArray().Any(x => x.ValueKind == JsonValueKind.String && x.GetString() == flag);
        static bool Hidden(JsonElement e) => e.TryGetProperty("hidden", out var h) && h.ValueKind == JsonValueKind.True || Flag(e, "hidden");
        static string? Text(JsonElement e, string key) =>
            e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;

        // Items: which are hidden, and which entities a visible item builds.
        var hiddenItems = new HashSet<string>(StringComparer.Ordinal);
        var builtByVisible = new HashSet<string>(StringComparer.Ordinal);
        foreach (var type in raw.EnumerateObject())
        {
            if (type.Value.ValueKind != JsonValueKind.Object) continue;
            foreach (var proto in type.Value.EnumerateObject())
            {
                if (proto.Value.ValueKind != JsonValueKind.Object) continue;
                bool hidden = Hidden(proto.Value);
                if (hidden) hiddenItems.Add(proto.Name);
                if (!hidden && Text(proto.Value, "place_result") is { } placed) builtByVisible.Add(placed);
            }
        }

        static IEnumerable<string> MinedInto(JsonElement minable)
        {
            if (Text(minable, "result") is { } result) yield return result;
            if (minable.TryGetProperty("results", out var results) && results.ValueKind == JsonValueKind.Array)
                foreach (var r in results.EnumerateArray())
                    if (r.ValueKind == JsonValueKind.Object && (Text(r, "type") ?? "item") == "item" && Text(r, "name") is { } name)
                        yield return name;
        }

        var entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        foreach (var type in raw.EnumerateObject())
        {
            if (type.Value.ValueKind != JsonValueKind.Object) continue;
            foreach (var proto in type.Value.EnumerateObject())
            {
                var p = proto.Value;
                if (p.ValueKind != JsonValueKind.Object || !p.TryGetProperty("collision_box", out var cb) || !Prototypes.TryReadBox(cb, out Box box)) continue;
                bool target = builtByVisible.Contains(proto.Name);
                bool source = p.TryGetProperty("minable", out var minable) && minable.ValueKind == JsonValueKind.Object
                    && !Flag(p, "not-upgradable") && !Hidden(p) && !MinedInto(minable).Any(hiddenItems.Contains);
                if (!source && !target) continue;
                string? group = null;
                if (Text(p, "fast_replaceable_group") is { } frg)
                {
                    var mask = p.TryGetProperty("collision_mask", out var m) && m.ValueKind == JsonValueKind.Object
                        ? layers.Read(m) : defaultMasks.GetValueOrDefault(type.Name);
                    string kind = type.Name switch { "underground-belt" => "underground", "transport-belt" => "belt", _ => "" };
                    group = FormattableString.Invariant($"{frg}|{kind}|{box.Left},{box.Top},{box.Right},{box.Bottom}|{mask.Layers}|{mask.NotCollidingWithItself}");
                }
                entries.TryAdd(proto.Name, new Entry(source, target, group, Text(p, "next_upgrade")));
            }
        }
        return new UpgradeRules(entries);
    }
}
