namespace Blueprint.GameData;

/// <summary>
/// A mark at a block's end, drawn with the rails' <c>segment_visualisation_endings</c>: at <paramref name="X"/>,
/// <paramref name="Y"/> (a joint), pointing out of the piece along <paramref name="Direction"/> (16-way), in frame
/// <paramref name="Frame"/> (<see cref="RailBlocks.Arrow"/> and so on), in the colour of <paramref name="Block"/>.
/// </summary>
public readonly record struct BlockEnding(double X, double Y, int Direction, int Frame, int Block);

/// <summary>
/// The track's blocks, as the game colours them with a signal in hand (docs/m5-plan.md §6 C9, fitted to the session's
/// item 13: <c>is_rail_in_same_rail_block_as</c> over the case layout, and <c>block-colours-signal-in-hand.png</c>).
/// <list type="bullet">
/// <item>Pieces meeting at a joint are one block, unless a signal stands at the joint: then the pieces on one side are
/// one block and those on the other another (a stop or a switch splits the game's segments, never a block).</item>
/// <item>Pieces whose centre lines cross (a crossing) are one block.</item>
/// <item>Each block takes one of <c>rail_segment_colors</c>, the first that no block beside it across a signal already
/// has, blocks taken from the top left. How the game deals its colours out no doc gives; this matches the session's
/// layout and keeps neighbours apart, as the game's do.</item>
/// <item>Ends: at a signal, the side trains leave by shows an arrow out of it, along their way, and the side they enter
/// a funnel facing back; a side both (a signal each way) a diamond (not seen in the session); an open end a T; every
/// other end (a plain joint, a switch, a stop) a short line, which carries on the piece's middle line (that stops half a
/// tile short of each end).</item>
/// </list>
/// </summary>
public sealed class RailBlocks
{
    public const int Line = 0, Arrow = 1, Funnel = 2, Diamond = 3, Star = 4, Tee = 5;

    /// <summary>Each piece's block, by its index in the pieces given.</summary>
    public int[] BlockOf { get; }

    /// <summary>Each block's colour, an index into <c>rail_segment_colors</c>.</summary>
    public int[] ColourOf { get; }

    public IReadOnlyList<BlockEnding> Endings { get; }

    // Each piece's way of travel, as its block's signals say: bit 0, trains leave by its first end; bit 1, by its second.
    // None set: no signal says (a block with none); both: either way.
    private readonly int[] _flow;
    private readonly IReadOnlyList<RailPiece> _pieces;

    private RailBlocks(int[] blockOf, int[] colourOf, IReadOnlyList<BlockEnding> endings, int[] flow, IReadOnlyList<RailPiece> pieces)
    {
        BlockOf = blockOf;
        ColourOf = colourOf;
        Endings = endings;
        _flow = flow;
        _pieces = pieces;
    }

    /// <summary>
    /// Whether a signal facing <paramref name="signalDirection"/> at end <paramref name="end"/> of piece
    /// <paramref name="piece"/> lets trains the way its block's signals already send them: where they say only one way
    /// (the block's signals all let trains through it the same way), a spot for the other way is not marked
    /// (block-colours-signal-in-hand.png: none on the far side of a branch whose block trains only leave westward).
    /// </summary>
    public bool Agrees(int piece, int end, int signalDirection)
    {
        int flow = _flow[piece];
        if (flow == 0 || flow == 3) return true;
        var ends = Rails.Ends(_pieces[piece]);
        if (end < 0 || end >= ends.Length) return true;
        bool leaving = Along(ends[end].Direction, (signalDirection + 8) % 16);
        return (flow & (1 << (leaving ? end : 1 - end))) != 0;
    }

    private static (long, long) Key(double x, double y) => ((long)Math.Round(x * 2), (long)Math.Round(y * 2));

    /// <summary>
    /// The blocks of ground <paramref name="pieces"/>, split by the signals at <paramref name="signals"/> (each standing
    /// on a spot of these pieces, as <see cref="SignalPlacement.SpotOf"/> finds it; a signal on no spot splits nothing).
    /// <paramref name="colours"/>: how many colours there are to deal.
    /// </summary>
    public static RailBlocks Find(IReadOnlyList<RailPiece> pieces, IEnumerable<SignalSpot> signals, int colours)
    {
        int n = pieces.Count;
        var parent = new int[n];
        for (int i = 0; i < n; i++) parent[i] = i;
        int Root(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
        void Join(int a, int b) { a = Root(a); b = Root(b); if (a != b) parent[Math.Max(a, b)] = Math.Min(a, b); }

        // The ends meeting at each joint: piece and end direction.
        var joints = new Dictionary<(long, long), List<(int Piece, int Direction, double X, double Y, int End)>>();
        for (int i = 0; i < n; i++)
        {
            var pe = Rails.Ends(pieces[i]);
            for (int x = 0; x < pe.Length; x++)
            {
                var end = pe[x];
                var k = Key(end.X, end.Y);
                if (!joints.TryGetValue(k, out var list)) joints[k] = list = [];
                list.Add((i, end.Direction, end.X, end.Y, x));
            }
        }

        // Each signal's way of travel (the way it faces, turned round), by joint.
        var ways = new Dictionary<(long, long), List<int>>();
        foreach (var s in signals)
        {
            var k = Key(s.JointX, s.JointY);
            if (!ways.TryGetValue(k, out var list)) ways[k] = list = [];
            list.Add((s.Direction + 8) % 16);
        }

        foreach (var (k, ends) in joints)
        {
            if (ends.Count < 2) continue;
            if (!ways.ContainsKey(k))
            {
                for (int a = 1; a < ends.Count; a++) Join(ends[0].Piece, ends[a].Piece);
                continue;
            }
            // A signal: each side's pieces together, the two sides apart.
            int side = ends[0].Direction;
            int? first = null, other = null;
            foreach (var e in ends)
            {
                bool same = Along(e.Direction, side);
                ref int? into = ref same ? ref first : ref other;
                if (into is int p) Join(p, e.Piece); else into = e.Piece;
            }
        }

        // Crossings: pieces whose centre lines cross away from their ends.
        var boxes = new (double X0, double Y0, double X1, double Y1)[n];
        for (int i = 0; i < n; i++)
        {
            var ends = Rails.Ends(pieces[i]);
            boxes[i] = ends.Length == 2
                ? (Math.Min(ends[0].X, ends[1].X) - 1, Math.Min(ends[0].Y, ends[1].Y) - 1, Math.Max(ends[0].X, ends[1].X) + 1, Math.Max(ends[0].Y, ends[1].Y) + 1)
                : (0, 0, -1, -1);
        }
        var byCell = new Dictionary<(long, long), List<int>>();
        for (int i = 0; i < n; i++)
            for (long cx = (long)Math.Floor(boxes[i].X0 / 8); cx <= (long)Math.Floor(boxes[i].X1 / 8); cx++)
                for (long cy = (long)Math.Floor(boxes[i].Y0 / 8); cy <= (long)Math.Floor(boxes[i].Y1 / 8); cy++)
                {
                    if (!byCell.TryGetValue((cx, cy), out var list)) byCell[(cx, cy)] = list = [];
                    list.Add(i);
                }
        var tried = new HashSet<(int, int)>();
        foreach (var list in byCell.Values)
            for (int a = 0; a < list.Count; a++)
                for (int b = a + 1; b < list.Count; b++)
                {
                    int i = list[a], j = list[b];
                    if (Root(i) == Root(j) || !tried.Add((Math.Min(i, j), Math.Max(i, j)))) continue;
                    var (p, q) = (boxes[i], boxes[j]);
                    if (p.X1 < q.X0 || q.X1 < p.X0 || p.Y1 < q.Y0 || q.Y1 < p.Y0) continue;
                    if (Cross(pieces[i], pieces[j])) Join(i, j);
                }

        // Blocks numbered from the top left, then coloured.
        var corner = new Dictionary<int, (double X, double Y)>();
        for (int i = 0; i < n; i++)
        {
            int r = Root(i);
            var at = (pieces[i].X, pieces[i].Y);
            if (!corner.TryGetValue(r, out var had) || at.CompareTo(had) < 0) corner[r] = at;
        }
        var order = corner.OrderBy(c => c.Value.X).ThenBy(c => c.Value.Y).Select(c => c.Key).ToList();
        var number = new Dictionary<int, int>();
        foreach (int r in order) number[r] = number.Count;
        var blockOf = new int[n];
        for (int i = 0; i < n; i++) blockOf[i] = number[Root(i)];

        var touching = new HashSet<int>[number.Count];
        for (int b = 0; b < touching.Length; b++) touching[b] = [];
        foreach (var (k, ends) in joints)
            if (ways.ContainsKey(k))
                foreach (var a in ends)
                    foreach (var c in ends)
                        if (blockOf[a.Piece] != blockOf[c.Piece]) touching[blockOf[a.Piece]].Add(blockOf[c.Piece]);
        var colourOf = new int[number.Count];
        Array.Fill(colourOf, -1);
        int count = Math.Max(1, colours);
        for (int b = 0; b < colourOf.Length; b++)
        {
            int c = 0;
            while (c < count && touching[b].Any(t => colourOf[t] == c)) c++;
            colourOf[b] = c < count ? c : b % count;
        }

        var endings = new List<BlockEnding>();
        foreach (var (k, ends) in joints)
        {
            if (ends.Count == 1)
            {
                var e = ends[0];
                endings.Add(new BlockEnding(e.X, e.Y, e.Direction, Tee, blockOf[e.Piece]));
                continue;
            }
            if (!ways.TryGetValue(k, out var signalled))
            {
                foreach (var e in ends) endings.Add(new BlockEnding(e.X, e.Y, e.Direction, Line, blockOf[e.Piece]));
                continue;
            }
            foreach (var e in ends)
            {
                bool leave = signalled.Any(w => Along(e.Direction, w)), enter = signalled.Any(w => !Along(e.Direction, w));
                endings.Add(new BlockEnding(e.X, e.Y, e.Direction, leave && enter ? Diamond : leave ? Arrow : Funnel, blockOf[e.Piece]));
            }
        }
        return new RailBlocks(blockOf, colourOf, endings, Flow(pieces, joints, ways), pieces);
    }

    /// <summary>
    /// Each piece's way of travel: at each signal's joint, trains leave the pieces on one side and enter those on the
    /// other; carried on through joints without a signal (at a joint, the ends on one side share the way, the ends on the
    /// other the opposite), so it fills the block.
    /// </summary>
    private static int[] Flow(IReadOnlyList<RailPiece> pieces, Dictionary<(long, long), List<(int Piece, int Direction, double X, double Y, int End)>> joints,
        Dictionary<(long, long), List<int>> ways)
    {
        var flow = new int[pieces.Count];
        var pending = new Queue<(int Piece, int End)>(); // trains leave Piece by End
        void Leave(int piece, int end)
        {
            int bit = 1 << end;
            if ((flow[piece] & bit) != 0) return;
            flow[piece] |= bit;
            pending.Enqueue((piece, end));
        }
        foreach (var (k, travel) in ways)
            if (joints.TryGetValue(k, out var ends))
                foreach (var t in travel)
                    foreach (var e in ends)
                        Leave(e.Piece, Along(e.Direction, t) ? e.End : 1 - e.End);
        while (pending.Count > 0)
        {
            var (piece, end) = pending.Dequeue();
            var pe = Rails.Ends(pieces[piece]);
            for (int x = 0; x < pe.Length; x++)
            {
                var k = Key(pe[x].X, pe[x].Y);
                if (ways.ContainsKey(k) || !joints.TryGetValue(k, out var ends)) continue;
                bool leaves = x == end; // trains leave by this end, or enter by it
                foreach (var e in ends)
                {
                    bool sameSide = Along(e.Direction, pe[x].Direction);
                    Leave(e.Piece, sameSide == leaves ? e.End : 1 - e.End);
                }
            }
        }
        return flow;
    }

    /// <summary>Whether an end leading out along <paramref name="direction"/> points the way <paramref name="way"/> goes (within 3 sixteenths).</summary>
    private static bool Along(int direction, int way)
    {
        int diff = ((direction - way) % 16 + 16) % 16;
        return diff <= 3 || diff >= 13;
    }

    /// <summary>Whether two pieces' centre lines cross at a point away from both pieces' ends (a crossing, not a switch).</summary>
    private static bool Cross(RailPiece a, RailPiece b)
    {
        if (Rails.CentreLine(a) is not { } c) return false;
        var ea = Rails.Ends(a);
        var eb = Rails.Ends(b);
        const int Steps = 16;
        for (int s = 1; s < Steps; s++)
        {
            double t = (double)s / Steps, u = 1 - t;
            double x = u * u * u * c[0].X + 3 * u * u * t * c[1].X + 3 * u * t * t * c[2].X + t * t * t * c[3].X;
            double y = u * u * u * c[0].Y + 3 * u * u * t * c[1].Y + 3 * u * t * t * c[2].Y + t * t * t * c[3].Y;
            if (Rails.DistanceTo(b, x, y) > 0.1) continue;
            static bool Near(RailEnd[] ends, double x, double y) => ends.Any(e => (e.X - x) * (e.X - x) + (e.Y - y) * (e.Y - y) < 0.5 * 0.5);
            if (!Near(ea, x, y) && !Near(eb, x, y)) return true;
        }
        return false;
    }
}
