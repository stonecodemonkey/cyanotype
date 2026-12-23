using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// An inserter's pictures and how the game draws its arm at rest, worked out from the game's own
/// screenshots (2.1, 2026-12-19; see the M3 plan). The platform draws the frame of its sheet that
/// faces the drop side. A new inserter's hand rests towards its pickup at <c>starting_distance</c>.
/// The arm is a 3D arm seen from above: <c>hand_base_picture</c> stretched from the inserter's
/// centre up to the elbow, then <c>hand_open_picture</c> from the elbow down to the hand. The elbow
/// sits over the midpoint, lifted on screen by half of √(hand_size² − (D/2)²), D being the hand's
/// distance. Both pictures are stretched along their length only. Facing north the game draws the
/// gripper a few pixels higher than this; the rest matches to within a pixel.
/// </summary>
public sealed class InserterArt
{
    /// <summary>Where the base's joints sit in its picture, as fractions of its height from the bottom (measured).</summary>
    private const double BaseLow = 0.07, BaseHigh = 0.92;

    /// <summary>The render layer of the arm: above the buildings around it.</summary>
    private static readonly int ArmLayer = RenderLayers.Of("higher-object-under");

    private readonly IReadOnlyList<SpriteLayer>[] _platform;
    private readonly SpriteLayer? _base, _hand;
    private readonly double _handSize, _start, _pickupX, _pickupY, _dropX, _dropY;

    private InserterArt(IReadOnlyList<SpriteLayer>[] platform, SpriteLayer? @base, SpriteLayer? hand,
        double handSize, double start, double pickupX, double pickupY, double dropX, double dropY)
    {
        _dropX = dropX;
        _dropY = dropY;
        _platform = platform;
        _base = @base;
        _hand = hand;
        _handSize = handSize;
        _start = start;
        _pickupX = pickupX;
        _pickupY = pickupY;
    }

    /// <summary>
    /// The most the game's Override hand size slider allows: 1, plus the prototype's <c>stack_size_bonus</c>, plus every
    /// research's <c>bulk-inserter-capacity-bonus</c> on a <c>bulk</c> inserter, or <c>inserter-stack-size-bonus</c> on the rest.
    /// Matches the game's export (2026-12-23): 4 on inserter, long-handed and fast, 12 on bulk, 16 on stack.
    /// </summary>
    public int MaxHandSize { get; private set; } = 1;

    /// <summary>The research totals of the two capacity bonuses, from every technology's effects.</summary>
    public static (int Normal, int Bulk) CapacityBonus(JsonElement raw)
    {
        int normal = 0, bulk = 0;
        if (!raw.TryGetProperty("technology", out var techs) || techs.ValueKind != JsonValueKind.Object) return (0, 0);
        foreach (var t in techs.EnumerateObject())
        {
            if (!t.Value.TryGetProperty("effects", out var effects) || effects.ValueKind != JsonValueKind.Array) continue;
            foreach (var e in effects.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String
                    || !e.TryGetProperty("modifier", out var m) || m.ValueKind != JsonValueKind.Number) continue;
                if (type.GetString() == "inserter-stack-size-bonus") normal += m.GetInt32();
                else if (type.GetString() == "bulk-inserter-capacity-bonus") bulk += m.GetInt32();
            }
        }
        return (normal, bulk);
    }

    public static InserterArt? Read(JsonElement p, (int Normal, int Bulk) bonus)
    {
        var art = Read(p);
        if (art is null) return null;
        bool isBulk = p.TryGetProperty("bulk", out var b) && b.ValueKind == JsonValueKind.True;
        int own = p.TryGetProperty("stack_size_bonus", out var sb) && sb.ValueKind == JsonValueKind.Number ? sb.GetInt32() : 0;
        art.MaxHandSize = 1 + own + (isBulk ? bonus.Bulk : bonus.Normal);
        return art;
    }

    public static InserterArt? Read(JsonElement p)
    {
        if (!p.TryGetProperty("platform_picture", out var platform)) return null;
        var frames = new IReadOnlyList<SpriteLayer>[4];
        for (int way = 0; way < 4; way++)
        {
            var list = new List<SpriteLayer>();
            SpriteReader.Read(platform, way, list);
            frames[way] = list;
        }
        SpriteLayer? Single(string name) =>
            p.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.Object ? SpriteReader.ReadLayer(e, 0) : null;
        double Number(string name, double fallback) =>
            p.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.Number ? e.GetDouble() : fallback;
        double px = 0, py = -1;
        if (p.TryGetProperty("pickup_position", out var pick) && TryVector(pick, out double x, out double y)) (px, py) = (x, y);
        double dx = 0, dy = 1.2;
        if (p.TryGetProperty("insert_position", out var drop) && TryVector(drop, out x, out y)) (dx, dy) = (x, y);
        return new InserterArt(frames, Single("hand_base_picture"), Single("hand_open_picture"),
            Number("hand_size", 0.75), Number("starting_distance", 0.7), px, py, dx, dy);
    }

    internal static bool TryVector(JsonElement e, out double x, out double y)
    {
        x = y = 0;
        if (e.ValueKind == JsonValueKind.Array && e.GetArrayLength() >= 2
            && e[0].ValueKind == JsonValueKind.Number && e[1].ValueKind == JsonValueKind.Number)
        {
            x = e[0].GetDouble();
            y = e[1].GetDouble();
            return true;
        }
        if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("x", out var ex) && e.TryGetProperty("y", out var ey)
            && ex.ValueKind == JsonValueKind.Number && ey.ValueKind == JsonValueKind.Number)
        {
            x = ex.GetDouble();
            y = ey.GetDouble();
            return true;
        }
        return false;
    }

    /// <summary>Where it picks up from, from its centre, in tiles: the prototype's <c>pickup_position</c> turned its way.</summary>
    public (double X, double Y) Pickup(int direction16, bool mirror) => Turned(_pickupX, _pickupY, direction16, mirror);

    /// <summary>Where it drops, from its centre, in tiles: the prototype's <c>insert_position</c> turned its way.</summary>
    public (double X, double Y) Drop(int direction16, bool mirror) => Turned(_dropX, _dropY, direction16, mirror);

    private static (double X, double Y) Turned(double x, double y, int direction16, bool mirror)
    {
        if (mirror) x = -x;
        // Turn clockwise a quarter at a time, as the game turns the prototype's vectors.
        for (int k = SpriteReader.Direction4(direction16); k > 0; k--) (x, y) = (-y, x);
        return (x, y);
    }

    /// <summary>Where the hand rests, from the inserter's centre, in tiles: towards the pickup, at the starting distance.</summary>
    public (double X, double Y) Hand(int direction16, bool mirror)
    {
        var (x, y) = Pickup(direction16, mirror);
        double length = Math.Sqrt(x * x + y * y);
        if (length < 1e-9) return (0, 0);
        return (x / length * _start, y / length * _start);
    }

    /// <summary>The platform, then the arm, for a resting inserter facing <paramref name="direction16"/>.</summary>
    public IReadOnlyList<SpriteLayer> Layers(int direction16, bool mirror)
    {
        var result = new List<SpriteLayer>(_platform[(SpriteReader.Direction4(direction16) + 2) % 4]);
        var (hx, hy) = Hand(direction16, mirror);
        double d = Math.Sqrt(hx * hx + hy * hy);
        double lift = 0.5 * Math.Sqrt(Math.Max(_handSize * _handSize - d * d / 4, 0));
        double ex = hx / 2, ey = hy / 2 - lift;
        if (_base is not null && Between(_base, 0, 0, ex, ey, BaseLow, BaseHigh) is { } arm) result.Add(arm);
        if (_hand is not null && Between(_hand, ex, ey, hx, hy, 0, 1) is { } hand) result.Add(hand);
        return result;
    }

    /// <summary>
    /// The picture turned and stretched so that its rows at <paramref name="low"/> and <paramref name="high"/>
    /// (fractions of its height from the bottom) land on (x0, y0) and (x1, y1).
    /// </summary>
    private static SpriteLayer? Between(SpriteLayer picture, double x0, double y0, double x1, double y1, double low, double high)
    {
        double vx = (x1 - x0) / (high - low), vy = (y1 - y0) / (high - low);
        double length = Math.Sqrt(vx * vx + vy * vy);
        if (length < 1e-6 || picture.TilesHigh <= 0) return null;
        // The picture's bottom edge and top edge, and its centre between them.
        double bx = x0 - vx * low, by = y0 - vy * low;
        double cx = bx + vx / 2, cy = by + vy / 2;
        double angle = Math.Atan2(vx, -vy) * 180 / Math.PI;
        return picture with
        {
            ShiftX = cx, ShiftY = cy, Angle = angle, Stretch = length / picture.TilesHigh, Layer = ArmLayer,
        };
    }
}
