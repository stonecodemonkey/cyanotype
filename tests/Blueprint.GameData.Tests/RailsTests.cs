using System.Text.Json;
using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>
/// The rail geometry (docs/m5-plan.md §4 A1): the table against the game's own answers from the M5 probe, and every rail
/// blueprint in the user's Train Stuff folder against the table. Both are outside the repo; the tests that need them
/// are inconclusive where they're missing.
/// </summary>
[TestClass]
public sealed class RailsTests
{
    private const string ProbeResults = @"C:\My\factorio\game-reference\rails\results.txt";
    private const string TrainStuff = @"C:\My\factorio\blueprints\Train Stuff";

    [TestMethod]
    public void TableHasEveryPieceInEveryDirection()
    {
        CollectionAssert.AreEqual(new[] { 0, 2, 4, 6 }, Rails.Directions(RailShape.Straight).ToArray());
        CollectionAssert.AreEqual(new[] { 0, 2, 4, 6 }, Rails.Directions(RailShape.HalfDiagonal).ToArray());
        CollectionAssert.AreEqual(new[] { 0, 2, 4, 6, 8, 10, 12, 14 }, Rails.Directions(RailShape.CurvedA).ToArray());
        CollectionAssert.AreEqual(new[] { 0, 2, 4, 6, 8, 10, 12, 14 }, Rails.Directions(RailShape.CurvedB).ToArray());
        CollectionAssert.AreEqual(new[] { 0, 4, 8, 12 }, Rails.Directions(RailShape.Ramp).ToArray());
    }

    [TestMethod]
    public void EndsAndGridMatchTheResearch()
    {
        // An east straight at (41, 9): ends at x 40 and 42, leading out west and east.
        var ends = Rails.Ends(new RailPiece(RailShape.Straight, false, 4, 41, 9));
        Assert.AreEqual(new RailEnd(42, 9, 4, false), ends[0]);
        Assert.AreEqual(new RailEnd(40, 9, 12, false), ends[1]);
        Assert.IsTrue(Rails.OnGrid(new RailPiece(RailShape.Straight, false, 4, 41, 9)));
        Assert.IsFalse(Rails.OnGrid(new RailPiece(RailShape.Straight, false, 4, 40, 9)));
        Assert.IsTrue(Rails.OnGrid(new RailPiece(RailShape.Straight, false, 2, 26, 10)));
        Assert.IsTrue(Rails.OnGrid(new RailPiece(RailShape.CurvedA, false, 0, 9, 42)));
        Assert.IsTrue(Rails.OnGrid(new RailPiece(RailShape.CurvedA, false, 4, 42, 41)));
        Assert.AreEqual((41.0, 9.0), Rails.Snap(RailShape.Straight, 4, 41.7, 8.2));
        // A ramp's end in its own direction is elevated.
        var ramp = Rails.Ends(new RailPiece(RailShape.Ramp, false, 4, 38, 141));
        Assert.IsFalse(ramp.Single(e => e.Direction == 12).Elevated);
        Assert.IsTrue(ramp.Single(e => e.Direction == 4).Elevated);
    }

    [TestMethod]
    public void StraightEndOffersWhatTheGameOffers()
    {
        // The game: from a north straight's north end, a straight, two curves and a ramp.
        var from = Rails.Ends(new RailPiece(RailShape.Straight, false, 0, 9, 9))[0];
        var got = Rails.Extensions(from).Select(x => (x.Piece.Type, x.Piece.X, x.Piece.Y, x.Piece.Direction)).OrderBy(t => t).ToArray();
        CollectionAssert.AreEqual(new[]
        {
            ("curved-rail-a", 9.0, 6.0, 0), ("curved-rail-a", 9.0, 6.0, 2), ("rail-ramp", 9.0, 0.0, 0), ("straight-rail", 9.0, 7.0, 0),
        }, got);
    }

    /// <summary>Every end of every piece the probe measured, ground and elevated: the same ends, signal spots and extensions.</summary>
    [TestMethod]
    public void TableAgreesWithEveryProbeAnswer()
    {
        if (!File.Exists(ProbeResults)) Assert.Inconclusive("No probe results at " + ProbeResults);
        int pieces = 0, extensions = 0;
        foreach (string line in File.ReadLines(ProbeResults))
        {
            if (!line.StartsWith("GEO ", StringComparison.Ordinal)) continue;
            var geo = JsonNode.Parse(line[4..])!.AsObject();
            string name = (string)geo["name"]!;
            if (Rails.ShapeOf(name) is not { } shape) continue;
            int dir = (int)geo["direction"]!;
            double x = (double)geo["position"]!["x"]!, y = (double)geo["position"]!["y"]!;
            var piece = new RailPiece(shape.Shape, shape.Elevated, dir, x, y);
            Assert.IsTrue(Rails.OnGrid(piece), $"{name} {dir} at {x},{y} is off the table's grid");
            Assert.AreEqual((double)geo["rail_length"]!, Rails.Length(shape.Shape, dir), 1e-6, $"{name} {dir} length");
            var ends = Rails.Ends(piece);
            var probeEnds = geo["ends"]!.AsArray();
            for (int i = 0; i < 2; i++)
            {
                var pe = probeEnds[i]!.AsObject();
                var end = Location(pe["location"]!);
                Assert.AreEqual(end, ends[i], $"{name} {dir} end {i}");

                var spots = Rails.SignalSpots(piece, i).ToDictionary(s => s.Kind);
                foreach (var (key, kind) in new[] { ("in_signal", SignalSpotKind.In), ("out_signal", SignalSpotKind.Out),
                    ("alt_in_signal", SignalSpotKind.AlternativeIn), ("alt_out_signal", SignalSpotKind.AlternativeOut) })
                {
                    if (pe[key] is not JsonObject s) { Assert.IsFalse(spots.ContainsKey(kind), $"{name} {dir} end {i} has no {key}"); continue; }
                    var l = Location(s);
                    Assert.IsTrue(spots.TryGetValue(kind, out var mine), $"{name} {dir} end {i} lacks {key}");
                    Assert.AreEqual((l.X, l.Y, l.Direction), (mine.X, mine.Y, mine.Direction), $"{name} {dir} end {i} {key}");
                }

                var theirs = pe["extensions"]!.AsArray().Select(n => n!.AsObject())
                    .Select(n => Key((string)n["name"]!, (double)n["position"]!["x"]!, (double)n["position"]!["y"]!, (int)n["direction"]!, Location(n["goal"]!)))
                    .OrderBy(k => k, StringComparer.Ordinal).ToArray();
                var mineExt = Rails.Extensions(end)
                    .Select(n => Key(n.Piece.Type, n.Piece.X, n.Piece.Y, n.Piece.Direction, n.Goal))
                    .OrderBy(k => k, StringComparer.Ordinal).ToArray();
                CollectionAssert.AreEqual(theirs, mineExt, $"{name} {dir} end {i}: extensions\n game: {string.Join(" | ", theirs)}\n mine: {string.Join(" | ", mineExt)}");
                extensions += theirs.Length;
            }
            pieces++;
        }
        Assert.IsTrue(pieces >= 52, $"only {pieces} pieces in the probe's results");
        Console.WriteLine($"{pieces} pieces, {extensions} extensions agree");
    }

    private static string Key(string name, double x, double y, int dir, RailEnd goal) =>
        FormattableString.Invariant($"{name} {x} {y} {dir} -> {goal.X} {goal.Y} {goal.Direction} {(goal.Elevated ? "e" : "g")}");

    private static RailEnd Location(JsonNode l) =>
        new((double)l["position"]!["x"]!, (double)l["position"]!["y"]!, (int)l["direction"]!, (string?)l["layer"] == "elevated");

    /// <summary>
    /// Every rail blueprint the user designed in the game: each piece on the grid, every join between two pieces one the
    /// table offers, no two ends meeting at an angle, and every signal at a signal spot of some rail end.
    /// </summary>
    [TestMethod]
    public void TrainStuffJoinsAsTheTableSays()
    {
        if (!Directory.Exists(TrainStuff)) Assert.Inconclusive("No library folder at " + TrainStuff);
        int blueprints = 0, joins = 0, signals = 0;
        var problems = new List<string>();
        foreach (string file in Directory.EnumerateFiles(TrainStuff, "*.txt"))
        {
            var root = BlueprintString.Decode(File.ReadAllText(file));
            if (root["blueprint"] is not JsonObject json) continue;
            var bp = new Format.Blueprint(json);
            string label = Path.GetFileNameWithoutExtension(file);
            var pieces = new List<RailPiece>();
            foreach (var e in bp.Entities)
                if (Rails.ShapeOf(e.Name) is { } s)
                {
                    var p = new RailPiece(s.Shape, s.Elevated, e.Direction, e.X, e.Y);
                    if (!Rails.OnGrid(p)) problems.Add($"{label}: {e.Name} {e.Direction} at {e.X},{e.Y} is off the grid");
                    pieces.Add(p);
                }
            if (pieces.Count == 0) continue;
            blueprints++;

            var byPoint = new Dictionary<(long, long, bool), List<(RailPiece Piece, RailEnd End)>>();
            foreach (var p in pieces)
                foreach (var end in Rails.Ends(p))
                {
                    var k = ((long)Math.Round(end.X * 2), (long)Math.Round(end.Y * 2), end.Elevated);
                    if (!byPoint.TryGetValue(k, out var list)) byPoint[k] = list = [];
                    list.Add((p, end));
                }
            foreach (var list in byPoint.Values)
            {
                int d0 = list[0].End.Direction;
                foreach (var (_, end) in list)
                    if (end.Direction != d0 && end.Direction != (d0 + 8) % 16)
                        problems.Add($"{label}: ends meet at an angle at {end.X},{end.Y} ({d0} and {end.Direction})");
                foreach (var a in list)
                    foreach (var b in list)
                    {
                        if (b.End.Direction != (a.End.Direction + 8) % 16) continue;
                        if (!Rails.Extensions(a.End).Any(x => x.Piece == b.Piece))
                            problems.Add($"{label}: {b.Piece.Type} {b.Piece.Direction} at {b.Piece.X},{b.Piece.Y} joins {a.Piece.Type} at {a.End.X},{a.End.Y} but isn't one of its extensions");
                        else joins++;
                    }
            }

            var spots = pieces.SelectMany(p => Enumerable.Range(0, 2).SelectMany(i => Rails.SignalSpots(p, i)
                .Select(s => (s.X, s.Y, s.Direction, Rails.Ends(p)[i].Elevated)))).ToList();
            foreach (var e in bp.Entities.Where(e => e.Name is "rail-signal" or "rail-chain-signal"))
            {
                bool elevated = e.Json["rail_layer"] is JsonValue v && v.TryGetValue(out string? layer) && layer == "elevated";
                bool found = spots.Any(s => Math.Abs(s.X - e.X) < 0.01 && Math.Abs(s.Y - e.Y) < 0.01 && s.Direction == e.Direction && s.Elevated == elevated);
                if (!found) problems.Add($"{label}: {e.Name} {e.Direction} at {e.X},{e.Y}{(elevated ? " (elevated)" : "")} isn't at a signal spot");
                else signals++;
            }
        }
        Console.WriteLine($"{blueprints} blueprints, {joins} joins, {signals} signals at their spots");
        Assert.IsTrue(blueprints >= 15, $"only {blueprints} rail blueprints found");
        Assert.AreEqual(0, problems.Count, string.Join("\n", problems.Take(40)));
    }
}
