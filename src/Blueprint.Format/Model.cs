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
    private int? _nextNumber;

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

    /// <summary>A new, empty blueprint file, as the game would write one.</summary>
    public static BlueprintFile CreateFile(string label, long version = DefaultVersion)
    {
        var root = new JsonObject
        {
            ["blueprint"] = new JsonObject
            {
                ["item"] = "blueprint",
                ["label"] = label,
                ["entities"] = new JsonArray(),
                ["version"] = version,
            },
        };
        return new BlueprintFile(root);
    }

    /// <summary>Map version 2.0.0.0, packed as the game packs it (16 bits each part).</summary>
    public const long DefaultVersion = 2L << 48;

    public BlueprintEntity AddEntity(string name, double x, double y, int direction = 0)
    {
        if (Json["entities"] is not JsonArray array)
            Json["entities"] = array = new JsonArray();
        _nextNumber ??= _entities.Count == 0 ? 1 : _entities.Max(e => e.EntityNumber) + 1;
        int number = _nextNumber.Value;
        _nextNumber = number + 1;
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
            else Json["direction"] = value;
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
            else Json["quality"] = value;
        }
    }

    /// <summary>True when the entity faces east or west, so its footprint is turned a quarter.</summary>
    public bool IsTurned => Direction is 4 or 12;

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
