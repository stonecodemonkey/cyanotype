using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>
/// The drag session (docs/m5-plan.md §4 A4): the user's ten cases laid with the game's planner in the
/// <c>tools/m5-drags</c> scenario, saved as one blueprint with its markers, compared with the designer's planner.
/// For each case: the game's chain walked from the start piece, the designer's plan to the same final end
/// (does it choose the same pieces?), and its plan to the marker (does it end where the game did?).
/// </summary>
[TestClass]
public sealed class DragSessionTests
{
    private const string File_ = @"C:\My\factorio\blueprints\rail-case-test.txt";

    public TestContext TestContext { get; set; } = null!;

    // As the scenario places them (tools/m5-drags/control.lua): start piece direction, the end dragged from, marker offset.
    private static readonly (int Dir, int From, double Dx, double Dy)[] Cases =
    [
        (4, 4, 14, -14), (4, 4, 14, 14), (4, 4, 20, -20), (4, 4, 16, -8), (4, 4, 26, -10),
        (4, 4, 22, -6), (4, 4, 20, 0), (4, 4, -10, -6), (2, 2, 8, -20), (2, 2, 16, -16),
    ];

    private const int Spacing = 64;

    private static string Shape(RailPiece p) => p.Shape switch
    {
        RailShape.Straight => p.Direction is 0 or 4 or 8 or 12 ? "S" : "D",
        RailShape.HalfDiagonal => "H",
        RailShape.CurvedA => "A",
        RailShape.CurvedB => "B",
        _ => "R",
    };

    private static string Shapes(IEnumerable<RailPiece> pieces) => string.Join(" ", pieces.Select(Shape));

    private static string End(RailEnd e) => $"({e.X:0.#}, {e.Y:0.#}) dir {e.Direction}";

    [TestMethod]
    public void GameAndDesignerLayTheSameDrags()
    {
        if (!File.Exists(File_)) Assert.Inconclusive("No drag session blueprint at " + File_);
        var root = BlueprintString.Decode(File.ReadAllText(File_));
        var bp = new Format.Blueprint((JsonObject)root["blueprint"]!);
        var pieces = bp.Entities
            .Select(e => Rails.ShapeOf(e.Name) is { } s ? new RailPiece(s.Shape, s.Elevated, e.Direction, e.X, e.Y) : (RailPiece?)null)
            .OfType<RailPiece>().ToList();

        // The markers: 2 by 2 squares of tiles, by case from west to east.
        var tiles = bp.Json["tiles"]!.AsArray().Select(t => ((double)t!["position"]!["x"]!, (double)t["position"]!["y"]!)).ToList();
        var markers = tiles.GroupBy(t => Math.Floor((t.Item1 - tiles.Min(u => u.Item1) + Spacing / 2.0) / Spacing))
            .OrderBy(g => g.Key)
            .Select(g => (X: g.Average(t => t.Item1) + 0.5, Y: g.Average(t => t.Item2) + 0.5)).ToList();
        Assert.AreEqual(Cases.Length, markers.Count, "markers");

        // The export moved everything: find the shift from case 1's marker (on the rail grid, by 2).
        double sx = markers[0].X - (1 + Cases[0].Dx), sy = markers[0].Y - (1 + Cases[0].Dy);

        var report = new List<string>();
        int same = 0, ring = 0;
        for (int i = 0; i < Cases.Length; i++)
        {
            var c = Cases[i];
            double px = (c.Dir == 4 ? i * Spacing + 1 : i * Spacing) + sx, py = (c.Dir == 4 ? 1 : 0) + sy;
            var start = pieces.FirstOrDefault(p => p.Shape == RailShape.Straight && p.Direction == c.Dir
                && Math.Abs(p.X - px) < 0.01 && Math.Abs(p.Y - py) < 0.01);
            if (start == default)
            {
                report.Add($"Case {i + 1}: no start piece at ({px}, {py})");
                continue;
            }
            var from = Rails.Ends(start).Single(e => e.Direction == c.From);

            // The game's chain: from the start's end, the piece that joins it, then on from that piece's other end.
            var chain = new List<RailPiece>();
            var at = from;
            var used = new HashSet<RailPiece> { start };
            while (true)
            {
                var next = Rails.Extensions(at, ramps: false).FirstOrDefault(x => pieces.Contains(x.Piece) && !used.Contains(x.Piece));
                if (next.Piece == default) break;
                chain.Add(next.Piece);
                used.Add(next.Piece);
                at = next.Goal;
            }
            var gameEnd = at;
            var marker = markers[i];

            var toEnd = RailPlanner.PlanTo(from, gameEnd, 5000);
            var toMarker = RailPlanner.Plan(from, marker.X, marker.Y, 5000);
            var toMarkerHand = RailPlanner.Plan(from, marker.X, marker.Y, 22.5);
            bool match = toEnd is not null && Shapes(toEnd.Pieces) == Shapes(chain)
                && toEnd.Pieces.SequenceEqual(chain);
            if (match) same++;
            double miss = Math.Sqrt((gameEnd.X - marker.X) * (gameEnd.X - marker.X) + (gameEnd.Y - marker.Y) * (gameEnd.Y - marker.Y));
            report.Add($"Case {i + 1}: marker at ({marker.X - px:0.#}, {marker.Y - py:0.#}) from the start");
            report.Add($"  game      {Shapes(chain),-28} ends {End(gameEnd)}, {miss:0.0} from the marker; length {chain.Sum(p => Rails.Length(p.Shape, p.Direction)):0.0}");
            report.Add($"  to its end {(toEnd is null ? "none" : Shapes(toEnd.Pieces)),-27} {(match ? "SAME pieces" : "differs")}");
            report.Add($"  to marker {Shapes(toMarker.Pieces),-28} ends {End(toMarker.End)}" +
                $"{(toMarker.End.SamePlace(gameEnd) && toMarker.End.Direction == gameEnd.Direction ? " (game's end)" : "")}");
            report.Add($"  by hand   {Shapes(toMarkerHand.Pieces),-28} ends {End(toMarkerHand.End)}, miss {toMarkerHand.Miss:0.0}");
            // The cursor inside the marker's ring (radius 0.6), on the side of the game's end: where the user's could have been.
            double ux = (gameEnd.X - marker.X) / Math.Max(miss, 1e-9), uy = (gameEnd.Y - marker.Y) / Math.Max(miss, 1e-9);
            var inRing = RailPlanner.Plan(from, marker.X + ux * 0.5, marker.Y + uy * 0.5, 5000);
            bool ringMatch = inRing.Pieces.SequenceEqual(chain);
            if (ringMatch) ring++;
            report.Add($"  ring side {Shapes(inRing.Pieces),-28} ends {End(inRing.End)} {(ringMatch ? "SAME as the game" : "differs")}");
        }
        report.Add($"{same} of {Cases.Length} cases: the designer lays the game's pieces to the game's end.");
        report.Add($"{ring} of {Cases.Length} cases: with the cursor in the ring on the game's side, the designer lays the game's track.");
        foreach (var line in report) TestContext.WriteLine(line);
        File.WriteAllLines(Path.Combine(Path.GetTempPath(), "bpd-drag-session.txt"), report);
        Assert.AreEqual(Cases.Length, same, "the game's pieces to the game's end");
        Assert.AreEqual(Cases.Length, ring, "the game's track with the cursor in the ring on the game's side");
    }
}
