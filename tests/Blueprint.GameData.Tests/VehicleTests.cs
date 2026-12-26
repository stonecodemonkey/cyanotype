using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>
/// Cars, tanks and spidertrons (docs/vehicles.md, stage V1): their pictures read from the dump, the fields placing
/// writes (the game's own export, tools/vehicles-probe), and how a blueprint holding one turns and flips.
/// </summary>
[TestClass]
public sealed class VehicleTests
{
    private static Prototypes? _prototypes;

    [ClassInitialize]
    public static void Load(TestContext _)
    {
        if (Prototypes.DefaultDumpPath is { } dump) _prototypes = Prototypes.Load(dump);
    }

    private static Prototypes Protos => _prototypes ?? throw new AssertInconclusiveException("No prototype dump.");

    private static VehicleArt Car(string name) => Protos.Find(name)?.Car ?? throw new AssertFailedException(name + " has no vehicle art");

    [TestMethod]
    public void CarsTanksAndSpidertronsAreInThePalette()
    {
        var items = Protos.Palette.SelectMany(g => g.Rows).SelectMany(r => r).Select(i => i.Entity).ToHashSet();
        foreach (var name in new[] { "car", "tank", "spidertron" }) Assert.IsTrue(items.Contains(name), name);
        Assert.AreEqual(4, Protos.Find("car")!.Directions);
        Assert.AreEqual(4, Protos.Find("tank")!.Directions);
        Assert.AreEqual(0, Protos.Find("spidertron")!.Directions);
    }

    [TestMethod]
    public void StripesGiveEachDirectionItsFirstFrame()
    {
        var body = Car("car").Body!;
        Assert.AreEqual(3, body.Layers.Count); // body, mask, shadow
        // The body: six stripes of eleven directions, two frames wide; direction 11 starts the second file.
        var b = body.Layers[0].Frames;
        Assert.AreEqual(64, b.Length);
        StringAssert.EndsWith(b[10].File, "car-1.png");
        Assert.AreEqual(10 * 172, b[10].Y);
        StringAssert.EndsWith(b[11].File, "car-2.png");
        Assert.AreEqual(0, b[11].Y);
        Assert.AreEqual(0, b[11].X); // frame 0, the first column
        // The mask: each file listed twice (its second frame is the same column), thirteen directions to a pair.
        var m = body.Layers[1].Frames;
        StringAssert.EndsWith(m[12].File, "car-mask-1.png");
        Assert.AreEqual(12 * 147, m[12].Y);
        StringAssert.EndsWith(m[13].File, "car-mask-2.png");
        Assert.AreEqual(0, m[13].Y);
        StringAssert.EndsWith(m[63].File, "car-mask-5.png");
        Assert.AreEqual(11 * 147, m[63].Y);
        Assert.IsTrue(body.Layers[2].Frames[0].Shadow);
    }

    [TestMethod]
    public void AnAnimationWithoutStripesStepsByItsFrames()
    {
        // The tank's turret: one frame a direction, eight to a line.
        var turret = Car("tank").Turret!.Layers[0].Frames;
        Assert.AreEqual(179, turret[9].X); // column 1 of line 1
        Assert.AreEqual(132, turret[9].Y);
    }

    [TestMethod]
    public void TheCarsMaskTakesItsColourElseWhite()
    {
        var plain = Car("car").Layers(0, null).Where(l => l.Overlay).ToList();
        Assert.IsTrue(plain.Count > 0);
        Assert.IsTrue(plain.All(l => l.Tint.IsWhite));
        var red = new Tint(1, 0, 0, 1);
        Assert.IsTrue(Car("tank").Layers(0.3, red).Where(l => l.Overlay).All(l => l.Tint == red));
        Assert.IsFalse(Car("car").Layers(0, null).Any(l => l.RuntimeTint));
    }

    [TestMethod]
    public void TheSpidertronStandsOnEightLegsWithItsTorsoRaised()
    {
        var spider = Car("spidertron");
        Assert.IsTrue(spider.Spider);
        Assert.AreEqual(8, spider.Legs.Count);
        Assert.AreEqual(1.5, spider.Height);
        Assert.AreEqual(20, spider.Trash);
        Assert.AreEqual(0, Car("car").Trash);
        // A foot stands at its ground position as given (the fit to the game's shot), a knee raised by its height.
        var leg = spider.Legs[0];
        Assert.AreEqual(2.25, leg.GroundX);
        Assert.AreEqual(-2.5, leg.GroundY);
        var layers = spider.Layers(0, null);
        Assert.IsTrue(layers.Any(l => l.Angle != 0 && l.Stretch != 1), "the legs' middles are turned and stretched");
        Assert.IsTrue(layers.Where(l => l.Overlay).All(l => l.Tint == VehicleArt.SpiderDefault));
    }

    [TestMethod]
    public void TheWindowsPartsComeFromThePrototype()
    {
        // vehicles.md §8.1: fuel for a burner, logistics where there are trash slots, the grid where there is one.
        var car = Car("car");
        Assert.AreEqual((80, 1, 0), (car.InventorySize, car.FuelSlots, car.Trash));
        CollectionAssert.AreEqual(new[] { "chemical" }, car.FuelCategories.ToList());
        Assert.IsNull(car.Grid);
        Assert.IsFalse(car.RemoteDriving);
        var tank = Car("tank");
        Assert.AreEqual((80, 2, 20), (tank.InventorySize, tank.FuelSlots, tank.Trash));
        Assert.AreEqual(("medium-equipment-grid", 6, 8), (tank.Grid!.Name, tank.Grid.Width, tank.Grid.Height));
        Assert.IsTrue(tank.RemoteDriving);
        var spider = Car("spidertron");
        Assert.AreEqual((80, 0, 20), (spider.InventorySize, spider.FuelSlots, spider.Trash));
        Assert.AreEqual(("spidertron-equipment-grid", 10, 6), (spider.Grid!.Name, spider.Grid.Width, spider.Grid.Height));
    }

    [TestMethod]
    public void EachGunTakesOnlyItsOwnAmmo()
    {
        string Guns(string name) => string.Join(" ", Car(name).Guns.Select(g => g.Name + ":" + string.Join(",", g.AmmoCategories)));
        Assert.AreEqual("vehicle-machine-gun:bullet", Guns("car"));
        Assert.AreEqual("tank-cannon:cannon-shell tank-machine-gun:bullet tank-flamethrower:flamethrower", Guns("tank"));
        Assert.AreEqual(4, Car("spidertron").Guns.Count(g => g.AmmoCategories.SequenceEqual(["rocket"])));
        // The ammo picker's test: an item's category against the gun's.
        Assert.AreEqual("bullet", Protos.Settings.Item("firearm-magazine")!.AmmoCategory);
        Assert.AreEqual("cannon-shell", Protos.Settings.Item("explosive-cannon-shell")!.AmmoCategory);
        Assert.AreEqual("rocket", Protos.Settings.Item("capture-robot-rocket")!.AmmoCategory);
        Assert.IsNull(Protos.Settings.Item("iron-plate")!.AmmoCategory);
    }

    [TestMethod]
    public void EquipmentHasItsShapeAndSprite()
    {
        var exo = Protos.Equipment("exoskeleton-equipment")!;
        Assert.AreEqual((2, 4), (exo.Width, exo.Height));
        Assert.IsNotNull(exo.Sprite);
        Assert.AreEqual((1, 1), (Protos.Equipment("solar-panel-equipment")!.Width, Protos.Equipment("solar-panel-equipment")!.Height));
        Assert.IsNull(Protos.Equipment("iron-plate"));
    }

    [TestMethod]
    public void VehiclesOpenTheVehicleWindow()
    {
        Assert.AreEqual(WindowKind.Vehicle, WindowCoverage.For("car", "tank").Kind);
        Assert.AreEqual(WindowKind.Vehicle, WindowCoverage.For("spider-vehicle", "spidertron").Kind);
        Assert.AreEqual("vehicles.md §8", WindowCoverage.For("car", "car").Entry);
    }

    [TestMethod]
    public void PlacingWritesTheGamesFieldsInItsOrder()
    {
        // The game's export of each placed plain (tools/vehicles-probe, EXPORT plain), less number and position.
        var expected = new Dictionary<string, string>
        {
            ["car"] = """{"enable_logistics_while_moving":true,"trunk_inventory":null,"ammo_inventory":null,"driver_is_main_gunner":false,"selected_gun_index":1}""",
            ["tank"] = """{"enable_logistics_while_moving":true,"trunk_inventory":null,"ammo_inventory":null,"driver_is_main_gunner":false,"selected_gun_index":1,"request_filters":{"sections":[{"index":1}]}}""",
            ["spidertron"] = """{"enable_logistics_while_moving":true,"trunk_inventory":null,"ammo_inventory":null,"driver_is_main_gunner":false,"automatic_targeting_parameters":{"auto_target_without_gunner":true,"auto_target_with_gunner":false},"selected_gun_index":1,"request_filters":{"sections":[{"index":1}]}}""",
        };
        foreach (var (name, json) in expected)
        {
            var entity = new JsonObject();
            var info = Protos.Find(name)!;
            PlacedDefaults.Apply(entity, info.Type, info.Car);
            Assert.AreEqual(json, entity.ToJsonString(), name);
        }
    }

    [TestMethod]
    public void ABlueprintsVehiclesTurnAndFlipByOrientation()
    {
        // The export run: a car at 0.1 in a blueprint turned east stands at 0.35, flipped left to right at 0.9,
        // top to bottom at 0.4; its offset from a chest turns with the chest. A spidertron keeps no orientation.
        static List<BlueprintEntity> Make() =>
        [
            new(new JsonObject { ["entity_number"] = 1, ["name"] = "car", ["position"] = new JsonObject { ["x"] = 0.296875, ["y"] = 0.59765625 }, ["orientation"] = 0.1 }),
            new(new JsonObject { ["entity_number"] = 2, ["name"] = "iron-chest", ["position"] = new JsonObject { ["x"] = 3.5, ["y"] = 0.5 } }),
            new(new JsonObject { ["entity_number"] = 3, ["name"] = "spidertron", ["position"] = new JsonObject { ["x"] = 6, ["y"] = 0 } }),
        ];
        var turned = Make();
        Transform.Rotate(turned, 3.5, 0.5, clockwise: true, _ => false);
        Assert.AreEqual(0.35, turned[0].Orientation!.Value, 1e-9);
        Assert.AreEqual(3.5 - 0.09765625, turned[0].X, 1e-9);
        Assert.AreEqual(0.5 - 3.203125, turned[0].Y, 1e-9);
        Assert.IsNull(turned[2].Orientation);
        Assert.IsFalse(turned[2].Json.ContainsKey("orientation"));

        var h = Make();
        Transform.Flip(h, 0, 0, horizontal: true, e => (e.Direction, e.Mirror));
        Assert.AreEqual(0.9, h[0].Orientation!.Value, 1e-9);
        var v = Make();
        Transform.Flip(v, 0, 0, horizontal: false, e => (e.Direction, e.Mirror));
        Assert.AreEqual(0.4, v[0].Orientation!.Value, 1e-9);
        Assert.IsFalse(v[2].Json.ContainsKey("orientation"));
    }
    [TestMethod]
    public void TheUnloadingBayTurnsWithAPictureEachWay()
    {
        if (Protos.Find("landing-pad-unloading-bay") is not { } bay) throw new AssertInconclusiveException("No unloading bay (Factorio 2.1 with Space Age).");
        Assert.AreEqual(4, bay.Directions);
        Assert.AreEqual(4, Flipping.TurnInBlueprint(bay, 0, clockwise: true));
        var files = Enumerable.Range(0, 4).Select(d => string.Join(",", bay.Sprites![d].Select(l => l.File + l.X + l.Y))).ToList();
        Assert.AreEqual(4, files.Distinct().Count(), "north, east, south and west pictures");
        Assert.AreEqual(0, Protos.Find("cargo-bay")!.Directions, "the plain cargo bay still doesn't turn");
    }
    [TestMethod]
    public void PositionsDropTheirRestTowardZero()
    {
        // The game's: a cursor at 20.37 places at 5214/256, at -20.37 at -5214/256 (tools/vehicles-check).
        Assert.AreEqual(20.3671875, VehicleArt.ToFixed(20.37));
        Assert.AreEqual(-20.3671875, VehicleArt.ToFixed(-20.37));
        Assert.AreEqual(-30.70703125, VehicleArt.ToFixed(-30.71));
        Assert.AreEqual(-44.62890625, VehicleArt.ToFixed(-44.63));
    }
}
