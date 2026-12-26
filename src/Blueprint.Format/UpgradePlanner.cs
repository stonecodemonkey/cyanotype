using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>One mapper of an upgrade planner: From becomes To. A From with no quality matches every quality; a To with
/// none gives normal (docs/upgrade-modules.md §3.1, AA and S). The module settings (§1): a module mapper's Entity filter
/// (<c>module_filter</c>) and Count limit (<c>module_limit</c>), a building mapper's Module slots (<c>module_slots</c>, an
/// empty slot with a null name).</summary>
public sealed record UpgradeMapper(int Index, string? FromType, string? FromName, string? FromQuality, string? FromComparator,
    string? ToType, string? ToName, string? ToQuality)
{
    public ItemFilter? ModuleFilter { get; init; }
    public int? ModuleLimit { get; init; }
    public IReadOnlyList<(string? Name, string? Quality)>? ModuleSlots { get; init; }
}

/// <summary>A module in a slot, at a quality ("normal" written out).</summary>
public readonly record struct ModuleInSlot(string Name, string Quality);

/// <summary>
/// An upgrade planner's settings (docs/toolbar-design.md §3, docs/upgrade-modules.md): under <c>settings</c>, null on a
/// fresh one; <c>mappers</c> a sparse list of {from, to, index} with indices from 0. From is {type, name, quality?,
/// comparator?, module_filter?} and To {type, name, quality?, module_limit?, module_slots?}; modules map as type "item".
/// </summary>
public sealed class UpgradeSettings
{
    /// <summary>The hidden item the game's module pickers end with: as a To it takes modules out, as a From it fills empty
    /// slots (§2, §3.1 AJ to AL).</summary>
    public const string EmptyModuleSlot = "empty-module-slot";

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
            ItemFilter? filter = from?["module_filter"] is JsonObject f && Str(f["name"]) is { } fn
                ? ItemFilter.Of(fn, Str(f["quality"]), Str(f["comparator"])) : null;
            List<(string?, string?)>? slots = null;
            if (to?["module_slots"] is JsonArray ms)
            {
                slots = [];
                foreach (var e in ms) slots.Add(e is JsonObject o ? (Str(o["name"]), Str(o["quality"])) : (null, null));
            }
            mappers.Add(new UpgradeMapper(index, Str(from?["type"]), Str(from?["name"]), Str(from?["quality"]), Str(from?["comparator"]),
                Str(to?["type"]), Str(to?["name"]), Str(to?["quality"]))
            {
                ModuleFilter = filter,
                ModuleLimit = Int(to?["module_limit"]) is int n and > 0 ? n : null,
                ModuleSlots = slots,
            });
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
    /// What a building becomes under the box (the first building mapper, by index, whose From it matches and whose pair
    /// the rule allows): its new name and quality, and the mapper (for its Module slots); null when no mapper takes it.
    /// A To with no quality gives normal (AA); a From with no To follows the building's <c>next_upgrade</c> at its own
    /// quality (AB). A mapper that changes nothing takes the building only when it has Module slots (H).
    /// </summary>
    public (string Name, string Quality, UpgradeMapper Mapper)? Upgrade(string name, string quality, Func<string, int> level,
        Func<string, string, bool> allowed, Func<string, string?> nextUpgrade)
    {
        foreach (var m in Mappers)
        {
            if (m.FromType is not (null or "entity") || m.FromName != name || !QualityMatches(quality, m.FromQuality, m.FromComparator, level)) continue;
            string? to = m.ToName ?? nextUpgrade(name);
            if (to is null || !allowed(name, to)) continue;
            string q = m.ToName is null ? quality : m.ToQuality ?? "normal";
            if ((to, q) == (name, quality) && m.ModuleSlots is null) continue;
            return (to, q, m);
        }
        return null;
    }

    /// <summary>
    /// What a building becomes under a right drag, the game's downgrade (reverse_select) (the designer's reading, §5.5): a building that is a
    /// mapper's To at the To's quality (normal when it names none; any quality for a From with no To) goes back to the
    /// From, at the From's quality when it names one with "=", else its own.
    /// </summary>
    public (string Name, string Quality)? Downgrade(string name, string quality, Func<string, string, bool> allowed, Func<string, string?> nextUpgrade)
    {
        foreach (var m in Mappers)
        {
            if (m.FromType is not (null or "entity") || m.FromName is not { } from) continue;
            string? to = m.ToName ?? nextUpgrade(from);
            if (to != name || m.ToName is not null && (m.ToQuality ?? "normal") != quality || !allowed(from, to)) continue;
            string back = m.FromQuality is { } fq && (m.FromComparator ?? "=") == "=" ? fq : quality;
            if ((from, back) == (name, quality)) continue;
            return (from, back);
        }
        return null;
    }

    /// <summary>
    /// A building's modules after the box (§5.3): <paramref name="slots"/> are its module slots before (null for empty,
    /// already cut or padded to the new building's <paramref name="slotCount"/> by the caller or not: this cuts them).
    /// With <paramref name="mapperSlots"/> (the building mapper's Module slots) it holds exactly those, each where the
    /// building takes it. Otherwise each module mapper applies in index order: only where the Entity filter matches the
    /// building as it was (<paramref name="oldName"/>, <paramref name="oldQuality"/>; AC), and the building takes the To
    /// module (V); its candidates the From module at a matching quality, lowest quality first, then by slot (S, T, AD),
    /// or the empty slots in order for Empty module slot (AK); each slot changing once (AF); up to Count limit of the To
    /// at the To's quality, earlier mappers' included (C, T, U, AE). Empty module slot as a To empties (AJ).
    /// <paramref name="reverse"/> runs the module mappers backwards for a right drag (downgrade) (§5.5); <paramref name="mappers"/> false
    /// only cuts the slots to <paramref name="slotCount"/>. Null when nothing changes. The filter is matched against the
    /// building given; which one that is (before or after an upgrade) is the caller's rule (UpgradeBox).
    /// </summary>
    public IReadOnlyList<ModuleInSlot?>? PlanModules(string oldName, string oldQuality, int slotCount, IReadOnlyList<ModuleInSlot?> slots,
        IReadOnlyList<(string? Name, string? Quality)>? mapperSlots, bool reverse, Func<string, bool> takes, Func<string, int> level, bool mappers = true)
    {
        var result = new ModuleInSlot?[slotCount];
        for (int k = 0; k < slotCount && k < slots.Count; k++) result[k] = slots[k];
        if (mapperSlots is not null && !reverse)
        {
            for (int k = 0; k < slotCount; k++)
                result[k] = k < mapperSlots.Count && mapperSlots[k].Name is { } n && n != EmptyModuleSlot && takes(n)
                    ? new ModuleInSlot(n, mapperSlots[k].Quality ?? "normal") : null;
        }
        else if (mappers)
        {
            var changed = new bool[slotCount];
            foreach (var m in Mappers)
            {
                if (m.FromType != "item" || m.FromName is not { } fromName || m.ToName is not { } toName) continue;
                if (m.ModuleFilter is { } f && (f.Name != oldName || !QualityMatches(oldQuality, f.Quality, f.Comparator, level))) continue;
                // Forwards From → To; backwards To → From. Empty module slot stands for an empty slot on either side.
                string matchName = reverse ? toName : fromName, giveName = reverse ? fromName : toName;
                string giveQuality = reverse ? (m.FromQuality is { } fq && (m.FromComparator ?? "=") == "=" ? fq : "normal") : m.ToQuality ?? "normal";
                bool matchEmpty = matchName == EmptyModuleSlot, giveEmpty = giveName == EmptyModuleSlot;
                if (reverse && toName == EmptyModuleSlot) continue; // the modules taken out aren't known
                if (!giveEmpty && !takes(giveName)) continue;
                bool Matches(ModuleInSlot s) => s.Name == matchName && (reverse
                    ? s.Quality == (m.ToQuality ?? "normal")
                    : QualityMatches(s.Quality, m.FromQuality, m.FromComparator, level));
                var candidates = Enumerable.Range(0, slotCount).Where(k => !changed[k] && (matchEmpty ? result[k] is null : result[k] is { } s && Matches(s)));
                if (!matchEmpty) candidates = candidates.OrderBy(k => level(result[k]!.Value.Quality)).ThenBy(k => k);
                int? limit = giveEmpty || reverse ? null : m.ModuleLimit;
                int count = limit is null ? 0 : result.Count(s => s is { } x && x.Name == giveName && x.Quality == giveQuality);
                foreach (int k in candidates.ToList())
                {
                    if (limit is { } max && count >= max) break;
                    result[k] = giveEmpty ? null : new ModuleInSlot(giveName, giveQuality);
                    changed[k] = true;
                    count++;
                }
            }
        }
        bool same = slots.Count == slotCount || slots.Skip(slotCount).All(s => s is null);
        for (int k = 0; same && k < slotCount; k++) same = Nullable.Equals(result[k], k < slots.Count ? slots[k] : null);
        return same ? null : result;
    }

    // ---- Changing them (each through an edit of the planner's JSON) ----

    private static readonly string[] FromOrder = ["type", "name", "quality", "comparator", "module_filter"];
    private static readonly string[] ToOrder = ["type", "name", "quality", "module_limit", "module_slots"];
    private static readonly string[] ModuleKeys = ["module_filter", "module_limit", "module_slots"];

    /// <summary>Sets one side ("from" or "to") of mapper <paramref name="index"/>, or clears it (name null); a mapper with
    /// neither side goes. The rest of that side is kept, but a side that changes between building and module loses its
    /// module settings (§4.7).</summary>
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
            bool typeChanged = Str(part["type"]) is { } old && old != (type ?? "entity");
            var kept = part.Where(kv => kv.Key is not ("type" or "name" or "quality" or "comparator") && !(typeChanged && ModuleKeys.Contains(kv.Key)))
                .Select(kv => (kv.Key, kv.Value?.DeepClone())).ToList();
            part = new JsonObject { ["type"] = type ?? "entity", ["name"] = name };
            if (quality is not null)
            {
                part["quality"] = quality;
                if (side == "from") part["comparator"] = comparator ?? "=";
            }
            foreach (var (key, value) in kept) part[key] = value;
            Reorder(part, side == "from" ? FromOrder : ToOrder);
            mapper[side] = part;
            Reorder(mapper, ["from", "to", "index"]);
        }
        if (!mapper.ContainsKey("from") && !mapper.ContainsKey("to")) list.Remove(mapper);
        Tidy(planner);
    }

    /// <summary>Sets a module mapper's Entity filter (<c>module_filter</c>), or takes it away (null): {name} at Any quality,
    /// else {name, quality, comparator}, normal written out (§1).</summary>
    public static void SetModuleFilter(JsonObject planner, int index, ItemFilter? filter) =>
        SetModuleKey(planner, index, "from", "module_filter", filter is { Name: { } n } f
            ? f.Quality is null ? new JsonObject { ["name"] = n } : new JsonObject { ["name"] = n, ["quality"] = f.Quality, ["comparator"] = f.Comparator ?? "=" }
            : null);

    /// <summary>Sets a module mapper's Count limit (<c>module_limit</c>); null or 0 takes it away, as the game writes no 0 (N).</summary>
    public static void SetModuleLimit(JsonObject planner, int index, int? limit) =>
        SetModuleKey(planner, index, "to", "module_limit", limit is int n and > 0 ? JsonValue.Create(n) : null);

    /// <summary>Sets a building mapper's Module slots (<c>module_slots</c>): one entry a slot, <c>{}</c> for an empty one,
    /// even all empty; null takes the list away (§4.5).</summary>
    public static void SetModuleSlots(JsonObject planner, int index, IReadOnlyList<(string? Name, string? Quality)>? slots)
    {
        JsonArray? array = null;
        if (slots is not null)
        {
            array = [];
            foreach (var (name, quality) in slots)
            {
                var o = new JsonObject();
                if (name is not null && name != EmptyModuleSlot)
                {
                    o["name"] = name;
                    if (quality is not null and not "normal") o["quality"] = quality;
                }
                array.Add(o);
            }
        }
        SetModuleKey(planner, index, "to", "module_slots", array);
    }

    private static void SetModuleKey(JsonObject planner, int index, string side, string key, JsonNode? value)
    {
        if (planner["settings"] is not JsonObject s || s["mappers"] is not JsonArray list) return;
        if (list.OfType<JsonObject>().FirstOrDefault(m => Int(m["index"]) == index)?[side] is not JsonObject part) return;
        if (value is null) part.Remove(key);
        else part[key] = value;
        Reorder(part, side == "from" ? FromOrder : ToOrder);
    }

    /// <summary>Puts the named keys first, in that order, and the rest after them as they were.</summary>
    private static void Reorder(JsonObject o, string[] order)
    {
        var all = order.Where(o.ContainsKey).Select(k => (k, o[k]?.DeepClone()))
            .Concat(o.Where(kv => !order.Contains(kv.Key)).Select(kv => (kv.Key, kv.Value?.DeepClone()))).ToList();
        o.Clear();
        foreach (var (key, value) in all) o[key] = value;
    }

    private static void Tidy(JsonObject planner)
    {
        if (planner["settings"] is JsonObject s && s["mappers"] is JsonArray { Count: 0 }) s.Remove("mappers");
        DeconstructionSettings.Tidy(planner);
    }
}

/// <summary>One building an upgrade planner changes: its new name and quality, and, when its modules change, its module
/// inventory and the new slots (null for an empty slot).</summary>
public sealed record UpgradeChange(BlueprintEntity Entity, string Name, string Quality, int Inventory = 0, IReadOnlyList<ModuleInSlot?>? Slots = null);

/// <summary>
/// Buildings changed in place by an upgrade planner: name and quality, and modules in them; everything else (position,
/// direction, settings, wires, entity number) stays, as the game's upgrade keeps them. Modules change slot by slot in the
/// module inventory only; entries of one module and quality merge and the entries are sorted in the game's menu order,
/// then by quality (§5.4). Undo puts each back as it was.
/// </summary>
public sealed class UpgradeEntities : IEdit
{
    private readonly List<UpgradeChange> _changes;
    private readonly Func<string, string?> _menuKey;
    private readonly Func<string, int?> _qualityLevel;
    private readonly List<(JsonObject Entity, JsonObject Before, JsonObject After)> _done = [];

    /// <param name="menuKey">An item's place in the game's menus, or null when unknown (sorted last).</param>
    /// <param name="qualityLevel">A quality's level, or null when unknown.</param>
    public UpgradeEntities(string description, IEnumerable<UpgradeChange> changes, Func<string, string?> menuKey, Func<string, int?> qualityLevel)
    {
        Description = description;
        _changes = changes.ToList();
        _menuKey = menuKey;
        _qualityLevel = qualityLevel;
    }

    public string Description { get; }

    public void Do(Blueprint blueprint)
    {
        if (_done.Count > 0)
        {
            foreach (var (entity, _, after) in _done) Restore(entity, after);
            return;
        }
        foreach (var change in _changes)
        {
            var json = change.Entity.Json;
            var before = (JsonObject)json.DeepClone();
            var entity = new BlueprintEntity(json);
            if (json["name"]?.GetValue<string>() != change.Name) json["name"] = change.Name;
            entity.Quality = change.Quality;
            if (change.Slots is { } slots)
            {
                var held = entity.Slots(change.Inventory);
                int top = Math.Max(slots.Count, held.Count == 0 ? 0 : held.Keys.Max() + 1);
                for (int k = 0; k < top; k++)
                {
                    ModuleInSlot? want = k < slots.Count ? slots[k] : null;
                    ModuleInSlot? have = held.TryGetValue(k, out var h) ? new ModuleInSlot(h.Name, h.Quality ?? "normal") : null;
                    if (Nullable.Equals(want, have)) continue;
                    entity.SetSlot(change.Inventory, k, want?.Name, want?.Quality);
                }
                SortItems(json, _menuKey, _qualityLevel);
            }
            _done.Add((json, before, (JsonObject)json.DeepClone()));
        }
    }

    /// <summary>The game's order of <c>items</c>: by menu place, then quality level; unknown ones after, in their order.</summary>
    public static void SortItems(JsonObject json, Func<string, string?> menuKey, Func<string, int?> qualityLevel)
    {
        if (json["items"] is not JsonArray items || items.Count < 2) return;
        static string? Name(JsonNode? e) => e?["id"]?["name"] is JsonValue v && v.TryGetValue(out string? s) ? s : null;
        static string Quality(JsonNode? e) => e?["id"]?["quality"] is JsonValue v && v.TryGetValue(out string? s) ? s : "normal";
        var sorted = items.Select((e, i) => (Entry: e, Index: i, Key: Name(e) is { } n ? menuKey(n) : null))
            .OrderBy(x => x.Key is null ? 1 : 0)
            .ThenBy(x => x.Key ?? "", StringComparer.Ordinal)
            .ThenBy(x => qualityLevel(Quality(x.Entry)) ?? int.MaxValue)
            .ThenBy(x => x.Index)
            .Select(x => x.Entry).ToList();
        if (sorted.Select((e, i) => ReferenceEquals(e, items[i])).All(b => b)) return;
        var copies = sorted.Select(e => e?.DeepClone()).ToList();
        items.Clear();
        foreach (var e in copies) items.Add(e);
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
