using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>
/// The model is a thin view over the JSON: every object keeps its own <see cref="JsonObject"/>,
/// typed properties read and write that object, and fields the designer does not understand
/// are never touched. Setters write only when the value changes, so reading and writing back
/// an unchanged value leaves the JSON exactly as it was.
/// </summary>
public sealed class BlueprintFile
{
    public BlueprintFile(JsonNode root)
    {
        Root = root as JsonObject ?? throw new FormatException("A blueprint string must hold a JSON object.");
        if (Root["blueprint"] is null && Root["blueprint_book"] is null
            && Root["deconstruction_planner"] is null && Root["upgrade_planner"] is null)
            throw new FormatException("This is not a blueprint, blueprint book or planner.");
    }

    public JsonObject Root { get; }

    public static BlueprintFile Decode(string text) => new(BlueprintString.Decode(text));

    public string Encode() => BlueprintString.Encode(Root);

    public bool IsBook => Root["blueprint_book"] is JsonObject;

    /// <summary>Every blueprint in the file: the blueprint itself, or each one in the book and its sub-books.</summary>
    public IReadOnlyList<BookEntry> Blueprints
    {
        get
        {
            var list = new List<BookEntry>();
            Collect(Root, "", list);
            return list;
        }
    }

    private static void Collect(JsonObject holder, string prefix, List<BookEntry> list)
    {
        if (holder["blueprint"] is JsonObject bp)
        {
            var blueprint = new Blueprint(bp);
            list.Add(new BookEntry(prefix + (blueprint.Label ?? "(unnamed blueprint)"), blueprint));
        }
        else if (holder["blueprint_book"] is JsonObject book)
        {
            string label = book["label"]?.GetValue<string>() ?? "(unnamed book)";
            string inner = prefix + label + " / ";
            if (book["blueprints"] is JsonArray children)
            {
                var ordered = children.OfType<JsonObject>()
                    .OrderBy(c => c["index"] is JsonValue v && v.TryGetValue(out int i) ? i : int.MaxValue);
                foreach (var child in ordered)
                    Collect(child, inner, list);
            }
        }
    }
}

public sealed record BookEntry(string Title, Blueprint Blueprint);

/// <summary>A tile in a blueprint; X and Y are its top-left corner in tiles.</summary>
public sealed record BlueprintTile(string Name, int X, int Y);

/// <summary>
/// A wire between two entities' connectors, by entity_number. Connector ids are the game's
/// wire_connector_id: 1 red and 2 green (a combinator's inputs), 3 red and 4 green (its outputs),
/// 5 copper (a pole; a power switch's left side), 6 copper (a power switch's right side).
/// </summary>
public sealed record BlueprintWire(int Entity1, int Connector1, int Entity2, int Connector2);

public sealed class Blueprint
{
    private readonly List<BlueprintEntity> _entities;

    public Blueprint(JsonObject json)
    {
        Json = json;
        _entities = json["entities"] is JsonArray array
            ? array.OfType<JsonObject>().Select(o => new BlueprintEntity(o)).ToList()
            : [];
    }

    public JsonObject Json { get; }

    public string? Label => Json["label"] is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    public IReadOnlyList<BlueprintEntity> Entities => _entities;

    /// <summary>The blueprint's tiles (concrete, landfill, platform foundation, ...): name and top-left corner.</summary>
    public IReadOnlyList<BlueprintTile> Tiles =>
        Json["tiles"] is JsonArray array
            ? array.OfType<JsonObject>().Select(o => new BlueprintTile(
                o["name"] is JsonValue n && n.TryGetValue(out string? name) ? name : "",
                o["position"] is JsonObject p && p["x"] is JsonValue x && x.TryGetValue(out int tx) ? tx : 0,
                o["position"] is JsonObject q && q["y"] is JsonValue y && y.TryGetValue(out int ty) ? ty : 0)).ToList()
            : [];

    /// <summary>The blueprint's wires (2.0 and later write them as [entity, connector, entity, connector]).</summary>
    public IReadOnlyList<BlueprintWire> Wires =>
        Json["wires"] is JsonArray array
            ? array.OfType<JsonArray>().Where(w => w.Count >= 4).Select(w => new BlueprintWire(
                Int(w[0]), Int(w[1]), Int(w[2]), Int(w[3]))).ToList()
            : [];

    private static int Int(JsonNode? node) => node is JsonValue v && v.TryGetValue(out int n) ? n : 0;

    /// <summary>A new, empty blueprint file, as the game would write one (its keys in the game's export order).</summary>
    public static BlueprintFile CreateFile(string label, long version = DefaultVersion)
    {
        var root = new JsonObject
        {
            ["blueprint"] = new JsonObject
            {
                ["entities"] = new JsonArray(),
                ["item"] = "blueprint",
                ["label"] = label,
                ["version"] = version,
            },
        };
        return new BlueprintFile(root);
    }

    /// <summary>Map version 2.0.0.0, packed as the game packs it (16 bits each part).</summary>
    public const long DefaultVersion = 2L << 48;

    /// <summary>The number a new building takes: one past the highest in use.</summary>
    public int NextEntityNumber() => _entities.Count == 0 ? 1 : _entities.Max(e => e.EntityNumber) + 1;

    /// <summary>The entities array, made when missing.</summary>
    internal JsonArray EntitiesArray()
    {
        if (Json["entities"] is not JsonArray array) Json["entities"] = array = new JsonArray();
        return array;
    }

    /// <summary>The tiles array, made when missing where the game puts it: after the entities and wires, before the item.</summary>
    internal JsonArray TilesArray()
    {
        if (Json["tiles"] is JsonArray existing) return existing;
        var array = new JsonArray();
        int index = Json.IndexOf("item");
        if (index >= 0) Json.Insert(index, "tiles", array);
        else Json["tiles"] = array;
        return array;
    }

    /// <summary>
    /// The route plans (<c>schedules</c>: <c>{ locomotives, schedule }</c>), made when missing where the game puts
    /// them: after the entities, before the wires.
    /// </summary>
    internal JsonArray SchedulesArray()
    {
        if (Json["schedules"] is JsonArray existing) return existing;
        var array = new JsonArray();
        int index = Json.IndexOf("entities");
        if (index >= 0) Json.Insert(index + 1, "schedules", array);
        else Json["schedules"] = array;
        return array;
    }

    /// <summary>
    /// The train records (<c>stock_connections</c>: <c>{ stock, front, back }</c>), made when missing where the game
    /// puts them: after the schedules if there are any, else right after the entities (m5-plan §5 B5).
    /// </summary>
    internal JsonArray StockArray()
    {
        if (Json["stock_connections"] is JsonArray existing) return existing;
        var array = new JsonArray();
        int index = Json.IndexOf("schedules");
        if (index < 0) index = Json.IndexOf("entities");
        if (index >= 0) Json.Insert(index + 1, "stock_connections", array);
        else Json["stock_connections"] = array;
        return array;
    }

    /// <summary>The wires array, made when missing.</summary>
    internal JsonArray WiresArray()
    {
        if (Json["wires"] is not JsonArray array) Json["wires"] = array = new JsonArray();
        return array;
    }

    /// <summary>
    /// Brings the entity list back in line with the JSON after an edit, keeping the wrapper of
    /// each building still there (so references held elsewhere stay good).
    /// </summary>
    internal void Sync()
    {
        var known = _entities.ToDictionary(e => e.Json); // JsonObject compares by reference
        _entities.Clear();
        if (Json["entities"] is JsonArray array)
            foreach (var o in array.OfType<JsonObject>())
                _entities.Add(known.TryGetValue(o, out var e) ? e : new BlueprintEntity(o));
    }

    /// <summary>The building whose JSON this is, or null.</summary>
    public BlueprintEntity? EntityOf(JsonObject json) => _entities.FirstOrDefault(e => ReferenceEquals(e.Json, json));

    public BlueprintEntity AddEntity(string name, double x, double y, int direction = 0)
    {
        var array = EntitiesArray();
        int number = NextEntityNumber();
        var obj = new JsonObject
        {
            ["entity_number"] = number,
            ["name"] = name,
            ["position"] = new JsonObject { ["x"] = x, ["y"] = y },
        };
        array.Add(obj);
        var entity = new BlueprintEntity(obj) { Direction = direction };
        _entities.Add(entity);
        return entity;
    }
}

public sealed class BlueprintEntity
{
    public BlueprintEntity(JsonObject json) => Json = json;

    public JsonObject Json { get; }

    public int EntityNumber => Json["entity_number"] is JsonValue v && v.TryGetValue(out int n) ? n : 0;

    public string Name
    {
        get => Json["name"] is JsonValue v && v.TryGetValue(out string? s) ? s : "";
        set
        {
            if (Name != value) Json["name"] = value;
        }
    }

    public double X
    {
        get => ReadPosition("x");
        set => WritePosition("x", value);
    }

    public double Y
    {
        get => ReadPosition("y");
        set => WritePosition("y", value);
    }

    /// <summary>One of 16 directions: 0 north, 4 east, 8 south, 12 west. The game leaves out 0.</summary>
    public int Direction
    {
        get => Json["direction"] is JsonValue v && v.TryGetValue(out int d) ? d : 0;
        set
        {
            if (Direction == value) return;
            if (value == 0) Json.Remove("direction");
            else SetAfter("direction", value, "position");
        }
    }

    /// <summary>
    /// A vehicle's heading, 0 to 1 clockwise from north (a train running east is 0.25); null for a building, which has a
    /// direction instead. Written after <c>enable_logistics_while_moving</c>, as the game writes it.
    /// </summary>
    public double? Orientation
    {
        get => Json["orientation"] is JsonValue v && v.TryGetValue(out double o) ? o : null;
        set
        {
            if (Orientation == value) return;
            if (value is not { } o) Json.Remove("orientation");
            else SetAfter("orientation", o, "enable_logistics_while_moving", "quality", "position");
        }
    }

    /// <summary>The quality's name; the game leaves out "normal".</summary>
    public string Quality
    {
        get => Json["quality"] is JsonValue v && v.TryGetValue(out string? s) ? s : "normal";
        set
        {
            if (Quality == value) return;
            if (value == "normal") Json.Remove("quality");
            else SetAfter("quality", value, "control_behavior", "mirror", "direction", "position");
        }
    }

    /// <summary>A crafting machine's recipe, or null for none. Set, the game writes its quality beside it ("normal" too); cleared, both go.</summary>
    public string? Recipe
    {
        get => Json["recipe"] is JsonValue v && v.TryGetValue(out string? s) ? s : null;
        set
        {
            if (Recipe == value) return;
            if (value is null)
            {
                Json.Remove("recipe");
                Json.Remove("recipe_quality");
                return;
            }
            SetAfter("recipe", value, "quality", "control_behavior", "mirror", "direction", "position");
            if (!Json.ContainsKey("recipe_quality")) SetAfter("recipe_quality", "normal", "recipe");
        }
    }

    /// <summary>The recipe's quality ("normal" when the blueprint names none).</summary>
    public string RecipeQuality
    {
        get => Json["recipe_quality"] is JsonValue v && v.TryGetValue(out string? s) ? s : "normal";
        set
        {
            if (Recipe is null || RecipeQuality == value && Json.ContainsKey("recipe_quality")) return;
            SetAfter("recipe_quality", value, "recipe");
        }
    }

    /// <summary>
    /// What an inventory's slots hold, as the blueprint asks for it (its <c>items</c>: a crafting machine's
    /// modules are in inventory 4): each slot's item and quality (null for normal).
    /// </summary>
    /// <summary>How many a slot's request puts there (its <c>count</c>, else 1); 0 for an empty slot.</summary>
    public int SlotCount(int inventory, int stack)
    {
        if (Json["items"] is not JsonArray items) return 0;
        foreach (var item in items)
            if (item?["items"]?["in_inventory"] is JsonArray places)
                foreach (var place in places)
                    if (place?["inventory"] is JsonValue i && i.TryGetValue(out int inv) && inv == inventory
                        && place["stack"] is JsonValue s && s.TryGetValue(out int st) && st == stack)
                        return place["count"] is JsonValue c && c.TryGetValue(out int n) ? n : 1;
        return 0;
    }

    public SortedDictionary<int, (string Name, string? Quality)> Slots(int inventory)
    {
        var slots = new SortedDictionary<int, (string, string?)>();
        if (Json["items"] is not JsonArray items) return slots;
        foreach (var item in items)
        {
            if (item?["id"] is not JsonObject id || id["name"] is not JsonValue n || !n.TryGetValue(out string? name)) continue;
            string? quality = id["quality"] is JsonValue q && q.TryGetValue(out string? qs) && qs != "normal" ? qs : null;
            if (item["items"]?["in_inventory"] is not JsonArray places) continue;
            foreach (var place in places)
                if (place?["inventory"] is JsonValue i && i.TryGetValue(out int inv) && inv == inventory
                    && place["stack"] is JsonValue s && s.TryGetValue(out int stack))
                    slots[stack] = (name, quality);
        }
        return slots;
    }

    /// <summary>
    /// Puts an item in an inventory's slot, or empties it (<paramref name="name"/> null), as the game writes
    /// it: one entry per item and quality, its places in slot order; an emptied entry goes, and
    /// <c>items</c> with the last. Other inventories' requests are kept as they are. <paramref name="count"/>: how many,
    /// written as the game writes a stack of fuel; left out for one (a module).
    /// </summary>
    public void SetSlot(int inventory, int stack, string? name, string? quality = null, int? count = null)
    {
        if (quality == "normal") quality = null;
        var items = Json["items"] as JsonArray;
        if (items is not null)
            for (int k = items.Count - 1; k >= 0; k--)
            {
                if (items[k]?["items"]?["in_inventory"] is not JsonArray places) continue;
                for (int j = places.Count - 1; j >= 0; j--)
                    if (places[j]?["inventory"] is JsonValue i && i.TryGetValue(out int inv) && inv == inventory
                        && places[j]?["stack"] is JsonValue s && s.TryGetValue(out int st) && st == stack)
                        places.RemoveAt(j);
                if (places.Count == 0 && items[k]!["items"] is JsonObject within && within.Count == 1) items.RemoveAt(k);
            }
        if (name is not null)
        {
            if (items is null) SetAfter("items", items = [], "recipe_quality", "recipe", "quality", "control_behavior", "mirror", "direction", "position");
            JsonArray? into = null;
            foreach (var item in items)
                if (item?["id"] is JsonObject id && id["name"] is JsonValue n && n.TryGetValue(out string? existing) && existing == name
                    && (id["quality"] is JsonValue q && q.TryGetValue(out string? qs) && qs != "normal" ? qs : null) == quality
                    && item["items"]?["in_inventory"] is JsonArray places)
                {
                    into = places;
                    break;
                }
            if (into is null)
            {
                var id = new JsonObject { ["name"] = name };
                if (quality is not null) id["quality"] = quality;
                into = [];
                items.Add(new JsonObject { ["id"] = id, ["items"] = new JsonObject { ["in_inventory"] = into } });
            }
            int at = 0;
            while (at < into.Count && into[at]?["inventory"] is JsonValue i && i.TryGetValue(out int inv)
                   && into[at]?["stack"] is JsonValue s && s.TryGetValue(out int st) && (inv, st).CompareTo((inventory, stack)) < 0) at++;
            var place = new JsonObject { ["inventory"] = inventory, ["stack"] = stack };
            if (count is { } many) place["count"] = many;
            into.Insert(at, place);
        }
        if (items is { Count: 0 }) Json.Remove("items");
    }

    /// <summary>
    /// Puts a new <c>control_behavior</c> where the game writes it: right after the mirror, direction or
    /// position, ahead of the quality, recipe and the rest. See <see cref="ControlBehavior"/>.
    /// </summary>
    public void SetControlBehavior(JsonObject value) => SetAfter("control_behavior", value, "mirror", "direction", "position");

    /// <summary>Whether it is mirrored (2.0: crafting machines with fluid connections can be); the game leaves out false.</summary>
    public bool Mirror
    {
        get => Json["mirror"] is JsonValue v && v.TryGetValue(out bool b) && b;
        set
        {
            if (Mirror == value) return;
            if (!value) Json.Remove("mirror");
            else SetAfter("mirror", true, "direction", "position");
        }
    }

    /// <summary>True when the entity faces east or west, so its footprint is turned a quarter.</summary>
    public bool IsTurned => Direction is 4 or 12;

    /// <summary>
    /// Sets a key the game sometimes leaves out; a new one goes after the first of
    /// <paramref name="after"/> there is, where the game writes it, not at the end.
    /// </summary>
    private void SetAfter(string key, JsonNode value, params string[] after)
    {
        if (Json.ContainsKey(key))
        {
            Json[key] = value;
            return;
        }
        foreach (var previous in after)
        {
            int at = Json.IndexOf(previous);
            if (at >= 0)
            {
                Json.Insert(at + 1, key, value);
                return;
            }
        }
        Json[key] = value;
    }

    private double ReadPosition(string axis) =>
        Json["position"] is JsonObject p && p[axis] is JsonValue v && v.TryGetValue(out double d) ? d : 0;

    private void WritePosition(string axis, double value)
    {
        if (Json["position"] is not JsonObject p)
            Json["position"] = p = new JsonObject();
        if (p[axis] is JsonValue v && v.TryGetValue(out double old) && old == value) return;
        p[axis] = value;
    }
}
