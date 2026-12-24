using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// A rail or chain signal on ground track, from its <c>ground_picture_set</c> (docs/m5-plan.md §6 C2). The set's tables
/// run over 192 slots, <c>direction × 12 + turn × 4 + parity</c>: <c>structure_align_to_animation_index</c> picks the
/// post's direction row, <c>rail_piece.align_to_frame_index</c> the plate (the cables down to the rail) and
/// <c>selection_box_shift</c> moves the selection box. Turn and parity are the fitted rule (C2, <c>tools/m5-plates</c>):
/// parity from the signal's tile, turn Straight except at a curve's odd-direction end. The post shows its colour on
/// empty track: green, every signal open there (C8, item 1).
/// </summary>
public sealed class SignalArt
{
    public const int Slots = 192;

    /// <summary>Turn, as the slot counts it: Left 0, Straight 1, Right 2.</summary>
    public const int Left = 0, Straight = 1, Right = 2;

    private readonly IReadOnlyList<SpriteLayer>[] _posts; // by animation index (16 directions), in the colour of empty track
    private readonly SpriteLayer?[] _plates;              // by plate frame
    private readonly int[] _animation, _plateFrame;       // by slot
    private readonly (double X, double Y)[] _shift;       // by slot
    private readonly IReadOnlyList<SpriteLayer>[]? _connectors; // by direction
    private readonly IReadOnlyDictionary<int, WirePoint>[]? _points; // by direction

    private SignalArt(IReadOnlyList<SpriteLayer>[] posts, SpriteLayer?[] plates, int[] animation, int[] plateFrame,
        (double, double)[] shift, IReadOnlyList<SpriteLayer>[]? connectors, IReadOnlyDictionary<int, WirePoint>[]? points)
    {
        _posts = posts;
        _plates = plates;
        _animation = animation;
        _plateFrame = plateFrame;
        _shift = shift;
        _connectors = connectors;
        _points = points;
    }

    /// <summary>The slot of a signal facing <paramref name="direction"/> (16-way) at (<paramref name="x"/>, <paramref name="y"/>) with the spot's turn.</summary>
    public static int Slot(int direction, double x, double y, int turn) =>
        ((direction % 16 + 16) % 16) * 12 + Math.Clamp(turn, Left, Right) * 4 + Parity(x) + 2 * Parity(y);

    private static int Parity(double v) => (int)(((long)Math.Floor(v + 1e-9) % 2 + 2) % 2);

    /// <summary>The post's direction row in a slot (<c>structure_align_to_animation_index</c>).</summary>
    public int Animation(int slot) => _animation[slot];

    /// <summary>The plate's frame in a slot (<c>rail_piece.align_to_frame_index</c>).</summary>
    public int PlateFrame(int slot) => _plateFrame[slot];

    /// <summary>How far the selection box moves in a slot (<c>selection_box_shift</c>).</summary>
    public (double X, double Y) SelectionShift(int slot) => _shift[slot];

    /// <summary>
    /// The signal's layers: the post, the plate when it stands at a rail's spot (<paramref name="turn"/> not null; with
    /// <c>hide_if_not_connected_to_rails</c> a signal by no rail has none), and its circuit connector when wired.
    /// </summary>
    public List<SpriteLayer> Layers(int direction, double x, double y, int? turn, bool wired)
    {
        int slot = Slot(direction, x, y, turn ?? Straight);
        var layers = new List<SpriteLayer>();
        if (turn is not null && _plates[_plateFrame[slot]] is { } plate) layers.Add(plate);
        layers.AddRange(_posts[_animation[slot] % _posts.Length]);
        if (wired && _connectors is { Length: > 0 } c) layers.AddRange(c[((direction % c.Length) + c.Length) % c.Length]);
        return layers;
    }

    /// <summary>Where red and green wires end on a signal facing <paramref name="direction"/>; null when the set has no connector.</summary>
    public IReadOnlyDictionary<int, WirePoint>? WirePoints(int direction) =>
        _points is { Length: > 0 } p ? p[((direction % p.Length) + p.Length) % p.Length] : null;

    /// <summary>
    /// The turn of the spots at one end of a piece: Straight, except at an odd-direction end of a curve, where it is Left
    /// or Right as the curve bends for a train coming in from that end (C2's fitted rule).
    /// </summary>
    public static int Turn(RailPiece piece, int end)
    {
        if (piece.Shape is not (RailShape.CurvedA or RailShape.CurvedB)) return Straight;
        var ends = Rails.Ends(piece);
        if (ends.Length != 2 || end is < 0 or > 1 || ends[end].Direction % 2 == 0) return Straight;
        int here = ends[end].Direction, other = ends[1 - end].Direction;
        int s = (((other - (here + 8)) % 16 + 16 + 8) % 16) - 8;
        return s > 0 ? Right : Left;
    }

    /// <summary>
    /// Every signal spot of the ground pieces given (elevated track and ramps are stage D), keyed by position in half
    /// tiles and direction, with the spot's turn. A spot two pieces share takes a curve's turn: the neighbour beyond it
    /// doesn't change the plate (C2).
    /// </summary>
    public static Dictionary<(long X, long Y, int Direction), int> SpotTurns(IEnumerable<RailPiece> pieces)
    {
        var spots = new Dictionary<(long, long, int), int>();
        foreach (var piece in pieces)
        {
            if (piece.Elevated || piece.Shape == RailShape.Ramp) continue;
            for (int end = 0; end < 2; end++)
            {
                int turn = Turn(piece, end);
                foreach (var spot in Rails.SignalSpots(piece, end))
                {
                    var key = SpotKey(spot.X, spot.Y, spot.Direction);
                    if (!spots.TryGetValue(key, out int had) || had == Straight) spots[key] = turn;
                }
            }
        }
        return spots;
    }

    /// <summary>A spot's key in <see cref="SpotTurns"/>.</summary>
    public static (long X, long Y, int Direction) SpotKey(double x, double y, int direction) =>
        ((long)Math.Round(x * 2), (long)Math.Round(y * 2), ((direction % 16) + 16) % 16);

    public static SignalArt? Read(JsonElement prototype)
    {
        if (!prototype.TryGetProperty("ground_picture_set", out var set) || set.ValueKind != JsonValueKind.Object) return null;
        if (!set.TryGetProperty("structure", out var structure) || structure.ValueKind != JsonValueKind.Object) return null;
        var animation = Table(set, "structure_align_to_animation_index");
        if (animation is null) return null;

        int colour = 0;
        if (set.TryGetProperty("signal_color_to_structure_frame_index", out var colours) && colours.ValueKind == JsonValueKind.Object
            && colours.TryGetProperty("green", out var green) && green.ValueKind == JsonValueKind.Number)
            colour = green.GetInt32();
        int postLayer = RenderLayers.Of(Str(set, "structure_render_layer") ?? "floor-mechanics");
        var parts = structure.TryGetProperty("layers", out var ls) && ls.ValueKind == JsonValueKind.Array ? ls.EnumerateArray().ToList() : [structure];
        int rows = 16;
        foreach (var part in parts)
            if (part.TryGetProperty("direction_count", out var dc) && dc.ValueKind == JsonValueKind.Number) rows = Math.Max(1, dc.GetInt32());
        var posts = new IReadOnlyList<SpriteLayer>[rows];
        for (int row = 0; row < rows; row++)
        {
            var layers = new List<SpriteLayer>();
            foreach (var part in parts)
            {
                int frames = part.TryGetProperty("frame_count", out var fc) && fc.ValueKind == JsonValueKind.Number ? Math.Max(1, fc.GetInt32()) : 1;
                // the light layer (draw_as_light) is left out, as every light is by day
                if (SpriteReader.ReadLayer(part, row * frames + Math.Min(colour, frames - 1)) is { } l) layers.Add(l with { Layer = postLayer });
            }
            posts[row] = layers;
        }

        var plateFrame = new int[Slots];
        SpriteLayer?[] plates = [];
        if (set.TryGetProperty("rail_piece", out var piece) && piece.ValueKind == JsonValueKind.Object
            && piece.TryGetProperty("sprites", out var sprites) && sprites.ValueKind == JsonValueKind.Object)
        {
            plateFrame = Table(piece, "align_to_frame_index") ?? plateFrame;
            int frames = sprites.TryGetProperty("frame_count", out var fc) && fc.ValueKind == JsonValueKind.Number ? Math.Max(1, fc.GetInt32()) : 1;
            int plateLayer = RenderLayers.Of(Str(piece, "render_layer") ?? "rail-chain-signal-metal");
            plates = new SpriteLayer?[frames];
            for (int f = 0; f < frames; f++)
                plates[f] = SpriteReader.ReadLayer(sprites, f) is { } l ? l with { Layer = plateLayer } : null;
        }
        for (int i = 0; i < Slots; i++) plateFrame[i] = plates.Length == 0 ? 0 : Math.Clamp(plateFrame[i], 0, plates.Length - 1);
        if (plates.Length == 0) plates = [null];

        var shift = new (double, double)[Slots];
        if (set.TryGetProperty("selection_box_shift", out var shifts) && shifts.ValueKind == JsonValueKind.Array)
        {
            int i = 0;
            foreach (var v in shifts.EnumerateArray())
            {
                if (i >= Slots) break;
                shift[i++] = EntityGraphics.ReadVector(v);
            }
        }

        IReadOnlyList<SpriteLayer>[]? connectors = null;
        IReadOnlyDictionary<int, WirePoint>[]? points = null;
        if (set.TryGetProperty("circuit_connector", out var cc) && cc.ValueKind == JsonValueKind.Array && cc.GetArrayLength() > 0)
        {
            var list = cc.EnumerateArray().ToList();
            connectors = list.Select(c => (IReadOnlyList<SpriteLayer>)EntityGraphics.ReadConnectorSprites(c)).ToArray();
            points = list.Select(c => (IReadOnlyDictionary<int, WirePoint>)EntityGraphics.ReadConnectorPoints(c)).ToArray();
        }
        return new SignalArt(posts, plates, animation, plateFrame, shift, connectors, points);
    }

    private static int[]? Table(JsonElement owner, string name)
    {
        if (!owner.TryGetProperty(name, out var t) || t.ValueKind != JsonValueKind.Array || t.GetArrayLength() < Slots) return null;
        var result = new int[Slots];
        for (int i = 0; i < Slots; i++) result[i] = t[i].ValueKind == JsonValueKind.Number ? t[i].GetInt32() : 0;
        return result;
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
