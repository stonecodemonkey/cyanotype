using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.Format.Tests;

/// <summary>Edits and undo: an undo brings back the same JSON, key order and array places included.</summary>
[TestClass]
public sealed class EditTests
{
    private static Blueprint Load(string sample) =>
        BlueprintFile.Decode(File.ReadAllText(Path.Combine(RoundTripTests.SamplesFolder(), sample))).Blueprints[0].Blueprint;

    private static string Json(Blueprint bp) => bp.Json.ToJsonString();

    /// <summary>Makes an edit (some edits change the blueprint as they're made) and checks undo and redo.</summary>
    private static void AssertUndoRedo(Blueprint bp, Func<IEdit> make)
    {
        string before = Json(bp);
        var edit = make();
        var history = new EditHistory(bp);
        history.Apply(edit);
        string after = Json(bp);
        Assert.AreNotEqual(before, after, "the edit changed nothing");
        history.Undo();
        Assert.AreEqual(before, Json(bp), "undo");
        history.Redo();
        Assert.AreEqual(after, Json(bp), "redo");
        history.Undo();
        Assert.AreEqual(before, Json(bp), "undo after redo");
    }

    [TestMethod]
    public void RemovingTakesItsWiresAndUndoPutsEverythingBack()
    {
        var bp = Load("egg-burner.txt");
        var wired = bp.Entities.First(e => bp.Wires.Any(w => w.Entity1 == e.EntityNumber || w.Entity2 == e.EntityNumber));
        int wiresBefore = bp.Wires.Count, entitiesBefore = bp.Entities.Count;
        var edit = new RemoveEntities([wired]);
        edit.Do(bp);
        Assert.HasCount(entitiesBefore - 1, bp.Entities);
        Assert.IsLessThan(wiresBefore, bp.Wires.Count);
        Assert.IsFalse(bp.Wires.Any(w => w.Entity1 == wired.EntityNumber || w.Entity2 == wired.EntityNumber));
        edit.Undo(bp);
        AssertUndoRedo(bp, () => new RemoveEntities(bp.Entities.Where((_, i) => i % 3 == 0).ToList()));
    }

    [TestMethod]
    public void AddingWiresAppendsThemAndUndoTakesThemAway()
    {
        var bp = Load("egg-burner.txt");
        int a = bp.Entities[0].EntityNumber, b = bp.Entities[1].EntityNumber, before = bp.Wires.Count;
        var edit = new AddWires([new BlueprintWire(a, 5, b, 5)]);
        edit.Do(bp);
        Assert.HasCount(before + 1, bp.Wires);
        Assert.AreEqual(new BlueprintWire(a, 5, b, 5), bp.Wires[^1]);
        edit.Undo(bp);
        AssertUndoRedo(bp, () => new AddWires([new BlueprintWire(a, 5, b, 5), new BlueprintWire(b, 5, a, 5)]));
    }

    [TestMethod]
    public void AddingGivesFreshNumbersAndKeepsTheWiresAmongThem()
    {
        var bp = Load("egg-burner.txt");
        // Copy the whole blueprint onto itself, moved 20 tiles east: every building and wire doubles.
        var fragment = new Fragment(bp.Entities.Select(e => e.Json).ToList(), bp.Wires);
        int count = bp.Entities.Count, wires = bp.Wires.Count, next = bp.NextEntityNumber();
        var edit = new AddEntities(bp, fragment, dx: 20);
        AssertUndoRedo(bp, () => edit);
        edit.Do(bp);
        Assert.HasCount(2 * count, bp.Entities);
        Assert.HasCount(2 * wires, bp.Wires);
        Assert.AreEqual(count, bp.Entities.Select(e => e.EntityNumber).Count(n => n >= next), "fresh numbers");
        var first = bp.EntityOf(edit.Added[0])!;
        Assert.AreEqual(fragment.Entities[0]["position"]!["x"]!.GetValue<double>() + 20, first.X);
    }

    [TestMethod]
    public void AddingToAnEmptyBlueprintAndUndoingLeavesItEmpty()
    {
        var bp = BlueprintFile.Decode(Blueprint.CreateFile("Empty").Encode()).Blueprints[0].Blueprint;
        bp.Json.Remove("entities");
        var thing = new JsonObject { ["entity_number"] = 1, ["name"] = "iron-chest", ["position"] = new JsonObject { ["x"] = 0.5, ["y"] = 0.5 } };
        AssertUndoRedo(bp, () => new AddEntities(bp, new Fragment([thing], [])));
        Assert.IsNull(bp.Json["entities"], "the array made for it went again");
    }

    [TestMethod]
    public void TilesReplaceOthersAndUndoPutsThemBack()
    {
        var bp = Load("simple-platform.txt");
        var first = bp.Tiles[0];
        int count = bp.Tiles.Count;
        var tiles = new[] { first with { Name = "concrete" }, new BlueprintTile("space-platform-foundation", 500, 500), first with { Name = "concrete" } };
        AssertUndoRedo(bp, () => new SetTiles(tiles));
        var edit = new SetTiles(tiles);
        edit.Do(bp);
        Assert.HasCount(count + 1, bp.Tiles);
        Assert.AreEqual("concrete", bp.Tiles[0].Name, "replaced in its place");
        Assert.IsTrue(new SetTiles([first with { Name = "concrete" }]).ChangesNothing(bp));
    }

    [TestMethod]
    public void RemovingTilesAndUndoPutsThemBackInPlace()
    {
        var bp = Load("simple-platform.txt");
        int count = bp.Tiles.Count;
        var gone = new[] { bp.Tiles[0], bp.Tiles[count / 2], bp.Tiles[^1] };
        AssertUndoRedo(bp, () => new RemoveTiles(gone));
        new RemoveTiles(gone).Do(bp);
        Assert.HasCount(count - 3, bp.Tiles);
        Assert.IsFalse(bp.Tiles.Any(t => gone.Any(g => g.X == t.X && g.Y == t.Y)));

        // Every tile gone: the key goes, and undo puts it back where it was.
        var all = Load("simple-platform.txt");
        AssertUndoRedo(all, () => new RemoveTiles(all.Tiles.ToList()));
        var edit = new RemoveTiles(all.Tiles.ToList());
        edit.Do(all);
        Assert.IsNull(all.Json["tiles"]);
    }

    [TestMethod]
    public void TilesGoWhereTheGameWritesThem()
    {
        var bp = BlueprintFile.Decode(Blueprint.CreateFile("Empty").Encode()).Blueprints[0].Blueprint;
        var thing = new JsonObject { ["entity_number"] = 1, ["name"] = "iron-chest", ["position"] = new JsonObject { ["x"] = 0.5, ["y"] = 0.5 } };
        AssertUndoRedo(bp, () => new CombinedEdit("Placed", new AddEntities(bp, new Fragment([thing], [])),
            new SetTiles([new BlueprintTile("space-platform-foundation", 0, 0)])));
        new SetTiles([new BlueprintTile("space-platform-foundation", 0, 0)]).Do(bp);
        var keys = bp.Json.Select(kv => kv.Key).ToList();
        Assert.AreEqual(keys.IndexOf("item") - 1, keys.IndexOf("tiles"));
        Assert.AreEqual("{\"position\":{\"x\":0,\"y\":0},\"name\":\"space-platform-foundation\"}", bp.Json["tiles"]![0]!.ToJsonString());
    }

    [TestMethod]
    public void ChangesKeepKeyOrderThroughUndo()
    {
        var bp = Load("egg-burner.txt");
        // Turning to north drops "direction"; undo must put it back where it was, not at the end.
        var turned = bp.Entities.Where(e => e.Direction != 0).ToList();
        Assert.IsNotEmpty(turned);
        AssertUndoRedo(bp, () => new ChangeEntities("Turn north", turned, e => e.Direction = 0));
        AssertUndoRedo(bp, () => new ChangeEntities("Move", bp.Entities, e => { e.X += 3; e.Y -= 2; }));
    }

    [TestMethod]
    public void RotatingTurnsPositionsAndDirections()
    {
        var bp = Load("egg-burner.txt");
        var a = bp.Entities[0];
        double x = a.X, y = a.Y;
        int dir = a.Direction;
        Transform.Rotate([a], 0, 0, clockwise: true, _ => true);
        Assert.AreEqual(-y, a.X);
        Assert.AreEqual(x, a.Y);
        Assert.AreEqual((dir + 4) % 16, a.Direction);
        Transform.Rotate([a], 0, 0, clockwise: false, _ => true);
        Assert.AreEqual((x, y, dir), (a.X, a.Y, a.Direction));
        // Four quarter turns of a whole blueprint come back to the same JSON.
        string before = Json(bp);
        for (int i = 0; i < 4; i++) Transform.Rotate(bp.Entities, 0.5, 0.5, true, _ => true);
        Assert.AreEqual(before, Json(bp));
    }

    [TestMethod]
    public void FlippingReflectsPositionsAndTakesEachBuildingsOwnFlip()
    {
        var bp = Load("egg-burner.txt");
        var e = bp.Entities[0];
        e.X = 3.5;
        e.Y = -1.5;
        e.Direction = 4;
        Transform.Flip([e], 0.5, 0.5, horizontal: true, x => (12, !x.Mirror));
        Assert.AreEqual(-2.5, e.X, "reflected about x = 0.5");
        Assert.AreEqual(-1.5, e.Y, "left to right keeps y");
        Assert.AreEqual(12, e.Direction);
        Assert.IsTrue(e.Mirror);
        Transform.Flip([e], 0.5, 0.5, horizontal: false, x => (x.Direction, !x.Mirror));
        Assert.AreEqual(2.5, e.Y, "reflected about y = 0.5");
        Assert.IsFalse(e.Mirror);
        Assert.IsNull(e.Json["mirror"], "the game leaves out false");
    }

    [TestMethod]
    public void HistoryTracksWhetherThereIsAnythingToSave()
    {
        var bp = Load("egg-burner.txt");
        var history = new EditHistory(bp);
        Assert.IsFalse(history.IsDirty);
        history.Apply(new ChangeEntities("Move", [bp.Entities[0]], e => e.X += 1));
        Assert.IsTrue(history.IsDirty);
        history.MarkSaved();
        Assert.IsFalse(history.IsDirty);
        history.Undo();
        Assert.IsTrue(history.IsDirty, "undone past the save");
        history.Redo();
        Assert.IsFalse(history.IsDirty, "back to what was saved");
        Assert.IsFalse(history.CanRedo);
    }

    private static JsonObject Belt(double x, double y) =>
        new() { ["entity_number"] = 1, ["name"] = "transport-belt", ["position"] = new JsonObject { ["x"] = x, ["y"] = y }, ["direction"] = 4 };

    [TestMethod]
    public void ADragIsOneStepOfUndo()
    {
        var bp = Load("egg-burner.txt");
        string before = Json(bp);
        var history = new EditHistory(bp);
        history.Apply(new ChangeEntities("Move", [bp.Entities[0]], e => e.X += 1));
        string moved = Json(bp);
        history.BeginGroup();
        for (int i = 0; i < 5; i++) history.Apply(new AddEntities(bp, new Fragment([Belt(100.5 + i, 100.5)], [])));
        history.Apply(new SetTiles([new BlueprintTile("stone-path", 100, 101), new BlueprintTile("stone-path", 101, 101)]));
        history.Apply(new RemoveEntities([bp.Entities[1]]));
        Assert.IsTrue(history.Grouping);
        var group = history.EndGroup();
        Assert.IsNotNull(group);
        StringAssert.StartsWith(group.Description, "Placed 5 transport-belt, removed ");
        StringAssert.EndsWith(group.Description, ", laid 2 stone-path");
        string after = Json(bp);

        Assert.AreSame(group, history.NextUndo, "the toolbar names the whole drag");
        Assert.AreSame(group, history.Undo());
        Assert.AreSame(group, history.NextRedo);
        Assert.AreEqual(moved, Json(bp), "one undo takes the whole drag");
        history.Redo();
        Assert.AreEqual(after, Json(bp), "one redo puts it all back");
        history.Undo();
        history.Undo();
        Assert.AreEqual(before, Json(bp));
        Assert.IsFalse(history.CanUndo);
    }

    [TestMethod]
    public void AGroupOfOneOrNoneStaysAsItIs()
    {
        var bp = Load("egg-burner.txt");
        var history = new EditHistory(bp);
        history.BeginGroup();
        Assert.IsNull(history.EndGroup(), "nothing in it");
        history.BeginGroup();
        var add = new AddEntities(bp, new Fragment([Belt(100.5, 100.5)], []));
        history.Apply(add);
        Assert.IsNull(history.EndGroup());
        Assert.AreSame(add, history.Undo(), "the one edit, with its own description");
        Assert.IsNull(history.EndGroup(), "no group open");
    }

    [TestMethod]
    public void UndoInADragClosesTheGroupFirst()
    {
        var bp = Load("egg-burner.txt");
        string before = Json(bp);
        var history = new EditHistory(bp);
        history.BeginGroup();
        history.Apply(new AddEntities(bp, new Fragment([Belt(100.5, 100.5)], [])));
        history.Apply(new AddEntities(bp, new Fragment([Belt(101.5, 100.5)], [])));
        Assert.AreEqual("Placed 2 transport-belt", history.Undo()!.Description);
        Assert.IsFalse(history.Grouping);
        Assert.AreEqual(before, Json(bp));
    }

    [TestMethod]
    public void ADragSavedAtItsEndIsStillSaved()
    {
        var bp = Load("egg-burner.txt");
        var history = new EditHistory(bp);
        history.BeginGroup();
        history.Apply(new AddEntities(bp, new Fragment([Belt(100.5, 100.5)], [])));
        history.MarkSaved(); // the save timer ran mid-drag
        history.Apply(new AddEntities(bp, new Fragment([Belt(101.5, 100.5)], [])));
        history.MarkSaved(); // and again after its last building
        history.EndGroup();
        Assert.IsFalse(history.IsDirty);
        history.BeginGroup();
        history.Apply(new AddEntities(bp, new Fragment([Belt(102.5, 100.5)], [])));
        history.MarkSaved();
        history.Apply(new AddEntities(bp, new Fragment([Belt(103.5, 100.5)], [])));
        history.EndGroup();
        Assert.IsTrue(history.IsDirty, "the last building wasn't saved");
    }

    [TestMethod]
    public void SummariesNameOneKindAndCountMixedOnes()
    {
        var bp = Load("egg-burner.txt");
        var belt = new AddEntities(bp, new Fragment([Belt(100.5, 100.5)], []));
        var two = new AddEntities(bp, new Fragment([Belt(100.5, 100.5), Belt(101.5, 100.5)], []));
        var pole = new AddEntities(bp, new Fragment([new JsonObject { ["entity_number"] = 1, ["name"] = "small-electric-pole", ["position"] = new JsonObject { ["x"] = 0.5, ["y"] = 0.5 } }], []));
        Assert.AreEqual("Placed 3 transport-belt", EditHistory.Summarize([belt, two]));
        Assert.AreEqual("Placed 2 buildings", EditHistory.Summarize([belt, pole]));
        Assert.AreEqual("Placed 2 buildings", EditHistory.Summarize([new CombinedEdit("x", belt, pole)]), "inside combined edits too");
        Assert.AreEqual("Added a wire", EditHistory.Summarize([new AddWires([new BlueprintWire(1, 5, 2, 5)])]), "nothing counted: the last description");
    }
}
