using System.Text.Json;
using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>
/// How a vehicle stands on track (docs/m5-plan.md §5, stage B), from the probe's drive round its loop (§3.1 item 2):
/// each sample's two joints, <c>joint_distance</c> apart along its orientation, should lie on the track's centre line,
/// the body at their midpoint. The track is the loop exported with the train (<c>train-straight</c>).
/// </summary>
[TestClass]
public sealed class RollingStockProbeTests
{
    private const string Results = @"C:\My\factorio\game-reference\rails\results.txt";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void VehiclesStandWithBothJointsOnTheTrack()
    {
        if (!File.Exists(Results)) Assert.Inconclusive("No probe results at " + Results);
        var lines = File.ReadAllLines(Results);
        string bp = lines.First(l => l.StartsWith("BP train-straight ", StringComparison.Ordinal))["BP train-straight ".Length..];
        var blueprint = new Format.Blueprint((JsonObject)BlueprintString.Decode(bp)["blueprint"]!);
        var pieces = blueprint.Entities
            .Select(e => Rails.ShapeOf(e.Name) is { } s ? new RailPiece(s.Shape, s.Elevated, e.Direction, e.X, e.Y) : (RailPiece?)null)
            .OfType<RailPiece>().ToList();
        double Track(double x, double y) => pieces.Min(p => Math.Abs(p.X - x) < 8 && Math.Abs(p.Y - y) < 8 ? Rails.DistanceTo(p, x, y) : double.PositiveInfinity);

        var joints = new List<double>();
        var centres = new List<double>();
        foreach (var line in lines.Where(l => l.StartsWith("DRV ", StringComparison.Ordinal)))
        {
            using var doc = JsonDocument.Parse(line[4..]);
            var r = doc.RootElement;
            double x = r.GetProperty("x").GetDouble(), y = r.GetProperty("y").GetDouble(), o = r.GetProperty("o").GetDouble();
            double hx = Math.Sin(2 * Math.PI * o), hy = -Math.Cos(2 * Math.PI * o);
            joints.Add(Math.Max(Track(x + 2 * hx, y + 2 * hy), Track(x - 2 * hx, y - 2 * hy)));
            centres.Add(Track(x, y));
        }
        static string Stats(List<double> v)
        {
            var s = v.Order().ToList();
            return $"median {s[s.Count / 2]:0.000}, 99% {s[(int)(s.Count * 0.99)]:0.000}, max {s[^1]:0.000}";
        }
        TestContext.WriteLine($"{joints.Count} samples on {pieces.Count} pieces");
        TestContext.WriteLine("joints off the centre line: " + Stats(joints));
        TestContext.WriteLine("centre off the centre line: " + Stats(centres));
        File.WriteAllLines(Path.Combine(Path.GetTempPath(), "bpd-rolling-stock.txt"),
            [$"{joints.Count} samples", "joints: " + Stats(joints), "centre: " + Stats(centres)]);
    }

    [TestMethod]
    public void OnCurvesTheJointsStayOnTheTrack()
    {
        if (!File.Exists(Results)) Assert.Inconclusive("No probe results at " + Results);
        // The curve the snap cases stood on (their names give each piece; "+0" asks at its position), with straights
        // run out from its open ends.
        var pieces = new List<RailPiece>
        {
            new(RailShape.CurvedA, false, 12, 30, 149), new(RailShape.CurvedB, false, 12, 25, 151),
            new(RailShape.CurvedB, false, 2, 21, 155), new(RailShape.CurvedA, false, 2, 19, 160),
        };
        var counts = new Dictionary<(long, long), int>();
        foreach (var e in pieces.SelectMany(Rails.Ends)) counts[((long)Math.Round(e.X * 2), (long)Math.Round(e.Y * 2))] = counts.GetValueOrDefault(((long)Math.Round(e.X * 2), (long)Math.Round(e.Y * 2))) + 1;
        foreach (var open in pieces.SelectMany(Rails.Ends).Where(e => counts[((long)Math.Round(e.X * 2), (long)Math.Round(e.Y * 2))] == 1).ToList())
        {
            var at = open;
            for (int k = 0; k < 4; k++)
            {
                var next = Rails.Extensions(at, ramps: false).Single(x => x.Piece.Shape == RailShape.Straight);
                pieces.Add(next.Piece);
                at = next.Goal;
            }
        }
        double Track(double x, double y) => pieces.Min(p => Rails.DistanceTo(p, x, y));
        var report = new List<string>();
        double worstJoint = 0, worstCentre = 0;
        foreach (var line in File.ReadLines(Results).Where(l => l.StartsWith("SNAP {\"case\":\"curve", StringComparison.Ordinal)))
        {
            using var doc = JsonDocument.Parse(line[5..]);
            var r = doc.RootElement;
            if (r.GetProperty("asked_orientation").GetDouble() != 0) continue; // the same answer for every asked orientation
            var pos = r.GetProperty("position");
            double x = pos.GetProperty("x").GetDouble(), y = pos.GetProperty("y").GetDouble(), o = r.GetProperty("orientation").GetDouble();
            double hx = Math.Sin(2 * Math.PI * o), hy = -Math.Cos(2 * Math.PI * o);
            double j = Math.Max(Track(x + 2 * hx, y + 2 * hy), Track(x - 2 * hx, y - 2 * hy)), c = Track(x, y);
            worstJoint = Math.Max(worstJoint, j);
            worstCentre = Math.Max(worstCentre, c);
            report.Add($"{r.GetProperty("case").GetString(),-30} ({x:0.###}, {y:0.###}) o {o:0.0000}: joints {j:0.000} off, centre {c:0.000} off");
        }
        report.Add($"worst: joints {worstJoint:0.000}, centre {worstCentre:0.000}");
        foreach (var l in report) TestContext.WriteLine(l);
        File.WriteAllLines(Path.Combine(Path.GetTempPath(), "bpd-rolling-stock-curves.txt"), report);
    }

    /// <summary>The train session's blueprint (B7, items 1, 10 and 11), saved from the game into the library.</summary>
    private const string Session = @"C:\My\factorio\blueprints\train-test.txt";

    [TestMethod]
    public void InTheSessionEveryVehicleStandsOnTheTrack()
    {
        if (!File.Exists(Session)) Assert.Inconclusive("No session blueprint at " + Session);
        var blueprint = new Format.Blueprint((JsonObject)BlueprintString.Decode(File.ReadAllText(Session).Trim())["blueprint"]!);
        var pieces = blueprint.Entities
            .Select(e => Rails.ShapeOf(e.Name) is { } s ? new RailPiece(s.Shape, s.Elevated, e.Direction, e.X, e.Y) : (RailPiece?)null)
            .OfType<RailPiece>().ToList();
        double Track(double x, double y) => pieces.Min(p => Math.Abs(p.X - x) < 8 && Math.Abs(p.Y - y) < 8 ? Rails.DistanceTo(p, x, y) : double.PositiveInfinity);
        var report = new List<string>();
        double worstJoint = 0, worstCentre = 0;
        foreach (var e in blueprint.Entities.Where(e => e.Json["orientation"] is not null))
        {
            double x = e.X, y = e.Y, o = (double)e.Json["orientation"]!;
            double hx = Math.Sin(2 * Math.PI * o), hy = -Math.Cos(2 * Math.PI * o);
            double j = Math.Max(Track(x + 2 * hx, y + 2 * hy), Track(x - 2 * hx, y - 2 * hy)), c = Track(x, y);
            worstJoint = Math.Max(worstJoint, j);
            worstCentre = Math.Max(worstCentre, c);
            report.Add($"{e.Name,-16} ({x:0.###}, {y:0.###}) o {o:0.0000}: joints {j:0.000} off, centre {c:0.000} off");
        }
        report.Add($"worst: joints {worstJoint:0.000}, centre {worstCentre:0.000}");
        foreach (var l in report) TestContext.WriteLine(l);
        File.WriteAllLines(Path.Combine(Path.GetTempPath(), "bpd-rolling-stock-session.txt"), report);
    }
}
