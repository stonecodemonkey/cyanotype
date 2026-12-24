namespace Blueprint.GameData;

/// <summary>A signal spot of a placed piece: where it is, which way it faces, the joint (rail end) it guards and its kind.</summary>
public readonly record struct SignalSpot(double X, double Y, int Direction, double JointX, double JointY, SignalSpotKind Kind, RailPiece Piece)
{
    /// <summary>In or out, an alternative spot counting as the spot it stands in for.</summary>
    public bool IsIn => Kind is SignalSpotKind.In or SignalSpotKind.AlternativeIn;

    public bool SameJoint(SignalSpot other) => Math.Abs(JointX - other.JointX) < 1e-6 && Math.Abs(JointY - other.JointY) < 1e-6;
}

/// <summary>
/// Where the game lets a rail signal go by hand (docs/m5-plan.md §6 C3, fitted to the session's readings, C8 items 2
/// and 4: every spot of a test layout alone, <c>ALONE</c> and <c>ALT</c>, and with a signal on each spot nearby, <c>CLOSE</c>).
/// <list type="bullet">
/// <item>A spot is invalid where another piece, not meeting at its joint, passes within 1 tile of the joint (the
/// pieces of a switch, the run through a crossing), but not through it exactly (a crossing at the joint); or where
/// the signal would stand within 0.8 tiles of any track's centre line (on the track: alternative spots of
/// half-diagonal ends and curved-a backs, spots inside a crossing).</item>
/// <item>A signal is too close to another facing the same way under 1.9 tiles away or at the same joint; and to one
/// facing about the other way (7 to 9 sixteenths round) at the same joint, unless the two stand directly across the
/// track (one the joint's in spot, the other its out spot); and within 4.3 tiles of one facing about the other way on
/// the same track, its joint one or two pieces along.</item>
/// </list>
/// As ghosts the game accepts all of these, so a paste checks none of them (C8 item 6).
/// </summary>
public static class SignalPlacement
{
    public const string NotNextToRail = "Rail signals must be built next to rails";
    public const string TooClose = "Too close to existing rail signal";
    public const string Invalid = "Invalid rail signal position";

    /// <summary>Every signal spot of <paramref name="pieces"/> standing at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public static List<SignalSpot> SpotsAt(IEnumerable<RailPiece> pieces, double x, double y)
    {
        var found = new List<SignalSpot>();
        foreach (var piece in pieces)
        {
            if (piece.Elevated || piece.Shape == RailShape.Ramp) continue;
            var ends = Rails.Ends(piece);
            for (int e = 0; e < ends.Length; e++)
                foreach (var s in Rails.SignalSpots(piece, e))
                    if (Math.Abs(s.X - x) < 1e-6 && Math.Abs(s.Y - y) < 1e-6
                        && !found.Any(f => f.Direction == s.Direction))
                        found.Add(new SignalSpot(s.X, s.Y, s.Direction, ends[e].X, ends[e].Y, s.Kind, piece));
        }
        return found;
    }

    /// <summary>The spot a signal already standing at (<paramref name="x"/>, <paramref name="y"/>) facing <paramref name="direction"/> takes; null when it stands at none.</summary>
    public static SignalSpot? SpotOf(IEnumerable<RailPiece> pieces, double x, double y, int direction)
    {
        foreach (var s in SpotsAt(pieces, x, y))
            if (s.Direction == direction) return s;
        return null;
    }

    /// <summary>Whether the game takes a signal on <paramref name="spot"/> with no other signal near (the <c>ALONE</c> rule).</summary>
    public static bool Valid(SignalSpot spot, IReadOnlyCollection<RailPiece> pieces)
    {
        foreach (var piece in pieces)
        {
            if (piece.Elevated || piece.Shape == RailShape.Ramp) continue;
            if (Rails.DistanceTo(piece, spot.X, spot.Y) < 0.8) return false;
            if (Rails.Ends(piece).Any(e => Math.Abs(e.X - spot.JointX) < 1e-6 && Math.Abs(e.Y - spot.JointY) < 1e-6)) continue;
            double d = Rails.DistanceTo(piece, spot.JointX, spot.JointY);
            if (d > 0.05 && d < 0.99) return false;
        }
        return true;
    }

    /// <summary>Whether a signal on <paramref name="spot"/> is too close to one standing on <paramref name="other"/> (the <c>CLOSE</c> rule).</summary>
    public static bool TooCloseTo(SignalSpot spot, SignalSpot other, IEnumerable<RailPiece> pieces)
    {
        // two on one tile, whichever way they face (each is in the other's way)
        if (Math.Abs(spot.X - other.X) < 1e-6 && Math.Abs(spot.Y - other.Y) < 1e-6) return true;
        int turn = ((other.Direction - spot.Direction) % 16 + 16) % 16;
        if (turn == 0)
        {
            double dx = spot.X - other.X, dy = spot.Y - other.Y;
            return spot.SameJoint(other) || dx * dx + dy * dy < 1.9 * 1.9;
        }
        if (turn is < 7 or > 9) return false;
        if (spot.SameJoint(other)) return spot.IsIn == other.IsIn;
        double ox = spot.X - other.X, oy = spot.Y - other.Y;
        return ox * ox + oy * oy < 4.3 * 4.3 && Joined(spot, other, pieces);
    }

    /// <summary>Whether two spots' joints lie along the same track, one or two pieces apart.</summary>
    private static bool Joined(SignalSpot a, SignalSpot b, IEnumerable<RailPiece> pieces)
    {
        var list = pieces as IReadOnlyCollection<RailPiece> ?? pieces.ToList();
        static bool At(RailEnd e, double x, double y) => Math.Abs(e.X - x) < 1e-6 && Math.Abs(e.Y - y) < 1e-6;
        foreach (var p in list)
        {
            var ends = Rails.Ends(p);
            if (ends.Length != 2) continue;
            for (int i = 0; i < 2; i++)
            {
                if (!At(ends[i], a.JointX, a.JointY)) continue;
                var k = ends[1 - i];
                if (At(k, b.JointX, b.JointY)) return true;
                foreach (var q in list)
                {
                    if (q == p) continue;
                    var qe = Rails.Ends(q);
                    if (qe.Length == 2 && (At(qe[0], k.X, k.Y) && At(qe[1], b.JointX, b.JointY) || At(qe[1], k.X, k.Y) && At(qe[0], b.JointX, b.JointY)))
                        return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// The signal a click at (<paramref name="x"/>, <paramref name="y"/>) places, as the game's hand does: the tile under the cursor
    /// (the game rounds it to the signal's grid, and reaches for no other spot, C8 item 3), on the first of its spots that the
    /// rules allow; else the reason the game gives. <paramref name="signals"/> are the signals standing near, as position and direction.
    /// </summary>
    public static (SignalSpot? Spot, string? Refusal) Place(IReadOnlyCollection<RailPiece> pieces, IEnumerable<(double X, double Y, int Direction)> signals,
        double x, double y)
    {
        double sx = Math.Floor(x) + 0.5, sy = Math.Floor(y) + 0.5;
        var candidates = SpotsAt(pieces, sx, sy);
        if (candidates.Count == 0) return (null, NotNextToRail);
        var standing = new List<SignalSpot>();
        foreach (var (ox, oy, od) in signals)
            if (SpotOf(pieces, ox, oy, od) is { } s && Valid(s, pieces)) standing.Add(s);
        string refusal = Invalid;
        foreach (var c in candidates)
        {
            if (!Valid(c, pieces)) continue;
            if (standing.Any(s => s.X == c.X && s.Y == c.Y && s.Direction == c.Direction)) { refusal = TooClose; continue; }
            if (standing.Any(s => TooCloseTo(c, s, pieces))) { refusal = TooClose; continue; }
            return (c, null);
        }
        return (null, refusal);
    }
}
