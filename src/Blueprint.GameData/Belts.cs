using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// The pieces of a belt's sheet (its <c>belt_animation_set</c>): one row per piece, in the
/// game's default order unless the prototype names its own rows (<c>east_index</c> and so on,
/// counted from 1). Checked against the game (2026-12-19): straights, corners named from the side
/// fed to the way out (west_to_north: fed from the west, going north), and the line ends, each
/// drawn on the tile beyond the belt: <c>ending_east</c> past the end of a belt going east,
/// <c>starting_west</c> behind the start of one.
/// </summary>
public enum BeltPiece
{
    East, West, North, South,
    EastToNorth, NorthToEast, WestToNorth, NorthToWest, SouthToEast, EastToSouth, SouthToWest, WestToSouth,
    StartingSouth, EndingSouth, StartingWest, EndingWest, StartingNorth, EndingNorth, StartingEast, EndingEast,
}

public sealed class BeltArt
{
    private static readonly string[] IndexKeys =
    [
        "east_index", "west_index", "north_index", "south_index",
        "east_to_north_index", "north_to_east_index", "west_to_north_index", "north_to_west_index",
        "south_to_east_index", "east_to_south_index", "south_to_west_index", "west_to_south_index",
        "starting_south_index", "ending_south_index", "starting_west_index", "ending_west_index",
        "starting_north_index", "ending_north_index", "starting_east_index", "ending_east_index",
    ];

    private readonly SpriteLayer _first;   // frame 0 of the first row
    private readonly int[] _rows;          // each piece's row, from 0
    private readonly IReadOnlyList<SpriteLayer>[]? _reader; // the belt reader's 16 pieces, each in its layers
    private readonly IReadOnlyList<SpriteLayer>[]? _frames; // the wired belt's frame: 7 shapes by 4 states
    private readonly IReadOnlyDictionary<int, WirePoint>[]? _wirePoints; // red and green, by the frame's variation

    private BeltArt(SpriteLayer first, int[] rows, IReadOnlyList<SpriteLayer>[]? reader, IReadOnlyList<SpriteLayer>[]? frames,
        IReadOnlyDictionary<int, WirePoint>[]? wirePoints)
    {
        _wirePoints = wirePoints;
        _first = first;
        _rows = rows;
        _reader = reader;
        _frames = frames;
    }

    /// <summary>
    /// The frame the game draws on a belt with a red or green wire (<c>connector_frame_sprites</c>: <c>frame_main</c>
    /// and <c>frame_shadow</c>). Matched against the game's screenshots (2026-12-22, <c>tools/belt-probe</c>): its
    /// variation by shape (<see cref="BeltReaders.FrameVariation"/>), its frame by state: 0 wired only, 1 enable or
    /// disable, 2 reading its contents, 3 both.
    /// </summary>
    /// <summary>
    /// Where red (1) and green (2) wires attach to a belt: its <c>circuit_connector</c> holds one entry per variation of
    /// the frame, not per direction; null when it has no such list.
    /// </summary>
    public IReadOnlyDictionary<int, WirePoint>? WirePoints(int variation) =>
        _wirePoints is { } w && variation >= 0 && variation < w.Length ? w[variation] : null;

    public IReadOnlyList<SpriteLayer> Frame(int variation, int state) =>
        _frames is { } f && variation is >= 0 and < 7 && state is >= 0 and < 4 ? f[variation * 4 + state] : [];

    /// <summary>
    /// One of the belt reader's 16 pieces (<c>belt_animation_set.belt_reader</c>: frame k of each of its layers, each in
    /// its own render layer), or none when the belt has no reader art. The pieces, as their sheets show them: 0 to 3 the
    /// rail along a tile's top, right, bottom and left edge; 4 to 7 the reader's box (its top, right post, front and left
    /// post); 8 to 11 a turn's outer arc at the bottom-left, top-left, top-right and bottom-right corner; 12 to 15 the
    /// caps where rails end at the top, right, bottom and left side (<see cref="BeltReaders"/>).
    /// </summary>
    public IReadOnlyList<SpriteLayer> Reader(int piece) => _reader is { } r && piece >= 0 && piece < r.Length ? r[piece] : [];

    public bool HasReader => _reader is not null;

    /// <summary>
    /// Frame 0 of a piece (the game shows a blueprint's belts still), drawn
    /// <paramref name="dx"/>, <paramref name="dy"/> tiles from the belt: the line ends sit on the
    /// next tile. Ends draw in the game's transport-belt-endings layer, over the belts.
    /// </summary>
    public SpriteLayer Layer(BeltPiece piece, double dx = 0, double dy = 0) => _first with
    {
        Y = _first.Y + _rows[(int)piece] * _first.Height,
        ShiftX = _first.ShiftX + dx,
        ShiftY = _first.ShiftY + dy,
        Layer = piece >= BeltPiece.StartingSouth ? RenderLayers.Of("transport-belt-endings") : RenderLayers.Of("transport-belt"),
    };

    /// <summary>The belt art of a prototype with a <c>belt_animation_set</c>, or null.</summary>
    public static BeltArt? Read(JsonElement prototype)
    {
        if (!prototype.TryGetProperty("belt_animation_set", out var set) || set.ValueKind != JsonValueKind.Object) return null;
        if (!set.TryGetProperty("animation_set", out var animation) || animation.ValueKind != JsonValueKind.Object) return null;
        // One file, rows of frames: the layout every belt in the game uses.
        if (animation.TryGetProperty("stripes", out _) || animation.TryGetProperty("filenames", out _)) return null;
        if (SpriteReader.ReadLayer(animation, 0) is not { } first) return null;
        var rows = new int[IndexKeys.Length];
        for (int i = 0; i < rows.Length; i++)
            rows[i] = (set.TryGetProperty(IndexKeys[i], out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : i + 1) - 1;
        return new BeltArt(first, rows, ReadReader(set), ReadFrames(prototype), ReadWirePoints(prototype));
    }

    private static IReadOnlyDictionary<int, WirePoint>[]? ReadWirePoints(JsonElement prototype)
    {
        if (!prototype.TryGetProperty("circuit_connector", out var list) || list.ValueKind != JsonValueKind.Array || list.GetArrayLength() != 7) return null;
        var result = new IReadOnlyDictionary<int, WirePoint>[7];
        for (int v = 0; v < 7; v++)
        {
            var points = new Dictionary<int, WirePoint>();
            if (list[v].TryGetProperty("points", out var p) && p.TryGetProperty("wire", out var wire) && wire.ValueKind == JsonValueKind.Object)
            {
                p.TryGetProperty("shadow", out var shadow);
                foreach (var (colour, id) in new[] { ("red", 1), ("green", 2) })
                {
                    if (!wire.TryGetProperty(colour, out var at)) continue;
                    var (x, y) = EntityGraphics.ReadVector(at);
                    var (sx, sy) = shadow.ValueKind == JsonValueKind.Object && shadow.TryGetProperty(colour, out var s) ? EntityGraphics.ReadVector(s) : (x, y);
                    points[id] = new WirePoint(x, y, sx, sy);
                }
            }
            result[v] = points;
        }
        return result;
    }

    private static IReadOnlyList<SpriteLayer>[]? ReadFrames(JsonElement prototype)
    {
        if (!prototype.TryGetProperty("connector_frame_sprites", out var sprites) || sprites.ValueKind != JsonValueKind.Object) return null;
        var frames = new List<SpriteLayer>[28];
        for (int k = 0; k < frames.Length; k++) frames[k] = [];
        foreach (var key in new[] { "frame_shadow", "frame_main" })
        {
            if (!sprites.TryGetProperty(key, out var picture) || picture.ValueKind != JsonValueKind.Object) continue;
            var sheet = picture.TryGetProperty("sheet", out var inner) && inner.ValueKind == JsonValueKind.Object ? inner : picture;
            for (int k = 0; k < frames.Length; k++)
                if (SpriteReader.ReadLayer(sheet, k) is { } layer) frames[k].Add(layer);
        }
        return frames;
    }

    private static IReadOnlyList<SpriteLayer>[]? ReadReader(JsonElement set)
    {
        if (!set.TryGetProperty("belt_reader", out var reader) || reader.ValueKind != JsonValueKind.Array) return null;
        var pieces = new List<SpriteLayer>[16];
        for (int k = 0; k < 16; k++) pieces[k] = [];
        foreach (var layer in reader.EnumerateArray())
        {
            if (!layer.TryGetProperty("sprites", out var sprites) || sprites.ValueKind != JsonValueKind.Object) continue;
            string? name = layer.TryGetProperty("render_layer", out var rl) && rl.ValueKind == JsonValueKind.String ? rl.GetString() : null;
            for (int k = 0; k < 16; k++)
                if (SpriteReader.ReadLayer(sprites, k) is { } piece) pieces[k].Add(piece with { Layer = RenderLayers.Of(name ?? "object") });
        }
        return pieces;
    }
}

/// <summary>
/// A splitter's pictures (checked against the game, 2026-12-19): each tile it covers is drawn
/// as a belt in the line, from its own belt sheet, and its body over them. Going east or west
/// the body is cut in two: <c>structure_patch</c> is its top, over the tile north of the middle.
/// </summary>
public sealed record SplitterArt(BeltArt Belt, IReadOnlyList<SpriteLayer>[] Structure, IReadOnlyList<SpriteLayer>[] Patch)
{
    public static SplitterArt? Read(JsonElement prototype)
    {
        if (BeltArt.Read(prototype) is not { } belt) return null;
        if (Ways(prototype, "structure") is not { } structure) return null;
        return new SplitterArt(belt, structure, Ways(prototype, "structure_patch") ?? [[], [], [], []]);
    }

    private static IReadOnlyList<SpriteLayer>[]? Ways(JsonElement prototype, string key)
    {
        if (!prototype.TryGetProperty(key, out var picture) || picture.ValueKind != JsonValueKind.Object) return null;
        var ways = new IReadOnlyList<SpriteLayer>[4];
        for (int way = 0; way < 4; way++)
        {
            var layers = new List<SpriteLayer>();
            SpriteReader.Read(picture, way, layers);
            // The game's blank picture stands for "nothing" (a splitter going north or south has no patch).
            layers.RemoveAll(l => l.File.EndsWith("/empty.png", StringComparison.Ordinal));
            ways[way] = layers;
        }
        return ways;
    }
}

/// <summary>
/// An underground belt's pictures: the belt on its tile (from its own belt sheet) and its
/// housing by direction, checked against the game (2026-12-19). An entrance takes the
/// <c>direction_in</c> picture for its own way; an exit the <c>direction_out</c> picture for the
/// opposite way. The side-loading pictures are for one going east or west with a belt loading
/// onto it from the south, which passes in front of the housing.
/// </summary>
/// <param name="MaxDistance">How far apart an entrance and its exit may be, in tiles (5 for the first tier).</param>
public sealed record UndergroundArt(BeltArt Belt, IReadOnlyList<SpriteLayer>[] In, IReadOnlyList<SpriteLayer>[] Out,
    IReadOnlyList<SpriteLayer>[] InSideLoaded, IReadOnlyList<SpriteLayer>[] OutSideLoaded, int MaxDistance)
{
    public static UndergroundArt? Read(JsonElement prototype)
    {
        if (BeltArt.Read(prototype) is not { } belt) return null;
        if (!prototype.TryGetProperty("structure", out var structure) || structure.ValueKind != JsonValueKind.Object) return null;
        IReadOnlyList<SpriteLayer>[]? Ways(string key)
        {
            if (!structure.TryGetProperty(key, out var picture) || picture.ValueKind != JsonValueKind.Object) return null;
            var ways = new IReadOnlyList<SpriteLayer>[4];
            for (int way = 0; way < 4; way++)
            {
                var layers = new List<SpriteLayer>();
                SpriteReader.Read(picture, way, layers);
                ways[way] = layers;
            }
            return ways;
        }
        if (Ways("direction_in") is not { } input || Ways("direction_out") is not { } output) return null;
        int reach = prototype.TryGetProperty("max_distance", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetInt32() : 5;
        return new UndergroundArt(belt, input, output, Ways("direction_in_side_loading") ?? input,
            Ways("direction_out_side_loading") ?? output, reach);
    }
}
