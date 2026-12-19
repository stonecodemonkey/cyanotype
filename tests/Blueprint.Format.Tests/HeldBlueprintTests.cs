using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.Format.Tests;

/// <summary>A blueprint in hand: what the copy tool takes, turning and flipping it, and the string it writes.</summary>
[TestClass]
public sealed class HeldBlueprintTests
{
    private static Blueprint Load(string sample) =>
        BlueprintFile.Decode(File.ReadAllText(Path.Combine(RoundTripTests.SamplesFolder(), sample))).Blueprints[0].Blueprint;

    [TestMethod]
    public void CopyKeepsOnlyTheWiresAmongWhatItTakesAndLeavesTheBlueprintAlone()
    {
        var bp = Load("egg-burner.txt");
        string before = bp.Json.ToJsonString();
        var wire = bp.Wires[0];
        var taken = bp.Entities.Where(e => e.EntityNumber == wire.Entity1 || e.EntityNumber == wire.Entity2).ToList();
        var held = HeldBlueprint.Copy(bp, taken, []);
        Assert.HasCount(taken.Count, held.Entities);
        var numbers = taken.Select(e => e.EntityNumber).ToHashSet();
        Assert.IsTrue(held.Wires.All(w => numbers.Contains(w.Entity1) && numbers.Contains(w.Entity2)));
        Assert.Contains(wire, held.Wires.ToList());
        held.Move(3, 4);
        Assert.AreEqual(before, bp.Json.ToJsonString(), "the held copy is its own JSON");
    }

    [TestMethod]
    public void FourQuarterTurnsAndTwoFlipsGiveBackTheSameBlueprint()
    {
        var bp = Load("egg-burner.txt");
        var held = HeldBlueprint.Of(bp);
        string Snapshot() => string.Join(";", held.Entities.Select(e => e.Json.ToJsonString())) + "|" + string.Join(";", held.Tiles);
        string before = Snapshot();
        for (int i = 0; i < 4; i++) held.Rotate(2, -4, clockwise: true, e => (e.Direction + 4) % 16);
        Assert.AreEqual(before, Snapshot(), "four turns");
        held.Rotate(0, 0, clockwise: true, e => (e.Direction + 4) % 16);
        held.Rotate(0, 0, clockwise: false, e => (e.Direction + 12) % 16);
        Assert.AreEqual(before, Snapshot(), "a turn and back");
        held.Flip(6, 0, horizontal: true, e => ((16 - e.Direction) % 16, e.Mirror));
        held.Flip(6, 0, horizontal: true, e => ((16 - e.Direction) % 16, e.Mirror));
        Assert.AreEqual(before, Snapshot(), "two flips");
    }

    [TestMethod]
    public void TilesTurnAndFlipAboutATileCorner()
    {
        var held = new HeldBlueprint([], [], [new BlueprintTile("concrete", 0, 0), new BlueprintTile("concrete", 1, 0)], Blueprint.DefaultVersion);
        // Cells (0,0) and (1,0), a row to the right of the corner (0,0); turned clockwise they go down the column left of it.
        held.Rotate(0, 0, clockwise: true, e => e.Direction);
        CollectionAssert.AreEquivalent(new[] { (-1, 0), (-1, 1) }, held.Tiles.Select(t => (t.X, t.Y)).ToArray());
        held.Flip(0, 0, horizontal: true, e => (e.Direction, e.Mirror));
        CollectionAssert.AreEquivalent(new[] { (0, 0), (0, 1) }, held.Tiles.Select(t => (t.X, t.Y)).ToArray());
        held.Flip(0, 0, horizontal: false, e => (e.Direction, e.Mirror));
        CollectionAssert.AreEquivalent(new[] { (0, -1), (0, -2) }, held.Tiles.Select(t => (t.X, t.Y)).ToArray());
    }

    [TestMethod]
    public void ItsStringNumbersFromOneKeepsTheWiresAndMovesByEvenTiles()
    {
        var bp = Load("egg-burner.txt");
        var wire = bp.Wires[^1];
        var taken = bp.Entities.Where(e => e.EntityNumber == wire.Entity1 || e.EntityNumber == wire.Entity2).ToList();
        var held = HeldBlueprint.Copy(bp, taken, []);
        held.Move(101, -57);
        var back = BlueprintFile.Decode(held.Encode()).Blueprints[0].Blueprint;
        Assert.HasCount(taken.Count, back.Entities);
        CollectionAssert.AreEqual(Enumerable.Range(1, taken.Count).ToArray(), back.Entities.Select(e => e.EntityNumber).ToArray());
        Assert.HasCount(1, back.Wires.Where(w => w.Connector1 == wire.Connector1 && w.Connector2 == wire.Connector2));
        for (int k = 0; k < taken.Count; k++)
        {
            double dx = back.Entities[k].X - held.Entities[k].X, dy = back.Entities[k].Y - held.Entities[k].Y;
            Assert.AreEqual(0, dx % 2, "moved by an even number of tiles");
            Assert.AreEqual(0, dy % 2);
            Assert.AreEqual(held.Entities[k].Name, back.Entities[k].Name);
        }
        Assert.IsLessThan(20, Math.Abs(back.Entities[0].X), "about the origin");
        Assert.AreEqual("blueprint", back.Json["item"]?.GetValue<string>());
        Assert.AreEqual(HeldBlueprint.VersionOf(bp), back.Json["version"]?.GetValue<long>());
    }

    [TestMethod]
    public void PlacingItIsAddingItsFragment()
    {
        var bp = Load("egg-burner.txt");
        int count = bp.Entities.Count, wires = bp.Wires.Count;
        var held = HeldBlueprint.Of(bp);
        held.Move(40, 0);
        var history = new EditHistory(bp);
        history.Apply(new AddEntities(bp, held.Fragment));
        Assert.HasCount(2 * count, bp.Entities);
        Assert.HasCount(2 * wires, bp.Wires);
        history.Apply(new AddEntities(bp, held.Fragment));
        Assert.HasCount(3 * count, bp.Entities, "it stays in hand and places again");
        Assert.AreEqual(bp.Entities.Count, bp.Entities.Select(e => e.EntityNumber).Distinct().Count());
    }
}
