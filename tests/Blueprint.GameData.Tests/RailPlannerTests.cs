using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>
/// The planner's search (docs/m5-plan.md §4 A4): the game's costs, the user's own planner-made shapes found again from
/// their two ends, and the spec's drag cases giving the shapes they name.
/// </summary>
[TestClass]
public sealed class RailPlannerTests
{
    private const string TrainStuff = @"C:\My\factorio\blueprints\Train Stuff";

    [TestMethod]
    public void CostsComeFromTheDump()
    {
        string dump = Prototypes.DefaultDumpPath ?? throw new AssertInconclusiveException("No prototype dump");
        var costs = Prototypes.Load(dump).RailCosts;
        foreach (var shape in Enum.GetValues<RailShape>())
        {
            Assert.AreEqual(RailCosts.Default.Penalty[shape], costs.Penalty[shape], shape + " penalty");
            Assert.AreEqual(RailCosts.Default.GoalPenalty[shape], costs.GoalPenalty[shape], shape + " goal penalty");
        }
    }

    /// <summary>Each reference shape, walked from one open end: the search finds the same pieces between its first piece and its other end.</summary>
    [TestMethod]
    [DataRow("MIN-RADIUS (game).txt")]
    [DataRow("MIN-RADIUS.txt")]
    [DataRow("MinS.txt")]
    [DataRow("Off-Ramp.txt")]
    [DataRow("On-Ramp.txt")]
    public void FindsTheUsersShapes(string file)
    {
        string path = Path.Combine(TrainStuff, file);
        if (!File.Exists(path)) Assert.Inconclusive("No blueprint at " + path);
        var bp = new Format.Blueprint((JsonObject)BlueprintString.Decode(File.ReadAllText(path))["blueprint"]!);
        var pieces = bp.Entities.Where(e => Rails.ShapeOf(e.Name) is not null)
            .Select(e => { var s = Rails.ShapeOf(e.Name)!.Value; return new RailPiece(s.Shape, s.Elevated, e.Direction, e.X, e.Y); }).ToList();
        var chain = Walk(pieces);
        Assert.AreEqual(pieces.Count, chain.Count, "the pieces don't make one path");
        // From the far end of the first piece to the open end of the last: the pieces in between and the last.
        var start = chain[0].Out;
        var goal = chain[^1].Out;
        var plan = RailPlanner.PlanTo(start, goal, 200);
        Assert.IsNotNull(plan, "no plan");
        string expected = string.Join(", ", chain.Skip(1).Select(c => $"{c.Piece.Shape} {c.Piece.Direction} {c.Piece.X},{c.Piece.Y}"));
        string got = string.Join(", ", plan.Pieces.Select(p => $"{p.Shape} {p.Direction} {p.X},{p.Y}"));
        Assert.AreEqual(expected, got);
    }

    /// <summary>The pieces in path order from an open end, each with the end it leaves by.</summary>
    private static List<(RailPiece Piece, RailEnd Out)> Walk(List<RailPiece> pieces)
    {
        var ends = pieces.SelectMany(p => Rails.Ends(p).Select(e => (Piece: p, End: e))).ToList();
        bool Joined((RailPiece Piece, RailEnd End) a) => ends.Any(b => b.Piece != a.Piece && b.End.SamePlace(a.End));
        var first = ends.First(e => !Joined(e));
        var result = new List<(RailPiece, RailEnd)>();
        var piece = first.Piece;
        var inEnd = first.End;
        while (true)
        {
            var outEnd = Rails.Ends(piece).First(e => !e.SamePlace(inEnd));
            result.Add((piece, outEnd));
            var next = ends.FirstOrDefault(b => b.Piece != piece && b.End.SamePlace(outEnd));
            if (next.Piece == default || result.Any(r => r.Item1 == next.Piece)) break;
            piece = next.Piece;
            inEnd = next.End;
        }
        return result;
    }

    // The spec's drag cases (A4 table): a start piece and the cursor's offset from its centre.
    private static RailPlan Drag(RailShape shape, int dir, double cx, double cy, double dx, double dy, double maxLength = 200)
    {
        var start = new RailPiece(shape, false, dir, cx, cy);
        // the end dragged from leads out in the start piece's own direction: east for 4, north-east for 2
        var end = Rails.Ends(start).Single(e => e.Direction == dir);
        return RailPlanner.Plan(end, cx + dx, cy + dy, maxLength);
    }

    private static string Shapes(RailPlan p) => string.Join(" ", p.Pieces.Select(x => x.Shape switch
    {
        RailShape.Straight => x.Direction is 0 or 4 ? "S" : "D",
        RailShape.HalfDiagonal => "H",
        RailShape.CurvedA => "A",
        RailShape.CurvedB => "B",
        _ => "R",
    }));

    [TestMethod]
    public void DragCasesGiveTheirShapes()
    {
        var log = new List<string>();
        void Case(string name, RailPlan p, string? expectBend)
        {
            string s = Shapes(p);
            log.Add($"{name}: {s} (miss {p.Miss:0.##}, length {p.Length:0.#})");
            Assert.IsTrue(p.Miss <= RailPlanner.Reach, $"{name} doesn't reach the cursor: {s}");
            // Only the cases with a reference shape (A4's table) are held to it; the others are the drag session's to settle.
            if (expectBend is not null) Assert.IsTrue(s.Contains(expectBend, StringComparison.Ordinal), $"{name}: expected {expectBend} in {s}");
        }
        Case("1 90° left", Drag(RailShape.Straight, 4, 1, 1, 14, -14), "A B B A");
        Case("2 90° right", Drag(RailShape.Straight, 4, 1, 1, 14, 14), "A B B A");
        Case("3 wider 90° left", Drag(RailShape.Straight, 4, 1, 1, 20, -20), null);
        Case("4 45° left", Drag(RailShape.Straight, 4, 1, 1, 16, -8), null);
        Case("5 45° S-bend", Drag(RailShape.Straight, 4, 1, 1, 26, -10), null);
        Case("6 shallow lane change", Drag(RailShape.Straight, 4, 1, 1, 22, -6), null);
        Case("7 straight on", Drag(RailShape.Straight, 4, 1, 1, 20, 0), "S S S");
        Case("8 back towards the start", Drag(RailShape.Straight, 4, 1, 1, -10, -6), null);
        Case("9 diagonal to north", Drag(RailShape.Straight, 2, 0, 0, 8, -20), null);
        Case("10 diagonal on", Drag(RailShape.Straight, 2, 0, 0, 16, -16), "D D D");
        Console.WriteLine(string.Join("\n", log));
    }

    [TestMethod]
    public void ShortLimitStopsShort()
    {
        // The normal planner's 22.5 tiles: a long straight drag ends at the limit, nearest the cursor.
        var p = Drag(RailShape.Straight, 4, 1, 1, 60, 0, maxLength: 22.5);
        Assert.IsTrue(p.Length <= 22.5);
        Assert.AreEqual(11, p.Pieces.Count);
    }

    [TestMethod]
    [DataRow(60.0, 0.0)]
    [DataRow(40.0, 40.0)]
    [DataRow(-30.0, 50.0)]
    [DataRow(70.0, -20.0)]
    [DataRow(300.0, 40.0)]
    [DataRow(-150.0, 250.0)]
    [DataRow(500.0, 500.0)]
    [DoNotParallelize] // timed: run alone, after the tests that run side by side
    public void GhostPlannerIsQuickEnoughToFollowTheCursor(double x, double y)
    {
        // The ghost replans on every mouse move and pan frame, and Shift has no length limit (as far as the view
        // is panned): a long plan must come back quickly (700 tiles away takes about 55 ms).
        Drag(RailShape.Straight, 4, 1, 1, x, y, maxLength: 5000); // warm up
        // The best of five, so the other tests running beside it don't decide the answer.
        long best = long.MaxValue;
        RailPlan p = null!;
        for (int run = 0; run < 5; run++)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            p = Drag(RailShape.Straight, 4, 1, 1, x, y, maxLength: 5000);
            best = Math.Min(best, watch.ElapsedMilliseconds);
        }
        Assert.IsTrue(p.Pieces.Count > 0);
        Assert.IsTrue(best < 150, $"took {best} ms, miss {p.Miss:0.0}");
    }

    [TestMethod]
    [DataRow(12.0, 8.0)]
    [DataRow(20.0, -6.0)]
    [DataRow(16.0, 16.0)]
    public void ClosesAGapToAnOpenEndLinedUp(double dx, double dy)
    {
        // Two runs heading east, one ahead and to the side of the other, facing each other: the planner's path from
        // one open end must arrive at the other exactly, lined up with it (the designer's join, the user 2026-12-24).
        var from = new RailPiece(RailShape.Straight, false, 4, 1, 1);
        var start = Rails.Ends(from).Single(e => e.Direction == 4);
        var other = new RailPiece(RailShape.Straight, false, 4, 1 + dx * 2, 1 + dy * 2);
        var open = Rails.Ends(other).Single(e => e.Direction == 12); // its west end, facing back toward the first run
        var plan = RailPlanner.PlanTo(start, open.Reversed, 200);
        Assert.IsNotNull(plan, "no path closes the gap");
        Assert.IsTrue(plan.End.SamePlace(open) && plan.End.Direction == open.Reversed.Direction);
        // Joined: the last piece's end meets the other run's end, facing back along it.
        var last = Rails.Ends(plan.Pieces[^1]);
        Assert.IsTrue(last.Any(e => e.SamePlace(open) && e.Direction == open.Reversed.Direction));
    }

    [TestMethod]
    public void JoinsARunInTheMiddleAsASwitch()
    {
        // A run heading east along y = 1; a start below it heading east too, 8 tiles down. Aimed at a joint in the
        // middle of the run, the path arrives at that joint heading east: a switch onto the run.
        var start = Rails.Ends(new RailPiece(RailShape.Straight, false, 4, 1, 17)).Single(e => e.Direction == 4);
        var run = Enumerable.Range(0, 20).Select(k => new RailPiece(RailShape.Straight, false, 4, 1 + 2 * k, 1)).ToList();
        var joint = Rails.Ends(run[12]).Single(e => e.Direction == 12); // the west end of piece 12, joined to piece 11
        var plan = RailPlanner.PlanTo(start, joint.Reversed, 200);
        Assert.IsNotNull(plan, "no path joins the run");
        Assert.IsTrue(plan.End.SamePlace(joint));
        Assert.AreEqual(4, plan.End.Direction);
    }
}
