using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>How vehicles stand on track and are drawn (m5-plan §5 B2, B3).</summary>
[TestClass]
public sealed class TrainTrackTests
{
    private const string Session = @"C:\My\factorio\blueprints\train-test.txt";

    private static IEnumerable<RailPiece> Straight(double y, double x0, double x1)
    {
        for (double x = x0; x <= x1; x += 2) yield return new RailPiece(RailShape.Straight, false, 4, x, y);
    }

    [TestMethod]
    public void OnStraightTrackAVehicleStandsWhereTheCursorIs()
    {
        var track = new TrainTrack(Straight(1, 1, 41));
        var at = track.Nearest(10.5, 1.4, 2)!.Value;
        var stand = track.Stand(at, TrainTrack.WayFor(at, 0.25), 4)!.Value;
        Assert.AreEqual(10.5, stand.X, 1e-9);
        Assert.AreEqual(1, stand.Y, 1e-9);
        Assert.AreEqual(0.25, stand.Orientation, 1e-9);
        var west = track.Stand(at, TrainTrack.WayFor(at, 0.75), 4)!.Value;
        Assert.AreEqual(0.75, west.Orientation, 1e-9);
    }

    [TestMethod]
    public void WhereTheTrackRunsOutThereIsNoStand()
    {
        var track = new TrainTrack(Straight(1, 1, 9)); // x 0 to 10
        Assert.IsNotNull(track.Stand(track.Nearest(2, 1, 1)!.Value, 1, 4));
        Assert.IsNull(track.Stand(track.Nearest(1.5, 1, 1)!.Value, 1, 4));
        Assert.IsNull(track.Nearest(5, 4, 2), "beyond reach");
    }

    [TestMethod]
    public void AWalkCrossesFromPieceToPiece()
    {
        var track = new TrainTrack(Straight(1, 1, 41));
        var at = track.Nearest(3, 1, 1)!.Value;
        var p = track.Walk(at, 21, TrainTrack.WayFor(at, 0.25))!.Value;
        Assert.AreEqual(24, p.X, 1e-6);
        Assert.IsNull(track.Walk(at, 50, 1));
    }

    [TestMethod]
    public void TheSessionsVehiclesStandWhereTheGamePutThem()
    {
        if (!File.Exists(Session)) { Assert.Inconclusive("No session blueprint at " + Session); return; }
        var bp = BlueprintFile.Decode(File.ReadAllText(Session).Trim()).Blueprints[0].Blueprint;
        var track = new TrainTrack(bp.Entities
            .Select(e => Rails.ShapeOf(e.Name) is { } s ? new RailPiece(s.Shape, s.Elevated, e.Direction, e.X, e.Y) : (RailPiece?)null)
            .OfType<RailPiece>());
        int curved = 0;
        foreach (var e in bp.Entities.Where(e => e.Orientation is not null))
        {
            var at = track.Nearest(e.X, e.Y, 1)!.Value;
            var stand = track.Stand(at, TrainTrack.WayFor(at, e.Orientation!.Value), 4)!.Value;
            double off = Math.Sqrt((stand.X - e.X) * (stand.X - e.X) + (stand.Y - e.Y) * (stand.Y - e.Y));
            double turn = Math.Abs(Math.IEEERemainder(stand.Orientation - e.Orientation!.Value, 1));
            Assert.IsTrue(off <= 0.25, $"{e.Name} at {e.X},{e.Y}: {off:0.000} off");
            Assert.IsTrue(turn <= 0.02, $"{e.Name} at {e.X},{e.Y}: turned {turn:0.0000} off");
            if (e.Orientation % 0.25 != 0) curved++;
        }
        Assert.IsTrue(curved >= 4, "the curve cases are in it");
    }

    [TestMethod]
    public void ADiagonalTrainShowsTheFrameTheGameDraws()
    {
        // The probe's diagonal locomotive (o = 0.125) best matches frame 25 of 256 in the game's screenshot.
        Assert.AreEqual(25, (int)Math.Round(RollingStockArt.Project(0.125) * 256));
        Assert.AreEqual(64, (int)Math.Round(RollingStockArt.Project(0.25) * 256));
        Assert.AreEqual(0, (int)Math.Round(RollingStockArt.Project(0) * 256));
    }

    [TestMethod]
    [DataRow("locomotive", 0.0, 0.0, 0.0)]
    [DataRow("locomotive", 0.125, -0.25, -0.25)]
    [DataRow("cargo-wagon", 0.25, 0.0, -0.5)]
    [DataRow("cargo-wagon", 0.5, 0.0, 0.297)]
    [DataRow("fluid-wagon", 0.125, -0.398, -0.102)]
    [DataRow("fluid-wagon", 0.875, 0.398, -0.102)]
    public void SelectionBoxesAsTheGameReadsThem(string type, double o, double x, double y)
    {
        var (ox, oy) = RollingStockArt.SelectionOffset(type, o);
        Assert.AreEqual(x, ox, 1e-9);
        Assert.AreEqual(y, oy, 1e-9);
    }

    [TestMethod]
    public void OverlapsAreTurned()
    {
        var box = new Box(-0.6, -2.6, 0.6, 2.6);
        var a = RollingStockArt.Corners(box, 0, 0, 0.25);
        Assert.IsTrue(RollingStockArt.Overlap(a, RollingStockArt.Corners(box, 5, 0, 0.25)));
        Assert.IsFalse(RollingStockArt.Overlap(a, RollingStockArt.Corners(box, 7, 0, 0.25)), "joined, 7 apart");
        Assert.IsFalse(RollingStockArt.Overlap(a, RollingStockArt.Corners(box, 0, 2, 0.25)), "the next track over");
    }
}
