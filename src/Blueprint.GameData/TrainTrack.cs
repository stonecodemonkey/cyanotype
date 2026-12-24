namespace Blueprint.GameData;

/// <summary>A point on a track's centre line: the piece, how far along it, where, and the way the piece runs there.</summary>
public readonly record struct TrackPoint(int Piece, double S, double X, double Y, double Hx, double Hy);

/// <summary>
/// Where a vehicle stands (m5-plan §5 B2): its joints on the centre line, <c>joint_distance</c> apart; the body at
/// their midpoint, heading from the back joint to the front. <see cref="At"/> is the track point it was stood from.
/// </summary>
public readonly record struct VehicleStand(double X, double Y, double Orientation, double FrontX, double FrontY,
    double BackX, double BackY, TrackPoint At, int Way);

/// <summary>
/// Ground track as a vehicle sees it: each piece's centre line (<see cref="Rails.CentreLine"/>) cut into short straight
/// steps, joined to the pieces that continue it, so a point can be found near the cursor and walked along through
/// curves. Elevated track and ramps are stage D: they are left out.
/// </summary>
public sealed class TrainTrack
{
    private const int Steps = 24;
    private const double Cell = 8;

    private readonly List<(double X, double Y)[]> _lines = [];
    private readonly List<double[]> _lengths = []; // cumulative length at each step's start, the last the piece's length
    private readonly Dictionary<(long, long), List<int>> _cells = [];
    private readonly Dictionary<(long, long), List<(int Piece, bool AtStart)>> _ends = [];

    public TrainTrack(IEnumerable<RailPiece> pieces)
    {
        foreach (var piece in pieces)
        {
            if (piece.Elevated || piece.Shape == RailShape.Ramp || Rails.CentreLine(piece) is not { } c) continue;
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
            var cells = new HashSet<(long, long)>();
            foreach (var p in points) cells.Add(CellOf(p.X, p.Y));
            foreach (var cell in cells)
            {
                if (!_cells.TryGetValue(cell, out var list)) _cells[cell] = list = [];
                list.Add(index);
            }
            AddEnd(points[0], index, true);
            AddEnd(points[^1], index, false);
        }
    }

    public int Count => _lines.Count;

    /// <summary>The nearest point of any centre line within <paramref name="reach"/> of (x, y), or null.</summary>
    public TrackPoint? Nearest(double x, double y, double reach)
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
                        var line = _lines[piece];
                        for (int n = 0; n < Steps; n++)
                        {
                            var (a, b) = (line[n], line[n + 1]);
                            double dx = b.X - a.X, dy = b.Y - a.Y, len2 = dx * dx + dy * dy;
                            double t = len2 == 0 ? 0 : Math.Clamp(((x - a.X) * dx + (y - a.Y) * dy) / len2, 0, 1);
                            double px = a.X + t * dx, py = a.Y + t * dy;
                            double d = Math.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                            if (d >= bestD) continue;
                            bestD = d;
                            double len = Math.Sqrt(len2);
                            best = new TrackPoint(piece, _lengths[piece][n] + t * len, px, py, dx / len, dy / len);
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
            var (hx, hy) = dir > 0 ? Unit(line[^2], line[^1]) : Unit(line[1], line[0]);
            (int Piece, bool AtStart)? next = null;
            double bestDot = 0.5;
            if (_ends.TryGetValue(Key(endPoint), out var meeting))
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
    public double? HeadingAt(double x, double y)
    {
        if (Nearest(x, y, 0.5) is not { } p) return null;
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

    private void AddEnd((double X, double Y) p, int piece, bool atStart)
    {
        var key = Key(p);
        if (!_ends.TryGetValue(key, out var list)) _ends[key] = list = [];
        list.Add((piece, atStart));
    }

    private static (long, long) Key((double X, double Y) p) => ((long)Math.Round(p.X * 4), (long)Math.Round(p.Y * 4));

    private static (long, long) CellOf(double x, double y) => ((long)Math.Floor(x / Cell), (long)Math.Floor(y / Cell));

    private static double Dist((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static (double X, double Y) Unit((double X, double Y) a, (double X, double Y) b)
    {
        double d = Dist(a, b);
        return d == 0 ? (0, 0) : ((b.X - a.X) / d, (b.Y - a.Y) / d);
    }
}
