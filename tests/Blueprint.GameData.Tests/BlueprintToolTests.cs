using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>
/// Which filters "Set up new blueprint" shows (docs/blueprint-tool.md §4.2 item 6), against the game's shots of the
/// session's plain and full areas (§10), and what the filters do with the game data.
/// </summary>
[TestClass]
public sealed class BlueprintToolTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Protos()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    private static readonly string Coal = """[{"id":{"name":"coal"},"items":{"in_inventory":[{"inventory":1,"stack":0,"count":20}]}}]""";
    private static readonly string Modules = """[{"id":{"name":"speed-module"},"items":{"in_inventory":[{"inventory":4,"stack":0}]}}]""";

    private static Format.Blueprint Of(params (string Name, string? Items, string? Station)[] things)
    {
        var entities = new JsonArray();
        int n = 0;
        foreach (var (name, items, station) in things)
        {
            var e = new JsonObject { ["entity_number"] = ++n, ["name"] = name, ["position"] = new JsonObject { ["x"] = n * 10.5, ["y"] = 0.5 } };
            if (items is not null) e["items"] = JsonNode.Parse(items);
            if (station is not null) e["station"] = station;
            entities.Add(e);
        }
        return new Format.Blueprint(new JsonObject { ["entities"] = entities });
    }

    [TestMethod]
    public void APlainAreaShowsEntitiesAndTiles()
    {
        var b = Of(("wooden-chest", null, null), ("transport-belt", null, null));
        CollectionAssert.AreEqual(new[] { BlueprintFilter.Entities, BlueprintFilter.Tiles }, BlueprintTool.Shown(b.Entities, Protos()).ToArray());
    }

    [TestMethod]
    public void TheFullAreaShowsAllSevenInTheWindowsOrder()
    {
        var b = Of(("assembling-machine-3", Modules, null), ("wooden-chest", null, null), ("car", Coal, null), ("spidertron", null, null),
            ("locomotive", Coal, null), ("cargo-wagon", null, null), ("train-stop", null, "Test stop"));
        CollectionAssert.AreEqual(Enum.GetValues<BlueprintFilter>(), BlueprintTool.Shown(b.Entities, Protos()).ToArray());
    }

    [TestMethod]
    public void VehicleFuelNeedsAVehicleWithFuel()
    {
        var b = Of(("car", null, null));
        CollectionAssert.DoesNotContain(BlueprintTool.Shown(b.Entities, Protos()).ToArray(), BlueprintFilter.Fuel);
        CollectionAssert.Contains(BlueprintTool.Shown(b.Entities, Protos()).ToArray(), BlueprintFilter.Vehicles);
    }

    [TestMethod]
    public void KindsAndItemsFromTheGameData()
    {
        var p = Protos();
        Assert.AreEqual(TakenKind.RollingStock, BlueprintTool.Kind("fluid-wagon", p));
        Assert.AreEqual(TakenKind.Vehicle, BlueprintTool.Kind("tank", p));
        Assert.AreEqual(TakenKind.Building, BlueprintTool.Kind("train-stop", p));
        Assert.IsTrue(BlueprintTool.IsModule("efficiency-module", p));
        Assert.IsFalse(BlueprintTool.IsModule("coal", p));
        Assert.IsTrue(BlueprintTool.IsFuel("coal", p));
        Assert.IsFalse(BlueprintTool.IsFuel("speed-module", p));
    }

    [TestMethod]
    public void TheDefaultsWithTheGameData()
    {
        var b = Of(("assembling-machine-3", Modules, null), ("car", Coal, null), ("locomotive", Coal, null), ("train-stop", null, "Test stop"));
        var f = BlueprintTool.Apply(b, b.Entities, [], BlueprintFilterSet.Defaults with { Trains = true, Vehicles = true, Fuel = false }, null, Protos());
        Assert.IsTrue(f.Entities.Single(e => e.Name == "assembling-machine-3").Json.ContainsKey("items"));
        Assert.IsFalse(f.Entities.Single(e => e.Name == "car").Json.ContainsKey("items"));
        Assert.IsFalse(f.Entities.Single(e => e.Name == "locomotive").Json.ContainsKey("items"));
    }
}
