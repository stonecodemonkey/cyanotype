namespace Blueprint.GameData;

/// <summary>Something that holds elevated track up: a support on a joint, or a ramp's elevated end, with its reach.</summary>
public readonly record struct RailHolder(double X, double Y, double Range);

/// <summary>
/// Which elevated pieces are held up, as the game checks a piece built by hand (docs/m5-plan.md §7 D3, settled by
/// D7 item 1, reading (a)): some one holder reaches the piece's farther end along the elevated track, through joints
/// and switches. A support counts from the joint it stands on (11 tiles, its <c>support_range</c>); one off a joint
/// holds nothing. A ramp counts from its elevated end (9). Ghosts ignore reach: that is the caller's to skip.
/// </summary>
public static class RailReach
{
    private static (long, long) Key(double x, double y) => ((long)Math.Round(x * 2), (long)Math.Round(y * 2));

    /// <summary>
    /// The holders among <paramref name="track"/> and <paramref name="supports"/>: each support standing on a joint of
    /// elevated track (an end of an elevated piece), and each ramp's elevated end.
    /// </summary>
    public static List<RailHolder> Holders(IEnumerable<RailPiece> track, IEnumerable<(double X, double Y)> supports, double supportRange, double rampRange)
    {
        var joints = new HashSet<(long, long)>();
        var holders = new List<RailHolder>();
        foreach (var piece in track)
            foreach (var end in Rails.Ends(piece))
            {
                if (!end.Elevated) continue;
                joints.Add(Key(end.X, end.Y));
                if (piece.Shape == RailShape.Ramp) holders.Add(new RailHolder(end.X, end.Y, rampRange));
            }
        foreach (var (x, y) in supports)
            if (joints.Contains(Key(x, y))) holders.Add(new RailHolder(x, y, supportRange));
        return holders;
    }

    /// <summary>
    /// The indexes in <paramref name="added"/> of the elevated pieces no holder reaches, measured along the elevated track
    /// of <paramref name="track"/> and <paramref name="added"/> together (the pieces of one plan hold through each other).
    /// Ground pieces and ramps are never in the list.
    /// </summary>
    public static List<int> Unheld(IReadOnlyList<RailPiece> track, IReadOnlyList<RailHolder> holders, IReadOnlyList<RailPiece> added)
    {
        // The elevated track as a graph: joints, and the pieces between them with their lengths.
        var edges = new Dictionary<(long, long), List<((long, long) To, double Length)>>();
        void Join(RailPiece piece)
        {
            if (!piece.Elevated) return;
            var ends = Rails.Ends(piece);
            if (ends.Length != 2) return;
            double length = Rails.Length(piece.Shape, piece.Direction);
            var (a, b) = (Key(ends[0].X, ends[0].Y), Key(ends[1].X, ends[1].Y));
            (edges.TryGetValue(a, out var la) ? la : edges[a] = []).Add((b, length));
            (edges.TryGetValue(b, out var lb) ? lb : edges[b] = []).Add((a, length));
        }
        foreach (var piece in track) Join(piece);
        foreach (var piece in added) Join(piece);

        var held = new bool[added.Count];
        double longest = holders.Count == 0 ? 0 : holders.Max(h => h.Range);
        foreach (var holder in holders)
        {
            var distance = Walk(edges, Key(holder.X, holder.Y), holder.Range);
            for (int i = 0; i < added.Count; i++)
            {
                if (held[i] || !added[i].Elevated) continue;
                var ends = Rails.Ends(added[i]);
                if (ends.Length != 2) continue;
                // The piece's farther end from this holder: in through its nearer end, along the piece.
                double near = Math.Min(distance.GetValueOrDefault(Key(ends[0].X, ends[0].Y), double.PositiveInfinity),
                                       distance.GetValueOrDefault(Key(ends[1].X, ends[1].Y), double.PositiveInfinity));
                if (near + Rails.Length(added[i].Shape, added[i].Direction) <= holder.Range + 1e-6) held[i] = true;
            }
        }
        var unheld = new List<int>();
        for (int i = 0; i < added.Count; i++)
            if (added[i].Elevated && !held[i]) unheld.Add(i);
        return unheld;
    }

    /// <summary>The distance along the track from one joint to every joint within <paramref name="range"/>.</summary>
    private static Dictionary<(long, long), double> Walk(Dictionary<(long, long), List<((long, long) To, double Length)>> edges, (long, long) from, double range)
    {
        var distance = new Dictionary<(long, long), double> { [from] = 0 };
        var open = new PriorityQueue<(long, long), double>();
        open.Enqueue(from, 0);
        while (open.TryDequeue(out var at, out double d))
        {
            if (d > distance[at] + 1e-9) continue;
            if (!edges.TryGetValue(at, out var next)) continue;
            foreach (var (to, length) in next)
            {
                double nd = d + length;
                if (nd > range + 1e-6 || distance.TryGetValue(to, out double seen) && seen <= nd) continue;
                distance[to] = nd;
                open.Enqueue(to, nd);
            }
        }
        return distance;
    }

    /// <summary>
    /// The supports a plan lays with its click (D5, read in plan-ramp, plan-end, plan-turn and plan-diagonal): walking out
    /// along the plan, while a new piece is out of reach, the next support goes on the farthest joint this click lays that
    /// keeps every new piece up to that joint held by one holder. A click whose pieces are all held adds none; a joint where
    /// <paramref name="canStand"/> says no support can stand is passed over. <paramref name="plan"/> runs from
    /// <paramref name="start"/>, in order; <paramref name="isNew"/> says which of its pieces the click lays (the rest are there).
    /// </summary>
    public static List<(double X, double Y, int Direction)> PlanSupports(IReadOnlyList<RailPiece> track, IEnumerable<(double X, double Y)> supports,
        RailEnd start, IReadOnlyList<RailPiece> plan, Func<RailPiece, bool> isNew, double supportRange, double rampRange,
        Func<double, double, int, bool>? canStand = null)
    {
        var added = new List<RailPiece>();
        var joints = new List<RailEnd?>(); // the end each new piece leads to, where a support could stand
        var at = start;
        foreach (var piece in plan)
        {
            var ends = Rails.Ends(piece);
            if (ends.Length != 2) continue;
            static bool Same(RailEnd a, RailEnd b) => Math.Abs(a.X - b.X) < 0.01 && Math.Abs(a.Y - b.Y) < 0.01;
            var next = Same(ends[0], at) ? ends[1] : ends[0];
            if (isNew(piece))
            {
                added.Add(piece);
                joints.Add(next.Elevated && piece.Elevated ? next : null);
            }
            at = next;
        }
        var chosen = new List<(double X, double Y, int Direction)>();
        var standing = supports.ToList();
        var all = track.Concat(added).ToList();
        while (true)
        {
            var unheld = Unheld(track, Holders(all, standing, supportRange, rampRange), added);
            if (unheld.Count == 0) break;
            int first = unheld[0];
            (double X, double Y, int Direction)? pick = null;
            for (int j = added.Count - 1; j >= first && pick is null; j--)
            {
                if (joints[j] is not { } joint) continue;
                int direction = joint.Direction % 8;
                if (canStand is not null && !canStand(joint.X, joint.Y, direction)) continue;
                var trial = Unheld(track, Holders(all, [.. standing, (joint.X, joint.Y)], supportRange, rampRange), added);
                if (trial.All(i => i > j)) pick = (joint.X, joint.Y, direction);
            }
            if (pick is not { } p) break; // nowhere to stand: the plan stays out of reach
            chosen.Add(p);
            standing.Add((p.X, p.Y));
        }
        return chosen;
    }

    /// <summary>
    /// Where a support in hand lands (D4, from D7 item 2): on the nearest joint of elevated track within
    /// <paramref name="snap"/> (the support's <c>snap_to_spots_distance</c>, 3) of the cursor, of any kind, facing the
    /// joint's direction mod 8, odd directions included. Null away from every joint: the support stays where it is put.
    /// </summary>
    public static (double X, double Y, int Direction)? SupportSpot(IEnumerable<RailPiece> track, double x, double y, double snap)
    {
        (double X, double Y, int Direction)? best = null;
        double nearest = snap * snap + 1e-9;
        foreach (var piece in track)
        {
            if (!piece.Elevated) continue;
            foreach (var end in Rails.Ends(piece))
            {
                double d = (end.X - x) * (end.X - x) + (end.Y - y) * (end.Y - y);
                if (d >= nearest) continue;
                nearest = d;
                best = (end.X, end.Y, end.Direction % 8);
            }
        }
        return best;
    }
}
