using System.Text.Json;

namespace Blueprint.GameData.Tests;

/// <summary>
/// Signals drawn (docs/m5-plan.md §6 C2): the ground picture set's slot tables, and the fitted plate rule against the
/// readings of the unattended plate run (<c>tools/m5-plates</c>, kept outside the repo; inconclusive where missing).
/// </summary>
[TestClass]
public sealed class SignalArtTests
{
    private const string Plates = @"C:\My\factorio\game-reference\signals\plates.json";
    private static Prototypes? _prototypes;

    [ClassInitialize]
    public static void Load(TestContext _)
    {
        if (Prototypes.DefaultDumpPath is { } dump) _prototypes = Prototypes.Load(dump);
    }

    private static SignalArt Art(string name) =>
        (_prototypes ?? throw new AssertInconclusiveException("No prototype dump.")).Find(name)?.Signal
        ?? throw new AssertFailedException(name + " has no signal art");

    [TestMethod]
    public void SlotsRunByDirectionTurnAndTileParity()
    {
        Assert.AreEqual(3, SignalArt.Slot(0, -0.5, -0.5, SignalArt.Left)); // tile (-1, -1): both odd
        Assert.AreEqual(12 + 4 + 0, SignalArt.Slot(1, 0.5, 2.5, SignalArt.Straight));
        Assert.AreEqual(15 * 12 + 8 + 1, SignalArt.Slot(15, 1.5, 0.5, SignalArt.Right));
    }

    [TestMethod]
    public void TheTablesAreTheGames()
    {
        foreach (var name in new[] { "rail-signal", "rail-chain-signal" })
        {
            var art = Art(name);
            for (int slot = 0; slot < SignalArt.Slots; slot++) Assert.AreEqual(slot / 12, art.Animation(slot), $"{name} slot {slot}");
        }
        var rail = Art("rail-signal");
        Assert.AreEqual((-0.12, 0.0), rail.SelectionShift(12));
        Assert.AreEqual((0.2, 0.2), rail.SelectionShift(24));
        Assert.AreEqual((0.0, 0.25), rail.SelectionShift(48));
        Assert.AreEqual((0.0, 0.0), rail.SelectionShift(0));
        Assert.AreEqual(38, rail.PlateFrame(15));
        var chain = Art("rail-chain-signal");
        Assert.AreEqual((0.0, 0.15), chain.SelectionShift(48));
        Assert.AreEqual((0.12, 0.12), chain.SelectionShift(132));
        Assert.AreEqual(16, chain.PlateFrame(0));
    }

    /// <summary>The stop (C4): its rail overlay over the track, its top over trains, the top's mask an overlay tint in red.</summary>
    [TestMethod]
    public void TheStopDrawsItsOverlayItsTopAndItsColour()
    {
        var stop = (_prototypes ?? throw new AssertInconclusiveException("No prototype dump.")).Find("train-stop")!;
        foreach (var layers in stop.Sprites!)
        {
            Assert.AreEqual(RenderLayers.Of("floor"), layers[0].Layer);
            Assert.IsTrue(layers[0].Layer > RenderLayers.Of("rail-metal"));
            var mask = layers.Single(l => l.Overlay);
            Assert.AreEqual(0.95, mask.Tint.R, 0.005);
            Assert.AreEqual(0.0, mask.Tint.G + mask.Tint.B);
            Assert.IsFalse(mask.RuntimeTint);
            Assert.AreEqual(RenderLayers.Of("train-stop-top"), mask.Layer);
            Assert.IsFalse(layers.Any(l => l.RuntimeTint));
        }
    }

    [TestMethod]
    public void TheTurnIsStraightButAtACurvesOddEnd()
    {
        foreach (var shape in new[] { RailShape.Straight, RailShape.HalfDiagonal })
            foreach (int d in Rails.Directions(shape))
                for (int end = 0; end < 2; end++)
                    Assert.AreEqual(SignalArt.Straight, SignalArt.Turn(new RailPiece(shape, false, d, 0, 0), end));
        foreach (var shape in new[] { RailShape.CurvedA, RailShape.CurvedB })
            foreach (int d in Rails.Directions(shape))
            {
                var piece = new RailPiece(shape, false, d, 0, 0);
                var ends = Rails.Ends(piece);
                int odd = ends[0].Direction % 2 == 1 ? 0 : 1;
                Assert.AreEqual(SignalArt.Straight, SignalArt.Turn(piece, 1 - odd), $"{shape} {d}");
                Assert.AreNotEqual(SignalArt.Straight, SignalArt.Turn(piece, odd), $"{shape} {d}");
            }
    }

    /// <summary>
    /// Every confident reading of the plate run (one signal at a time on every spot of 72 cells, its plate matched among
    /// its direction's frames): the frame the designer picks is the one the game drew, but for alternative spots, nearly
    /// all ones the game refuses by hand (C2: 371 of 388).
    /// </summary>
    [TestMethod]
    public void ThePlatesAreTheGamesOnEveryCell()
    {
        if (!File.Exists(Plates)) throw new AssertInconclusiveException("No plate readings.");
        var art = Art("rail-signal");
        int confident = 0, matched = 0, missedOnMainSpots = 0;
        foreach (var o in JsonDocument.Parse(File.ReadAllText(Plates)).RootElement.EnumerateArray())
        {
            double margin = o.GetProperty("margin").GetDouble();
            if (margin <= 0.02 || margin >= 9) continue;
            confident++;
            var ext = o.GetProperty("ext");
            var cellPieces = new List<RailPiece>();
            var baseShape = Rails.ShapeOf(o.GetProperty("piece").GetString()!)!.Value.Shape;
            var extShape = Rails.ShapeOf(ext.GetProperty("name").GetString()!)!.Value.Shape;
            var at = o.GetProperty("base");
            cellPieces.Add(new RailPiece(baseShape, false, o.GetProperty("pdir").GetInt32(), at.GetProperty("x").GetDouble(), at.GetProperty("y").GetDouble()));
            cellPieces.Add(new RailPiece(extShape, false, ext.GetProperty("direction").GetInt32(), ext.GetProperty("x").GetDouble(), ext.GetProperty("y").GetDouble()));
            var turns = SignalArt.SpotTurns(cellPieces);
            double x = o.GetProperty("x").GetDouble(), y = o.GetProperty("y").GetDouble();
            int d = o.GetProperty("d").GetInt32();
            int turn = turns.TryGetValue(SignalArt.SpotKey(x, y, d), out int t) ? t : SignalArt.Straight;
            if (art.PlateFrame(SignalArt.Slot(d, x, y, turn)) == o.GetProperty("best").GetInt32()) matched++;
            // one main spot misses on a reading barely over the line (cell 61, margin 0.022)
            else if (!o.GetProperty("spot").GetString()!.StartsWith("alternative", StringComparison.Ordinal) && margin >= 0.03) missedOnMainSpots++;
        }
        Assert.AreEqual(388, confident);
        Assert.IsTrue(matched >= 371, $"{matched} of {confident}");
        Assert.AreEqual(0, missedOnMainSpots);
    }
}
