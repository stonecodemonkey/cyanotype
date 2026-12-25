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

    // D6, D8 step 5: both layers and ramps. A ramp at (0, 1) facing east (direction 4) runs from the ground at x -8 up to
    // elevated track at x 8, as in the game's ramp shots.
    private static IEnumerable<RailPiece> RampRun()
    {
        for (double x = -15; x <= -9; x += 2) yield return new RailPiece(RailShape.Straight, false, 4, x, 1);
        yield return new RailPiece(RailShape.Ramp, false, 4, 0, 1);
        for (double x = 9; x <= 15; x += 2) yield return new RailPiece(RailShape.Straight, true, 4, x, 1);
    }

    [TestMethod]
    public void AlongARampTheHeightFollowsTheGamesReadings()
    {
        var track = new TrainTrack(RampRun());
        foreach (var (offset, height, slope) in new[] { (-6.0, 0.160, 0.080), (-2.0, 0.892, 0.271), (0.0, 1.5, 0.297), (4.0, 2.575, 0.192), (8.0, 2.981, 0.0094) })
        {
            var p = track.PointUnder(offset, 1, 0.25, 0.5)!.Value;
            Assert.AreEqual(TrackLevel.Ramp, track.LevelOf(p), $"at {offset}");
            Assert.AreEqual(height, track.HeightAt(p), 0.01, $"height at {offset}");
            Assert.AreEqual(slope, Math.Abs(track.SlopeAt(p)), 0.01, $"slope at {offset}");
        }
        Assert.AreEqual(0, track.HeightAt(track.PointUnder(-12, 1, 0.25, 0.5)!.Value));
        Assert.AreEqual(3, track.HeightAt(track.PointUnder(12, 1, 0.25, 0.5)!.Value));
    }

    [TestMethod]
    public void AWalkRunsFromTheGroundOverARampOntoElevatedTrack()
    {
        var track = new TrainTrack(RampRun());
        var at = track.Nearest(-12, 1, 0.5)!.Value;
        var p = track.Walk(at, 24, TrainTrack.WayFor(at, 0.25))!.Value;
        Assert.AreEqual(12, p.X, 0.05);
        Assert.AreEqual(TrackLevel.Elevated, track.LevelOf(p));
        Assert.IsNotNull(track.Stand(track.Nearest(0, 1, 0.5)!.Value, 1, 4), "a vehicle stands on the ramp");
    }

    [TestMethod]
    public void TheLayersMeetOnlyAtARamp()
    {
        // ground track ends at x 10 where elevated track begins, at the same place: no way across
        var pieces = Straight(1, 1, 9).Concat(Enumerable.Range(0, 4).Select(i => new RailPiece(RailShape.Straight, true, 4, 11 + 2 * i, 1)));
        var track = new TrainTrack(pieces);
        var at = track.Nearest(5, 1, 0.5, TrackLevel.Ground)!.Value;
        Assert.IsNull(track.Walk(at, 8, TrainTrack.WayFor(at, 0.25)), "the ground track runs out at 10");
    }

    [TestMethod]
    public void AVehicleStandsOnTheTrackRunningItsWay()
    {
        // ground and elevated track along y 1, and elevated track crossing north-south at x 21
        var pieces = Straight(1, 1, 41).Concat(Straight(1, 1, 41).Select(p => p with { Elevated = true }))
            .Concat(Enumerable.Range(0, 10).Select(i => new RailPiece(RailShape.Straight, true, 0, 21, -9 + 2 * i)));
        var track = new TrainTrack(pieces);
        Assert.AreEqual(TrackLevel.Elevated, track.LevelOf(track.PointUnder(10, 1, 0.25, 0.5)!.Value), "elevated first");
        Assert.AreEqual(TrackLevel.Ground, track.LevelOf(track.PointUnder(10, 1, 0.25, 0.5, elevatedTaken: true)!.Value), "the second goes under");
        var crossing = track.PointUnder(21, 1, 0.25, 0.5)!.Value;
        Assert.AreEqual(0, crossing.Hy, 1e-9, "running east, on the track that runs east");
        Assert.AreEqual(TrackLevel.Ground, track.LevelOf(track.NearestOn(30, 1, 0.5, TrackLevel.Ground)!.Value));
        Assert.IsTrue(TrainTrack.Meet(TrackLevel.Ramp, TrackLevel.Ground));
        Assert.IsFalse(TrainTrack.Meet(TrackLevel.Elevated, TrackLevel.Ground));
    }

    [TestMethod]
    public void OnARampTheSlopedFrameFollowsTheApparentAngle()
    {
        // 40 frames a heading, the 20th level; atan(rise x sqrt 2) in 1.25 degree steps (fitted to the game's shots)
        var frames = Enumerable.Range(0, 160).Select(i => new SpriteLayer($"f{i}", 0, 0, 1, 1, 0, 0, 1, false, Tint.White, false)).ToArray();
        var layer = new RotatedLayer(160, false, frames);
        var art = new RollingStockArt(4, 3, new Box(-0.6, -2.4, 0.6, 2.4), Tint.White, true, null, null, null, null, null, 0, false, false, 0) { SlopeStep = 1.25 };
        Assert.AreEqual("f60", art.SlopedFrame(layer, 0.25, 0).File, "east, level");
        Assert.AreEqual("f55", art.SlopedFrame(layer, 0.25, 0.080).File, "east, climbing");
        Assert.AreEqual("f43", art.SlopedFrame(layer, 0.25, 0.271).File);
        Assert.AreEqual("f145", art.SlopedFrame(layer, 0.75, -0.080).File, "west, going down");
        Assert.AreEqual("f157", art.SlopedFrame(layer, 0.75, -0.271).File);
        var wagon = new RotatedLayer(80, true, frames[..80]);
        Assert.AreEqual("f55", art.SlopedFrame(wagon, 0.75, -0.080).File, "a wagon looks the same from either end: west going down is east climbing");
    }
}
