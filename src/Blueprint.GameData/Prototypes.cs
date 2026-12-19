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

/// <summary>
/// A tile's art. Either sheets of variations (Main: each sheet holds Count squares of Size tiles,
/// side by side; bigger sizes are placed with their probability), or one material texture
/// (Material: Count panels side by side, each covering several tiles). Scale is as for sprites:
/// at 0.5 a tile is 64 pixels. Edges: how it meets empty cells, or null where it draws nothing there.
/// </summary>
public sealed record TileArt(IReadOnlyList<TileVariants> Main, TileVariants? Material, TileEdges? Edges = null);

/// <param name="Probability">For sizes over 1: how often a free square of that size takes one.</param>
public sealed record TileVariants(string File, int Count, int Size, double Scale, double Probability);

/// <summary>What the designer needs to know about one entity prototype.</summary>
/// <param name="Sprites">Layers for frame 0 of each direction (north, east, south, west); null means draw the icon.</param>
/// <param name="PlatformSprites">The same on a space platform, or null when it looks the same there.</param>
/// <param name="Connections">How it joins its neighbours (hubs, cargo bays, landing pads), on a planet.</param>
/// <param name="PlatformConnections">The same on a space platform.</param>
/// <param name="CircuitConnector">The box circuit wires attach to, per direction, drawn only when a red or green wire is.</param>
public sealed record EntityInfo(string Name, string Type, Box CollisionBox, IReadOnlyList<IconLayer> Icon, bool Placeable,
    IReadOnlyList<SpriteLayer>[]? Sprites = null, IReadOnlyList<SpriteLayer>[]? PlatformSprites = null,
    ConnectionSet? Connections = null, ConnectionSet? PlatformConnections = null,
    IReadOnlyDictionary<int, WirePoint>[]? WirePoints = null, IReadOnlyList<SpriteLayer>[]? CircuitConnector = null);

/// <summary>Where a wire attaches, relative to the entity's position, in tiles; and where its shadow does.</summary>
public readonly record struct WirePoint(double X, double Y, double ShadowX, double ShadowY);

/// <summary>
/// The entity prototypes read from the game's prototype dump (factorio.exe --dump-data).
/// An entity is any prototype with a collision_box; it is placeable when an item's
/// place_result (or a rail planner's rails) names it.
/// </summary>
public sealed class Prototypes
{
    private readonly Dictionary<string, EntityInfo> _entities;

    private readonly Dictionary<string, (byte R, byte G, byte B)> _tileColors;
    private readonly Dictionary<string, TileArt> _tileArt = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Type, string Name), IconLayer> _signalIcons = new();
    private readonly Dictionary<string, IconLayer> _qualityIcons;

    private Prototypes(Dictionary<string, EntityInfo> entities, Dictionary<string, (byte, byte, byte)> tileColors,
        Dictionary<string, IconLayer> qualityIcons)
    {
        _entities = entities;
        _tileColors = tileColors;
        _qualityIcons = qualityIcons;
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

    /// <summary>A tile's colour on the map, or null for a tile the dump doesn't have.</summary>
    public (byte R, byte G, byte B)? TileColor(string name) =>
        _tileColors.TryGetValue(name, out var c) ? c : null;

    /// <summary>A tile's art, or null for a tile the dump doesn't have or that has none.</summary>
    public TileArt? TileArtOf(string name) => _tileArt.GetValueOrDefault(name);

    /// <summary>
    /// The icon for a signal, as blueprint icons name them: type "item" (the default when a
    /// signal has no type), "fluid", "virtual", "entity", "recipe", "space-location",
    /// "asteroid-chunk" or "quality". The first layer of the icon; null when unknown.
    /// </summary>
    public IconLayer? SignalIcon(string? type, string name) =>
        _signalIcons.GetValueOrDefault((type ?? "item", name));

    /// <summary>A quality's icon ("uncommon", "rare", ...), or null for normal and unknown names.</summary>
    public IconLayer? QualityIcon(string quality) =>
        quality == "normal" ? null : _qualityIcons.GetValueOrDefault(quality);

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
                // Pictures are read now, for placeable entities only, so drawing never touches JSON.
                var sprites = placeable ? EntityGraphics.Read(type.Name, p) : null;
                var platformSprites = placeable ? EntityGraphics.ReadPlatform(type.Name, p) : null;
                var connections = placeable ? EntityGraphics.ReadConnections(type.Name, p, platform: false) : null;
                var platformConnections = placeable ? EntityGraphics.ReadConnections(type.Name, p, platform: true) : null;
                var wirePoints = placeable ? EntityGraphics.ReadWirePoints(p) : null;
                var circuitConnector = placeable ? EntityGraphics.ReadCircuitConnector(p) : null;
                entities.TryAdd(proto.Name, new EntityInfo(proto.Name, type.Name, box, icon, placeable, sprites, platformSprites,
                    connections, platformConnections, wirePoints, circuitConnector));
            }
        }
        var tileColors = new Dictionary<string, (byte, byte, byte)>(StringComparer.Ordinal);
        if (raw.TryGetProperty("tile", out var tiles) && tiles.ValueKind == JsonValueKind.Object)
            foreach (var tile in tiles.EnumerateObject())
                if (tile.Value.TryGetProperty("map_color", out var color) && TryReadColor(color, out var rgb))
                    tileColors[tile.Name] = rgb;

        var qualityIcons = new Dictionary<string, IconLayer>(StringComparer.Ordinal);
        if (raw.TryGetProperty("quality", out var qualities) && qualities.ValueKind == JsonValueKind.Object)
            foreach (var quality in qualities.EnumerateObject())
                if (ReadIcon(quality.Value) is [var first, ..])
                    qualityIcons[quality.Name] = first;

        var result = new Prototypes(entities, tileColors, qualityIcons);
        if (tiles.ValueKind == JsonValueKind.Object)
            foreach (var tile in tiles.EnumerateObject())
                if (ReadTileArt(tile.Value) is { } art) result._tileArt[tile.Name] = art;
        ReadSignalIcons(raw, entities, result._signalIcons);
        return result;
    }

    private static TileArt? ReadTileArt(JsonElement tile)
    {
        if (!tile.TryGetProperty("variants", out var v) || v.ValueKind != JsonValueKind.Object) return null;
        static TileVariants? Read(JsonElement e)
        {
            if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty("picture", out var pic) || pic.ValueKind != JsonValueKind.String) return null;
            int Int(string name, int fallback) => e.TryGetProperty(name, out var x) && x.ValueKind == JsonValueKind.Number ? x.GetInt32() : fallback;
            double Num(string name, double fallback) => e.TryGetProperty(name, out var x) && x.ValueKind == JsonValueKind.Number ? x.GetDouble() : fallback;
            return new TileVariants(pic.GetString()!, Math.Max(1, Int("count", 1)), Math.Max(1, Int("size", 1)), Num("scale", 1), Num("probability", 1));
        }
        var main = new List<TileVariants>();
        if (v.TryGetProperty("main", out var m) && m.ValueKind == JsonValueKind.Array)
            foreach (var e in m.EnumerateArray())
                if (Read(e) is { } variants) main.Add(variants);
        var material = v.TryGetProperty("material_background", out var mb) ? Read(mb) : null;
        return main.Count > 0 || material is not null ? new TileArt(main, material, ReadEdges(v)) : null;
    }

    private static readonly (string Name, EdgeKind Kind)[] EdgeNames =
    [
        ("side", EdgeKind.Side), ("outer_corner", EdgeKind.OuterCorner), ("inner_corner", EdgeKind.InnerCorner),
        ("double_side", EdgeKind.DoubleSide), ("u_transition", EdgeKind.U),
    ];

    /// <summary>
    /// The edge a tile draws into empty cells: only tiles whose transition background is drawn
    /// under the tiles (the space platform's underside). On a planet the ground under a blueprint
    /// is unknown, so other transitions aren't drawn.
    /// </summary>
    private static TileEdges? ReadEdges(JsonElement variants)
    {
        if (!variants.TryGetProperty("transition", out var tr) || tr.ValueKind != JsonValueKind.Object) return null;
        if (!(tr.TryGetProperty("draw_background_layer_under_tiles", out var under) && under.ValueKind == JsonValueKind.True)) return null;
        string? defaultSheet = Str(tr, "background_spritesheet") ?? Str(tr, "spritesheet");
        var background = new Dictionary<EdgeKind, EdgeSheet>();
        if (tr.TryGetProperty("background_layout", out var layout) && layout.ValueKind == JsonValueKind.Object)
            foreach (var (name, kind) in EdgeNames)
                if (ReadEdgeSheet(layout, name, defaultSheet) is { } sheet) background[kind] = sheet;
        EdgeSheet? hole = tr.TryGetProperty("overlay_layout", out var overlay) && overlay.ValueKind == JsonValueKind.Object
            ? ReadEdgeSheet(overlay, "o_transition", Str(tr, "overlay_spritesheet") ?? Str(tr, "spritesheet"))
            : null;
        return background.Count > 0 || hole is not null ? new TileEdges(background, hole) : null;
    }

    /// <summary>One kind's sheet from a TileTransitionVariantLayout: its own table, else the layout's name_* fields.</summary>
    private static EdgeSheet? ReadEdgeSheet(JsonElement layout, string name, string? defaultSheet)
    {
        layout.TryGetProperty(name, out var own);
        JsonElement? Get(string field) =>
            own.ValueKind == JsonValueKind.Object && own.TryGetProperty(field, out var x) ? x
            : layout.TryGetProperty(name + "_" + field, out var y) ? y
            : layout.TryGetProperty(field, out var z) ? z
            : null;
        double? Num(string field) => Get(field) is { ValueKind: JsonValueKind.Number } n ? n.GetDouble() : null;
        string? file = Get("spritesheet") is { ValueKind: JsonValueKind.String } s ? s.GetString() : defaultSheet;
        int count = (int)(Num("count") ?? 0);
        if (file is null || count <= 0) return null;
        return new EdgeSheet(file, count, Num("scale") ?? 1, (int)(Num("tile_height") ?? 1),
            (int)(Num("x") ?? 0) + (int)(Num("x_offset") ?? 0), (int)(Num("y") ?? 0) + (int)(Num("y_offset") ?? 0));
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var x) && x.ValueKind == JsonValueKind.String ? x.GetString() : null;

    /// <summary>Every icon a blueprint's icons can name, by signal type and name.</summary>
    private static void ReadSignalIcons(JsonElement raw, Dictionary<string, EntityInfo> entities, Dictionary<(string, string), IconLayer> into)
    {
        void Add(string signalType, string name, JsonElement p)
        {
            if (ReadIcon(p) is [var first, ..]) into.TryAdd((signalType, name), first);
        }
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
                _ => null,
            };
            foreach (var proto in type.Value.EnumerateObject())
            {
                if (proto.Value.ValueKind != JsonValueKind.Object) continue;
                if (signalType is not null) Add(signalType, proto.Name, proto.Value);
                else if (proto.Value.TryGetProperty("stack_size", out _)) Add("item", proto.Name, proto.Value); // every kind of item has a stack size
            }
        }
        foreach (var e in entities.Values)
            if (e.Icon is [var first, ..]) into.TryAdd(("entity", e.Name), first);
        // A recipe without its own icon shows its main product's.
        if (raw.TryGetProperty("recipe", out var recipes) && recipes.ValueKind == JsonValueKind.Object)
            foreach (var recipe in recipes.EnumerateObject())
            {
                if (ReadIcon(recipe.Value) is [var own, ..])
                {
                    into.TryAdd(("recipe", recipe.Name), own);
                    continue;
                }
                string? product = recipe.Value.TryGetProperty("main_product", out var mp) && mp.ValueKind == JsonValueKind.String ? mp.GetString() : null;
                string productType = "item";
                if (product is null && recipe.Value.TryGetProperty("results", out var results) && results.ValueKind == JsonValueKind.Array
                    && results.GetArrayLength() > 0 && results[0].TryGetProperty("name", out var rn))
                {
                    product = rn.GetString();
                    if (results[0].TryGetProperty("type", out var rt) && rt.GetString() == "fluid") productType = "fluid";
                }
                if (product is not null && (into.GetValueOrDefault((productType, product)) ?? into.GetValueOrDefault(("item", product))) is { } icon)
                    into.TryAdd(("recipe", recipe.Name), icon);
            }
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

    /// <summary>Reads [r,g,b(,a)] or {r,g,b(,a)}, in 0-1 or 0-255 (the game takes 0-255 when any part is over 1).</summary>
    internal static bool TryReadColor(JsonElement e, out (byte R, byte G, byte B) rgb)
    {
        rgb = default;
        double r, g, b;
        if (e.ValueKind == JsonValueKind.Array && e.GetArrayLength() >= 3)
        {
            r = e[0].GetDouble();
            g = e[1].GetDouble();
            b = e[2].GetDouble();
        }
        else if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("r", out var er)
                 && e.TryGetProperty("g", out var eg) && e.TryGetProperty("b", out var eb))
        {
            r = er.GetDouble();
            g = eg.GetDouble();
            b = eb.GetDouble();
        }
        else return false;
        double k = r > 1 || g > 1 || b > 1 ? 1 : 255;
        rgb = ((byte)Math.Clamp(r * k, 0, 255), (byte)Math.Clamp(g * k, 0, 255), (byte)Math.Clamp(b * k, 0, 255));
        return true;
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
