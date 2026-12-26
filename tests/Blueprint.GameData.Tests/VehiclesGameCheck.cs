using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>
/// Makes the designer's blueprint for the V2 game check (docs/vehicles.md §8.7): a chest, a car, a tank and a spidertron,
/// placed as the hand places them and set up through every V2 control's writer, as the windows call them. Runs only
/// when BPD_VEHICLES_CHECK names the data.lua to write for tools/vehicles-check.
/// </summary>
[TestClass]
public sealed class VehiclesGameCheck
{
    private static void Edit(BlueprintEntity vehicle, Action<BlueprintEntity> change)
    {
        var before = vehicle.Json.Select(p => p.Key).ToHashSet(StringComparer.Ordinal);
        change(vehicle);
        VehicleKeys.PlaceNew(vehicle.Json, before);
    }

    private static BlueprintEntity Place(Prototypes protos, string name, int number, double x, double y, int direction = 0)
    {
        var info = protos.Find(name)!;
        var car = info.Car!;
        var entity = new BlueprintEntity(new JsonObject
        {
            ["entity_number"] = number, ["name"] = name, ["position"] = new JsonObject { ["x"] = 0, ["y"] = 0 },
        }) { X = VehicleArt.ToFixed(x), Y = VehicleArt.ToFixed(y), Quality = "normal" };
        PlacedDefaults.Apply(entity.Json, info.Type, car);
        if (!car.Spider) entity.Json["orientation"] = direction / 16.0;
        return entity;
    }

    [TestMethod]
    public void MakeTheCheck()
    {
        string? file = Environment.GetEnvironmentVariable("BPD_VEHICLES_CHECK");
        if (file is null) Assert.Inconclusive("Only for tools/vehicles-check.");
        if (Prototypes.DefaultDumpPath is not { } dump) { Assert.Inconclusive("No prototype dump."); return; }
        var protos = Prototypes.Load(dump);

        var chest = new BlueprintEntity(new JsonObject
        {
            ["entity_number"] = 1, ["name"] = "iron-chest", ["position"] = new JsonObject { ["x"] = 0.5, ["y"] = 0.5 },
        });

        var car = Place(protos, "car", 2, 6, 0.5, direction: 4);
        Edit(car, e => Vehicles.SetFilter(e, 1, ItemFilter.Of("iron-plate", "normal", "="), "trunk_inventory"));
        Edit(car, e => Vehicles.SetFilter(e, 3, ItemFilter.Of("stone", null), "trunk_inventory"));
        Edit(car, e => Vehicles.SetFilter(e, 1, ItemFilter.Of("piercing-rounds-magazine", "normal", "="), "ammo_inventory"));
        Edit(car, e => e.SetSlot(1, 0, "coal", null, 10));

        var tank = Place(protos, "tank", 3, 14, 0.5);
        Edit(tank, e => Vehicles.SetFilter(e, 1, ItemFilter.Of("cannon-shell", "normal", "="), "ammo_inventory"));
        Edit(tank, e => Vehicles.SetFilter(e, 3, ItemFilter.Of("flamethrower-ammo", null), "ammo_inventory"));
        Edit(tank, e => e.SetSlot(1, 0, "solid-fuel", null, 20));
        Edit(tank, e => Requests.SetEnabled(e.Json, false));
        Edit(tank, e => Requests.SetFlag(e.Json, "trash_not_requested", true));
        Edit(tank, e => Requests.SetFilter(e.Json, 0, 1, "iron-plate", "normal", "=", 50, 100, "nauvis"));
        Edit(tank, e => Requests.AddSection(e.Json));
        Edit(tank, e => Requests.SetFilter(e.Json, 1, 2, "copper-plate", "normal", "=", 10, null, "nauvis"));
        Edit(tank, e => e.Json["enable_logistics_while_moving"] = false);

        var spider = Place(protos, "spidertron", 4, 24, 0.5);
        Edit(spider, e => e.Json["label"] = "V2 spider");
        Edit(spider, e => e.Json["color"] = new JsonObject { ["r"] = (double)(float)0.2, ["g"] = (double)(float)0.4, ["b"] = 1, ["a"] = 1 } /* as the colour flyout writes it */);
        Edit(spider, e => Vehicles.SetAutoTargeting(e, false, true));
        Edit(spider, e => Vehicles.SetFilter(e, 2, ItemFilter.Of("rocket", "normal", "="), "ammo_inventory"));
        Edit(spider, e => Vehicles.SetFilter(e, 5, ItemFilter.Of("copper-plate", "normal", "="), "trunk_inventory"));
        Edit(spider, e => Requests.SetFilter(e.Json, 0, 1, "explosive-rocket", "normal", "=", 20, 40, "nauvis"));

        var blueprint = new JsonObject
        {
            ["item"] = "blueprint", ["label"] = "vehicles V2 check",
            ["entities"] = new JsonArray(chest.Json, car.Json, tank.Json, spider.Json),
            ["version"] = Format.Blueprint.DefaultVersion,
        };
        var lone = new JsonObject
        {
            ["item"] = "blueprint",
            ["entities"] = new JsonArray(Place(protos, "car", 1, 0.5, 0.5).Json),
            ["version"] = Format.Blueprint.DefaultVersion,
        };
        string designer = BlueprintString.Encode(new JsonObject { ["blueprint"] = blueprint });
        File.WriteAllText(file, $"return {{ designer = [==[{designer}]==], lone = [==[{BlueprintString.Encode(new JsonObject { ["blueprint"] = lone })}]==] }}\n");
        File.WriteAllText(Path.ChangeExtension(file, ".txt"), designer);
    }
}
