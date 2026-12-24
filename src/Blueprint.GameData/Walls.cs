using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// A wall's pictures (<c>pictures</c> on a wall), read from the prototype, and how the game picks
/// them (its screenshots and <c>wall_neighbours</c>, 2.1, 2026-12-19). A wall joins the walls beside
/// it on all four sides, and a gate along the gate's own line. Its picture follows the walls to its
/// right, below it and to its left (one above changes nothing: the wall above reaches down over it);
/// gates don't count, the wall draws a patch and a red light towards each gate it joins instead.
/// Each picture comes in several variations, which the game picks at random as a wall is built; a
/// blueprint doesn't keep them, so the designer picks one by the wall's tile, the same every time.
/// </summary>
public sealed class WallArt
{
    private readonly Dictionary<string, IReadOnlyList<SpriteLayer>[]> _pieces;

    private WallArt(Dictionary<string, IReadOnlyList<SpriteLayer>[]> pieces, IReadOnlyList<SpriteLayer>[] filling,
        IReadOnlyList<SpriteLayer>[]? gatePatch, IReadOnlyList<SpriteLayer>[]? light, int mergeGroup)
    {
        _pieces = pieces;
        Filling = filling;
        GatePatch = gatePatch;
        Light = light;
        MergeGroup = mergeGroup;
    }

    /// <summary>The names of the pictures, by the walls joined to the right, below and to the left (bits 2, 4, 8 of <see cref="PipeShapes"/>).</summary>
    public static string Name(int joins) => (joins & (PipeShapes.Right | PipeShapes.Down | PipeShapes.Left)) switch
    {
        PipeShapes.Right | PipeShapes.Down | PipeShapes.Left => "t_up",
        PipeShapes.Right | PipeShapes.Left => "straight_horizontal",
        PipeShapes.Right | PipeShapes.Down => "corner_right_down",
        PipeShapes.Down | PipeShapes.Left => "corner_left_down",
        PipeShapes.Down => "straight_vertical",
        PipeShapes.Right => "ending_right",
        PipeShapes.Left => "ending_left",
        _ => "single",
    };

    /// <summary>The picture for the walls it joins, in the variation for its tile; null when the prototype has none.</summary>
    public IReadOnlyList<SpriteLayer>? Picture(int joins, int x, int y) =>
        _pieces.TryGetValue(Name(joins), out var variations) ? variations[Variation(x, y, variations.Length)] : null;

    /// <summary>
    /// The piece that fills the top between four walls in a square (<c>filling</c>), on the corner they
    /// share, half a tile above it (where the walls' tops are). The square's top-right wall draws it, so it
    /// lies on the top two walls and under the bottom two, as in the game.
    /// </summary>
    public IReadOnlyList<SpriteLayer>[] Filling { get; }

    /// <summary>The patch towards a gate the wall joins, one per way from the wall (<c>gate_connection_patch</c>).</summary>
    public IReadOnlyList<SpriteLayer>[]? GatePatch { get; }

    /// <summary>The red light towards a gate the wall joins, one per way (<c>wall_diode_red</c>, a glow drawn as is).</summary>
    public IReadOnlyList<SpriteLayer>[]? Light { get; }

    /// <summary>Walls join only walls of the same group (<c>visual_merge_group</c>).</summary>
    public int MergeGroup { get; }

    /// <summary>A variation, from 0, picked by the tile: the same tile always gets the same one.</summary>
    public static int Variation(int x, int y, int count)
    {
        if (count <= 1) return 0;
        uint h = unchecked((uint)x * 73856093u ^ (uint)y * 19349663u);
        h ^= h >> 13;
        h = unchecked(h * 0x5bd1e995u);
        h ^= h >> 15;
        return (int)(h % (uint)count);
    }

    public static WallArt? Read(JsonElement prototype)
    {
        if (!prototype.TryGetProperty("pictures", out var pictures) || pictures.ValueKind != JsonValueKind.Object) return null;
        var pieces = new Dictionary<string, IReadOnlyList<SpriteLayer>[]>(StringComparer.Ordinal);
        foreach (string name in (string[])["single", "straight_vertical", "straight_horizontal", "corner_right_down",
                     "corner_left_down", "t_up", "ending_right", "ending_left"])
            if (pictures.TryGetProperty(name, out var picture) && Variations(picture) is { } variations)
                pieces[name] = variations;
        if (pieces.Count == 0) return null;
        var filling = pictures.TryGetProperty("filling", out var f) ? Variations(f) ?? [] : [];
        var patch = pictures.TryGetProperty("gate_connection_patch", out var g) ? FourWays(g, glow: false) : null;
        var light = prototype.TryGetProperty("wall_diode_red", out var d) ? FourWays(d, glow: true) : null;
        int group = prototype.TryGetProperty("visual_merge_group", out var m) && m.ValueKind == JsonValueKind.Number ? m.GetInt32() : 0;
        return new WallArt(pieces, filling, patch, light, group);
    }

    /// <summary>Every variation of a picture: variation_count of its first layer (1 when it names none).</summary>
    private static IReadOnlyList<SpriteLayer>[]? Variations(JsonElement picture)
    {
        int count = Math.Max(1, CountOf(picture));
        var result = new IReadOnlyList<SpriteLayer>[count];
        for (int k = 0; k < count; k++)
        {
            var layers = new List<SpriteLayer>();
            SpriteReader.ReadVariation(picture, k, layers);
            if (layers.Count == 0) return null;
            result[k] = layers;
        }
        return result;
    }

    private static int CountOf(JsonElement picture)
    {
        if (picture.ValueKind == JsonValueKind.Array) return picture.GetArrayLength();
        if (picture.ValueKind != JsonValueKind.Object) return 0;
        if (picture.TryGetProperty("variation_count", out var n) && n.ValueKind == JsonValueKind.Number) return n.GetInt32();
        foreach (string key in (string[])["layers", "sheets"])
            if (picture.TryGetProperty(key, out var list) && list.ValueKind == JsonValueKind.Array && list.GetArrayLength() > 0)
                return CountOf(list[0]);
        if (picture.TryGetProperty("sheet", out var sheet)) return CountOf(sheet);
        return 1;
    }

    /// <summary>A sheet of four frames, north, east, south and west (a Sprite4Way's <c>sheet</c> or <c>sheets</c>).</summary>
    private static IReadOnlyList<SpriteLayer>[]? FourWays(JsonElement picture, bool glow)
    {
        var sheets = new List<JsonElement>();
        if (picture.TryGetProperty("sheets", out var many) && many.ValueKind == JsonValueKind.Array) sheets.AddRange(many.EnumerateArray());
        else if (picture.TryGetProperty("sheet", out var one) && one.ValueKind == JsonValueKind.Object) sheets.Add(one);
        if (sheets.Count == 0) return null;
        var result = new IReadOnlyList<SpriteLayer>[4];
        for (int way = 0; way < 4; way++)
        {
            var layers = new List<SpriteLayer>();
            foreach (var sheet in sheets)
                if (SpriteReader.ReadLayer(sheet, way, sheetLayout: true, keepGlow: glow) is { } l) layers.Add(l);
            result[way] = layers;
        }
        return result;
    }
}

/// <summary>
/// A gate's pictures, closed (frame 0 of its animations): a gate facing north or south stands in a
/// wall running up and down (<c>vertical_animation</c>), one facing east or west in a wall running
/// across (<c>horizontal_animation</c>). It joins walls and gates along that line only (the game's
/// <c>wall_neighbours</c>). An upright gate with a wall or gate joined below it also draws the piece
/// that reaches down onto it (<c>wall_patch</c>). Across straight track (m5-plan §6 C6) a gate draws its rail pictures
/// instead, an upright gate's on east–west track (<c>vertical_rail_*</c>), a lying gate's on north–south track
/// (<c>horizontal_rail_*</c>): the tile on the track's west or north half takes the <c>_left</c> piece and draws the
/// base once, centred on the track; the other takes <c>_right</c>. As the session's close-ups show (<c>gates-ew.png</c>,
/// <c>gates-ns.png</c>): the base lies under the rails; an upright gate's pieces stand over them, a lying gate's under.
/// </summary>
public sealed record GateArt(IReadOnlyList<SpriteLayer> Vertical, IReadOnlyList<SpriteLayer> Horizontal, IReadOnlyList<SpriteLayer>? WallPatch)
{
    /// <summary>Across track: by upright (0 lying, 1 upright) and half (0 left, 1 right), the piece; null when the prototype has none.</summary>
    public IReadOnlyList<SpriteLayer>?[,] OnRail { get; init; } = new IReadOnlyList<SpriteLayer>?[2, 2];

    /// <summary>Across track: by upright (0 lying, 1 upright), the base, drawn once at the track's centre.</summary>
    public IReadOnlyList<SpriteLayer>?[] RailBase { get; init; } = new IReadOnlyList<SpriteLayer>?[2];

    public static GateArt? Read(JsonElement prototype)
    {
        var vertical = Frame0(prototype, "vertical_animation");
        var horizontal = Frame0(prototype, "horizontal_animation");
        if (vertical is null || horizontal is null) return null;
        var onRail = new IReadOnlyList<SpriteLayer>?[2, 2];
        var railBase = new IReadOnlyList<SpriteLayer>?[2];
        int baseLayer = RenderLayers.Of("ground-patch-higher"), underRails = RenderLayers.Of("ground-patch-higher2");
        foreach (var (upright, line) in new[] { (0, "horizontal"), (1, "vertical") })
        {
            railBase[upright] = Frame0(prototype, line + "_rail_base")?.Select(l => l with { Layer = baseLayer }).ToList();
            for (int half = 0; half < 2; half++)
                if (Frame0(prototype, line + "_rail_animation_" + (half == 0 ? "left" : "right")) is { } piece)
                    onRail[upright, half] = upright == 1 ? piece : piece.Select(l => l with { Layer = underRails }).ToList();
        }
        return new GateArt(vertical, horizontal, Frame0(prototype, "wall_patch")) { OnRail = onRail, RailBase = railBase };
    }

    /// <summary>Whether a gate facing this way (0 to 15) stands in a wall running up and down.</summary>
    public static bool Upright(int direction) => SpriteReader.Direction4(direction) % 2 == 0;

    private static IReadOnlyList<SpriteLayer>? Frame0(JsonElement prototype, string key)
    {
        if (!prototype.TryGetProperty(key, out var picture)) return null;
        var layers = new List<SpriteLayer>();
        SpriteReader.Read(picture, 0, layers);
        return layers.Count > 0 ? layers : null;
    }
}
