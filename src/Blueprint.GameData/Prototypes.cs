using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>A box in tiles, relative to the entity's position.</summary>
public readonly record struct Box(double Left, double Top, double Right, double Bottom)
{
    public double Width => Right - Left;
    public double Height => Bottom - Top;
}

/// <summary>One layer of an icon. Size is the icon's size in pixels inside the file (the file also holds mipmaps).</summary>
public sealed record IconLayer(string Path, int Size);

/// <summary>What the designer needs to know about one entity prototype.</summary>
public sealed record EntityInfo(string Name, string Type, Box CollisionBox, IReadOnlyList<IconLayer> Icon, bool Placeable);

/// <summary>
/// The entity prototypes read from the game's prototype dump (factorio.exe --dump-data).
/// An entity is any prototype with a collision_box; it is placeable when an item's
/// place_result (or a rail planner's rails) names it.
/// </summary>
public sealed class Prototypes
{
    private readonly Dictionary<string, EntityInfo> _entities;

    private Prototypes(Dictionary<string, EntityInfo> entities)
    {
        _entities = entities;
        Placeable = entities.Values.Where(e => e.Placeable).OrderBy(e => e.Name, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// The game's own dump (factorio.exe --dump-data writes it to script-output, with the user's
    /// enabled mods), else the development copy. Null when neither exists.
    /// </summary>
    public static string? DefaultDumpPath => DumpCandidates.FirstOrDefault(File.Exists);

    public static IEnumerable<string> DumpCandidates =>
    [
        Path.Combine(FactorioInstall.DefaultUserDataPath, "script-output", "data-raw-dump.json"),
        @"C:\My\factorio\mods\_shared\data-raw-dump.json",
    ];

    public IReadOnlyList<EntityInfo> Placeable { get; }

    public int EntityCount => _entities.Count;

    public EntityInfo? Find(string name) => _entities.GetValueOrDefault(name);

    public static Prototypes Load(string dumpPath)
    {
        using var stream = File.OpenRead(dumpPath);
        using var doc = JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = 1024 });
        return Load(doc.RootElement);
    }

    public static Prototypes Load(JsonElement raw)
    {
        // Pass 1: what items place, and each placed entity's item (for its icon).
        var placedBy = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var type in raw.EnumerateObject())
        {
            if (type.Value.ValueKind != JsonValueKind.Object) continue;
            foreach (var proto in type.Value.EnumerateObject())
            {
                if (proto.Value.ValueKind != JsonValueKind.Object) continue;
                if (proto.Value.TryGetProperty("place_result", out var placed) && placed.ValueKind == JsonValueKind.String)
                    placedBy.TryAdd(placed.GetString()!, proto.Value);
                if (proto.Value.TryGetProperty("rails", out var rails) && rails.ValueKind == JsonValueKind.Array)
                    foreach (var rail in rails.EnumerateArray())
                        if (rail.ValueKind == JsonValueKind.String)
                            placedBy.TryAdd(rail.GetString()!, proto.Value);
            }
        }

        // Pass 2: every prototype with a collision box is an entity.
        var entities = new Dictionary<string, EntityInfo>(StringComparer.Ordinal);
        foreach (var type in raw.EnumerateObject())
        {
            if (type.Value.ValueKind != JsonValueKind.Object) continue;
            foreach (var proto in type.Value.EnumerateObject())
            {
                var p = proto.Value;
                if (p.ValueKind != JsonValueKind.Object || !p.TryGetProperty("collision_box", out var cb)) continue;
                if (!TryReadBox(cb, out Box box)) continue;

                bool placeable = placedBy.TryGetValue(proto.Name, out var item);
                var icon = ReadIcon(p);
                if (icon.Count == 0 && placeable) icon = ReadIcon(item);
                entities.TryAdd(proto.Name, new EntityInfo(proto.Name, type.Name, box, icon, placeable));
            }
        }
        return new Prototypes(entities);
    }

    private static IReadOnlyList<IconLayer> ReadIcon(JsonElement p)
    {
        int defaultSize = p.TryGetProperty("icon_size", out var s) && s.TryGetInt32(out int size) ? size : 64;
        if (p.TryGetProperty("icons", out var icons) && icons.ValueKind == JsonValueKind.Array)
        {
            var layers = new List<IconLayer>();
            foreach (var layer in icons.EnumerateArray())
            {
                if (layer.TryGetProperty("icon", out var path) && path.ValueKind == JsonValueKind.String)
                {
                    int layerSize = layer.TryGetProperty("icon_size", out var ls) && ls.TryGetInt32(out int n) ? n : defaultSize;
                    layers.Add(new IconLayer(path.GetString()!, layerSize));
                }
            }
            if (layers.Count > 0) return layers;
        }
        if (p.TryGetProperty("icon", out var single) && single.ValueKind == JsonValueKind.String)
            return [new IconLayer(single.GetString()!, defaultSize)];
        return [];
    }

    /// <summary>Reads [[x1,y1],[x2,y2]], or the same with {x,y} points, or {left_top, right_bottom}.</summary>
    internal static bool TryReadBox(JsonElement e, out Box box)
    {
        box = default;
        JsonElement a, b;
        if (e.ValueKind == JsonValueKind.Array && e.GetArrayLength() >= 2)
        {
            a = e[0];
            b = e[1];
        }
        else if (e.ValueKind == JsonValueKind.Object
                 && e.TryGetProperty("left_top", out a) && e.TryGetProperty("right_bottom", out b))
        {
        }
        else return false;

        if (!TryReadVector(a, out double x1, out double y1) || !TryReadVector(b, out double x2, out double y2))
            return false;
        box = new Box(Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2), Math.Max(y1, y2));
        return true;
    }

    private static bool TryReadVector(JsonElement e, out double x, out double y)
    {
        x = y = 0;
        if (e.ValueKind == JsonValueKind.Array && e.GetArrayLength() >= 2)
            return e[0].TryGetDouble(out x) && e[1].TryGetDouble(out y);
        if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("x", out var ex) && e.TryGetProperty("y", out var ey))
            return ex.TryGetDouble(out x) && ey.TryGetDouble(out y);
        return false;
    }
}
