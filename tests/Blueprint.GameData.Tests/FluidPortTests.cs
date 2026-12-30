namespace Blueprint.GameData.Tests;

/// <summary>
/// Fluid connections and the pipe ends drawn at them, against the game's own screenshot of the same
/// buildings (2.1, 2026-12-19): tanks, pumps, a boiler and steam engine, chemical plants, a refinery,
/// assembling machines with and without a fluid recipe, a drill, foundries, electromagnetic and cryogenic plants.
/// </summary>
[TestClass]
public sealed class FluidPortTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    private static string Placed(EntityInfo info, int direction, bool mirror = false) =>
        string.Join(" ", info.Ports!.Select(p => p.Place(direction, mirror)).Select(p => FormattableString.Invariant($"{p.X},{p.Y}:{"NESW"[p.Way]}")).Order());

    [TestMethod]
    public void AStorageTanksFourConnectionsTurnWithIt()
    {
        var tank = Load().Find("storage-tank")!;
        Assert.AreEqual("-1,-1:N -1,-1:W 1,1:E 1,1:S", Placed(tank, 0));
        Assert.AreEqual("-1,1:S -1,1:W 1,-1:E 1,-1:N", Placed(tank, 4), "facing east, a quarter turn: the pinwheel the game shows");
        Assert.IsNotNull(tank.Ports![0].Covers);
    }

    [TestMethod]
    public void MirroringSwapsEastAndWestBeforeTurning()
    {
        var pump = Load().Find("pump")!;
        Assert.AreEqual("0,-0.5:N 0,0.5:S", Placed(pump, 0));
        Assert.AreEqual("-0.5,0:W 0.5,0:E", Placed(pump, 4));
        var electromagnetic = Load().Find("electromagnetic-plant")!;
        Assert.AreEqual("-0.5,-1.5:N -1.5,0.5:W 0.5,1.5:S 1.5,-0.5:E", Placed(electromagnetic, 0));
        Assert.AreEqual("-0.5,1.5:S -1.5,-0.5:W 0.5,-1.5:N 1.5,0.5:E", Placed(electromagnetic, 0, mirror: true));
    }

    [TestMethod]
    public void APumpjackPlacesItsConnectionByDirection()
    {
        var pumpjack = Load().Find("pumpjack")!;
        Assert.AreEqual("1,-1:N", Placed(pumpjack, 0));
        Assert.AreEqual("1,1:E", Placed(pumpjack, 4));
        Assert.AreEqual("-1,-1:N -1,1:W 1,-1:E 1,1:S", string.Join(" ", new[] { 0, 4, 8, 12 }.Select(d => Placed(pumpjack, d, mirror: true)).Order()),
            "mirrored, on the other side of the way it faces");
        Assert.AreEqual("1,-1:E", Placed(pumpjack, 4, mirror: true));
    }

    /// <summary>Which of a machine's connections a recipe opens, as "i1 i2 o1": inputs and outputs from 1, in the prototype's order.</summary>
    private static string Open(string machine, string? recipe)
    {
        var p = Load();
        var info = p.Find(machine)!;
        var fluids = p.FluidsOf(recipe);
        return string.Join(" ", info.Ports!.Where(x => x.Opens(info.PortsNeedFluidRecipe, fluids)).Select(x => $"{x.Flow}{x.Rank + 1}"));
    }

    /// <summary>
    /// Checked in the game (2026-12-19): each machine built with a recipe and a pipe on every connection,
    /// and the pipes each joined read back (<c>fluidbox_neighbours</c>).
    /// </summary>
    [TestMethod]
    [DataRow("chemical-plant", null, "i1 i2 o1 o2", "no recipe: all open")]
    [DataRow("chemical-plant", "plastic-bar", "i1 i2", "one fluid in opens both inputs; no fluid out, no outputs")]
    [DataRow("chemical-plant", "sulfur", "i1 i2", "")]
    [DataRow("chemical-plant", "lubricant", "i1 i2 o1 o2", "")]
    [DataRow("oil-refinery", "basic-oil-processing", "i2 o3", "crude oil names the second input, gas the third output")]
    [DataRow("oil-refinery", "advanced-oil-processing", "i1 i2 o1 o2 o3", "")]
    [DataRow("oil-refinery", "simple-coal-liquefaction", "i1 i2 o1", "acid names no box: both inputs; heavy oil names the first output")]
    [DataRow("foundry", "casting-iron", "i1 i2", "")]
    [DataRow("cryogenic-plant", "fluoroketone", "i1 i2 i3 o1 o2 o3", "")]
    [DataRow("cryogenic-plant", "fluoroketone-cooling", "i1 i2 i3 o1 o2 o3", "")]
    [DataRow("assembling-machine-3", "electric-engine-unit", "i1", "")]
    [DataRow("assembling-machine-2", null, "", "none without a fluid recipe")]
    [DataRow("assembling-machine-2", "iron-gear-wheel", "", "")]
    public void ARecipeOpensTheConnectionsTheGameJoins(string machine, string? recipe, string open, string why)
    {
        Assert.AreEqual(open, Open(machine, recipe), why);
    }

    [TestMethod]
    public void RecipesNameTheirFluidBoxes()
    {
        var p = Load();
        var basic = p.FluidsOf("basic-oil-processing")!;
        Assert.AreEqual((1, 1), (basic.Inputs, basic.Outputs));
        CollectionAssert.AreEquivalent(new[] { 2 }, basic.InputBoxes.ToArray());
        CollectionAssert.AreEquivalent(new[] { 3 }, basic.OutputBoxes.ToArray());
        Assert.AreEqual((0, 0), (p.FluidsOf("iron-gear-wheel")!.Inputs, p.FluidsOf("iron-gear-wheel")!.Outputs), "a known recipe with no fluids");
        Assert.IsNull(p.FluidsOf("no-such-recipe"), "unknown: as no recipe");
        Assert.IsNull(p.FluidsOf(null));
        Assert.IsTrue(p.Find("assembling-machine-2")!.PortsNeedFluidRecipe);
        Assert.IsFalse(p.Find("chemical-plant")!.PortsNeedFluidRecipe, "a chemical plant draws all its pipe ends always");
    }

    /// <summary>The ways (north, east, south, west) whose pipe ends go over the building, as in the game's pictures (2026-12-29).</summary>
    [TestMethod]
    [DataRow("assembling-machine-2", "ESW")]
    [DataRow("assembling-machine-3", "ESW")]
    [DataRow("electromagnetic-plant", "ESW")]
    [DataRow("chemical-plant", "NESW")]
    [DataRow("fusion-generator", "NESW")]
    [DataRow("storage-tank", "NESW")]
    [DataRow("flamethrower-turret", "")]
    public void PipeEndsGoOverTheBuildingUnlessItsFluidBoxSaysUnder(string name, string over)
    {
        foreach (var port in Load().Find(name)!.Ports!)
            Assert.AreEqual(over, string.Concat("NESW".Where((_, way) => port.Over![way])));
    }

    /// <summary>
    /// The connections drawn, "+" open and "-" closed but capped, as in the game's pictures (2026-12-29): with a recipe a
    /// cryogenic plant caps the ones it closes, an assembling machine and a foundry show nothing there; with none, all three show nothing.
    /// </summary>
    [TestMethod]
    [DataRow("cryogenic-plant", "sulfur", "+++---")]
    [DataRow("cryogenic-plant", "fluoroketone", "++++++")]
    [DataRow("cryogenic-plant", null, "")]
    [DataRow("assembling-machine-3", "processing-unit", "+")]
    [DataRow("foundry", "casting-low-density-structure", "++")]
    [DataRow("foundry", null, "")]
    [DataRow("chemical-plant", "sulfur", "++--")]
    public void AClosedConnectionIsCappedUnlessItsBoxSaysNot(string machine, string? recipe, string drawn)
    {
        var p = Load();
        var json = new System.Text.Json.Nodes.JsonObject
        {
            ["entity_number"] = 1, ["name"] = machine,
            ["position"] = new System.Text.Json.Nodes.JsonObject { ["x"] = 0.5, ["y"] = 0.5 },
        };
        if (recipe is not null) json["recipe"] = recipe;
        Assert.AreEqual(drawn, string.Concat(FluidPort.Placed(new Format.BlueprintEntity(json), p.Find(machine)!, p)
            .OrderByDescending(x => x.Open).Select(x => x.Open ? "+" : "-")));
    }

    [TestMethod]
    public void AFoundrysStubsAndAThrustersPipesAreSwitchedOnByTheirConnections()
    {
        var p = Load();
        var foundry = p.Find("foundry")!;
        CollectionAssert.AreEquivalent(new[] { "input-pipe", "output-pipe" }, foundry.Switched!.Keys.ToArray());
        Assert.IsTrue(foundry.Ports!.All(x => x.Shows!.Single() == (x.Flow == 'i' ? "input-pipe" : "output-pipe") && !x.ShowsWhenJoined));
        Assert.IsTrue(foundry.Switched["output-pipe"].Under[0], "facing north, the outputs' stubs go under the foundry");
        Assert.IsFalse(foundry.Switched["input-pipe"].Under[0]);
        Assert.IsFalse(foundry.Sprites!.Any(way => way.Any(l => l.File.Contains("pipe-connections"))), "not part of its look by itself");
        var thruster = p.Find("thruster")!;
        Assert.AreEqual("pipe-1 pipe-2 pipe-3 pipe-4", string.Join(" ", thruster.Ports!.Select(x => x.Shows!.Single()).Order()));
        Assert.IsTrue(thruster.Ports!.All(x => x.ShowsWhenJoined));
        Assert.IsNull(p.Find("chemical-plant")!.Switched);
    }

    [TestMethod]
    public void APumpjacksPipesGoUnderItsJack()
    {
        var layers = Load().Find("pumpjack")!.Sprites![0].Where(l => !l.Shadow).Select(l => Path.GetFileName(l.File)).ToList();
        Assert.IsTrue(layers.IndexOf("pumpjack-base.png") is >= 0 and var under && under < layers.IndexOf("pumpjack-horsehead.png"), string.Join(" ", layers));
    }

    [TestMethod]
    public void AFlamethrowerTurretsPipeEndsAreOnALowerLayer()
    {
        var p = Load();
        Assert.IsTrue(p.Find("flamethrower-turret")!.Ports!.All(x => x.Layer < RenderLayers.Object));
        Assert.IsTrue(p.Find("chemical-plant")!.Ports!.All(x => x.Layer == RenderLayers.Object));
    }

    [TestMethod]
    public void APipeToGroundReachesTenTiles()
    {
        Assert.AreEqual(10, Load().Find("pipe-to-ground")!.UndergroundReach);
        Assert.AreEqual(0, Load().Find("pipe")!.UndergroundReach);
    }

    [TestMethod]
    public void FusionPlasmaJoinsOnlyItsOwnKind()
    {
        var p = Load();
        Assert.IsTrue(p.Find("pipe")!.Ports!.All(x => x.JoinsBy.SequenceEqual(["default"])));
        Assert.IsTrue(p.Find("fusion-reactor")!.Ports!.Any(x => !x.JoinsBy.Contains("default")), "the reactor's plasma");
        Assert.IsTrue(p.Find("infinity-pipe")!.Ports!.All(x => x.JoinsBy.Contains("default") && x.JoinsBy.Contains("fusion-reactor")));
    }

    [TestMethod]
    public void ADrillsFluidInputIsLeftOut()
    {
        Assert.IsNull(Load().Find("electric-mining-drill")!.Ports, "the game shows it only on ore that needs a fluid");
        Assert.IsNotNull(Load().Find("pumpjack")!.Ports, "a pumpjack's output stays");
    }
}
