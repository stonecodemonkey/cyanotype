namespace Blueprint.GameData;

/// <summary>The kinds of edge piece, by how many sides of an empty cell the tile closes.</summary>
public enum EdgeKind { Side, OuterCorner, InnerCorner, DoubleSide, U, O }

/// <summary>
/// One sheet of edge pieces: a row per direction, Count variants side by side, each a tile wide
/// and TileHeight tiles high. The piece's top tile lies on the cell it is drawn for; the rest
/// hangs below it.
/// </summary>
public sealed record EdgeSheet(string File, int Count, double Scale, int TileHeight, int X = 0, int Y = 0);

/// <summary>
/// How a tile meets empty cells: the space platform's underside, seen past its edges. Background
/// pieces are drawn under all tiles, in the empty cells beside the tile; Hole covers an empty cell
/// the tile closes on all four sides. (Matched against the game's screenshots.)
/// </summary>
public sealed record TileEdges(IReadOnlyDictionary<EdgeKind, EdgeSheet> Background, EdgeSheet? Hole)
{
    /// <summary>
    /// A piece for the empty cell (X, Y). Row is the direction it faces. Sides: the side the tile
    /// is on (north 0, east 1, south 2, west 3). Corners: the corner the tile is at (north-east 0,
    /// south-east 1, south-west 2, north-west 3). Double sides: 0 with tiles north and south, 1 east
    /// and west. U: the closed side facing the opening.
    /// </summary>
    public readonly record struct Piece(int X, int Y, EdgeKind Kind, int Row);

    private static readonly (int Dx, int Dy)[] Sides = [(0, -1), (1, 0), (0, 1), (-1, 0)];
    private static readonly (int Dx, int Dy)[] Corners = [(1, -1), (1, 1), (-1, 1), (-1, -1)];

    /// <summary>The pieces around a set of tiles, from the top down (lower pieces cover the ones above).</summary>
    public static List<Piece> Find(IReadOnlySet<(int X, int Y)> tiles)
    {
        var empty = new HashSet<(int X, int Y)>();
        foreach (var (x, y) in tiles)
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (!tiles.Contains((x + dx, y + dy))) empty.Add((x + dx, y + dy));

        var pieces = new List<Piece>();
        foreach (var (x, y) in empty.OrderBy(c => c.Y).ThenBy(c => c.X))
        {
            int sides = 0, corners = 0;
            for (int i = 0; i < 4; i++)
            {
                if (tiles.Contains((x + Sides[i].Dx, y + Sides[i].Dy))) sides |= 1 << i;
                if (tiles.Contains((x + Corners[i].Dx, y + Corners[i].Dy))) corners |= 1 << i;
            }
            int count = int.PopCount(sides);
            if (count == 4) pieces.Add(new(x, y, EdgeKind.O, 0));
            else if (count == 3) pieces.Add(new(x, y, EdgeKind.U, (int.TrailingZeroCount(~sides & 15) + 2) % 4));
            else if (sides == 0b0101) pieces.Add(new(x, y, EdgeKind.DoubleSide, 0));
            else if (sides == 0b1010) pieces.Add(new(x, y, EdgeKind.DoubleSide, 1));
            else if (count == 2)
            {
                // Two sides that meet: corner i lies between side i and side i + 1.
                int corner = sides == 0b1001 ? 3 : int.TrailingZeroCount(sides);
                pieces.Add(new(x, y, EdgeKind.InnerCorner, corner));
            }
            else if (count == 1) pieces.Add(new(x, y, EdgeKind.Side, int.TrailingZeroCount(sides)));

            // A corner tile that touches none of the closed sides shows its own corner piece.
            if (count < 3)
                for (int i = 0; i < 4; i++)
                    if ((corners & (1 << i)) != 0 && (sides & (1 << i)) == 0 && (sides & (1 << ((i + 1) % 4))) == 0)
                        pieces.Add(new(x, y, EdgeKind.OuterCorner, i));
        }
        return pieces;
    }

    /// <summary>The picture for a piece, centred on its cell's centre; null when the tile has none of that kind.</summary>
    public SpriteLayer? Layer(Piece piece)
    {
        var sheet = piece.Kind == EdgeKind.O ? Hole : Background.GetValueOrDefault(piece.Kind);
        if (sheet is null) return null;
        int side = (int)Math.Round(SpriteLayer.PixelsPerTile / sheet.Scale);
        int height = piece.Kind == EdgeKind.O ? 1 : Math.Max(1, sheet.TileHeight);
        int variant = (int)(Mix(piece.X, piece.Y, (int)piece.Kind) % (uint)Math.Max(1, sheet.Count));
        return new SpriteLayer(sheet.File, sheet.X + variant * side, sheet.Y + piece.Row * height * side,
            side, height * side, 0, (height - 1) / 2.0, sheet.Scale, false, Tint.White, false);
    }

    /// <summary>A steady pick per cell: the game's own choice is random, so this only has to look as varied.</summary>
    private static uint Mix(int x, int y, int salt)
    {
        uint h = (uint)x * 0x9E3779B1u ^ (uint)y * 0x85EBCA77u ^ (uint)salt * 0xC2B2AE3Du;
        h ^= h >> 15;
        h *= 0x2C1B3C6Du;
        h ^= h >> 12;
        return h;
    }
}
