using System.Text.Json;

namespace Blueprint.GameData.Tests;

/// <summary>
/// The track's blocks (docs/m5-plan.md §6 C9), held to the signals session's item 13 (<c>tools/m5-signals</c>): the case
/// layout's rails (<c>RAIL</c>) grouped by the game's <c>is_rail_in_same_rail_block_as</c> (<c>BLOCK</c>), kept outside
/// the repo; inconclusive where missing. The layout's signals are where the script put them: rail signals on the in
/// spot of the front end of the east–west run's 4th, 12th and 24th pieces, a chain signal on the out spot of the 18th's.
/// </summary>
[TestClass]
public sealed class RailBlocksTests
{
    private const string Results = @"C:\My\factorio\game-reference\signals\results.txt";

    private static string[] Lines => File.Exists(Results) ? File.ReadAllLines(Results) : throw new AssertInconclusiveException("No session results.");

    private static (List<RailPiece> Pieces, List<SignalSpot> Signals) Layout(string[] lines)
    {
        var pieces = new List<RailPiece>();
        foreach (var l in lines.Where(l => l.StartsWith("RAIL ", StringComparison.Ordinal)))
        {
            var r = JsonDocument.Parse(l[5..]).RootElement.GetProperty("rail");
            pieces.Add(new(Rails.ShapeOf(r.GetProperty("name").GetString()!)!.Value.Shape, false, r.GetProperty("direction").GetInt32(),
                r.GetProperty("position").GetProperty("x").GetDouble(), r.GetProperty("position").GetProperty("y").GetDouble()));
        }
        // the east–west run: pieces at x = 1, 3, ... on y = 145
        var signals = new List<SignalSpot>();
        foreach (var (x, y, d) in new[] { (7.5, 143.5, 4), (23.5, 143.5, 4), (47.5, 143.5, 4), (35.5, 146.5, 12) })
            signals.Add(SignalPlacement.SpotOf(pieces, x, y, d) ?? throw new AssertFailedException($"No spot at {x},{y}"));
        return (pieces, signals);
    }

    [TestMethod]
    public void BlocksAreTheGames()
    {
        var lines = Lines;
        var (pieces, signals) = Layout(lines);
        Assert.AreEqual(51, pieces.Count);
        var blocks = RailBlocks.Find(pieces, signals, 7);
        var expected = lines.Where(l => l.StartsWith("BLOCK ", StringComparison.Ordinal))
            .Select(l => JsonSerializer.Deserialize<int[]>(l[6..])!.OrderBy(i => i).ToArray()).ToList();
        Assert.AreEqual(5, expected.Count);
        var found = Enumerable.Range(0, pieces.Count).GroupBy(i => blocks.BlockOf[i])
            .Select(g => g.Select(i => i + 1).OrderBy(i => i).ToArray()).ToList();
        Assert.AreEqual(expected.Count, found.Count, "blocks");
        foreach (var block in expected)
            Assert.IsTrue(found.Any(f => f.SequenceEqual(block)), "block " + string.Join(",", block));
    }

    [TestMethod]
    public void ColoursAreTheGamesAndNeighboursDiffer()
    {
        var (pieces, signals) = Layout(Lines);
        var blocks = RailBlocks.Find(pieces, signals, 7);
        // the shot: cyan, magenta, cyan, magenta, cyan from the west; the crossing's runs one block, magenta
        int ColourAt(double x, double y) => blocks.ColourOf[blocks.BlockOf[pieces.FindIndex(p => p.X == x && p.Y == y && p.Direction == 4)]];
        CollectionAssert.AreEqual(new[] { 0, 1, 0, 1, 0 }, new[] { ColourAt(1, 145), ColourAt(9, 145), ColourAt(25, 145), ColourAt(37, 145), ColourAt(49, 145) });
        int ns = pieces.FindIndex(p => p.X == 41 && p.Y == 131);
        Assert.AreEqual(1, blocks.ColourOf[blocks.BlockOf[ns]]);
    }

    [TestMethod]
    public void EndingsAreMarkedAsInTheShot()
    {
        var (pieces, signals) = Layout(Lines);
        var blocks = RailBlocks.Find(pieces, signals, 7);
        BlockEnding? At(double x, double y, int direction) =>
            blocks.Endings.Where(e => e.X == x && e.Y == y && e.Direction == direction).Select(e => (BlockEnding?)e).FirstOrDefault();
        // rail signals on the north side let trains west: the block east of them shows an arrow out west, the block west a funnel
        Assert.AreEqual(RailBlocks.Arrow, At(8, 145, 12)?.Frame);
        Assert.AreEqual(RailBlocks.Funnel, At(8, 145, 4)?.Frame);
        Assert.AreEqual(RailBlocks.Arrow, At(48, 145, 12)?.Frame);
        // the chain signal on the south side lets trains east
        Assert.AreEqual(RailBlocks.Arrow, At(36, 145, 4)?.Frame);
        Assert.AreEqual(RailBlocks.Funnel, At(36, 145, 12)?.Frame);
        // open ends a T; the stop's joint, the switch and plain joints a short line
        Assert.AreEqual(RailBlocks.Tee, At(0, 145, 12)?.Frame);
        Assert.AreEqual(RailBlocks.Tee, At(62, 145, 4)?.Frame);
        Assert.AreEqual(RailBlocks.Line, At(54, 145, 4)?.Frame);
        Assert.AreEqual(RailBlocks.Line, At(16, 145, 4)?.Frame);
        Assert.AreEqual(5, blocks.Endings.Count(e => e.Frame == RailBlocks.Tee));
        Assert.AreEqual(2 * 51, blocks.Endings.Count); // every piece's two ends
    }

    [TestMethod]
    public void SpotsAgainstAOneWayBlockDisagree()
    {
        var (pieces, signals) = Layout(Lines);
        var blocks = RailBlocks.Find(pieces, signals, 7);
        int At(double x, double y, int d) => pieces.FindIndex(p => p.X == x && p.Y == y && p.Direction == d);
        // the block east of the last signal: trains only leave it westward, so no eastward spot (the shot's lower 49.5)
        Assert.IsFalse(blocks.Agrees(At(49, 145, 4), 0, 12));
        Assert.IsTrue(blocks.Agrees(At(49, 145, 4), 0, 4));
        // the branch's block, westward too: its far side (the way up the branch) disagrees
        Assert.IsFalse(blocks.Agrees(At(17, 145, 4), 1, 12));
        // two-way blocks and the unsignalled run take any spot
        Assert.IsTrue(blocks.Agrees(At(27, 145, 4), 0, 12));
        Assert.IsTrue(blocks.Agrees(At(27, 145, 4), 0, 4));
        Assert.IsTrue(blocks.Agrees(At(41, 131, 0), 0, 0));
    }
}
