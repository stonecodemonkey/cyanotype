using System.Text.Json;

namespace Blueprint.GameData.Tests;

/// <summary>Belt shapes from their neighbours; the rules were matched against the game's screenshots (2026-12-19).</summary>
[TestClass]
public sealed class BeltShapesTests
{
    // A sheet laid out as the game's belts are: 20 rows of 128 px, in the default order.
    private static readonly BeltArt Art = BeltArt.Read(JsonDocument.Parse(
        """{"belt_animation_set":{"animation_set":{"filename":"belt.png","size":128,"scale":0.5,"frame_count":16,"direction_count":20}}}""").RootElement)!;

    /// <summary>Belts from rows of ^ > v &lt; (any other character is empty ground).</summary>
    private static Dictionary<(int X, int Y), Conveyor> Map(params string[] rows)
    {
        var map = new Dictionary<(int X, int Y), Conveyor>();
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                if ("^>v<".IndexOf(rows[y][x]) is >= 0 and var way)
                    map[(x, y)] = new Conveyor(map.Count, ConveyorKind.Belt, way);
        return map;
    }

    /// <summary>The pieces of the belt at (x, y), as (piece, tiles across, tiles down from it).</summary>
    private static List<(BeltPiece, int, int)> At(Dictionary<(int X, int Y), Conveyor> map, int x, int y) =>
        BeltShapes.Pieces(Art, (px, py) => map.TryGetValue((px, py), out var c) ? c : null, x, y, map[(x, y)].Way)
            .Select(l => ((BeltPiece)(l.Y / 128), (int)l.ShiftX, (int)l.ShiftY)).ToList();

    [TestMethod]
    public void ALoneBeltHasAStartBehindAndAnEndAhead()
    {
        CollectionAssert.AreEqual(new[] { (BeltPiece.North, 0, 0), (BeltPiece.StartingSouth, 0, 1), (BeltPiece.EndingNorth, 0, -1) },
            At(Map("^"), 0, 0));
        CollectionAssert.AreEqual(new[] { (BeltPiece.East, 0, 0), (BeltPiece.StartingWest, -1, 0), (BeltPiece.EndingEast, 1, 0) },
            At(Map(">"), 0, 0));
    }

    [TestMethod]
    public void TheMiddleOfALineIsPlain()
    {
        var map = Map(">>>");
        CollectionAssert.AreEqual(new[] { (BeltPiece.East, 0, 0) }, At(map, 1, 0));
        CollectionAssert.AreEqual(new[] { (BeltPiece.East, 0, 0), (BeltPiece.StartingWest, -1, 0) }, At(map, 0, 0));
        CollectionAssert.AreEqual(new[] { (BeltPiece.East, 0, 0), (BeltPiece.EndingEast, 1, 0) }, At(map, 2, 0));
    }

    [TestMethod]
    public void ABeltFedFromOneSideCurves()
    {
        var map = Map(
            " ^",
            ">^");
        CollectionAssert.AreEqual(new[] { (BeltPiece.WestToNorth, 0, 0) }, At(map, 1, 1));
        // The belt feeding the corner is taken in: no end piece.
        CollectionAssert.AreEqual(new[] { (BeltPiece.East, 0, 0), (BeltPiece.StartingWest, -1, 0) }, At(map, 0, 1));
        // Fed from the south, going east.
        CollectionAssert.AreEqual(new[] { (BeltPiece.SouthToEast, 0, 0) }, At(Map(">>", "^ "), 0, 0));
    }

    [TestMethod]
    public void SideLoadingKeepsTheTargetStraightAndEndsTheFeeder()
    {
        var map = Map(
            " ^",
            ">^",
            " ^");
        CollectionAssert.AreEqual(new[] { (BeltPiece.North, 0, 0) }, At(map, 1, 1));
        CollectionAssert.AreEqual(new[] { (BeltPiece.East, 0, 0), (BeltPiece.StartingWest, -1, 0), (BeltPiece.EndingEast, 1, 0) },
            At(map, 0, 1));
    }

    [TestMethod]
    public void FedFromBothSidesIsStraightWithAStart()
    {
        var map = Map(
            " ^ ",
            ">^<");
        CollectionAssert.AreEqual(new[] { (BeltPiece.North, 0, 0), (BeltPiece.StartingSouth, 0, 1) }, At(map, 1, 1));
    }

    [TestMethod]
    public void BeltsHeadOnBothEnd()
    {
        var map = Map("><");
        CollectionAssert.Contains(At(map, 0, 0), (BeltPiece.EndingEast, 1, 0));
        CollectionAssert.Contains(At(map, 1, 0), (BeltPiece.EndingWest, -1, 0));
    }

    [TestMethod]
    public void UndergroundsAndSplittersJoinTheLine()
    {
        var map = Map(" > ");
        map[(0, 0)] = new Conveyor(10, ConveyorKind.UndergroundOut, 1); // an exit feeds the belt from behind
        map[(2, 0)] = new Conveyor(11, ConveyorKind.UndergroundIn, 1);  // an entrance takes it in
        CollectionAssert.AreEqual(new[] { (BeltPiece.East, 0, 0) }, At(map, 1, 0));
        map[(2, 0)] = new Conveyor(11, ConveyorKind.UndergroundOut, 1); // an exit ahead doesn't
        CollectionAssert.Contains(At(map, 1, 0), (BeltPiece.EndingEast, 1, 0));
        map[(0, 0)] = new Conveyor(12, ConveyorKind.Splitter, 1);
        map[(2, 0)] = new Conveyor(12, ConveyorKind.Splitter, 1);
        CollectionAssert.AreEqual(new[] { (BeltPiece.East, 0, 0) }, At(map, 1, 0));
    }

    [TestMethod]
    public void TheGamesBeltsUseTheDefaultRows()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null || !File.Exists(dump)) Assert.Inconclusive("No prototype dump.");
        var protos = Prototypes.Load(dump);
        foreach (var name in new[] { "transport-belt", "fast-transport-belt", "express-transport-belt" })
        {
            var art = protos.Find(name)?.Belt;
            Assert.IsNotNull(art, name);
            Assert.AreEqual(6 * 128, art.Layer(BeltPiece.WestToNorth).Y, name);
            Assert.AreEqual(RenderLayers.Of("transport-belt-endings"), art.Layer(BeltPiece.EndingEast).Layer);
        }
    }
}
