namespace Blueprint.GameData.Tests;

/// <summary>
/// Elevated rails drawn (docs/m5-plan.md §7 D2): supports by direction mod 8, fences, ramps' pictures, elevated signals
/// 3 tiles up, and signal spots by layer (a ramp's ends on their own layers).
/// </summary>
[TestClass]
public sealed class ElevatedArtTests
{
    private static Prototypes? _prototypes;

    [ClassInitialize]
    public static void Load(TestContext _)
    {
        if (Prototypes.DefaultDumpPath is { } dump) _prototypes = Prototypes.Load(dump);
    }

    private static EntityInfo Info(string name) =>
        (_prototypes ?? throw new AssertInconclusiveException("No prototype dump.")).Find(name)
        ?? throw new AssertInconclusiveException(name + " is not in the dump (no elevated rails?)");

    [TestMethod]
    public void ASupportShowsItsDirectionModEight()
    {
        var art = Info("rail-support").Support ?? throw new AssertFailedException("no support art");
        for (int d = 0; d < 8; d++)
        {
            Assert.AreEqual(art.Picture(d)[0], art.Picture(d + 8)[0], $"direction {d}");
            if (d > 0) Assert.AreNotEqual(art.Picture(0)[0], art.Picture(d)[0], $"direction {d} shows frame 0");
        }
        Assert.IsTrue(art.Picture(0).Any(l => l.Shadow), "the support's shadow");
    }

    [TestMethod]
    public void StraightsTakeSectionsAndCurvesRailings()
    {
        var straight = Info("elevated-straight-rail").Rail!;
        Assert.IsNotNull(straight.Section(4), "a straight's section (the second end set)");
        var curve = Info("elevated-curved-rail-a").Rail!;
        Assert.IsNotNull(curve.Railings(0), "a curve's railings");
        Assert.IsNull(Info("straight-rail").Rail!.Section(4), "ground track has no fence");
        Assert.IsNotNull(Info("rail-ramp").Rail?.Picture(0, 0, 0), "a ramp is drawn with its pictures");
        Assert.IsNotNull(Info("rail-ramp").Rail!.Railings(0), "a ramp's railings");
    }

    [TestMethod]
    public void ElevatedSignalsStandThreeTilesUp()
    {
        var ground = Info("rail-signal").Signal!;
        var elevated = ground.Elevated ?? throw new AssertFailedException("no elevated set");
        var post = elevated.Layers(4, 0.5, 0.5, null, wired: false).First(l => !l.Shadow);
        Assert.IsTrue(post.ShiftY < -2.5, $"the elevated post's shift {post.ShiftY}");
        Assert.IsTrue(elevated.SelectionShift(0).Y < -2.5, "the selection box moves up with it");
        var chain = Info("rail-chain-signal").Signal!.Elevated!;
        int withPlate = chain.Layers(4, 0.5, 0.5, SignalArt.Straight, wired: false).Count;
        int without = chain.Layers(4, 0.5, 0.5, null, wired: false).Count;
        Assert.IsTrue(withPlate >= without + 2, "the chain signal's plate and upper rail piece at a spot");
    }

    [TestMethod]
    public void ARampsSpotsGoByTheirEndsLayer()
    {
        var ramp = new RailPiece(RailShape.Ramp, false, 4, 0, 0);
        var spots = SignalArt.SpotTurns([ramp]);
        var ends = Rails.Ends(ramp);
        for (int end = 0; end < 2; end++)
            foreach (var spot in Rails.SignalSpots(ramp, end))
            {
                Assert.IsTrue(spots.ContainsKey(SignalArt.SpotKey(spot.X, spot.Y, spot.Direction, ends[end].Elevated)), $"end {end}'s spot");
                Assert.IsFalse(spots.ContainsKey(SignalArt.SpotKey(spot.X, spot.Y, spot.Direction, !ends[end].Elevated)), $"end {end} on the other layer");
            }
        var raised = new RailPiece(RailShape.Straight, true, 4, 1, 1);
        foreach (var key in SignalArt.SpotTurns([raised]).Keys) Assert.IsTrue(key.Direction >= 16, "an elevated piece's spots are elevated");
    }
}
