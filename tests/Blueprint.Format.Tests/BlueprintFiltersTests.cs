using System.Text.Json.Nodes;

namespace Blueprint.Format.Tests;

/// <summary>
/// The blueprint tool's filters (docs/blueprint-tool.md §4.4), each row against what the game exported in the session
/// (§10, tools/blueprint-tool-session): the full area's assembler with modules, chest, car with coal, locomotive with
/// coal and a schedule, wagon, named stop and concrete.
/// </summary>
[TestClass]
public sealed class BlueprintFiltersTests
{
    private const string Source = """
        {"entities":[
          {"entity_number":1,"name":"assembling-machine-3","position":{"x":2.5,"y":1.5},"recipe":"iron-gear-wheel",
           "items":[{"id":{"name":"speed-module"},"items":{"in_inventory":[{"inventory":4,"stack":0},{"inventory":4,"stack":1}]}},
                    {"id":{"name":"efficiency-module"},"items":{"in_inventory":[{"inventory":4,"stack":2},{"inventory":4,"stack":3}]}}]},
          {"entity_number":2,"name":"wooden-chest","position":{"x":6.5,"y":1.5}},
          {"entity_number":3,"name":"car","position":{"x":11,"y":1.5},
           "items":[{"id":{"name":"coal"},"items":{"in_inventory":[{"inventory":1,"stack":0,"count":20}]}}]},
          {"entity_number":4,"name":"cargo-wagon","position":{"x":13,"y":9},"direction":4},
          {"entity_number":5,"name":"locomotive","position":{"x":20,"y":9},"direction":4,
           "items":[{"id":{"name":"coal"},"items":{"in_inventory":[{"inventory":1,"stack":0,"count":20}]}}]},
          {"entity_number":6,"name":"train-stop","position":{"x":25,"y":11},"direction":4,"station":"Test stop"},
          {"entity_number":7,"name":"small-electric-pole","position":{"x":8.5,"y":1.5}},
          {"entity_number":8,"name":"medium-electric-pole","position":{"x":40.5,"y":1.5}}],
         "wires":[[7,5,8,5],[1,1,7,1]],
         "schedules":[{"locomotives":[5],"schedule":{"records":[{"station":"Test stop"}]}}],
         "stock_connections":[{"stock":5,"back":4},{"stock":4,"front":5}],
         "tiles":[{"position":{"x":0,"y":0},"name":"concrete"},{"position":{"x":1,"y":0},"name":"concrete"},{"position":{"x":0,"y":1},"name":"stone-path"}],
         "item":"blueprint","label":"Source","version":562949954076673}
        """;

    private static TakenKind Kind(string name) => name switch
    {
        "car" or "spidertron" or "tank" => TakenKind.Vehicle,
        "locomotive" or "cargo-wagon" => TakenKind.RollingStock,
        _ => TakenKind.Building,
    };
    private static bool IsModule(string item) => item.EndsWith("-module", StringComparison.Ordinal);
    private static bool IsFuel(string item) => item is "coal" or "wood";

    private static Blueprint Open() => new((JsonObject)JsonNode.Parse(Source)!);

    // The box: everything but the far pole (entity 8), and all the tiles.
    private static (Blueprint From, Blueprint Filtered) Run(BlueprintFilterSet filters, BlueprintLeaveOuts? left = null, Func<Blueprint, BlueprintLeaveOuts>? leave = null)
    {
        var from = Open();
        var box = from.Entities.Where(e => e.EntityNumber != 8).ToList();
        left ??= leave?.Invoke(from);
        return (from, BlueprintFilters.Apply(from, box, from.Tiles, filters, left, Kind, IsModule, IsFuel));
    }

    private static List<string> Names(Blueprint b) => b.Entities.Select(e => e.Name).ToList();
    private static JsonObject Entity(Blueprint b, string name) => b.Entities.Single(e => e.Name == name).Json;

    [TestMethod]
    public void TheDefaultsLeaveTrainsVehiclesAndTilesOut()
    {
        var (_, b) = Run(BlueprintFilterSet.Defaults);
        CollectionAssert.AreEqual(new[] { "assembling-machine-3", "wooden-chest", "train-stop", "small-electric-pole" }, Names(b));
        Assert.AreEqual(2, ((JsonArray)Entity(b, "assembling-machine-3")["items"]!).Count);
        Assert.AreEqual("Test stop", (string?)Entity(b, "train-stop")["station"]);
        Assert.AreEqual(0, b.Tiles.Count);
    }

    [TestMethod]
    public void ModulesOffDropsTheModulePlansAndTheKey()
    {
        var (_, b) = Run(BlueprintFilterSet.Defaults with { Modules = false, Vehicles = true });
        Assert.IsFalse(Entity(b, "assembling-machine-3").ContainsKey("items"));
        Assert.IsTrue(Entity(b, "car").ContainsKey("items"), "fuel plans stay with Modules off");
    }

    [TestMethod]
    public void SourcesMapEachCloneToTheOpenBlueprintsEntity()
    {
        var from = Open();
        var box = from.Entities.Where(e => e.EntityNumber != 8).ToList();
        var sources = new Dictionary<JsonObject, JsonObject>(ReferenceEqualityComparer.Instance);
        var b = BlueprintFilters.Apply(from, box, from.Tiles, BlueprintFilterSet.Defaults, null, Kind, IsModule, IsFuel, sources);
        Assert.AreEqual(b.Entities.Count, sources.Count);
        foreach (var e in b.Entities)
        {
            var source = sources[e.Json];
            Assert.AreNotSame(e.Json, source, "the clone is a copy");
            Assert.IsTrue(from.Entities.Any(f => ReferenceEquals(f.Json, source)));
            Assert.AreEqual(e.Name, (string?)source["name"]);
        }
    }

    [TestMethod]
    public void StationNamesOffWritesAnEmptyName()
    {
        var (_, b) = Run(BlueprintFilterSet.Defaults with { StationNames = false });
        Assert.AreEqual("", (string?)Entity(b, "train-stop")["station"]);
    }

    [TestMethod]
    public void TrainsBringTheirScheduleAndStock()
    {
        var (_, b) = Run(BlueprintFilterSet.Defaults with { Trains = true });
        CollectionAssert.IsSubsetOf(new[] { "locomotive", "cargo-wagon" }, Names(b));
        var held = BlueprintFilters.Take(b);
        Assert.AreEqual(1, held.Schedules.Count);
        Assert.AreEqual(2, held.Stock.Count);
    }

    [TestMethod]
    public void TrainsOffDropTheirScheduleAndStock()
    {
        var held = BlueprintFilters.Take(Run(BlueprintFilterSet.Defaults).Filtered);
        Assert.AreEqual(0, held.Schedules.Count);
        Assert.AreEqual(0, held.Stock.Count);
    }

    [TestMethod]
    public void FuelOffDropsTheFuelOfLocomotivesAndVehicles()
    {
        var (_, b) = Run(BlueprintFilterSet.Defaults with { Trains = true, Vehicles = true, Fuel = false });
        Assert.IsFalse(Entity(b, "locomotive").ContainsKey("items"));
        Assert.IsFalse(Entity(b, "car").ContainsKey("items"));
        Assert.AreEqual(2, ((JsonArray)Entity(b, "assembling-machine-3")["items"]!).Count);
    }

    [TestMethod]
    public void VehiclesOnTakesTheCarWithItsFuel()
    {
        var (_, b) = Run(BlueprintFilterSet.Defaults with { Vehicles = true });
        Assert.IsTrue(Entity(b, "car").ContainsKey("items"));
    }

    [TestMethod]
    public void EntitiesOffWithTilesOffIsEmpty()
    {
        var (_, b) = Run(BlueprintFilterSet.Defaults with { Entities = false });
        Assert.AreEqual(0, b.Entities.Count);
        Assert.AreEqual(0, b.Tiles.Count);
    }

    [TestMethod]
    public void EntitiesOffWithTilesOnTakesTheTilesOnly()
    {
        var (_, b) = Run(BlueprintFilterSet.Defaults with { Entities = false, Tiles = true });
        Assert.AreEqual(0, b.Entities.Count);
        Assert.AreEqual(3, b.Tiles.Count);
    }

    [TestMethod]
    public void ABoxWithNoBuildingsAlwaysTakesItsTiles()
    {
        var from = Open();
        var b = BlueprintFilters.Apply(from, [], from.Tiles, BlueprintFilterSet.Defaults, null, Kind, IsModule, IsFuel);
        Assert.AreEqual(3, b.Tiles.Count);
    }

    [TestMethod]
    public void LeaveOutsByBuildingTileAndModule()
    {
        var (_, b) = Run(BlueprintFilterSet.Defaults with { Tiles = true }, leave: from =>
        {
            var left = new BlueprintLeaveOuts();
            left.Entities.Add(from.Entities.Single(e => e.Name == "wooden-chest").Json);
            left.Tiles.Add("stone-path");
            left.Modules.Add("speed-module");
            return left;
        });
        CollectionAssert.DoesNotContain(Names(b), "wooden-chest");
        Assert.AreEqual(2, b.Tiles.Count);
        var plans = (JsonArray)Entity(b, "assembling-machine-3")["items"]!;
        Assert.AreEqual(1, plans.Count);
        Assert.AreEqual("efficiency-module", (string?)plans[0]!["id"]!["name"]);
    }

    [TestMethod]
    public void WiresToABuildingLeftOutAreDropped()
    {
        var held = BlueprintFilters.Take(Run(BlueprintFilterSet.Defaults).Filtered);
        // The pole outside the box (8) takes its copper wire with it; the assembler's wire to the pole stays.
        Assert.AreEqual(1, held.Wires.Count);
    }

    [TestMethod]
    public void TheOpenBlueprintIsNeverTouched()
    {
        var (from, _) = Run(BlueprintFilterSet.Defaults with { Modules = false, StationNames = false });
        Assert.AreEqual(JsonNode.Parse(Source)!.ToJsonString(), from.Json.ToJsonString());
    }

    [TestMethod]
    public void TheFiltersKeepTheirDefaultsAndOrder()
    {
        var d = BlueprintFilterSet.Defaults;
        Assert.IsTrue(d.Modules && d.Entities && d.StationNames && d.Fuel);
        Assert.IsFalse(d.Tiles || d.Trains || d.Vehicles);
        Assert.IsFalse(d.With(BlueprintFilter.Modules, false)[BlueprintFilter.Modules]);
        CollectionAssert.AreEqual(new[] { "Modules", "Entities", "Tiles", "StationNames", "Trains", "Fuel", "Vehicles" },
            Enum.GetNames<BlueprintFilter>());
    }

    [TestMethod]
    public void ANewBlueprintWritesItsLabelAndDescriptionWhereTheGameDoes()
    {
        var held = BlueprintFilters.Take(Run(BlueprintFilterSet.Defaults).Filtered);
        held.Label = "Smelter row";
        held.Description = "Two lines\nof text";
        var json = BlueprintString.Decode(held.Encode())["blueprint"]!.AsObject();
        var keys = json.Select(kv => kv.Key).ToList();
        Assert.AreEqual("description", keys[0]);
        Assert.AreEqual(keys.IndexOf("item") + 1, keys.IndexOf("label"));
        Assert.AreEqual("Smelter row", (string?)json["label"]);
        var order = BlueprintSetup.BlueprintOrder.ToList();
        Assert.IsTrue(keys.Select(k => order.IndexOf(k)).SequenceEqual(keys.Select(k => order.IndexOf(k)).Order()), string.Join(",", keys));
    }

    [TestMethod]
    public void NoLabelWritesNoLabelKey()
    {
        var held = BlueprintFilters.Take(Run(BlueprintFilterSet.Defaults).Filtered);
        var json = BlueprintString.Decode(held.Encode())["blueprint"]!.AsObject();
        Assert.IsFalse(json.ContainsKey("label"));
        Assert.IsFalse(json.ContainsKey("description"));
    }
}
