using System.Text.Json;

namespace Blueprint.GameData.Tests;

/// <summary>
/// Where a signal goes by hand (docs/m5-plan.md §6 C3), held to every reading of the signals session's test layout
/// (<c>tools/m5-signals</c>: <c>ALONE</c>, <c>ALT</c>, <c>CLOSE</c>, kept outside the repo; inconclusive where missing).
/// </summary>
[TestClass]
public sealed class SignalPlacementTests
{
    private const string Results = @"C:\My\factorio\game-reference\signals\results.txt";

    private static string[] Lines => File.Exists(Results) ? File.ReadAllLines(Results) : throw new AssertInconclusiveException("No session results.");

    private static RailPiece Piece(JsonElement r) =>
        new(Rails.ShapeOf(r.GetProperty("name").GetString()!)!.Value.Shape, false, r.GetProperty("direction").GetInt32(),
            r.GetProperty("position").GetProperty("x").GetDouble(), r.GetProperty("position").GetProperty("y").GetDouble());

    private static (double X, double Y) At(JsonElement spot) =>
        (spot.GetProperty("position").GetProperty("x").GetDouble(), spot.GetProperty("position").GetProperty("y").GetDouble());

    /// <summary>The test layout: every piece some spot was read from (an east–west run, a left switch turning diagonal, a north–south run crossing both).</summary>
    private static List<RailPiece> Layout(string[] lines)
    {
        var pieces = new List<RailPiece>();
        foreach (var l in lines.Where(l => l.StartsWith("ALONE ", StringComparison.Ordinal)))
        {
            var p = Piece(JsonDocument.Parse(l[6..]).RootElement.GetProperty("spot").GetProperty("rail"));
            if (!pieces.Contains(p)) pieces.Add(p);
        }
        return pieces;
    }

    [TestMethod]
    public void EverySpotAloneIsAsTheGameSays()
    {
        var lines = Lines;
        var pieces = Layout(lines);
        var misses = new List<string>();
        int n = 0;
        foreach (var l in lines.Where(l => l.StartsWith("ALONE ", StringComparison.Ordinal)))
        {
            var d = JsonDocument.Parse(l[6..]).RootElement;
            var s = d.GetProperty("spot");
            var (x, y) = At(s);
            var spot = SignalPlacement.SpotOf(pieces, x, y, s.GetProperty("direction").GetInt32());
            Assert.IsNotNull(spot, $"{x},{y}");
            n++;
            if (SignalPlacement.Valid(spot.Value, pieces) != d.GetProperty("answer").GetProperty("manual").GetBoolean()) misses.Add(l);
        }
        Assert.AreEqual(152, n);
        Assert.IsEmpty(misses, string.Join("\n", misses));
    }

    [TestMethod]
    public void AlternativeSpotsAreAsTheGameSays()
    {
        var misses = new List<string>();
        foreach (var l in Lines.Where(l => l.StartsWith("ALT ", StringComparison.Ordinal)))
        {
            var d = JsonDocument.Parse(l[4..]).RootElement;
            var piece = Piece(d.GetProperty("piece"));
            var pieces = new List<RailPiece> { piece };
            var s = d.GetProperty("spot");
            var (x, y) = At(s);
            var spot = SignalPlacement.SpotOf(pieces, x, y, s.GetProperty("direction").GetInt32())!.Value;
            bool alone = SignalPlacement.Valid(spot, pieces);
            if (alone != d.GetProperty("alone").GetProperty("manual").GetBoolean()) misses.Add("alone " + l);
            // with the end's in or out spot taken
            int end = d.GetProperty("end").GetString() == "front" ? 0 : 1;
            foreach (var w in d.GetProperty("with").EnumerateArray())
            {
                var kind = w.GetProperty("kind").GetString() == "in_signal_location" ? SignalSpotKind.In : SignalSpotKind.Out;
                var other = Rails.SignalSpots(piece, end).First(o => o.Kind == kind);
                var taken = SignalPlacement.SpotOf(pieces, other.X, other.Y, other.Direction)!.Value;
                bool ok = alone && !SignalPlacement.TooCloseTo(spot, taken, pieces);
                if (ok != w.GetProperty("answer").GetProperty("manual").GetBoolean()) misses.Add($"with {kind} " + l);
            }
        }
        Assert.IsEmpty(misses, string.Join("\n", misses));
    }

    /// <summary>Every pair whose two spots the game takes alone (a signal the script stood on a spot the game refuses guards nothing).</summary>
    [TestMethod]
    public void EveryPairIsAsTheGameSays()
    {
        var lines = Lines;
        var pieces = Layout(lines);
        var misses = new List<string>();
        int n = 0;
        foreach (var l in lines.Where(l => l.StartsWith("CLOSE ", StringComparison.Ordinal)))
        {
            var d = JsonDocument.Parse(l[6..]).RootElement;
            var (sx, sy) = At(d.GetProperty("spot"));
            var (tx, ty) = At(d.GetProperty("other"));
            var s = SignalPlacement.SpotOf(pieces, sx, sy, d.GetProperty("spot").GetProperty("direction").GetInt32())!.Value;
            var t = SignalPlacement.SpotOf(pieces, tx, ty, d.GetProperty("other").GetProperty("direction").GetInt32())!.Value;
            if (!SignalPlacement.Valid(s, pieces) || !SignalPlacement.Valid(t, pieces)) continue;
            n++;
            if (!SignalPlacement.TooCloseTo(s, t, pieces) != d.GetProperty("answer").GetProperty("manual").GetBoolean()) misses.Add(l);
        }
        Assert.IsGreaterThan(1000, n);
        // The game answers this pair both ways round differently (the curve's signal first: refused; the straight's
        // first: allowed); a rule by the pair can't match both, and the designer refuses.
        misses.RemoveAll(m => m.Contains("\"x\":562.5,\"y\":22.5},\"direction\":12,\"kind\":\"in_signal_location\"},\"other\":{\"position\":{\"x\":565.5,\"y\":19.5},\"direction\":3", StringComparison.Ordinal));
        Assert.IsEmpty(misses, $"{misses.Count} of {n}\n" + string.Join("\n", misses.Take(20)));
    }

    [TestMethod]
    public void AClickTakesTheSpotUnderTheCursorOnly()
    {
        // an east–west run: pieces at x 1, 3, 5, 7, y 1; spots 1.5 tiles off the centre line
        var pieces = Enumerable.Range(0, 4).Select(i => new RailPiece(RailShape.Straight, false, 4, 1 + 2 * i, 1)).ToList();
        var spot = SignalPlacement.SpotsAt(pieces, 3.5, -0.5).Concat(SignalPlacement.SpotsAt(pieces, 3.5, 2.5)).First();
        var (placed, refusal) = SignalPlacement.Place(pieces, [], spot.X + 0.4, spot.Y - 0.3);
        Assert.IsNull(refusal);
        Assert.AreEqual((spot.X, spot.Y, spot.Direction), (placed!.Value.X, placed.Value.Y, placed.Value.Direction));
        Assert.AreEqual(SignalPlacement.NotNextToRail, SignalPlacement.Place(pieces, [], spot.X + 20, spot.Y).Refusal);
        Assert.AreEqual(SignalPlacement.TooClose, SignalPlacement.Place(pieces, [(spot.X, spot.Y, spot.Direction)], spot.X, spot.Y).Refusal);
    }

    /// <summary>
    /// Stops beside the test layout's east-west run, as the session's <c>STOPFIT</c> readings (<c>can_place_entity</c> by
    /// hand at each point near 36 rails) say: refused where the piece it serves runs alongside the switch's curve, on both
    /// sides (the game's intersection), and where its box meets a rail's body (the crossing run); taken everywhere else.
    /// </summary>
    [TestMethod]
    public void StopsBesideTheRunAreAsTheGameSays()
    {
        var lines = Lines;
        var pieces = Layout(lines);
        var rail = new Box(-0.75, -2.5, 0.75, 2.5);
        var straightBox = new Box(-1, -1, 1, 1);
        var misses = new List<string>();
        int checkedCount = 0;
        foreach (var l in lines.Where(l => l.StartsWith("STOPFIT ", StringComparison.Ordinal)))
        {
            var r = JsonDocument.Parse(l[8..]).RootElement;
            double rx = r.GetProperty("rail").GetProperty("position").GetProperty("x").GetDouble(), ry = r.GetProperty("rail").GetProperty("position").GetProperty("y").GetDouble();
            foreach (var f in r.GetProperty("fits").EnumerateArray())
            {
                double x = rx + f.GetProperty("dx").GetDouble(), y = ry + f.GetProperty("dy").GetDouble();
                int d = f.GetProperty("direction").GetInt32();
                // the grid points beside the run (y 21): north facing west, south facing east
                if (!(x % 2 == 1 && (y == 19 && d == 12 || y == 23 && d == 4))) continue;
                bool game = f.GetProperty("manual").GetBoolean();
                var served = pieces.FirstOrDefault(p => p.Shape == RailShape.Straight && p.Direction == 4 && p.X == x && p.Y == 21);
                bool ours = served != default && !Rails.RunsAlongside(served, pieces)
                    && !pieces.Any(p => Rails.CollisionHits(p, p.Shape == RailShape.Straight ? straightBox : rail, x - 0.5, y - 0.5, x + 0.5, y + 0.5));
                checkedCount++;
                if (ours != game) misses.Add($"{x},{y} dir {d}: game {game}, ours {ours}");
            }
        }
        Assert.IsTrue(checkedCount > 20, $"only {checkedCount} readings");
        Assert.AreEqual(0, misses.Count, string.Join("; ", misses));
    }
}
