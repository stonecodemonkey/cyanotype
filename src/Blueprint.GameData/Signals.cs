using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>A signal the game's picker offers: its type as a blueprint names it, its name and its icon.</summary>
public sealed record SignalChoice(string Type, string Name, IReadOnlyList<IconLayer> Icon);

/// <summary>A tab of the signal picker: an item group's icon and its rows (subgroups) of signals.</summary>
public sealed record SignalGroup(string Name, IReadOnlyList<IconLayer> Icon, IReadOnlyList<IReadOnlyList<SignalChoice>> Rows);

/// <summary>
/// Every signal the game's "Select a signal" window offers, by its tabs (item groups) and rows (subgroups),
/// as the user's screenshots of every tab show it (2026-12-20):
/// <list type="bullet">
/// <item>items, fluids, virtual signals, space locations, asteroid chunks and qualities that aren't hidden;</item>
/// <item>recipes that aren't hidden and whose icon no item, fluid or virtual signal shares (the game's own rule
/// for <c>hide_from_signal_gui</c> when a recipe doesn't set it): barrelling, oil processing, ...;</item>
/// <item>buildings and other entities shown in the Factoriopedia whose icon no item, fluid or virtual signal
/// shares: trees, rocks, cliffs, enemies, asteroids, curved rails (31 enemies and 81 environment entries, as
/// the game's tabs hold).</item>
/// </list>
/// Each row is sorted by the game's order strings; a prototype with no subgroup goes to "other" (Unsorted).
/// </summary>
public sealed class SignalCatalog
{
    /// <summary>The virtual signals that stand for many: only some settings take them (Enable if: anything and everything).</summary>
    public static readonly string[] Wildcards = ["signal-everything", "signal-anything", "signal-each"];

    private readonly Dictionary<(string Type, string Name), SignalChoice> _byKey = new();

    public IReadOnlyList<SignalGroup> Groups { get; private set; } = [];

    public SignalChoice? Find(string type, string name) => _byKey.GetValueOrDefault((type, name));

    /// <summary>The tabs with only the wildcards <paramref name="wildcards"/> allows; a tab left empty goes.</summary>
    public IReadOnlyList<SignalGroup> GroupsFor(IReadOnlySet<string> wildcards) =>
        Groups.Select(g => g with
            {
                Rows = g.Rows.Select(r => (IReadOnlyList<SignalChoice>)r
                        .Where(s => s.Type != "virtual" || !Wildcards.Contains(s.Name) || wildcards.Contains(s.Name)).ToList())
                    .Where(r => r.Count > 0).ToList(),
            })
            .Where(g => g.Rows.Count > 0).ToList();

    internal static SignalCatalog Read(JsonElement raw, Func<JsonElement, IReadOnlyList<IconLayer>> readIcon)
    {
        static string Str(JsonElement e, string name, string fallback = "") =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : fallback;
        static bool Flag(JsonElement e, string name, bool fallback = false) =>
            e.TryGetProperty(name, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.ValueKind == JsonValueKind.True : fallback;
        static string IconKey(IReadOnlyList<IconLayer> icon) => string.Join("|", icon.Select(l => l.Path));

        var groups = new Dictionary<string, (string Order, IReadOnlyList<IconLayer> Icon)>(StringComparer.Ordinal);
        var subgroups = new Dictionary<string, (string Group, string Order)>(StringComparer.Ordinal);
        if (raw.TryGetProperty("item-group", out var ig) && ig.ValueKind == JsonValueKind.Object)
            foreach (var g in ig.EnumerateObject())
                groups[g.Name] = (Str(g.Value, "order"), readIcon(g.Value));
        if (raw.TryGetProperty("item-subgroup", out var isg) && isg.ValueKind == JsonValueKind.Object)
            foreach (var s in isg.EnumerateObject())
                subgroups[s.Name] = (Str(s.Value, "group", "other"), Str(s.Value, "order"));

        var entries = new List<(string Subgroup, string Order, SignalChoice Signal)>();
        var plainIcons = new HashSet<string>(StringComparer.Ordinal); // items', fluids' and virtual signals' icons
        var products = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        var entityCandidates = new List<(string Name, JsonElement P)>();

        foreach (var type in raw.EnumerateObject())
        {
            if (type.Value.ValueKind != JsonValueKind.Object) continue;
            string? signalType = type.Name switch
            {
                "fluid" => "fluid",
                "virtual-signal" => "virtual",
                "space-location" or "planet" => "space-location",
                "asteroid-chunk" => "asteroid-chunk",
                "quality" => "quality",
                "recipe" or "technology" or "tile" or "item-group" or "item-subgroup" => "",
                _ => null,
            };
            foreach (var proto in type.Value.EnumerateObject())
            {
                var p = proto.Value;
                if (p.ValueKind != JsonValueKind.Object) continue;
                bool item = signalType is null && p.TryGetProperty("stack_size", out _); // every kind of item has a stack size
                if (item || signalType is "fluid") products.TryAdd((item ? "item:" : "fluid:") + proto.Name, p);
                if (signalType is null && !item)
                {
                    if (p.TryGetProperty("collision_box", out _) || p.TryGetProperty("selection_box", out _)) entityCandidates.Add((proto.Name, p));
                    continue;
                }
                if (signalType is "") continue;
                if (Flag(p, "hidden") || Flag(p, "parameter")) continue;
                if (signalType == "asteroid-chunk" && Flag(p, "hide_from_signal_gui")) continue;
                var icon = readIcon(p);
                if (icon.Count == 0) continue;
                string kind = item ? "item" : signalType!;
                if (kind is "item" or "fluid" or "virtual") plainIcons.Add(IconKey(icon));
                entries.Add((Str(p, "subgroup", DefaultSubgroup(kind)), Str(p, "order"), new SignalChoice(kind, proto.Name, icon)));
            }
        }

        if (raw.TryGetProperty("recipe", out var recipes) && recipes.ValueKind == JsonValueKind.Object)
            foreach (var r in recipes.EnumerateObject())
            {
                var p = r.Value;
                if (p.ValueKind != JsonValueKind.Object || Flag(p, "hidden") || Flag(p, "parameter")) continue;
                var icon = readIcon(p);
                bool hide = p.TryGetProperty("hide_from_signal_gui", out var h) && h.ValueKind is JsonValueKind.True or JsonValueKind.False
                    ? h.ValueKind == JsonValueKind.True
                    : icon.Count == 0 || plainIcons.Contains(IconKey(icon)); // no icon of its own: its product's, so the same
                if (hide || icon.Count == 0) continue;
                JsonElement? product = null;
                string main = Str(p, "main_product");
                if (main.Length == 0 && p.TryGetProperty("results", out var results) && results.ValueKind == JsonValueKind.Array && results.GetArrayLength() == 1)
                    main = Str(results[0], "name");
                if (main.Length > 0)
                    product = products.TryGetValue("item:" + main, out var it) ? it : products.TryGetValue("fluid:" + main, out var fl) ? fl : null;
                string subgroup = Str(p, "subgroup", product is { } pr ? Str(pr, "subgroup", "other") : "other");
                string order = Str(p, "order", product is { } po ? Str(po, "order") : "");
                entries.Add((subgroup, order, new SignalChoice("recipe", r.Name, icon)));
            }

        foreach (var (name, p) in entityCandidates)
        {
            bool hidden = Flag(p, "hidden");
            if (hidden || Flag(p, "hidden_in_factoriopedia", hidden)) continue;
            var icon = readIcon(p);
            if (icon.Count == 0 || plainIcons.Contains(IconKey(icon))) continue;
            entries.Add((Str(p, "subgroup", "other"), Str(p, "order"), new SignalChoice("entity", name, icon)));
        }

        var catalog = new SignalCatalog();
        foreach (var e in entries) catalog._byKey.TryAdd((e.Signal.Type, e.Signal.Name), e.Signal);
        catalog.Groups = entries
            .GroupBy(e => subgroups.TryGetValue(e.Subgroup, out var sg) ? sg.Group : "other")
            .OrderBy(g => groups.TryGetValue(g.Key, out var info) ? info.Order : "", StringComparer.Ordinal).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new SignalGroup(g.Key, groups.TryGetValue(g.Key, out var info) ? info.Icon : [],
                g.GroupBy(e => e.Subgroup)
                    .OrderBy(s => subgroups.TryGetValue(s.Key, out var sg) ? sg.Order : "", StringComparer.Ordinal).ThenBy(s => s.Key, StringComparer.Ordinal)
                    .Select(s => (IReadOnlyList<SignalChoice>)s.OrderBy(e => e.Order, StringComparer.Ordinal).ThenBy(e => e.Signal.Name, StringComparer.Ordinal)
                        .Select(e => e.Signal).ToList())
                    .ToList()))
            .ToList();
        return catalog;
    }

    /// <summary>The subgroup the game gives a prototype that names none.</summary>
    private static string DefaultSubgroup(string kind) => kind switch
    {
        "fluid" => "fluid",
        "virtual" => "virtual-signal",
        "quality" => "qualities",
        _ => "other",
    };
}
