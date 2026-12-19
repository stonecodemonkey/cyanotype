namespace Blueprint.GameData;

/// <summary>What a tile's belt-like building does with items: where it takes them in and lets them out.</summary>
public enum ConveyorKind { Belt, UndergroundIn, UndergroundOut, Splitter }

/// <summary>A belt-like building on one tile: its index in the blueprint, what it is, and its way (0 north, 1 east, 2 south, 3 west).</summary>
public readonly record struct Conveyor(int Index, ConveyorKind Kind, int Way);

/// <summary>
/// The shape of a transport belt, worked out from its neighbours as the game does (checked
/// against the game, 2026-12-19). A belt curves when one side feeds it and nothing feeds it
/// from behind. A straight belt with nothing feeding it from behind gets a start piece on the
/// tile behind; a belt whose next tile doesn't take it in gets an end piece on that tile (also
/// when it loads onto another belt's side). Nothing of this is in the blueprint.
/// </summary>
public static class BeltShapes
{
    private static readonly (int X, int Y)[] Step = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    private static readonly BeltPiece[] Straight = [BeltPiece.North, BeltPiece.East, BeltPiece.South, BeltPiece.West];
    private static readonly BeltPiece[] Ending = [BeltPiece.EndingNorth, BeltPiece.EndingEast, BeltPiece.EndingSouth, BeltPiece.EndingWest];
    // The start piece is named for the side it is on: behind a belt going north is the south.
    private static readonly BeltPiece[] Starting = [BeltPiece.StartingSouth, BeltPiece.StartingWest, BeltPiece.StartingNorth, BeltPiece.StartingEast];

    /// <summary>The corner piece fed from side <paramref name="from"/> going out <paramref name="way"/> (ways 0-3).</summary>
    private static BeltPiece Corner(int from, int way) => (from, way) switch
    {
        (1, 0) => BeltPiece.EastToNorth,
        (0, 1) => BeltPiece.NorthToEast,
        (3, 0) => BeltPiece.WestToNorth,
        (0, 3) => BeltPiece.NorthToWest,
        (2, 1) => BeltPiece.SouthToEast,
        (1, 2) => BeltPiece.EastToSouth,
        (2, 3) => BeltPiece.SouthToWest,
        _ => BeltPiece.WestToSouth, // (3, 2)
    };

    /// <summary>The way (0-3) of a 16-way direction.</summary>
    public static int Way(int direction16) => SpriteReader.Direction4(direction16);

    /// <summary>Whether the building on <paramref name="tile"/> puts items out toward the tile one step <paramref name="way"/> from it.</summary>
    private static bool Feeds(Func<int, int, Conveyor?> at, int x, int y, int way) =>
        at(x, y) is { } c && c.Way == way && c.Kind is ConveyorKind.Belt or ConveyorKind.UndergroundOut or ConveyorKind.Splitter;

    /// <summary>The side (0-3) a belt at (x, y) going <paramref name="way"/> curves in from, or -1 when it is straight.</summary>
    public static int CurveFrom(Func<int, int, Conveyor?> at, int x, int y, int way)
    {
        var back = Step[(way + 2) % 4];
        if (Feeds(at, x + back.X, y + back.Y, way)) return -1;
        int from = -1;
        foreach (int side in new[] { (way + 1) % 4, (way + 3) % 4 })
        {
            var s = Step[side];
            if (!Feeds(at, x + s.X, y + s.Y, (side + 2) % 4)) continue;
            if (from >= 0) return -1; // fed from both sides: straight
            from = side;
        }
        return from;
    }

    /// <summary>
    /// The pieces of the belt at tile (x, y) going <paramref name="way"/>: its straight or corner,
    /// and the start and end pieces on the tiles beyond it where the line begins or ends.
    /// </summary>
    public static List<SpriteLayer> Pieces(BeltArt art, Func<int, int, Conveyor?> at, int x, int y, int way)
    {
        var pieces = new List<SpriteLayer>(3);
        int from = CurveFrom(at, x, y, way);
        pieces.Add(art.Layer(from >= 0 ? Corner(from, way) : Straight[way]));

        var back = Step[(way + 2) % 4];
        if (from < 0 && !Feeds(at, x + back.X, y + back.Y, way))
            pieces.Add(art.Layer(Starting[way], back.X, back.Y));

        var ahead = Step[way];
        if (!TakesIn(at, x + ahead.X, y + ahead.Y, way))
            pieces.Add(art.Layer(Ending[way], ahead.X, ahead.Y));
        return pieces;
    }

    /// <summary>
    /// The pieces of an underground at (x, y) going <paramref name="way"/>: the belt on its tile,
    /// as a belt in the line (an entrance starts the line when nothing feeds it, an exit ends it
    /// when nothing takes its items in), and its housing over it.
    /// </summary>
    public static List<SpriteLayer> UndergroundPieces(UndergroundArt art, Func<int, int, Conveyor?> at, int x, int y, int way, bool exit)
    {
        var pieces = new List<SpriteLayer> { art.Belt.Layer(Straight[way]) };
        var back = Step[(way + 2) % 4];
        var ahead = Step[way];
        if (!exit && !Feeds(at, x + back.X, y + back.Y, way)) pieces.Add(art.Belt.Layer(Starting[way], back.X, back.Y));
        if (exit && !TakesIn(at, x + ahead.X, y + ahead.Y, way)) pieces.Add(art.Belt.Layer(Ending[way], ahead.X, ahead.Y));
        // Going east or west with a belt loading on from the south: that belt passes in front of the housing.
        bool sideLoaded = way is 1 or 3 && Feeds(at, x, y + 1, 0);
        pieces.AddRange(exit
            ? (sideLoaded ? art.OutSideLoaded : art.Out)[(way + 2) % 4]
            : (sideLoaded ? art.InSideLoaded : art.In)[way]);
        return pieces;
    }

    /// <summary>
    /// The pieces of a splitter at (x, y) going <paramref name="way"/>: each tile it covers
    /// (<paramref name="tiles"/>) as a straight belt that starts where nothing feeds it and ends
    /// where nothing takes its items in, then its body.
    /// </summary>
    public static List<SpriteLayer> SplitterPieces(SplitterArt art, Func<int, int, Conveyor?> at, double x, double y, int way,
        IEnumerable<(int X, int Y)> tiles)
    {
        var pieces = new List<SpriteLayer>();
        var back = Step[(way + 2) % 4];
        var ahead = Step[way];
        foreach (var (tx, ty) in tiles)
        {
            double dx = tx + 0.5 - x, dy = ty + 0.5 - y;
            pieces.Add(art.Belt.Layer(Straight[way], dx, dy));
            if (!Feeds(at, tx + back.X, ty + back.Y, way)) pieces.Add(art.Belt.Layer(Starting[way], dx + back.X, dy + back.Y));
            if (!TakesIn(at, tx + ahead.X, ty + ahead.Y, way)) pieces.Add(art.Belt.Layer(Ending[way], dx + ahead.X, dy + ahead.Y));
        }
        pieces.AddRange(art.Patch[way]);
        pieces.AddRange(art.Structure[way]);
        return pieces;
    }

    /// <summary>Whether the building on (x, y) takes in what comes to it going <paramref name="way"/>: from behind, or as the one side a belt curves in from.</summary>
    private static bool TakesIn(Func<int, int, Conveyor?> at, int x, int y, int way)
    {
        if (at(x, y) is not { } c) return false;
        if (c.Kind == ConveyorKind.UndergroundOut) return false;
        if (c.Way == way) return true;
        // A belt turned across: it takes the item in only when it curves in from this side.
        return c.Kind == ConveyorKind.Belt && CurveFrom(at, x, y, c.Way) == (way + 2) % 4;
    }
}
