namespace Blueprint.GameData.Tests;

/// <summary>
/// Walls and gates, against the game's own screenshots of the same layouts (2.1, 2026-12-19): lone walls,
/// rows and columns, every corner and T, squares, gates each way alone, in walls and in runs.
/// </summary>
[TestClass]
public sealed class WallTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    private const int U = PipeShapes.Up, R = PipeShapes.Right, D = PipeShapes.Down, L = PipeShapes.Left;

    [TestMethod]
    [DataRow(0, "single")]
    [DataRow(U, "single", DisplayName = "a wall above changes nothing: it reaches down over this one")]
    [DataRow(D, "straight_vertical")]
    [DataRow(U | D, "straight_vertical")]
    [DataRow(L | R, "straight_horizontal")]
    [DataRow(R | D, "corner_right_down")]
    [DataRow(L | D, "corner_left_down")]
    [DataRow(U | R, "ending_right")]
    [DataRow(U | L, "ending_left")]
    [DataRow(L | R | D, "t_up")]
    [DataRow(U | L | R, "straight_horizontal")]
    [DataRow(U | L | R | D, "t_up")]
    public void AWallsPictureFollowsTheWallsRightBelowAndLeft(int joins, string name) => Assert.AreEqual(name, WallArt.Name(joins));

    [TestMethod]
    public void AStoneWallHasEveryPictureWithItsVariations()
    {
        var wall = Load().Find("stone-wall")!.Wall!;
        Assert.IsNotNull(wall);
        foreach (int joins in Enumerable.Range(0, 16)) Assert.IsNotNull(wall.Picture(joins, 3, 7), $"joins {joins}");
        Assert.AreEqual(8, wall.Filling.Length);
        Assert.AreEqual(4, wall.GatePatch!.Length);
        Assert.IsTrue(wall.Light!.All(l => l.Count == 1), "the red light by a gate is a glow, kept");
        Assert.AreNotEqual(wall.Light![0][0].X, wall.Light![1][0].X, "one frame per way");
    }

    [TestMethod]
    public void AVariationsShadowIsShared()
    {
        var wall = Load().Find("stone-wall")!.Wall!;
        var seen = new HashSet<int>();
        for (int x = 0; x < 40; x++)
        {
            var layers = wall.Picture(L | R, x, 0)!;
            var shadow = layers.Single(l => l.Shadow);
            Assert.AreEqual(0, shadow.X, "repeat_count: every variation has the one shadow");
            seen.Add(layers.First(l => !l.Shadow).X);
        }
        Assert.IsTrue(seen.Count > 1, "variations differ along a row");
    }

    [TestMethod]
    public void AVariationIsTheSameForTheSameTile()
    {
        for (int x = -20; x < 20; x++)
            for (int y = -20; y < 20; y++)
            {
                int v = WallArt.Variation(x, y, 5);
                Assert.IsTrue(v is >= 0 and < 5);
                Assert.AreEqual(v, WallArt.Variation(x, y, 5));
            }
        Assert.AreEqual(0, WallArt.Variation(4, 9, 1));
    }

    [TestMethod]
    public void AGateReplacesAWallAsAnIronChestAWoodenOne()
    {
        var p = Load();
        Assert.AreEqual("wall", p.Find("gate")!.FastReplace);
        Assert.AreEqual("wall", p.Find("stone-wall")!.FastReplace);
        Assert.AreEqual(p.Find("wooden-chest")!.FastReplace, p.Find("iron-chest")!.FastReplace);
        Assert.AreEqual(p.Find("transport-belt")!.FastReplace, p.Find("fast-transport-belt")!.FastReplace);
        Assert.AreNotEqual(p.Find("pipe")!.FastReplace, p.Find("wooden-chest")!.FastReplace, "a chest on a pipe is in the way");
    }

    [TestMethod]
    public void AGateStandsInTheWallItsDirectionRunsAlong()
    {
        var gate = Load().Find("gate")!.Gate!;
        Assert.IsNotNull(gate);
        Assert.IsNotNull(gate.WallPatch);
        Assert.AreNotEqual(gate.Vertical[0].File, gate.Horizontal[0].File);
        Assert.IsTrue(GateArt.Upright(0) && GateArt.Upright(8), "north and south: in a wall running up and down");
        Assert.IsFalse(GateArt.Upright(4) || GateArt.Upright(12));
    }
}
