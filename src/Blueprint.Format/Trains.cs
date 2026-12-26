using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>
/// One vehicle's record in <c>stock_connections</c>: its neighbours by entity number, <see cref="Front"/> the one its
/// orientation points at (m5-plan §5 B1). A lone vehicle has a record with neither.
/// </summary>
public readonly record struct StockLink(int Stock, int? Front, int? Back)
{
    /// <summary>The neighbour on one side, or null.</summary>
    public int? At(bool front) => front ? Front : Back;

    /// <summary>This record with one side set (or cleared, with null).</summary>
    public StockLink With(bool front, int? neighbour) => front ? this with { Front = neighbour } : this with { Back = neighbour };
}

/// <summary>
/// Trains in a blueprint (m5-plan §5 B1, B5): the vehicles' records in <c>stock_connections</c>, kept in their order,
/// and how joining and removing vehicles changes them and the trains' <c>schedules</c>.
/// </summary>
public static class Trains
{
    /// <summary>A record read; null when it has no <c>stock</c>.</summary>
    public static StockLink? Read(JsonNode? node)
    {
        if (node is not JsonObject o || Int(o["stock"]) is not { } stock) return null;
        return new StockLink(stock, Int(o["front"]), Int(o["back"]));
    }

    /// <summary>A record as the game writes it: <c>stock</c>, then <c>front</c> and <c>back</c> when there are any.</summary>
    public static JsonObject Write(StockLink link)
    {
        var o = new JsonObject { ["stock"] = link.Stock };
        if (link.Front is { } f) o["front"] = f;
        if (link.Back is { } b) o["back"] = b;
        return o;
    }

    /// <summary>Every record of the blueprint, in its order.</summary>
    public static List<StockLink> Links(JsonObject blueprint)
    {
        var list = new List<StockLink>();
        if (blueprint["stock_connections"] is JsonArray array)
            foreach (var node in array)
                if (Read(node) is { } link) list.Add(link);
        return list;
    }

    /// <summary>
    /// The records of the given vehicles, for a copy: a reference to a vehicle not among them is dropped, leaving that
    /// end open (a vehicle left with no neighbours keeps a lone record).
    /// </summary>
    public static List<JsonObject> Of(JsonObject blueprint, IReadOnlySet<int> numbers)
    {
        var list = new List<JsonObject>();
        foreach (var link in Links(blueprint))
        {
            if (!numbers.Contains(link.Stock)) continue;
            list.Add(Write(new StockLink(link.Stock,
                link.Front is { } f && numbers.Contains(f) ? f : null,
                link.Back is { } b && numbers.Contains(b) ? b : null)));
        }
        return list;
    }

    /// <summary>A copy of a record with its vehicles renumbered; null when its own vehicle isn't in <paramref name="numbers"/>.</summary>
    public static JsonObject? Renumbered(JsonObject record, IReadOnlyDictionary<int, int> numbers)
    {
        if (Read(record) is not { } link || !numbers.TryGetValue(link.Stock, out int stock)) return null;
        return Write(new StockLink(stock,
            link.Front is { } f && numbers.TryGetValue(f, out int nf) ? nf : null,
            link.Back is { } b && numbers.TryGetValue(b, out int nb) ? nb : null));
    }

    /// <summary>
    /// The vehicles of the train holding <paramref name="stock"/>, by the records: it and everything joined to it,
    /// either way along.
    /// </summary>
    public static HashSet<int> TrainOf(IEnumerable<StockLink> links, int stock)
    {
        var byStock = new Dictionary<int, StockLink>();
        foreach (var l in links) byStock.TryAdd(l.Stock, l);
        var train = new HashSet<int> { stock };
        var queue = new Queue<int>([stock]);
        while (queue.Count > 0)
        {
            if (!byStock.TryGetValue(queue.Dequeue(), out var l)) continue;
            foreach (var n in new[] { l.Front, l.Back })
                if (n is { } next && train.Add(next)) queue.Enqueue(next);
        }
        return train;
    }

    /// <summary>
    /// What joining a vehicle to its neighbours makes of the records and the schedules (m5-plan §5 B5): the new vehicle's
    /// record (<paramref name="added"/>, its <c>front</c> and <c>back</c> set) is appended, or replaces one it already
    /// has; each neighbour's matching end points back at it. Then the schedules: a train's locomotives all ride one
    /// schedule. The one kept is the schedule of the train on the new vehicle's <c>back</c> side if it has one (the
    /// session's join, B7 item 7), else any the train has; it lists every locomotive of the joined train, in order of
    /// number; the train's locomotives leave any other schedule, and a schedule left with none goes.
    /// </summary>
    /// <param name="frontEnd">For each neighbour, whether the new vehicle meets it at the neighbour's front.</param>
    /// <param name="isLocomotive">Whether an entity number is a locomotive (the game data knows).</param>
    public static (JsonArray Stock, JsonArray? Schedules) Join(JsonObject blueprint, StockLink added,
        IReadOnlyDictionary<int, bool> frontEnd, Func<int, bool> isLocomotive)
    {
        var links = Links(blueprint);
        int at = links.FindIndex(l => l.Stock == added.Stock);
        if (at >= 0) links[at] = added;
        else links.Add(added);
        for (int i = 0; i < links.Count; i++)
            if (frontEnd.TryGetValue(links[i].Stock, out bool front)) links[i] = links[i].With(front, added.Stock);
        // A neighbour joined without a record of its own (a blueprint written without them) gets one now (B5).
        foreach (var (neighbour, front) in frontEnd)
            if (!links.Any(l => l.Stock == neighbour)) links.Add(new StockLink(neighbour, null, null).With(front, added.Stock));
        var stock = new JsonArray(links.Select(l => (JsonNode)Write(l)).ToArray());

        if (blueprint["schedules"] is not JsonArray schedules) return (stock, null);
        var train = TrainOf(links, added.Stock);
        var locomotives = train.Where(isLocomotive).Order().ToList();
        var plans = schedules.Select(s => (JsonObject)s!.DeepClone()).ToList();
        int Owner(int? side)
        {
            if (side is not { } n) return -1;
            var part = TrainOf(links.Where(l => l.Stock != added.Stock), n); // the side, up to the new vehicle
            return plans.FindIndex(p => Numbers(p).Any(part.Contains));
        }
        int kept = Owner(added.Back);
        if (kept < 0) kept = plans.FindIndex(p => Numbers(p).Any(train.Contains));
        if (kept < 0) return (stock, schedules.DeepClone().AsArray());
        for (int i = plans.Count - 1; i >= 0; i--)
        {
            if (i == kept) continue;
            var left = Numbers(plans[i]).Where(n => !train.Contains(n)).ToList();
            if (left.Count == Numbers(plans[i]).Count) continue;
            if (left.Count == 0)
            {
                plans.RemoveAt(i);
                if (i < kept) kept--;
            }
            else plans[i]["locomotives"] = new JsonArray(left.Select(n => (JsonNode)n).ToArray());
        }
        var all = Numbers(plans[kept]).Where(n => !train.Contains(n)).Concat(locomotives).Distinct().Order();
        plans[kept]["locomotives"] = new JsonArray(all.Select(n => (JsonNode)n).ToArray());
        return (stock, new JsonArray(plans.Select(p => (JsonNode)p).ToArray()));
    }

    /// <summary>A schedule's locomotives by number.</summary>
    public static List<int> Numbers(JsonObject schedule) =>
        schedule["locomotives"] is JsonArray l ? l.Select(n => Int(n) ?? 0).ToList() : [];

    /// <summary>A vehicle's heading turned or flipped, kept in 0 to 1.</summary>
    public static double Normalize(double orientation)
    {
        double o = orientation % 1;
        if (o < 0) o += 1;
        if (o > 1 - 1e-9) o = 0;
        return Math.Round(o, 12);
    }

    internal static int? Int(JsonNode? node) => node is JsonValue v && v.TryGetValue(out int n) ? n : null;
}

/// <summary>
/// Sets the blueprint's train records and schedules as a whole (a join, a turn), remembering what was there and where.
/// A null array removes the key; one missing is made where the game writes it.
/// </summary>
public sealed class SetTrains : IEdit
{
    private readonly JsonArray? _stock, _schedules;
    private readonly bool _setSchedules;
    private (int Index, JsonNode? Node) _stockBefore, _schedulesBefore;

    public SetTrains(string description, JsonArray? stock, JsonArray? schedules = null, bool setSchedules = false)
    {
        Description = description;
        _stock = stock;
        _schedules = schedules;
        _setSchedules = setSchedules || schedules is not null;
    }

    public string Description { get; }

    public void Do(Blueprint blueprint)
    {
        if (_setSchedules) _schedulesBefore = Put(blueprint, "schedules", _schedules?.DeepClone().AsArray());
        _stockBefore = Put(blueprint, "stock_connections", _stock?.DeepClone().AsArray());
    }

    public void Undo(Blueprint blueprint)
    {
        Restore(blueprint, "stock_connections", _stockBefore);
        if (_setSchedules) Restore(blueprint, "schedules", _schedulesBefore);
    }

    private static (int, JsonNode?) Put(Blueprint blueprint, string key, JsonArray? value)
    {
        int index = blueprint.Json.IndexOf(key);
        var before = blueprint.Json[key]?.DeepClone();
        if (value is null)
        {
            blueprint.Json.Remove(key);
            return (index, before);
        }
        if (index >= 0) blueprint.Json[key] = value;
        else
        {
            var made = key == "schedules" ? blueprint.SchedulesArray() : blueprint.StockArray();
            foreach (var n in value.ToList())
            {
                value.Remove(n);
                made.Add(n);
            }
        }
        return (index, before);
    }

    private static void Restore(Blueprint blueprint, string key, (int Index, JsonNode? Node) before)
    {
        blueprint.Json.Remove(key);
        if (before.Node is null) return;
        blueprint.Json.Insert(Math.Clamp(before.Index, 0, blueprint.Json.Count), key, before.Node.DeepClone());
    }
}

/// <summary>
/// A vehicle's own settings as the game writes them (m5-plan §5 B1, B6): a cargo wagon's <c>inventory</c> (its limit
/// <c>bar</c> and slot <c>filters</c>, or null with neither), and every vehicle's <c>copy_color_from_train_stop</c>.
/// </summary>
public static class Vehicles
{
    /// <summary>A cargo wagon's slot filters by slot index (from 1), read by the API's rules (<see cref="ItemFilters.Read"/>):
    /// a filter with no quality is Any quality. <paramref name="key"/> names the inventory: a car's <c>trunk_inventory</c>
    /// or <c>ammo_inventory</c> (docs/vehicles.md §8.6).</summary>
    public static SortedDictionary<int, ItemFilter> Filters(BlueprintEntity wagon, string key = "inventory") => ItemFilters.ReadList(wagon.Json[key]?["filters"]);

    /// <summary>A cargo wagon's limit: how many slots are open; null for none.</summary>
    public static int? Bar(BlueprintEntity wagon) => Trains.Int(wagon.Json["inventory"]?["bar"]);

    /// <summary>Sets (or with null clears) a slot's filter, written as the game writes it ({index, name, quality,
    /// comparator}, docs/quality-filters.md §4); a filter already there keeps its other keys.</summary>
    public static void SetFilter(BlueprintEntity wagon, int index, ItemFilter? filter, string key = "inventory")
    {
        var inventory = Inventory(wagon, key);
        var array = inventory["filters"] as JsonArray ?? [];
        ItemFilters.SetAt(array, index, filter, ItemFilters.Indexed);
        if (array.Count > 0 && inventory["filters"] is null) inventory["filters"] = array;
        if (array.Count == 0) inventory.Remove("filters");
        Settle(wagon, inventory, key);
    }

    /// <summary>Sets a cargo wagon's limit (null takes it away); written before the filters, as the game writes it.</summary>
    public static void SetBar(BlueprintEntity wagon, int? bar)
    {
        var inventory = Inventory(wagon);
        inventory.Remove("bar");
        if (bar is { } b) inventory.Insert(0, "bar", b);
        Settle(wagon, inventory);
    }

    /// <summary>Whether it takes its colour from the train stop it is at; the prototype's default when not written.</summary>
    public static bool CopiesStopColor(BlueprintEntity vehicle, bool prototypeDefault) =>
        vehicle.Json["copy_color_from_train_stop"] is JsonValue v && v.TryGetValue(out bool b) ? b : prototypeDefault;

    /// <summary>Sets it, written only where it differs from the prototype's default (B1), before <c>color</c>.</summary>
    public static void SetCopiesStopColor(BlueprintEntity vehicle, bool copies, bool prototypeDefault)
    {
        vehicle.Json.Remove("copy_color_from_train_stop");
        if (copies == prototypeDefault) return;
        int at = vehicle.Json.IndexOf("color");
        if (at < 0) at = vehicle.Json.IndexOf("orientation") + 1;
        if (at <= 0) at = vehicle.Json.Count;
        vehicle.Json.Insert(at, "copy_color_from_train_stop", copies);
    }

    /// <summary>A spidertron's Auto targeting (vehicles.md §8.3): without a gunner true and with one false when not written.</summary>
    public static (bool Without, bool With) AutoTargeting(BlueprintEntity vehicle)
    {
        var p = vehicle.Json["automatic_targeting_parameters"] as JsonObject;
        static bool Get(JsonObject? o, string key, bool fallback) => o?[key] is JsonValue v && v.TryGetValue(out bool b) ? b : fallback;
        return (Get(p, "auto_target_without_gunner", true), Get(p, "auto_target_with_gunner", false));
    }

    /// <summary>Writes both keys always, as every export does; other keys there are kept.</summary>
    public static void SetAutoTargeting(BlueprintEntity vehicle, bool without, bool with)
    {
        if (vehicle.Json["automatic_targeting_parameters"] is not JsonObject p) vehicle.Json["automatic_targeting_parameters"] = p = new JsonObject();
        p["auto_target_without_gunner"] = without;
        p["auto_target_with_gunner"] = with;
    }

    private static JsonObject Inventory(BlueprintEntity wagon, string key = "inventory") => wagon.Json[key] as JsonObject ?? [];

    /// <summary>Writes the inventory back: null once it holds neither a limit nor a filter, as the game writes an untouched wagon.</summary>
    private static void Settle(BlueprintEntity wagon, JsonObject inventory, string key = "inventory")
    {
        if (inventory.Count == 0) wagon.Json[key] = null;
        else if (!ReferenceEquals(wagon.Json[key], inventory)) wagon.Json[key] = inventory;
    }
}
