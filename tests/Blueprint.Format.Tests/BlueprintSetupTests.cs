using System.Text.Json.Nodes;

namespace Blueprint.Format.Tests;

/// <summary>The blueprint item's own settings (docs/blueprint-setup.md §3): placed and undone as the game writes them.</summary>
[TestClass]
public sealed class BlueprintSetupTests
{
    private static Blueprint Parse(string json) => new((JsonObject)JsonNode.Parse(json)!);

    private static string Keys(JsonObject o) => string.Join(",", o.Select(kv => kv.Key));

    [TestMethod]
    public void NewKeysGoWhereTheGameExportsThem()
    {
        // The game's own order, with keys missing.
        var bp = Parse("""{"icons":[],"entities":[],"wires":[],"item":"blueprint","label":"A","version":1}""");
        BlueprintSetup.Put(bp.Json, "description", "D", BlueprintSetup.BlueprintOrder);
        BlueprintSetup.Put(bp.Json, "tiles", new JsonArray(), BlueprintSetup.BlueprintOrder);
        Assert.AreEqual("description,icons,entities,wires,tiles,item,label,version", Keys(bp.Json));

        // A new blueprint (CreateFile writes entities, item, label, version, as the game): icons and description first.
        var made = Blueprint.CreateFile("New").Blueprints[0].Blueprint;
        BlueprintSetup.Put(made.Json, "icons", new JsonArray(), BlueprintSetup.BlueprintOrder);
        BlueprintSetup.Put(made.Json, "description", "D", BlueprintSetup.BlueprintOrder);
        Assert.AreEqual("description,icons,entities,item,label,version", Keys(made.Json));

        // An older order (item, label, description, entities): icons after the description, the rest untouched.
        var old = Parse("""{"item":"blueprint","label":"A","description":"D","entities":[],"version":1}""");
        BlueprintSetup.Put(old.Json, "icons", new JsonArray(), BlueprintSetup.BlueprintOrder);
        Assert.AreEqual("item,label,description,icons,entities,version", Keys(old.Json));

        // A key already there keeps its place.
        BlueprintSetup.Put(old.Json, "label", "B", BlueprintSetup.BlueprintOrder);
        Assert.AreEqual("item,label,description,icons,entities,version", Keys(old.Json));
        Assert.AreEqual("B", BlueprintSetup.Label(old.Json));
    }

    [TestMethod]
    public void BooksAndPlannersTakeTheirOwnOrders()
    {
        var book = (JsonObject)JsonNode.Parse("""{"blueprints":[],"item":"blueprint-book","label":"B","active_index":0,"version":1}""")!;
        BlueprintSetup.Put(book, "icons", new JsonArray(), BlueprintSetup.BookOrder);
        BlueprintSetup.Put(book, "description", "D", BlueprintSetup.BookOrder);
        Assert.AreEqual("blueprints,item,label,description,icons,active_index,version", Keys(book));

        var settings = (JsonObject)JsonNode.Parse("""{"entity_filters":[],"tile_selection_mode":2}""")!;
        BlueprintSetup.Put(settings, "icons", new JsonArray(), BlueprintSetup.PlannerSettingsOrder);
        BlueprintSetup.Put(settings, "description", "D", BlueprintSetup.PlannerSettingsOrder);
        Assert.AreEqual("entity_filters,tile_selection_mode,description,icons", Keys(settings));

        var planner = (JsonObject)JsonNode.Parse("""{"settings":{},"item":"deconstruction-planner","version":1}""")!;
        BlueprintSetup.Put(planner, "label", "P", BlueprintSetup.PlannerOrder);
        Assert.AreEqual("settings,item,label,version", Keys(planner));
    }

    [TestMethod]
    public void IconsKeepTheirSlotsTypesAndQualities()
    {
        var bp = Parse("""
            {"icons":[{"signal":{"name":"solar-panel","quality":"legendary"},"index":1},{"signal":{"type":"virtual","name":"signal-A"},"index":3}],"item":"blueprint"}
            """);
        var icons = BlueprintSetup.Icons(bp.Json);
        Assert.HasCount(2, icons);
        Assert.AreEqual(new BlueprintIcon(1, new SignalId("item", "solar-panel", "legendary")), icons[0]);
        Assert.AreEqual(new BlueprintIcon(3, new SignalId("virtual", "signal-A")), icons[1]);
        // Written back as the game writes them: {signal, index}, type left out for items, normal left out.
        Assert.AreEqual(bp.Json["icons"]!.ToJsonString(), BlueprintSetup.IconsNode(icons)!.ToJsonString());
        Assert.AreEqual("""[{"signal":{"name":"iron-plate"},"index":2}]""",
            BlueprintSetup.IconsNode([new BlueprintIcon(2, new SignalId("item", "iron-plate"))])!.ToJsonString());
        Assert.IsNull(BlueprintSetup.IconsNode([]));
    }

    [TestMethod]
    public void TextIsCutToTheGamesLimitsAndEmptyRemovesIt()
    {
        Assert.AreEqual(200, BlueprintSetup.TextNode(new string('a', 300), BlueprintSetup.LabelLimit)!.GetValue<string>().Length);
        Assert.AreEqual(500, BlueprintSetup.TextNode(new string('d', 5000), BlueprintSetup.DescriptionLimit)!.GetValue<string>().Length);
        Assert.IsNull(BlueprintSetup.TextNode("", BlueprintSetup.LabelLimit));
        Assert.IsNull(BlueprintSetup.TextNode(null, BlueprintSetup.LabelLimit));
    }

    [TestMethod]
    public void SetKeysUndoesToTheSameJson()
    {
        const string json = """{"icons":[{"signal":{"name":"wooden-chest"},"index":1}],"entities":[{"entity_number":1,"name":"wooden-chest","position":{"x":0.5,"y":0.5}}],"item":"blueprint","label":"Old","version":1}""";
        var bp = Parse(json);
        var entity = bp.Entities[0];
        var history = new EditHistory(bp);
        var edit = new SetKeys("Set it up", [
            ("label", JsonValue.Create("New")),
            ("description", JsonValue.Create("A description")),
            ("icons", null),
        ]);
        Assert.IsTrue(edit.InfoOnly);
        history.Apply(edit);
        Assert.AreEqual("""{"description":"A description","entities":[{"entity_number":1,"name":"wooden-chest","position":{"x":0.5,"y":0.5}}],"item":"blueprint","label":"New","version":1}""",
            bp.Json.ToJsonString());
        Assert.AreSame(entity, bp.Entities[0]); // the buildings are left alone
        history.Undo();
        Assert.AreEqual(json, bp.Json.ToJsonString());
        history.Redo();
        Assert.AreEqual("New", BlueprintSetup.Label(bp.Json));
        Assert.IsNull(bp.Json["icons"]);
        history.Undo();
        Assert.AreEqual(json, bp.Json.ToJsonString());
    }

    [TestMethod]
    public void SetKeysKnowsWhenItChangesNothing()
    {
        var bp = Parse("""{"item":"blueprint","label":"A"}""");
        Assert.IsTrue(new SetKeys("Same", [("label", JsonValue.Create("A"))]).ChangesNothing(bp));
        Assert.IsTrue(new SetKeys("None", [("description", null)]).ChangesNothing(bp));
        Assert.IsFalse(new SetKeys("Other", [("label", JsonValue.Create("B"))]).ChangesNothing(bp));
        Assert.IsFalse(new SetKeys("Grid", [("snap-to-grid", new JsonObject { ["x"] = 4, ["y"] = 4 })]).InfoOnly);
    }

    /// <summary>Sets a label "follow" after each forward step, as the default icons follow the contents.</summary>
    private sealed class Follower : IStepFollower
    {
        public int Befores, Afters;

        public object? Before(Blueprint blueprint, IEdit? edit)
        {
            Befores++;
            return edit is SetKeys s && s.Sets("icons", out _) ? null : true; // icons set by hand: not followed
        }

        public IEdit? After(Blueprint blueprint, object? before, IEdit? edit)
        {
            Afters++;
            if (before is null) return null;
            string count = (blueprint.Json["entities"] as JsonArray)?.Count.ToString() ?? "0";
            return BlueprintSetup.Label(blueprint.Json) == count ? null : new SetKeys("Follow", [("label", JsonValue.Create(count))]);
        }
    }

    private static SetKeys Entities(int n) => new("Entities", [("entities", new JsonArray(Enumerable.Range(1, n).Select(i => (JsonNode)new JsonObject { ["entity_number"] = i }).ToArray()))]);

    [TestMethod]
    public void AFollowerJoinsTheSameStepAndNeverRunsOnUndo()
    {
        var bp = Parse("""{"entities":[],"item":"blueprint","version":1}""");
        string before = bp.Json.ToJsonString();
        var follower = new Follower();
        var history = new EditHistory(bp) { Follower = follower };

        history.Apply(Entities(2));
        Assert.AreEqual("2", BlueprintSetup.Label(bp.Json));
        history.Undo(); // one step: the follow-up goes with it
        Assert.AreEqual(before, bp.Json.ToJsonString());
        int afters = follower.Afters;
        history.Redo();
        Assert.AreEqual("2", BlueprintSetup.Label(bp.Json));
        Assert.AreEqual(afters, follower.Afters, "redo runs no follower");

        // A group is followed once, at its end.
        follower.Befores = follower.Afters = 0;
        history.BeginGroup();
        history.Apply(Entities(3));
        history.Apply(Entities(5));
        Assert.AreEqual("2", BlueprintSetup.Label(bp.Json), "not followed mid-group");
        history.EndGroup();
        Assert.AreEqual((1, 1), (follower.Befores, follower.Afters));
        Assert.AreEqual("5", BlueprintSetup.Label(bp.Json));
        history.Undo();
        Assert.AreEqual("2", BlueprintSetup.Label(bp.Json));

        // An empty group, and an edit the follower leaves alone, add nothing.
        history.BeginGroup();
        history.EndGroup();
        history.Apply(new SetKeys("Icons", [("icons", new JsonArray())]));
        Assert.AreEqual("2", BlueprintSetup.Label(bp.Json));
    }

    [TestMethod]
    public void GridKeysAreReadAndWrittenWhereTheGameHasThem()
    {
        var basic = Parse("""{"snap-to-grid":{"x":100,"y":100},"absolute-snapping":true,"position-relative-to-grid":{"x":17,"y":69},"icons":[],"entities":[],"item":"blueprint","version":1}""");
        Assert.AreEqual(new GridSettings(100, 100, true, 17, 69), BlueprintSetup.Grid(basic.Json));
        var relative = Parse("""{"snap-to-grid":{"x":16,"y":24},"icons":[],"entities":[],"item":"blueprint","version":1}""");
        Assert.AreEqual(new GridSettings(16, 24), BlueprintSetup.Grid(relative.Json));
        Assert.IsNull(BlueprintSetup.Grid(Parse("""{"item":"blueprint"}""").Json));

        // Written in the export order, and undone to the same JSON.
        var bp = Parse("""{"description":"D","icons":[],"entities":[],"item":"blueprint","label":"A","version":1}""");
        string before = bp.Json.ToJsonString();
        var history = new EditHistory(bp);
        history.Apply(new SetKeys("Grid", BlueprintSetup.GridValues(new GridSettings(9, 14, true, 5, 2))));
        Assert.AreEqual("description,snap-to-grid,absolute-snapping,position-relative-to-grid,icons,entities,item,label,version", Keys(bp.Json));
        history.Apply(new SetKeys("Relative", BlueprintSetup.GridValues(new GridSettings(9, 14))));
        Assert.AreEqual("description,snap-to-grid,icons,entities,item,label,version", Keys(bp.Json));
        history.Undo();
        history.Undo();
        Assert.AreEqual(before, bp.Json.ToJsonString());

        Assert.AreEqual(5, BlueprintSetup.Mod(-40, 9));
        Assert.AreEqual(2, BlueprintSetup.Mod(-40, 14));
    }

    [TestMethod]
    public void MoveAllMovesBuildingsAndTilesAndUndoesExactly()
    {
        var bp = Parse("""{"entities":[{"entity_number":1,"name":"wooden-chest","position":{"x":0.5,"y":1.5}}],"tiles":[{"position":{"x":-1,"y":2},"name":"concrete"}],"item":"blueprint","version":1}""");
        string before = bp.Json.ToJsonString();
        var history = new EditHistory(bp);
        history.Apply(new MoveAll(4, -2));
        Assert.AreEqual((4.5, -0.5), (bp.Entities[0].X, bp.Entities[0].Y));
        Assert.AreEqual(new BlueprintTile("concrete", 3, 0), bp.Tiles[0]);
        history.Undo();
        Assert.AreEqual(before, bp.Json.ToJsonString());
    }

    [TestMethod]
    public void TheCellInHandTurnsAndFlipsWithTheContents()
    {
        // A 9x14 cell from 0,0, a chest at its corner tile; turned about a tile corner, the cell stays whole tiles around it.
        var held = new HeldBlueprint([(JsonObject)JsonNode.Parse("""{"entity_number":1,"name":"wooden-chest","position":{"x":0.5,"y":0.5}}""")!], [], [], 1);
        held.SetGrid(new GridSettings(9, 14, true, 5, 2));
        held.Rotate(4, 8, clockwise: true, e => e.Direction);
        Assert.AreEqual((-2, 4, 14, 9), held.Cell);
        Assert.AreEqual((14, 9), (held.Grid!.Width, held.Grid.Height));
        var chest = held.Entities[0];
        Assert.IsTrue(chest.X > held.Cell.X && chest.X < held.Cell.X + 14 && chest.Y > held.Cell.Y && chest.Y < held.Cell.Y + 9);
        Assert.AreEqual((5, 2), (held.Grid.OffsetX, held.Grid.OffsetY), "a turn keeps the offset");
        held.Rotate(4, 8, clockwise: false, e => e.Direction);
        Assert.AreEqual((0, 0, 9, 14), held.Cell);
        held.Flip(4, 8, horizontal: true, e => (e.Direction, e.Mirror));
        Assert.AreEqual((-1, 0, 9, 14), held.Cell);
        Assert.AreEqual(7.5, held.Entities[0].X); // the chest at the cell's far corner tile
        held.Move(3, 5);
        Assert.AreEqual((2, 5, 9, 14), held.Cell);

        // Encoded, positions count from the cell's corner and the grid is written.
        var json = (JsonObject)BlueprintString.Decode(held.Encode())["blueprint"]!;
        Assert.AreEqual(new GridSettings(9, 14, true, 5, 2), BlueprintSetup.Grid(json));
        var e = (JsonObject)json["entities"]![0]!;
        Assert.AreEqual(8.5, e["position"]!["x"]!.GetValue<double>());
        Assert.AreEqual(0.5, e["position"]!["y"]!.GetValue<double>());

        held.MoveAbsoluteGrid(-6, 13);
        Assert.AreEqual((8, 1), (held.Grid!.OffsetX, held.Grid.OffsetY));
    }
}
