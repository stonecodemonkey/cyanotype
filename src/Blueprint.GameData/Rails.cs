namespace Blueprint.GameData;

/// <summary>The five rail shapes of 2.0; each has a ground and an elevated prototype type, except the ramp.</summary>
public enum RailShape { Straight, HalfDiagonal, CurvedA, CurvedB, Ramp }

/// <summary>Which of an end's signal spots (<c>LuaRailEnd</c>'s <c>in_signal_location</c> and the rest).</summary>
public enum SignalSpotKind { In, Out, AlternativeIn, AlternativeOut }

/// <summary>A signal spot: where a signal stands and the way it faces, as an offset from its rail piece's position.</summary>
public readonly record struct RailSignalSpotData(SignalSpotKind Kind, double X, double Y, int Direction);

/// <summary>One end of a piece, as an offset from its position, with the direction leading out of the piece.</summary>
public readonly record struct RailEndData(double X, double Y, int Direction, RailSignalSpotData[] Signals);

/// <summary>A piece in one direction: the parity of its position on the 2-tile grid, its length and its two ends.</summary>
public sealed record RailPieceData(RailShape Shape, int Direction, int ParityX, int ParityY, double Length, RailEndData[] Ends);

/// <summary>An end of a placed piece: where it is, the direction leading out of the piece, and its layer.</summary>
public readonly record struct RailEnd(double X, double Y, int Direction, bool Elevated)
{
    /// <summary>The same point facing the other way: the end a piece joined here has.</summary>
    public RailEnd Reversed => this with { Direction = (Direction + 8) % 16 };

    public bool SamePlace(RailEnd other) =>
        Math.Abs(X - other.X) < 0.01 && Math.Abs(Y - other.Y) < 0.01 && Elevated == other.Elevated;
}

/// <summary>A placed piece, by shape and layer (ramps are always <see cref="Elevated"/> false).</summary>
public readonly record struct RailPiece(RailShape Shape, bool Elevated, int Direction, double X, double Y)
{
    /// <summary>The prototype type, which for the game's own rails is also its name.</summary>
    public string Type => Rails.TypeOf(Shape, Elevated);
}

/// <summary>A piece that can be built from an end (<c>LuaRailEnd.get_rail_extensions</c>), and the end it leads to.</summary>
public readonly record struct RailExtension(RailPiece Piece, RailEnd Goal);

/// <summary>
/// The game's rail geometry (docs/m5-plan.md §4 A1), from the M5 probe's measurements (<see cref="RailTable"/>):
/// where each piece's ends are, which pieces join at an end, and the signal spots. Elevated pieces have the
/// ground pieces' geometry on their own layer; a ramp's end in its own direction is elevated, the other on the ground.
/// </summary>
public static class Rails
{
    private static readonly Dictionary<(RailShape, int), RailPieceData> ByShape =
        RailTable.Pieces.ToDictionary(p => (p.Shape, p.Direction));

    /// <summary>The pieces' ends by the direction they lead out: what can join at an end (the planner asks on every step).</summary>
    private static readonly (RailPieceData Piece, int End)[][] ByJoin = Enumerable.Range(0, 16)
        .Select(d => RailTable.Pieces.SelectMany(p => Enumerable.Range(0, p.Ends.Length).Where(i => p.Ends[i].Direction == d).Select(i => (p, i))).ToArray())
        .ToArray();

    /// <summary>How far above its position elevated track is drawn and picked, in tiles (the pictures' shift, D2).</summary>
    public const double ElevatedHeight = 3;

    /// <summary>The shape and layer of a rail prototype type; null for anything that isn't a 2.0 rail (legacy rails too).</summary>
    public static (RailShape Shape, bool Elevated)? ShapeOf(string type) => type switch
    {
        "straight-rail" => (RailShape.Straight, false),
        "half-diagonal-rail" => (RailShape.HalfDiagonal, false),
        "curved-rail-a" => (RailShape.CurvedA, false),
        "curved-rail-b" => (RailShape.CurvedB, false),
        "elevated-straight-rail" => (RailShape.Straight, true),
        "elevated-half-diagonal-rail" => (RailShape.HalfDiagonal, true),
        "elevated-curved-rail-a" => (RailShape.CurvedA, true),
        "elevated-curved-rail-b" => (RailShape.CurvedB, true),
        "rail-ramp" => (RailShape.Ramp, false),
        _ => null,
    };

    public static string TypeOf(RailShape shape, bool elevated) => shape switch
    {
        RailShape.Straight => elevated ? "elevated-straight-rail" : "straight-rail",
        RailShape.HalfDiagonal => elevated ? "elevated-half-diagonal-rail" : "half-diagonal-rail",
        RailShape.CurvedA => elevated ? "elevated-curved-rail-a" : "curved-rail-a",
        RailShape.CurvedB => elevated ? "elevated-curved-rail-b" : "curved-rail-b",
        _ => "rail-ramp",
    };

    /// <summary>The directions a shape is built in: straight and half-diagonal 0, 2, 4, 6; curves all eight even ones; the ramp 0, 4, 8, 12.</summary>
    public static IReadOnlyList<int> Directions(RailShape shape) =>
        RailTable.Pieces.Where(p => p.Shape == shape).Select(p => p.Direction).ToArray();

    /// <summary>The piece's data, or null for a direction the shape isn't built in.</summary>
    public static RailPieceData? Data(RailShape shape, int direction) => ByShape.GetValueOrDefault((shape, direction));

    /// <summary>A piece's length (<c>rail_length</c>).</summary>
    public static double Length(RailShape shape, int direction) => Data(shape, direction)?.Length ?? 0;

    /// <summary>Whether a piece's position lies on the game's grid for its shape and direction.</summary>
    public static bool OnGrid(RailPiece piece) =>
        Data(piece.Shape, piece.Direction) is { } d && Parity(piece.X) == d.ParityX && Parity(piece.Y) == d.ParityY;

    private static int Parity(double v)
    {
        double r = v - 2 * Math.Floor(v / 2);
        return Math.Abs(r - 1) < 0.01 ? 1 : Math.Abs(r) < 0.01 || Math.Abs(r - 2) < 0.01 ? 0 : -1;
    }

    /// <summary>The nearest position on the grid for a shape and direction (each axis rounded to its parity).</summary>
    public static (double X, double Y) Snap(RailShape shape, int direction, double x, double y)
    {
        var d = Data(shape, direction) ?? throw new ArgumentException($"{shape} isn't built in direction {direction}.");
        return (SnapAxis(x, d.ParityX), SnapAxis(y, d.ParityY));
    }

    private static double SnapAxis(double v, int parity) => 2 * Math.Round((v - parity) / 2) + parity;

    /// <summary>A placed piece's two ends, in the game's order (front, back).</summary>
    public static RailEnd[] Ends(RailPiece piece)
    {
        var d = Data(piece.Shape, piece.Direction);
        if (d is null) return [];
        var ends = new RailEnd[d.Ends.Length];
        for (int i = 0; i < ends.Length; i++)
        {
            var e = d.Ends[i];
            ends[i] = new RailEnd(piece.X + e.X, piece.Y + e.Y, e.Direction, EndElevated(piece, e));
        }
        return ends;
    }

    private static bool EndElevated(RailPiece piece, RailEndData end) =>
        piece.Shape == RailShape.Ramp ? end.Direction == piece.Direction : piece.Elevated;

    /// <summary>The signal spots at one end of a placed piece (index 0 or 1, as <see cref="Ends"/>), as world positions.</summary>
    public static IEnumerable<RailSignalSpotData> SignalSpots(RailPiece piece, int end)
    {
        var d = Data(piece.Shape, piece.Direction);
        if (d is null || end < 0 || end >= d.Ends.Length) yield break;
        foreach (var s in d.Ends[end].Signals) yield return s with { X = piece.X + s.X, Y = piece.Y + s.Y };
    }

    /// <summary>
    /// Every piece that can be built from an end, as the game's planner offers them: a piece of that layer with an end
    /// at the same point facing back into it, and a ramp where one fits (up from the ground, or down from elevated track).
    /// The game's own lists (<c>get_rail_extensions</c>, probe §3.1 item 1) are the check (RailsTests).
    /// </summary>
    public static IEnumerable<RailExtension> Extensions(RailEnd from, bool ramps = true)
    {
        var join = from.Reversed;
        foreach (var (d, i) in ByJoin[join.Direction])
        {
            if (d.Shape == RailShape.Ramp && !ramps) continue;
            {
                var e = d.Ends[i];
                bool elevated = d.Shape != RailShape.Ramp && from.Elevated;
                var piece = new RailPiece(d.Shape, elevated, d.Direction, join.X - e.X, join.Y - e.Y);
                var ends = Ends(piece);
                if (ends[i].Elevated != from.Elevated) continue;
                yield return new RailExtension(piece, ends[1 - i]);
            }
        }
    }

    /// <summary>The unit vector of a 16-way direction (0 north, clockwise; y grows downward).</summary>
    public static (double X, double Y) Heading(int direction)
    {
        double a = direction * Math.PI / 8;
        return (Math.Sin(a), -Math.Cos(a));
    }

    /// <summary>
    /// A piece's centre line as a cubic Bézier from its first end to its second, leaving each end along the
    /// track (against the end's outward direction), with handles a third of the chord long: straight for a
    /// straight piece, and close to the game's curves. For drawing track zoomed out and for picking a piece
    /// under the cursor; null for a direction the table doesn't hold.
    /// </summary>
    public static (double X, double Y)[]? CentreLine(RailPiece piece)
    {
        var ends = Ends(piece);
        if (ends.Length != 2) return null;
        var (a, b) = (ends[0], ends[1]);
        double chord = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        double k = chord / 3;
        var (ax, ay) = Heading(a.Direction);
        var (bx, by) = Heading(b.Direction);
        return [(a.X, a.Y), (a.X - ax * k, a.Y - ay * k), (b.X - bx * k, b.Y - by * k), (b.X, b.Y)];
    }

    /// <summary>
    /// Whether a placed piece's body meets an upright box (<paramref name="left"/> to <paramref name="bottom"/>, world
    /// tiles): its centre line comes within half the prototype's collision box's width (<paramref name="collision"/>,
    /// drawn for a piece running north: 1 for straight track, 0.75 for the rest) of the box. A curve's body follows the
    /// curve: block-colours and stop-in-hand.png refuse a stop where the branch passes beside it and take one where it has
    /// left (m5-plan C5), which neither its upright nor its turned box says. The reach is 0.05 short of the box's half width:
    /// the centre line is a Bézier close to the game's curve, and the game takes a stop the branch passes 0.73 tiles from
    /// by it (stop-in-hand.png, the stop at x 25 beside the curve).
    /// </summary>
    public static bool CollisionHits(RailPiece piece, Box collision, double left, double top, double right, double bottom)
    {
        double reach = collision.Width / 2 - 0.05;
        foreach (var (x, y, _) in Samples(piece, 32))
        {
            double dx = Math.Max(Math.Max(left - x, 0), x - right), dy = Math.Max(Math.Max(top - y, 0), y - bottom);
            if (dx * dx + dy * dy < reach * reach) return true;
        }
        return false;
    }

    /// <summary>Points along a piece's centre line, ends included, with the track's heading there (a unit vector).</summary>
    public static IEnumerable<(double X, double Y, (double X, double Y) Heading)> Samples(RailPiece piece, int steps)
    {
        if (CentreLine(piece) is not { } c) yield break;
        for (int n = 0; n <= steps; n++)
        {
            double t = (double)n / steps, u = 1 - t;
            double x = u * u * u * c[0].X + 3 * u * u * t * c[1].X + 3 * u * t * t * c[2].X + t * t * t * c[3].X;
            double y = u * u * u * c[0].Y + 3 * u * u * t * c[1].Y + 3 * u * t * t * c[2].Y + t * t * t * c[3].Y;
            double hx = 3 * u * u * (c[1].X - c[0].X) + 6 * u * t * (c[2].X - c[1].X) + 3 * t * t * (c[3].X - c[2].X);
            double hy = 3 * u * u * (c[1].Y - c[0].Y) + 6 * u * t * (c[2].Y - c[1].Y) + 3 * t * t * (c[3].Y - c[2].Y);
            double len = Math.Sqrt(hx * hx + hy * hy);
            yield return (x, y, len > 1e-9 ? (hx / len, hy / len) : (0, 0));
        }
    }

    /// <summary>
    /// Whether another of <paramref name="pieces"/> runs alongside <paramref name="piece"/>: a point of it, half a tile or
    /// more from this piece's ends (where a switch's pieces only meet), within 0.9 tiles of this piece's middle (half a tile
    /// or more from its ends), heading within 30 degrees of it. The pieces of a switch, where the game refuses a stop
    /// ("Cannot build train stop in intersection", m5-plan C5): the session's <c>STOPFIT</c> readings refuse stops on both
    /// sides of the three pieces beside the branch's first curve, and take the ones before the switch. A crossing, at a
    /// wide angle, isn't.
    /// </summary>
    public static bool RunsAlongside(RailPiece piece, IEnumerable<RailPiece> pieces)
    {
        var ends = Ends(piece);
        bool AwayFromEnds((double X, double Y, (double X, double Y) Heading) s) =>
            ends.All(e => (e.X - s.X) * (e.X - s.X) + (e.Y - s.Y) * (e.Y - s.Y) >= 0.5 * 0.5);
        var own = Samples(piece, 16).Where(AwayFromEnds).ToList();
        double cos30 = Math.Cos(Math.PI / 6);
        foreach (var other in pieces)
        {
            if (other == piece || other.Elevated != piece.Elevated) continue;
            foreach (var (x, y, h) in Samples(other, 16).Where(AwayFromEnds))
                foreach (var (ox, oy, oh) in own)
                    if ((ox - x) * (ox - x) + (oy - y) * (oy - y) < 0.9 * 0.9 && Math.Abs(h.X * oh.X + h.Y * oh.Y) > cos30)
                        return true;
        }
        return false;
    }

    /// <summary>How far a point is from a piece's centre line (sampled along <see cref="CentreLine"/>).</summary>
    public static double DistanceTo(RailPiece piece, double x, double y)
    {
        if (CentreLine(piece) is not { } c) return double.PositiveInfinity;
        double best = double.PositiveInfinity;
        const int Steps = 16;
        for (int n = 0; n <= Steps; n++)
        {
            double t = (double)n / Steps, u = 1 - t;
            double px = u * u * u * c[0].X + 3 * u * u * t * c[1].X + 3 * u * t * t * c[2].X + t * t * t * c[3].X;
            double py = u * u * u * c[0].Y + 3 * u * u * t * c[1].Y + 3 * u * t * t * c[2].Y + t * t * t * c[3].Y;
            best = Math.Min(best, (px - x) * (px - x) + (py - y) * (py - y));
        }
        return Math.Sqrt(best);
    }
}
