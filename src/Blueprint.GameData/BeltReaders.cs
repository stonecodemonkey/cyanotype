namespace Blueprint.GameData;

/// <summary>
/// The belt reader's marks, as the game draws them on a belt that reads its contents and has a red or green wire
/// (m4-design §5.4). Pulse and Hold put the reader's box on its own belt; Hold (all belts) also puts rails along the
/// belts of its line. Which belts make the line was read from the game (<c>tools/belt-probe</c>, 2026-12-22): belts
/// joined head to tail, through turns, underground pairs and tier changes, round a loop; it ends at a splitter or
/// lane splitter, which belongs to the line coming in; belts loading onto its side are another line. Undergrounds and
/// splitters are read but draw no rails.
/// </summary>
public static class BeltReaders
{
    private static readonly (int X, int Y)[] Step = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    /// <summary>How far an underground pair may be apart, at most, when looking for an entrance's exit.</summary>
    public const int MaxUndergroundReach = 16;

    // Pieces (BeltArt.Reader): edges and caps by side (north, east, south, west), arcs by corner.
    private static readonly int[] Edge = [0, 1, 2, 3];
    private static readonly int[] Cap = [12, 13, 14, 15];
    private static readonly int[] Box = [4, 5, 6, 7];

    /// <summary>The outer arc of a turn whose open corner is between sides <paramref name="a"/> and <paramref name="b"/>.</summary>
    private static int Arc(int a, int b)
    {
        bool north = a == 0 || b == 0, west = a == 3 || b == 3;
        return north ? (west ? 9 : 10) : (west ? 8 : 11);
    }

    /// <summary>
    /// The tiles of the line a reader at (<paramref name="x"/>, <paramref name="y"/>) reads in Hold (all belts): every
    /// conveyor tile of it, the reader's own included.
    /// </summary>
    public static HashSet<(int X, int Y)> Line(Func<int, int, Conveyor?> at, int x, int y)
    {
        var line = new HashSet<(int X, int Y)>();
        if (at(x, y) is not { } start) return line;
        line.Add((x, y));
        // Forward: where each piece puts its items, while the next piece takes them in from behind (or as its turn).
        int fx = x, fy = y;
        var c = start;
        while (true)
        {
            if (c.Kind == ConveyorKind.Splitter) break;
            (int X, int Y)? next = null;
            if (c.Kind == ConveyorKind.UndergroundIn)
                next = Partner(at, fx, fy, c, forward: true);
            else
            {
                var s = Step[c.Way];
                if (TakesIn(at, fx + s.X, fy + s.Y, c.Way)) next = (fx + s.X, fy + s.Y);
            }
            if (next is not { } n || !line.Add(n) || at(n.X, n.Y) is not { } nc) break;
            if (nc.Kind == ConveyorKind.Splitter) AddSplitter(at, line, n, nc);
            (fx, fy, c) = (n.X, n.Y, nc);
        }
        // Backward: what feeds each piece from behind (or the side it turns from), up to a splitter, which stays out.
        int bx = x, by = y;
        c = start;
        while (true)
        {
            (int X, int Y)? prev = null;
            if (c.Kind == ConveyorKind.UndergroundOut)
                prev = Partner(at, bx, by, c, forward: false);
            else if (c.Kind != ConveyorKind.Splitter)
            {
                int from = c.Kind == ConveyorKind.Belt ? BeltShapes.CurveFrom(at, bx, by, c.Way) : -1;
                var s = from >= 0 ? Step[from] : Step[(c.Way + 2) % 4];
                int feedWay = from >= 0 ? (from + 2) % 4 : c.Way;
                if (at(bx + s.X, by + s.Y) is { } f && f.Way == feedWay && f.Kind is ConveyorKind.Belt or ConveyorKind.UndergroundOut)
                    prev = (bx + s.X, by + s.Y);
            }
            if (prev is not { } p || !line.Add(p) || at(p.X, p.Y) is not { } pc) break;
            (bx, by, c) = (p.X, p.Y, pc);
        }
        return line;
    }

    private static void AddSplitter(Func<int, int, Conveyor?> at, HashSet<(int X, int Y)> line, (int X, int Y) tile, Conveyor splitter)
    {
        // Its other tile, beside this one across its way.
        foreach (int side in new[] { (splitter.Way + 1) % 4, (splitter.Way + 3) % 4 })
        {
            var s = Step[side];
            if (at(tile.X + s.X, tile.Y + s.Y) is { } other && other.Index == splitter.Index) line.Add((tile.X + s.X, tile.Y + s.Y));
        }
    }

    /// <summary>An underground's other end: the first of the other kind along its way (forward from an entrance, back from an exit).</summary>
    private static (int X, int Y)? Partner(Func<int, int, Conveyor?> at, int x, int y, Conveyor c, bool forward)
    {
        var s = Step[forward ? c.Way : (c.Way + 2) % 4];
        var want = forward ? ConveyorKind.UndergroundOut : ConveyorKind.UndergroundIn;
        for (int d = 1; d <= MaxUndergroundReach; d++)
            if (at(x + s.X * d, y + s.Y * d) is { } o && o.Way == c.Way && o.Kind == want) return (x + s.X * d, y + s.Y * d);
        return null;
    }

    /// <summary>
    /// The variation of the frame on a wired belt (<see cref="BeltArt.Frame"/>), by its shape: 1 going east or west, 2
    /// north or south; a turn by the two sides it joins, whichever way it runs: 3 south and east, 4 south and west,
    /// 5 north and east, 6 north and west (matched against the game's screenshots, 2026-12-22).
    /// </summary>
    public static int FrameVariation(Func<int, int, Conveyor?> at, int x, int y, int way)
    {
        int from = BeltShapes.CurveFrom(at, x, y, way);
        if (from < 0) return way is 1 or 3 ? 1 : 2;
        bool north = from == 0 || way == 0, east = from == 1 || way == 1;
        return north ? (east ? 5 : 6) : (east ? 3 : 4);
    }

    /// <summary>Whether the piece on (x, y) takes in what comes to it going <paramref name="way"/>: from behind, or as the side a belt turns from.</summary>
    private static bool TakesIn(Func<int, int, Conveyor?> at, int x, int y, int way)
    {
        if (at(x, y) is not { } c || c.Kind == ConveyorKind.UndergroundOut) return false;
        if (c.Way == way) return true;
        return c.Kind == ConveyorKind.Belt && BeltShapes.CurveFrom(at, x, y, c.Way) == (way + 2) % 4;
    }

    /// <summary>
    /// The reader pieces on a belt at (x, y) going <paramref name="way"/>, each with the tile it is drawn on (an offset
    /// from the belt): the box on a reader; on another belt of a line read whole, its rails: a straight belt's two side
    /// edges, and where a rail doesn't carry on into the next belt's, a cap on the tile beyond, as the game draws a belt's
    /// end pieces past it; a turn's outer arc, capped on the two sides it joins.
    /// </summary>
    /// <param name="line">The tiles read whole, of every Hold (all belts) reader.</param>
    /// <param name="readers">The tiles of belts that read (any mode, wired).</param>
    public static IEnumerable<(int Piece, int DX, int DY)> Pieces(Func<int, int, Conveyor?> at, ISet<(int X, int Y)> line,
        ISet<(int X, int Y)> readers, int x, int y, int way)
    {
        if (readers.Contains((x, y))) return Box.Select(p => (p, 0, 0));
        if (!line.Contains((x, y))) return [];
        var pieces = new List<(int, int, int)>(4);
        int from = BeltShapes.CurveFrom(at, x, y, way);
        if (from >= 0)
        {
            pieces.Add((Arc((from + 2) % 4, (way + 2) % 4), 0, 0));
            pieces.Add((Cap[from], 0, 0));
            pieces.Add((Cap[way], 0, 0));
            return pieces;
        }
        pieces.Add((Edge[(way + 1) % 4], 0, 0));
        pieces.Add((Edge[(way + 3) % 4], 0, 0));
        foreach (int side in new[] { way, (way + 2) % 4 })
        {
            var s = Step[side];
            bool carries = line.Contains((x + s.X, y + s.Y)) && !readers.Contains((x + s.X, y + s.Y))
                && at(x + s.X, y + s.Y) is { Kind: ConveyorKind.Belt };
            if (!carries) pieces.Add((Cap[(side + 2) % 4], s.X, s.Y));
        }
        return pieces;
    }
}
