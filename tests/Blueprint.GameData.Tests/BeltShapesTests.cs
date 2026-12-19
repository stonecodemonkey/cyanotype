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

    // Housings told apart by their file name: in0..in3, out0..out3, inside0.., outside0...
    private static readonly UndergroundArt Underground = new(Art,
        Housing("in"), Housing("out"), Housing("inside"), Housing("outside"), 5);

    private static IReadOnlyList<SpriteLayer>[] Housing(string name) =>
        Enumerable.Range(0, 4).Select(w => (IReadOnlyList<SpriteLayer>)[new SpriteLayer(name + w, 0, 0, 192, 192, 0, 0, 0.5, false, Tint.White, false)]).ToArray();

    private static List<string> UndergroundAt(Dictionary<(int X, int Y), Conveyor> map, int x, int y)
    {
        var c = map[(x, y)];
        return BeltShapes.UndergroundPieces(Underground, (px, py) => map.TryGetValue((px, py), out var v) ? v : null, x, y, c.Way,
                exit: c.Kind == ConveyorKind.UndergroundOut)
            .Select(l => l.File == "belt.png" ? $"{(BeltPiece)(l.Y / 128)}@{(int)l.ShiftX},{(int)l.ShiftY}" : l.File).ToList();
    }

    [TestMethod]
    public void AnEntranceStartsTheLineAndAnExitEndsIt()
    {
        // Entrances take the "in" housing for their own way, exits the "out" housing for the opposite way.
        var lone = new Dictionary<(int X, int Y), Conveyor> { [(0, 0)] = new(0, ConveyorKind.UndergroundIn, 1) };
        CollectionAssert.AreEqual(new[] { "East@0,0", "StartingWest@-1,0", "in1" }, UndergroundAt(lone, 0, 0));
        lone[(0, 0)] = new(0, ConveyorKind.UndergroundOut, 1);
        CollectionAssert.AreEqual(new[] { "East@0,0", "EndingEast@1,0", "out3" }, UndergroundAt(lone, 0, 0));
        lone[(0, 0)] = new(0, ConveyorKind.UndergroundIn, 0);
        CollectionAssert.AreEqual(new[] { "North@0,0", "StartingSouth@0,1", "in0" }, UndergroundAt(lone, 0, 0));
    }

    [TestMethod]
    public void BeltsJoinUndergroundsAsTheyJoinBelts()
    {
        var map = Map(">  >");
        map[(1, 0)] = new(10, ConveyorKind.UndergroundIn, 1);
        map[(2, 0)] = new(11, ConveyorKind.UndergroundOut, 1);
        CollectionAssert.AreEqual(new[] { "East@0,0", "in1" }, UndergroundAt(map, 1, 0));
        CollectionAssert.AreEqual(new[] { "East@0,0", "out3" }, UndergroundAt(map, 2, 0));
    }

    [TestMethod]
    public void LoadedFromTheSouthAnEastOrWestOneTakesTheSideLoadingHousing()
    {
        var map = Map(" ", "^");
        map[(0, 0)] = new(10, ConveyorKind.UndergroundIn, 1);
        Assert.AreEqual("inside1", UndergroundAt(map, 0, 0).Last());
        map[(0, 0)] = new(10, ConveyorKind.UndergroundOut, 3);
        Assert.AreEqual("outside1", UndergroundAt(map, 0, 0).Last());
        var fromNorth = Map("v", " ");
        fromNorth[(0, 1)] = new(10, ConveyorKind.UndergroundIn, 1);
        Assert.AreEqual("in1", UndergroundAt(fromNorth, 0, 1).Last()); // a belt from the north passes behind it
    }

    // Bodies and patches told apart by their file name: body0..body3, patch0..patch3.
    private static readonly SplitterArt Splitter = new(Art, Housing("body"), Housing("patch"));

    /// <summary>The pieces of a splitter centred at (x, y) on <paramref name="tiles"/>, with shifts from its centre.</summary>
    private static List<string> SplitterAt(Dictionary<(int X, int Y), Conveyor> map, double x, double y, int way, params (int, int)[] tiles)
    {
        foreach (var t in tiles) map[t] = new Conveyor(99, ConveyorKind.Splitter, way);
        return BeltShapes.SplitterPieces(Splitter, (px, py) => map.TryGetValue((px, py), out var v) ? v : null, x, y, way, tiles)
            .Select(l => l.File == "belt.png"
                ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{(BeltPiece)(l.Y / 128)}@{l.ShiftX},{l.ShiftY}")
                : l.File).ToList();
    }

    [TestMethod]
    public void EachHalfOfASplitterIsABeltInTheLine()
    {
        // A lone splitter going north on tiles (0,0) and (1,0), centred at (1, 0.5): both halves start and end.
        CollectionAssert.AreEqual(new[]
            {
                "North@-0.5,0", "StartingSouth@-0.5,1", "EndingNorth@-0.5,-1",
                "North@0.5,0", "StartingSouth@0.5,1", "EndingNorth@0.5,-1",
                "patch0", "body0",
            },
            SplitterAt([], 1, 0.5, 0, (0, 0), (1, 0)));
        // Going east on (0,0) and (0,1), centred at (0.5, 1), with a belt in and out on the top lane only.
        var map = Map("> >", "   ");
        CollectionAssert.AreEqual(new[]
            {
                "East@0,-0.5",
                "East@0,0.5", "StartingWest@-1,0.5", "EndingEast@1,0.5",
                "patch1", "body1",
            },
            SplitterAt(map, 1.5, 1, 1, (1, 0), (1, 1)));
        // The belts on either side join it as they join a belt.
        CollectionAssert.AreEqual(new[] { (BeltPiece.East, 0, 0), (BeltPiece.StartingWest, -1, 0) }, At(map, 0, 0));
        CollectionAssert.AreEqual(new[] { (BeltPiece.East, 0, 0), (BeltPiece.EndingEast, 1, 0) }, At(map, 2, 0));
    }

    [TestMethod]
    public void TheGamesSplittersHaveAPatchGoingEastOrWestOnly()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null || !File.Exists(dump)) Assert.Inconclusive("No prototype dump.");
        var art = Prototypes.Load(dump).Find("splitter")?.Splitter;
        Assert.IsNotNull(art);
        Assert.IsEmpty(art.Patch[0]);
        Assert.IsEmpty(art.Patch[2]);
        Assert.IsNotEmpty(art.Patch[1]);
        Assert.IsNotEmpty(art.Patch[3]);
        Assert.IsNotEmpty(art.Structure[0]);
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
        Assert.AreEqual(5, protos.Find("underground-belt")?.Underground?.MaxDistance);
        Assert.IsGreaterThan(5, protos.Find("express-underground-belt")?.Underground?.MaxDistance ?? 0);
        Assert.IsNotNull(protos.Find("fast-underground-belt")?.Underground);
    }
}
