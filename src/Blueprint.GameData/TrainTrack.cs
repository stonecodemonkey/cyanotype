namespace Blueprint.GameData;

/// <summary>A point on a track's centre line: the piece, how far along it, where, and the way the piece runs there.</summary>
public readonly record struct TrackPoint(int Piece, double S, double X, double Y, double Hx, double Hy);

/// <summary>
/// Where a vehicle stands (m5-plan §5 B2): its joints on the centre line, <c>joint_distance</c> apart; the body at
/// their midpoint, heading from the back joint to the front. <see cref="At"/> is the track point it was stood from.
/// </summary>
public readonly record struct VehicleStand(double X, double Y, double Orientation, double FrontX, double FrontY,
    double BackX, double BackY, TrackPoint At, int Way);

/// <summary>Which track a centre line is: on the ground, elevated, or a ramp between the two.</summary>
public enum TrackLevel { Ground, Elevated, Ramp }

/// <summary>
/// Track as a vehicle sees it: each piece's centre line (<see cref="Rails.CentreLine"/>) cut into short straight
/// steps, joined to the pieces that continue it on the same layer (a ramp joins one of each), so a point can be found
/// near the cursor and walked along through curves and up and down ramps (m5-plan D6).
/// </summary>
public sealed class TrainTrack
{
    /// <summary>
    /// How high a vehicle stands on a ramp by its centre's offset from the ramp's centre, toward the elevated end
    /// (D7 item 5's <c>draw_data</c>: the same for every vehicle and both ways, symmetric about 1.5), and its slope.
    /// </summary>
    private static readonly (double Offset, double Height, double Slope)[] RampTable =
    [
        (-8, 0.019, 0.0094), (-6, 0.160, 0.080), (-4, 0.425, 0.192), (-2, 0.892, 0.271), (0, 1.5, 0.297),
        (2, 2.108, 0.271), (4, 2.575, 0.192), (6, 2.840, 0.080), (8, 2.981, 0.0094),
    ];

    private readonly List<TrackLevel> _levels = [];
    private readonly List<bool> _rampUpAlong = []; // a ramp's centre line climbs from its first point to its last
    private const int Steps = 24;
    private const double Cell = 8;

    private readonly List<(double X, double Y)[]> _lines = [];
    private readonly List<double[]> _lengths = []; // cumulative length at each step's start, the last the piece's length
    private readonly Dictionary<(long, long), List<int>> _cells = [];
    private readonly Dictionary<(long, long, bool), List<(int Piece, bool AtStart)>> _ends = [];

    public TrainTrack(IEnumerable<RailPiece> pieces)
    {
        foreach (var piece in pieces)
        {
            if (Rails.CentreLine(piece) is not { } c) continue;
            var pieceEnds = Rails.Ends(piece);
            var points = new (double X, double Y)[Steps + 1];
            var lengths = new double[Steps + 1];
            for (int n = 0; n <= Steps; n++)
            {
                double t = (double)n / Steps, u = 1 - t;
                points[n] = (u * u * u * c[0].X + 3 * u * u * t * c[1].X + 3 * u * t * t * c[2].X + t * t * t * c[3].X,
                    u * u * u * c[0].Y + 3 * u * u * t * c[1].Y + 3 * u * t * t * c[2].Y + t * t * t * c[3].Y);
                if (n > 0) lengths[n] = lengths[n - 1] + Dist(points[n - 1], points[n]);
            }
            int index = _lines.Count;
            _lines.Add(points);
            _lengths.Add(lengths);
            _levels.Add(piece.Shape == RailShape.Ramp ? TrackLevel.Ramp : piece.Elevated ? TrackLevel.Elevated : TrackLevel.Ground);
            _rampUpAlong.Add(pieceEnds.Length == 2 && pieceEnds[1].Elevated && !pieceEnds[0].Elevated);
            var cells = new HashSet<(long, long)>();
            foreach (var p in points) cells.Add(CellOf(p.X, p.Y));
            foreach (var cell in cells)
            {
                if (!_cells.TryGetValue(cell, out var list)) _cells[cell] = list = [];
                list.Add(index);
            }
            // The centre line runs from the piece's first end to its second; each end on its own layer.
            AddEnd(points[0], pieceEnds[0].Elevated, index, true);
            AddEnd(points[^1], pieceEnds[1].Elevated, index, false);
        }
    }

    public int Count => _lines.Count;

    /// <summary>Which track a point is on.</summary>
    public TrackLevel LevelOf(TrackPoint p) => _levels[p.Piece];

    /// <summary>How high a vehicle centred at this point stands: 0 on the ground, 3 elevated, along a ramp by its table.</summary>
    public double HeightAt(TrackPoint p) => RampAt(p).Height;

    /// <summary>The slope there (height per tile, rising the way the piece's centre line runs); 0 off ramps.</summary>
    public double SlopeAt(TrackPoint p) => RampAt(p).Slope;

    private (double Height, double Slope) RampAt(TrackPoint p)
    {
        switch (_levels[p.Piece])
        {
            case TrackLevel.Ground: return (0, 0);
            case TrackLevel.Elevated: return (Rails.ElevatedHeight, 0);
        }
        double length = _lengths[p.Piece][^1];
        bool up = _rampUpAlong[p.Piece];
        double offset = (up ? p.S : length - p.S) - length / 2;
        double height, slope;
        if (offset <= RampTable[0].Offset) (height, slope) = (RampTable[0].Height, RampTable[0].Slope);
        else if (offset >= RampTable[^1].Offset) (height, slope) = (RampTable[^1].Height, RampTable[^1].Slope);
        else
        {
            int i = 0;
            while (RampTable[i + 1].Offset < offset) i++;
            var (a, b) = (RampTable[i], RampTable[i + 1]);
            double t = (offset - a.Offset) / (b.Offset - a.Offset);
            (height, slope) = (a.Height + t * (b.Height - a.Height), a.Slope + t * (b.Slope - a.Slope));
        }
        return (height, up ? slope : -slope);
    }

    /// <summary>
    /// The track a vehicle at (x, y) facing <paramref name="orientation"/> stands on (a blueprint says nothing of its layer,
    /// D6): the nearest point within <paramref name="reach"/> on a centre line running along it (a bridge crossing over at
    /// an angle doesn't count); a ramp first, as no other track shares its place; then elevated track, unless
    /// <paramref name="elevatedTaken"/> (another vehicle there already took it), then the ground.
    /// </summary>
    public TrackPoint? PointUnder(double x, double y, double orientation, double reach, bool elevatedTaken = false)
    {
        double a = orientation * 2 * Math.PI, hx = Math.Sin(a), hy = -Math.Cos(a);
        bool Along(TrackPoint p) => Math.Abs(p.Hx * hx + p.Hy * hy) > 0.9;
        TrackPoint? On(TrackLevel level) => Nearest(x, y, reach, level, Along);
        return On(TrackLevel.Ramp) ?? (elevatedTaken ? null : On(TrackLevel.Elevated)) ?? On(TrackLevel.Ground) ?? On(TrackLevel.Elevated);
    }

    /// <summary>
    /// The nearest point within <paramref name="reach"/> on track of <paramref name="level"/>, else on a ramp (whose ends
    /// run on to both layers); for a vehicle on a ramp, on any track. Null <paramref name="level"/>: any track.
    /// </summary>
    public TrackPoint? NearestOn(double x, double y, double reach, TrackLevel? level) => level switch
    {
        null => Nearest(x, y, reach),
        TrackLevel.Ramp => Nearest(x, y, reach, TrackLevel.Ramp) ?? Nearest(x, y, reach),
        { } l => Nearest(x, y, reach, l) ?? Nearest(x, y, reach, TrackLevel.Ramp),
    };

    /// <summary>Whether vehicles on these two levels share track: the same level, or one on a ramp.</summary>
    public static bool Meet(TrackLevel a, TrackLevel b) => a == b || a == TrackLevel.Ramp || b == TrackLevel.Ramp;

    /// <summary>The nearest point of any centre line within <paramref name="reach"/> of (x, y), or null.</summary>
    public TrackPoint? Nearest(double x, double y, double reach) => Nearest(x, y, reach, null, null);

    /// <summary>The nearest point within <paramref name="reach"/> of (x, y) on track of one level (all with null), passing <paramref name="keep"/>.</summary>
    public TrackPoint? Nearest(double x, double y, double reach, TrackLevel? level, Func<TrackPoint, bool>? keep = null)
    {
        TrackPoint? best = null;
        double bestD = reach;
        var (cx, cy) = CellOf(x, y);
        int r = (int)Math.Ceiling(reach / Cell);
        var seen = new HashSet<int>();
        for (long i = cx - r; i <= cx + r; i++)
            for (long j = cy - r; j <= cy + r; j++)
                if (_cells.TryGetValue((i, j), out var list))
                    foreach (int piece in list)
                    {
                        if (!seen.Add(piece)) continue;
                        if (level is { } only && _levels[piece] != only) continue;
                        var line = _lines[piece];
                        for (int n = 0; n < Steps; n++)
                        {
                            var (a, b) = (line[n], line[n + 1]);
                            double dx = b.X - a.X, dy = b.Y - a.Y, len2 = dx * dx + dy * dy;
                            double t = len2 == 0 ? 0 : Math.Clamp(((x - a.X) * dx + (y - a.Y) * dy) / len2, 0, 1);
                            double px = a.X + t * dx, py = a.Y + t * dy;
                            double d = Math.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                            if (d >= bestD) continue;
                            double len = Math.Sqrt(len2);
                            var point = new TrackPoint(piece, _lengths[piece][n] + t * len, px, py, dx / len, dy / len);
                            if (keep is not null && !keep(point)) continue;
                            bestD = d;
                            best = point;
                        }
                    }
        return best;
    }

    /// <summary>
    /// The point <paramref name="distance"/> along the track from <paramref name="from"/>, the way <paramref name="way"/>
    /// (+1 along the piece, −1 against it), crossing onto the piece that continues it at each end (the straightest, at
    /// a switch); null when the track runs out first. Like every track point, its heading is the way its
    /// piece runs, which may be against the way walked once a walk crosses onto a piece laid the other way.
    /// </summary>
    public TrackPoint? Walk(TrackPoint from, double distance, int way) => WalkOn(from, distance, way)?.Point;

    /// <summary>As <see cref="Walk"/>, with the way the walk is still going at the end (+1 along that point's piece, −1 against it).</summary>
    public (TrackPoint Point, int Way)? WalkOn(TrackPoint from, double distance, int way)
    {
        int piece = from.Piece;
        double s = from.S;
        double left = distance;
        int dir = way >= 0 ? 1 : -1;
        for (int guard = 0; guard < 64; guard++)
        {
            double length = _lengths[piece][^1];
            double room = dir > 0 ? length - s : s;
            if (left <= room + 1e-9)
            {
                return (PointAt(piece, s + dir * left), dir);
            }
            left -= room;
            // Off this piece's end: on to the piece meeting it there and running on the same way.
            var line = _lines[piece];
            var endPoint = dir > 0 ? line[^1] : line[0];
            bool endElevated = EndElevated(piece, atStart: dir < 0);
            var (hx, hy) = dir > 0 ? Unit(line[^2], line[^1]) : Unit(line[1], line[0]);
            (int Piece, bool AtStart)? next = null;
            double bestDot = 0.5;
            if (_ends.TryGetValue(Key(endPoint, endElevated), out var meeting))
                foreach (var (other, atStart) in meeting)
                {
                    if (other == piece) continue;
                    var o = _lines[other];
                    var (ox, oy) = atStart ? Unit(o[0], o[1]) : Unit(o[^1], o[^2]);
                    double dot = hx * ox + hy * oy;
                    if (dot > bestDot) (bestDot, next) = (dot, (other, atStart));
                }
            if (next is not { } n) return null;
            piece = n.Piece;
            dir = n.AtStart ? 1 : -1;
            s = n.AtStart ? 0 : _lengths[piece][^1];
        }
        return null;
    }

    /// <summary>
    /// A vehicle stood at a track point: its joints <paramref name="jointDistance"/>/2 either way along the track, its
    /// front the way <paramref name="way"/> (+1 along the piece). Null where the track runs out before a joint.
    /// </summary>
    public VehicleStand? Stand(TrackPoint at, int way, double jointDistance)
    {
        double half = jointDistance / 2;
        if (Walk(at, half, way) is not { } front || Walk(at, half, -way) is not { } back) return null;
        double x = (front.X + back.X) / 2, y = (front.Y + back.Y) / 2;
        double o = Math.Atan2(front.X - back.X, -(front.Y - back.Y)) / (2 * Math.PI);
        if (o < 0) o += 1;
        return new VehicleStand(x, y, o, front.X, front.Y, back.X, back.Y, at, way);
    }

    /// <summary>The way (+1 or −1 along the piece) that runs nearest the heading <paramref name="orientation"/>.</summary>
    public static int WayFor(TrackPoint at, double orientation)
    {
        double a = orientation * 2 * Math.PI;
        return at.Hx * Math.Sin(a) + at.Hy * -Math.Cos(a) >= 0 ? 1 : -1;
    }

    /// <summary>The track's heading at a point in turns (0 north, clockwise), for a wheel there; null off track.</summary>
    public double? HeadingAt(double x, double y) => HeadingAt(x, y, null);

    /// <summary>As <see cref="HeadingAt(double, double)"/>, on track of one level, or that level and a ramp.</summary>
    public double? HeadingAt(double x, double y, TrackLevel? level)
    {
        if ((level is { } l ? Nearest(x, y, 0.5, l) ?? Nearest(x, y, 0.5, TrackLevel.Ramp) : Nearest(x, y, 0.5)) is not { } p) return null;
        double o = Math.Atan2(p.Hx, -p.Hy) / (2 * Math.PI);
        return o < 0 ? o + 1 : o;
    }

    private TrackPoint PointAt(int piece, double s)
    {
        var line = _lines[piece];
        var lengths = _lengths[piece];
        s = Math.Clamp(s, 0, lengths[^1]);
        int n = Array.BinarySearch(lengths, s);
        if (n < 0) n = ~n - 1;
        n = Math.Clamp(n, 0, Steps - 1);
        double seg = lengths[n + 1] - lengths[n];
        double t = seg == 0 ? 0 : (s - lengths[n]) / seg;
        var (a, b) = (line[n], line[n + 1]);
        var (hx, hy) = Unit(a, b);
        return new TrackPoint(piece, s, a.X + t * (b.X - a.X), a.Y + t * (b.Y - a.Y), hx, hy);
    }

    private bool EndElevated(int piece, bool atStart) => _levels[piece] switch
    {
        TrackLevel.Ground => false,
        TrackLevel.Elevated => true,
        _ => atStart != _rampUpAlong[piece],
    };

    private void AddEnd((double X, double Y) p, bool elevated, int piece, bool atStart)
    {
        var key = Key(p, elevated);
        if (!_ends.TryGetValue(key, out var list)) _ends[key] = list = [];
        list.Add((piece, atStart));
    }

    private static (long, long, bool) Key((double X, double Y) p, bool elevated) => ((long)Math.Round(p.X * 4), (long)Math.Round(p.Y * 4), elevated);

    private static (long, long) CellOf(double x, double y) => ((long)Math.Floor(x / Cell), (long)Math.Floor(y / Cell));

    private static double Dist((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static (double X, double Y) Unit((double X, double Y) a, (double X, double Y) b)
    {
        double d = Dist(a, b);
        return d == 0 ? (0, 0) : ((b.X - a.X) / d, (b.Y - a.Y) / d);
    }
}
