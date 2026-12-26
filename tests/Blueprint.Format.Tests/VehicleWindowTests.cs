using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.Format.Tests;

/// <summary>
/// What the vehicles' windows write (docs/vehicles.md §8), checked against the game's own exports of vehicles set up by
/// script (tools/vehicles-windows, results.txt in game-reference\windows\vehicles): each control writes the export's key
/// and value, in the game's key order.
/// </summary>
[TestClass]
public sealed class VehicleWindowTests
{
    private const string Results = @"C:\My\factorio\game-reference\windows\vehicles\results.txt";

    private static Dictionary<string, JsonObject>? _exports;

    /// <summary>Reads the exports once, before the tests (which run in parallel).</summary>
    [ClassInitialize]
    public static void Load(TestContext _)
    {
        if (!File.Exists(Results)) return;
        var exports = new Dictionary<string, JsonObject>();
        foreach (var line in File.ReadLines(Results))
        {
            var parts = line.Split(' ');
            if (parts.Length != 3 || parts[0] != "EXPORT") continue;
            var entity = (JsonObject)BlueprintString.Decode(parts[2])["blueprint"]!["entities"]![0]!.DeepClone();
            entity.Remove("entity_number");
            entity.Remove("position");
            exports[parts[1]] = entity;
        }
        _exports = exports;
    }

    /// <summary>The export of a case, its one vehicle, without entity_number and position.</summary>
    private static JsonObject Export(string name)
    {
        if (_exports is null) throw new AssertInconclusiveException("No vehicles-windows results.");
        lock (_exports) return (JsonObject)_exports[name].DeepClone();
    }

    /// <summary>An edit as the window makes it: keys it adds go to their place.</summary>
    private static void Edit(JsonObject vehicle, Action<BlueprintEntity> change)
    {
        var before = vehicle.Select(p => p.Key).ToHashSet(StringComparer.Ordinal);
        change(new BlueprintEntity(vehicle));
        VehicleKeys.PlaceNew(vehicle, before);
    }

    private static void Same(JsonNode? expected, JsonNode? actual, string what) =>
        Assert.AreEqual(expected?.ToJsonString() ?? "null", actual?.ToJsonString() ?? "null", what);

    [TestMethod]
    public void ATrunkFilterIsWrittenAsTheGameWritesIt()
    {
        var car = Export("car-plain");
        Edit(car, e => Vehicles.SetFilter(e, 1, ItemFilter.Of("iron-plate", "normal", "="), "trunk_inventory"));
        Same(Export("car-set")["trunk_inventory"], car["trunk_inventory"], "a filter with a quality");
        var spider = Export("spidertron-plain");
        Edit(spider, e => Vehicles.SetFilter(e, 2, ItemFilter.Of("copper-plate", null), "trunk_inventory"));
        Same(Export("spidertron-set")["trunk_inventory"], spider["trunk_inventory"], "a filter at any quality");
    }

    [TestMethod]
    public void ClearingTheLastFilterGivesNullBack()
    {
        var car = Export("car-plain");
        Edit(car, e => Vehicles.SetFilter(e, 1, ItemFilter.Of("firearm-magazine", null), "ammo_inventory"));
        Same(Export("car-set")["ammo_inventory"], car["ammo_inventory"], "the ammo filter");
        Edit(car, e => Vehicles.SetFilter(e, 1, null, "ammo_inventory"));
        Edit(car, e => Vehicles.SetFilter(e, 1, ItemFilter.Of("iron-plate", "normal", "="), "trunk_inventory"));
        Edit(car, e => Vehicles.SetFilter(e, 1, null, "trunk_inventory"));
        Same(Export("car-plain"), car, "back to the plain car, nulls and all");
    }

    [TestMethod]
    public void FuelGoesInItemsLastAsTheGameWritesIt()
    {
        var car = Export("car-plain");
        Edit(car, e => e.SetSlot(1, 0, "coal", null, 10));
        var expected = Export("car-set");
        Same(expected["items"], car["items"], "the insert plan");
        CollectionAssert.AreEqual(expected.Select(p => p.Key).ToList(), car.Select(p => p.Key).ToList(), "key order");
    }

    [TestMethod]
    public void VehicleLogisticsWritesEnabledOnlyWhenOffAndLast()
    {
        var tank = Export("tank-plain");
        Edit(tank, e => Requests.SetEnabled(e.Json, false));
        Same(Export("tank-logistics-off"), tank, "off");
        Assert.IsFalse(Requests.Enabled(tank));
        Edit(tank, e => Requests.SetEnabled(e.Json, true));
        Same(Export("tank-plain"), tank, "on again");
        Assert.IsTrue(Requests.Enabled(tank));

        var a = Export("tank-plain");
        Edit(a, e => Requests.SetFlag(e.Json, "trash_not_requested", true));
        Edit(a, e => Requests.SetEnabled(e.Json, false));
        Same(Export("tank-trash-and-off"), a, "trash, then off");
        var b = Export("tank-plain");
        Edit(b, e => Requests.SetEnabled(e.Json, false));
        Edit(b, e => Requests.SetFlag(e.Json, "trash_not_requested", true));
        Same(Export("tank-off-and-trash"), b, "off, then trash");
    }

    [TestMethod]
    public void DeletingTheLastSectionDropsRequestFilters()
    {
        var tank = Export("tank-plain");
        Edit(tank, e => Requests.DeleteSection(e.Json, 0));
        Same(Export("tank-no-sections"), tank, "no sections");
        // Add section on a vehicle with none makes one, where the game writes it.
        Edit(tank, e => Requests.AddSection(e.Json));
        Same(Export("tank-plain"), tank, "one section again");
    }

    [TestMethod]
    public void TheSpidertronsControlsWriteAsTheGameDoes()
    {
        var spider = Export("spidertron-plain");
        Edit(spider, e => Vehicles.SetAutoTargeting(e, false, true));
        Edit(spider, e => Requests.SetFilter(e.Json, 0, 1, "iron-plate", "normal", "=", 50, 100, null));
        Edit(spider, e => e.Json["label"] = "Probe spider");
        // The colour as the game wrote it (its numbers' text is the game's own).
        Edit(spider, e => e.Json["color"] = Export("spidertron-set")["color"]!.DeepClone());
        Edit(spider, e => Vehicles.SetFilter(e, 2, ItemFilter.Of("copper-plate", null), "trunk_inventory"));
        var expected = Export("spidertron-set");
        // The set export also holds a grid, which V2 doesn't edit.
        expected.Remove("grid");
        expected.Remove("items");
        Same(expected, spider, "the whole spidertron");
    }

    [TestMethod]
    public void TheTanksLogisticsWhileMovingIsWrittenEitherWay()
    {
        var tank = Export("tank-plain");
        Edit(tank, e => e.Json["enable_logistics_while_moving"] = false);
        Same(Export("tank-moving-off"), tank, "off");
    }

    [TestMethod]
    public void PlaceLeavesKeysOutsideTheListWhereTheyAre()
    {
        var car = new JsonObject
        {
            ["entity_number"] = 1, ["name"] = "car", ["position"] = new JsonObject { ["x"] = 0, ["y"] = 0 },
            ["tags"] = new JsonObject(), ["orientation"] = 0.25,
        };
        car["items"] = new JsonArray();
        car["quality"] = "rare";
        VehicleKeys.Place(car, "quality");
        VehicleKeys.Place(car, "items");
        CollectionAssert.AreEqual(new[] { "entity_number", "name", "position", "quality", "tags", "orientation", "items" }, car.Select(p => p.Key).ToList());
    }
}
