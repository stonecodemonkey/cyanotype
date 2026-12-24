namespace Blueprint.GameData.Tests;

/// <summary>
/// Support reach and where a support in hand lands (docs/m5-plan.md §7 D3, D4), held to the D7 readings: one holder
/// reaches the piece's farther end along the track, 11 from a support's joint and 9 from a ramp's elevated end.
/// </summary>
[TestClass]
public sealed class RailReachTests
{
    private const double Support = 11, Ramp = 9;

    /// <summary>Elevated straights running east from the joint at x 0, each 2 long.</summary>
    private static List<RailPiece> East(int count)
    {
        var (x, y) = Rails.Snap(RailShape.Straight, 4, 1, 1);
        var first = new RailPiece(RailShape.Straight, true, 4, x, y);
        var ends = Rails.Ends(first);
        var west = ends.OrderBy(e => e.X).First();
        first = first with { X = first.X - west.X, Y = first.Y };
        var run = new List<RailPiece> { first };
        while (run.Count < count)
        {
            var end = Rails.Ends(run[^1]).OrderBy(e => e.X).Last();
            run.Add(Rails.Extensions(end, ramps: false).First(x => x.Piece.Shape == RailShape.Straight).Piece);
        }
        return run;
    }

    private static double JointY => Rails.Ends(East(1)[0])[0].Y;

    [TestMethod]
    public void OneSupportHoldsTheStraightToElevenTiles()
    {
        var run = East(6); // ends at 2, 4, ... 12
        var holders = RailReach.Holders(run, [(0, JointY)], Support, Ramp);
        Assert.AreEqual(1, holders.Count);
        var unheld = RailReach.Unheld([], holders, run);
        CollectionAssert.AreEqual(new[] { 5 }, unheld, "the piece ending 10 is held, the one ending 12 not");
    }

    [TestMethod]
    public void TwoSupportsHoldAsOneHolderEach()
    {
        // 20 apart: every piece held. 22 apart: the middle piece (each end 10 from one, 12 from the other) is not.
        // 24 apart: the two middle pieces are not (reading (a), not (b)).
        foreach (var (apart, expected) in new[] { (20, Array.Empty<int>()), (22, new[] { 5 }), (24, new[] { 5, 6 }) })
        {
            var run = East(apart / 2);
            var holders = RailReach.Holders(run, [(0, JointY), (apart, JointY)], Support, Ramp);
            CollectionAssert.AreEqual(expected, RailReach.Unheld([], holders, run), $"{apart} apart");
        }
    }

    [TestMethod]
    public void ASupportOffAJointHoldsNothing()
    {
        var run = East(2);
        Assert.AreEqual(0, RailReach.Holders(run, [(1, JointY)], Support, Ramp).Count);
        Assert.AreEqual(2, RailReach.Unheld([], [], run).Count);
    }

    [TestMethod]
    public void ARampHoldsNineFromItsElevatedEnd()
    {
        var ramp = Rails.Extensions(new RailEnd(0, JointY, 12, false)).First(x => x.Piece.Shape == RailShape.Ramp);
        Assert.IsTrue(ramp.Goal.Elevated, "up from the ground");
        var top = ramp.Goal;
        var run = new List<RailPiece>();
        var end = top;
        for (int i = 0; i < 5; i++)
        {
            var next = Rails.Extensions(end, ramps: false).First(x => x.Piece.Shape == RailShape.Straight);
            run.Add(next.Piece);
            end = next.Goal;
        }
        var holders = RailReach.Holders([ramp.Piece], [], Support, Ramp);
        Assert.AreEqual(1, holders.Count);
        CollectionAssert.AreEqual(new[] { 4 }, RailReach.Unheld([ramp.Piece], holders, run), "8 allowed, 10 refused");
    }

    [TestMethod]
    public void ASupportLandsOnTheNearestJointFacingItsDirectionModEight()
    {
        var run = East(3);
        double y = JointY;
        Assert.AreEqual((2.0, y, 4), RailReach.SupportSpot(run, 2.9, y + 0.5, 3));
        Assert.AreEqual((4.0, y, 4), RailReach.SupportSpot(run, 3.2, y, 3), "under a piece's middle: the nearer joint");
        Assert.IsNull(RailReach.SupportSpot(run, 2, y + 4, 3), "away from every joint it stays where it is put");
        Assert.IsNull(RailReach.SupportSpot(run.Select(p => p with { Elevated = false }), 2, y, 3), "ground track has no joints for it");
    }
}
