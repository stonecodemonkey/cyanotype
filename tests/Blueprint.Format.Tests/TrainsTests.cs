using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.Format.Tests;

/// <summary>Trains in a blueprint (m5-plan §5 B1, B5): the records in <c>stock_connections</c> and the schedules.</summary>
[TestClass]
public sealed class TrainsTests
{
    private const string Probe = @"C:\My\factorio\game-reference\rails\results.txt";
    private const string Session = @"C:\My\factorio\game-reference\rails\train-session-results.txt";

    private static JsonObject Vehicle(int n, string name, double x, double o) => new()
    {
        ["entity_number"] = n, ["name"] = name, ["position"] = new JsonObject { ["x"] = x, ["y"] = 1 },
        ["enable_logistics_while_moving"] = false, ["orientation"] = o,
    };

    private static Blueprint Make(JsonArray entities, JsonArray? stock = null, JsonArray? schedules = null)
    {
        var json = new JsonObject { ["entities"] = entities };
        if (schedules is not null) json["schedules"] = schedules;
        if (stock is not null) json["stock_connections"] = stock;
        json["item"] = "blueprint";
        json["version"] = Blueprint.DefaultVersion;
        return new Blueprint(json);
    }

    private static JsonObject Plan(params int[] locomotives) => new()
    {
        ["locomotives"] = new JsonArray(locomotives.Select(n => (JsonNode)n).ToArray()),
        ["schedule"] = new JsonObject { ["records"] = new JsonArray() },
    };

    private static string? Export(string file, string name)
    {
        if (!File.Exists(file)) return null;
        string prefix = "BP " + name + " ";
        return File.ReadLines(file).FirstOrDefault(l => l.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
    }

    [TestMethod]
    public void OrientationIsWrittenAfterLogistics()
    {
        var e = new BlueprintEntity(new JsonObject { ["entity_number"] = 1, ["name"] = "locomotive", ["position"] = new JsonObject { ["x"] = 0, ["y"] = 0 },
            ["enable_logistics_while_moving"] = false, ["color"] = new JsonObject() });
        e.Orientation = 0.25;
        CollectionAssert.AreEqual(new[] { "entity_number", "name", "position", "enable_logistics_while_moving", "orientation", "color" },
            e.Json.Select(p => p.Key).ToArray());
    }

    [TestMethod]
    public void RemovingAVehicleDropsItsRecordAndReferences()
    {
        var bp = Make(new JsonArray(Vehicle(1, "locomotive", 10, 0.25), Vehicle(2, "cargo-wagon", 3, 0.25)),
            new JsonArray(Trains.Write(new StockLink(1, null, 2)), Trains.Write(new StockLink(2, 1, null))),
            new JsonArray(Plan(1)));
        string before = bp.Json.ToJsonString();
        var edit = new RemoveEntities([bp.Entities[1]]);
        edit.Do(bp);
        Assert.AreEqual("""[{"stock":1}]""", bp.Json["stock_connections"]!.ToJsonString());
        edit.Undo(bp);
        Assert.AreEqual(before, bp.Json.ToJsonString());

        var all = new RemoveEntities(bp.Entities.ToList());
        all.Do(bp);
        Assert.IsNull(bp.Json["stock_connections"]);
        Assert.IsNull(bp.Json["schedules"]);
        all.Undo(bp);
        Assert.AreEqual(before, bp.Json.ToJsonString());
    }

    [TestMethod]
    public void TheArrayGoesWhereTheGameWritesIt()
    {
        var bp = Make(new JsonArray());
        bp.Json["wires"] = new JsonArray();
        bp.Json.Remove("item"); bp.Json.Remove("version");
        bp.Json["tiles"] = new JsonArray();
        var add = new AddEntities(bp, new Fragment([Vehicle(1, "locomotive", 0, 0)], [], null, [Trains.Write(new StockLink(1, null, null))]));
        add.Do(bp);
        CollectionAssert.AreEqual(new[] { "entities", "stock_connections", "wires", "tiles" }, bp.Json.Select(p => p.Key).ToArray());
        add.Undo(bp);
        CollectionAssert.AreEqual(new[] { "entities", "wires", "tiles" }, bp.Json.Select(p => p.Key).ToArray());

        bp.Json.Insert(1, "schedules", new JsonArray());
        new SetTrains("t", new JsonArray(Trains.Write(new StockLink(1, null, null)))).Do(bp);
        CollectionAssert.AreEqual(new[] { "entities", "schedules", "stock_connections", "wires", "tiles" }, bp.Json.Select(p => p.Key).ToArray());
    }

    [TestMethod]
    public void JoiningFillsBothEnds()
    {
        // A locomotive heading east at x 10; a wagon joins behind it (its own front meets the locomotive's back).
        var bp = Make(new JsonArray(Vehicle(1, "locomotive", 10, 0.25), Vehicle(2, "cargo-wagon", 3, 0.25)),
            new JsonArray(Trains.Write(new StockLink(1, null, null))));
        var (stock, schedules) = Trains.Join(bp.Json, new StockLink(2, 1, null), new Dictionary<int, bool> { [1] = false }, n => n == 1);
        Assert.AreEqual("""[{"stock":1,"back":2},{"stock":2,"front":1}]""", stock.ToJsonString());
        Assert.IsNull(schedules);
    }

    [TestMethod]
    public void ANeighbourWithoutARecordGetsOne()
    {
        // B5: a blueprint written without records (or edited by hand); the locomotive gets one as the wagon joins it.
        var bp = Make(new JsonArray(Vehicle(1, "locomotive", 10, 0.25), Vehicle(2, "cargo-wagon", 3, 0.25)), null);
        var (stock, _) = Trains.Join(bp.Json, new StockLink(2, 1, null), new Dictionary<int, bool> { [1] = false }, n => n == 1);
        Assert.AreEqual("""[{"stock":2,"front":1},{"stock":1,"back":2}]""", stock.ToJsonString());
    }

    [TestMethod]
    public void ALocomotiveJoiningATrainRidesItsSchedule()
    {
        // The session's 7a: a locomotive, facing west, joined behind a scheduled one.
        var bp = Make(new JsonArray(Vehicle(5, "locomotive", 30, 0.25), Vehicle(9, "locomotive", 23, 0.75)),
            new JsonArray(Trains.Write(new StockLink(5, null, null))), new JsonArray(Plan(5)));
        var (_, schedules) = Trains.Join(bp.Json, new StockLink(9, null, 5), new Dictionary<int, bool> { [5] = false }, _ => true);
        Assert.AreEqual("[5,9]", schedules![0]!["locomotives"]!.ToJsonString());
    }

    [TestMethod]
    public void TwoScheduledTrainsJoinedKeepTheBackSidesSchedule()
    {
        // The session's 7b: trains west (locomotive 1, wagon 2) and east (wagon 3, locomotive 4); a wagon 5 between,
        // its back toward the west train. One schedule stays, the west train's, listing both locomotives.
        var bp = Make(new JsonArray(Vehicle(1, "locomotive", 12, 0.75), Vehicle(2, "cargo-wagon", 19, 0.25),
                Vehicle(3, "cargo-wagon", 33, 0.25), Vehicle(4, "locomotive", 40, 0.25), Vehicle(5, "cargo-wagon", 26, 0.25)),
            new JsonArray(Trains.Write(new StockLink(1, null, 2)), Trains.Write(new StockLink(2, null, 1)),
                Trains.Write(new StockLink(4, null, 3)), Trains.Write(new StockLink(3, 4, null))),
            new JsonArray(Plan(4), Plan(1)));
        bp.Json["schedules"]![0]!["schedule"]!["records"] = new JsonArray("east");
        bp.Json["schedules"]![1]!["schedule"]!["records"] = new JsonArray("west");
        var (stock, schedules) = Trains.Join(bp.Json, new StockLink(5, 3, 2), new Dictionary<int, bool> { [3] = false, [2] = true },
            n => n is 1 or 4);
        Assert.AreEqual(1, schedules!.Count);
        Assert.AreEqual("""["west"]""", schedules[0]!["schedule"]!["records"]!.ToJsonString());
        Assert.AreEqual("[1,4]", schedules[0]!["locomotives"]!.ToJsonString());
        Assert.AreEqual("""{"stock":2,"front":5,"back":1}""", stock[1]!.ToJsonString());
        Assert.AreEqual("""{"stock":3,"front":4,"back":5}""", stock[3]!.ToJsonString());
    }

    [TestMethod]
    public void ACopyKeepsTheTrainRenumbered()
    {
        if (Export(Probe, "train-straight") is not { } s) { Assert.Inconclusive("No probe results at " + Probe); return; }
        var bp = BlueprintFile.Decode(s).Blueprints[0].Blueprint;
        var held = HeldBlueprint.Of(bp);
        var copy = BlueprintFile.Decode(held.Encode()).Blueprints[0].Blueprint;
        Assert.IsTrue(JsonNode.DeepEquals(Renumber(bp), Renumber(copy)), "the train's records survive a copy");
    }

    /// <summary>The train's records with entity numbers replaced by the vehicles' order among vehicles.</summary>
    private static JsonArray Renumber(Blueprint bp)
    {
        var order = bp.Entities.Where(e => e.Orientation is not null).Select((e, i) => (e.EntityNumber, i)).ToDictionary(p => p.EntityNumber, p => p.i);
        return new JsonArray(Trains.Links(bp.Json).OrderBy(l => order[l.Stock])
            .Select(l => (JsonNode)Trains.Write(new StockLink(order[l.Stock], l.Front is { } f ? order[f] : null, l.Back is { } b ? order[b] : null))).ToArray());
    }

    [TestMethod]
    [DataRow(Probe, "train-straight", "train-turned-east", "turn")]
    [DataRow(Probe, "train-straight", "train-flip-h", "h")]
    [DataRow(Probe, "train-straight", "train-flip-v", "v")]
    [DataRow(Session, "12-diagonal", "12-diagonal-flip-h", "h")]
    [DataRow(Session, "12-diagonal", "12-diagonal-flip-v", "v")]
    [DataRow(Session, "12-curve", "12-curve-flip-h", "h")]
    [DataRow(Session, "12-curve", "12-curve-flip-v", "v")]
    public void TurnedAndFlippedAsTheGameDoes(string file, string from, string to, string how)
    {
        if (Export(file, from) is not { } a || Export(file, to) is not { } b) { Assert.Inconclusive("No results at " + file); return; }
        var source = BlueprintFile.Decode(a).Blueprints[0].Blueprint;
        var target = BlueprintFile.Decode(b).Blueprints[0].Blueprint;
        var held = HeldBlueprint.Of(source);
        if (how == "turn") held.Rotate(0, 0, true, e => e.Direction);
        else held.Flip(0, 0, how == "h", e => (e.Direction, e.Mirror));
        var mine = BlueprintFile.Decode(held.Encode()).Blueprints[0].Blueprint;
        var vehicles = mine.Entities.Where(e => e.Orientation is not null).ToList();
        var theirs = target.Entities.Where(e => e.Orientation is not null).ToList();
        Assert.AreEqual(theirs.Count, vehicles.Count);
        // Match vehicles by their place relative to the train's middle, which both keep.
        double mx = vehicles.Average(v => v.X), my = vehicles.Average(v => v.Y), tx = theirs.Average(v => v.X), ty = theirs.Average(v => v.Y);
        foreach (var t in theirs)
        {
            var m = vehicles.Single(v => v.Name == t.Name
                && Math.Abs(v.X - mx - (t.X - tx)) < 0.01 && Math.Abs(v.Y - my - (t.Y - ty)) < 0.01);
            Assert.AreEqual(t.Orientation!.Value, m.Orientation!.Value, 1e-6, $"{t.Name} at {t.X},{t.Y}");
        }
        CollectionAssert.AreEquivalent(ByPlace(target), ByPlace(mine), "the records keep their sides");
    }

    /// <summary>Each record as text, its vehicles named by their place relative to the train's middle.</summary>
    private static List<string> ByPlace(Blueprint bp)
    {
        var vehicles = bp.Entities.Where(e => e.Orientation is not null).ToList();
        double mx = vehicles.Average(v => v.X), my = vehicles.Average(v => v.Y);
        var place = vehicles.ToDictionary(v => v.EntityNumber, v => $"({Math.Round(v.X - mx, 1)},{Math.Round(v.Y - my, 1)})");
        return Trains.Links(bp.Json).Select(l => $"{place[l.Stock]} front {(l.Front is { } f ? place[f] : "-")} back {(l.Back is { } b ? place[b] : "-")}").ToList();
    }

    [TestMethod]
    public void AWagonsFiltersAndLimitAreWrittenAsTheGameWritesThem()
    {
        // B6, as train-straight writes them: bar before filters; neither left: inventory back to null.
        var wagon = new BlueprintEntity(JsonNode.Parse("""{"entity_number":1,"name":"cargo-wagon","position":{"x":0,"y":0},"orientation":0.25,"inventory":null}""")!.AsObject());
        Vehicles.SetFilter(wagon, 2, ItemFilter.Of("copper-plate", "normal"));
        Vehicles.SetFilter(wagon, 1, ItemFilter.Of("iron-plate", "normal"));
        Vehicles.SetBar(wagon, 10);
        Assert.AreEqual("""{"bar":10,"filters":[{"index":1,"name":"iron-plate","quality":"normal","comparator":"="},{"index":2,"name":"copper-plate","quality":"normal","comparator":"="}]}""",
            wagon.Json["inventory"]!.ToJsonString());
        Assert.AreEqual(10, Vehicles.Bar(wagon));
        Assert.AreEqual("iron-plate", Vehicles.Filters(wagon)[1].Name);
        Vehicles.SetFilter(wagon, 1, null);
        Vehicles.SetFilter(wagon, 2, null);
        Vehicles.SetBar(wagon, null);
        Assert.AreEqual("""{"entity_number":1,"name":"cargo-wagon","position":{"x":0,"y":0},"orientation":0.25,"inventory":null}""", wagon.Json.ToJsonString());
        // Copy colour: written only where it differs from the prototype's default, before color.
        var locomotive = new BlueprintEntity(JsonNode.Parse("""{"entity_number":2,"name":"locomotive","position":{"x":0,"y":0},"orientation":0.25,"color":{"r":1,"g":0,"b":0,"a":1}}""")!.AsObject());
        Vehicles.SetCopiesStopColor(locomotive, false, prototypeDefault: true);
        CollectionAssert.AreEqual(new[] { "entity_number", "name", "position", "orientation", "copy_color_from_train_stop", "color" }, locomotive.Json.Select(p => p.Key).ToArray());
        Assert.IsFalse(Vehicles.CopiesStopColor(locomotive, true));
        Vehicles.SetCopiesStopColor(locomotive, true, prototypeDefault: true);
        Assert.IsNull(locomotive.Json["copy_color_from_train_stop"]);
    }
}
