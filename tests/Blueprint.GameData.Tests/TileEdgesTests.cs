using Blueprint.GameData;

namespace Blueprint.GameData.Tests;

/// <summary>Which edge piece each empty cell takes; the rules were matched against the game's screenshots.</summary>
[TestClass]
public sealed class TileEdgesTests
{
    private static HashSet<(int X, int Y)> Cells(params string[] rows)
    {
        var cells = new HashSet<(int, int)>();
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                if (rows[y][x] == '#') cells.Add((x, y));
        return cells;
    }

    private static List<TileEdges.Piece> At(List<TileEdges.Piece> pieces, int x, int y) =>
        pieces.Where(p => p.X == x && p.Y == y).ToList();

    [TestMethod]
    public void ARectangleHasSidesAndOuterCorners()
    {
        var pieces = TileEdges.Find(Cells("###", "###"));
        Assert.HasCount(5 * 4 - 6, pieces); // the ring of cells around it
        CollectionAssert.AreEqual(new[] { new TileEdges.Piece(1, -1, EdgeKind.Side, 2) }, At(pieces, 1, -1)); // tiles to the south
        CollectionAssert.AreEqual(new[] { new TileEdges.Piece(1, 2, EdgeKind.Side, 0) }, At(pieces, 1, 2));   // tiles to the north
        CollectionAssert.AreEqual(new[] { new TileEdges.Piece(-1, 0, EdgeKind.Side, 1) }, At(pieces, -1, 0)); // tiles to the east
        CollectionAssert.AreEqual(new[] { new TileEdges.Piece(3, 0, EdgeKind.Side, 3) }, At(pieces, 3, 0));   // tiles to the west
        CollectionAssert.AreEqual(new[] { new TileEdges.Piece(-1, 2, EdgeKind.OuterCorner, 0) }, At(pieces, -1, 2)); // tile to the north-east
        CollectionAssert.AreEqual(new[] { new TileEdges.Piece(3, -1, EdgeKind.OuterCorner, 2) }, At(pieces, 3, -1)); // tile to the south-west
    }

    [TestMethod]
    public void NotchesGapsAndHoles()
    {
        // An L: the cell in its notch has tiles south and west.
        Assert.AreEqual(new TileEdges.Piece(2, 0, EdgeKind.InnerCorner, 2), At(TileEdges.Find(Cells("##.", "###")), 2, 0).Single());
        // A 1-wide gap between two parts, both ways.
        Assert.AreEqual(EdgeKind.DoubleSide, At(TileEdges.Find(Cells("###", "...", "###")), 1, 1).Single().Kind);
        Assert.AreEqual(0, At(TileEdges.Find(Cells("###", "...", "###")), 1, 1).Single().Row);
        Assert.AreEqual(1, At(TileEdges.Find(Cells("#.#", "#.#")), 1, 0).Single().Row);
        // A 1-wide notch open to the north: the closed side facing it is the south.
        Assert.AreEqual(new TileEdges.Piece(1, 0, EdgeKind.U, 2), At(TileEdges.Find(Cells("#.#", "###")), 1, 0).Single());
        // A hole closed on all four sides.
        Assert.AreEqual(EdgeKind.O, At(TileEdges.Find(Cells("###", "#.#", "###")), 1, 1).Single().Kind);
    }

    [TestMethod]
    public void ASideAndAnUnrelatedCornerBothShow()
    {
        // The cell at (1, 1) has a tile to the north and another to the south-east.
        var cell = At(TileEdges.Find(Cells(".#.", "...", "..#")), 1, 1);
        CollectionAssert.AreEquivalent(new[]
        {
            new TileEdges.Piece(1, 1, EdgeKind.Side, 0),
            new TileEdges.Piece(1, 1, EdgeKind.OuterCorner, 1),
        }, cell);
    }

    [TestMethod]
    public void PiecesHangFromTheirCellAndAreDrawnTopDown()
    {
        var edges = new TileEdges(new Dictionary<EdgeKind, EdgeSheet>
            { [EdgeKind.Side] = new("side.png", 32, 0.5, 8) }, null);
        var layer = edges.Layer(new TileEdges.Piece(5, 7, EdgeKind.Side, 2))!;
        Assert.AreEqual(64, layer.Width);
        Assert.AreEqual(512, layer.Height);
        Assert.AreEqual(2 * 512, layer.Y);
        Assert.AreEqual(3.5, layer.ShiftY); // the top tile on the cell, seven below it
        var pieces = TileEdges.Find(Cells("##", "##"));
        CollectionAssert.AreEqual(pieces.OrderBy(p => p.Y).ToList(), pieces);
    }
}
