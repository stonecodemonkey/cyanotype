using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>
/// How far a pipeline spans, and one that spans too far (docs/pipeline-extent.md §2 to §4), on the real game data. The
/// layouts are those of tools/pipe-network-look and the numbers the game's own, by picture.
/// </summary>
[TestClass]
public sealed class PipelineExtentTests
{
    private static Prototypes Load() => PipeNetworkTests.Load();

    private static BlueprintEntity At(string name, double x, double y, int direction = 0, string? recipe = null, bool mirror = false) =>
        PipeNetworkTests.At(name, x, y, direction, recipe, mirror);

    private static PipeNetworks Of(IReadOnlyList<BlueprintEntity> entities, Prototypes? prototypes = null) => PipeNetworks.Build(entities, prototypes ?? Load());

    /// <summary>Pipes from one tile to another, both included, as the tool lays them.</summary>
    private static IEnumerable<BlueprintEntity> Pipes(int x1, int y1, int x2, int y2)
    {
        for (int x = x1; x <= x2; x++)
            for (int y = y1; y <= y2; y++) yield return At("pipe", x + 0.5, y + 0.5);
    }

    /// <summary>The network the pipe on a tile is in.</summary>
    private static PipeNetwork On(IReadOnlyList<BlueprintEntity> entities, int x, int y, Prototypes? prototypes = null) =>
        Of(entities, prototypes).At(entities.ToList().FindIndex(e => e.Name == "pipe" && e.X == x + 0.5 && e.Y == y + 0.5)).Single();

    private static string Status(IReadOnlyList<BlueprintEntity> entities, int building) =>
        PipeStatus.Of(Of(entities).At(building), b => Load().Find(entities[b].Name)?.Type)!;

    private static int Shown(PipeNetwork n) => (int)Math.Ceiling(n.Extent!.Value);

    private static List<BlueprintEntity> Shapes() =>
    [
        .. Pipes(-8, 0, -4, 0), .. Pipes(-8, 1, -8, 4), .. Pipes(-6, -3, -6, -1), .. Pipes(-4, -2, -4, -1), .. Pipes(-4, 1, -4, 2),
        At("pipe-to-ground", -2.5, 0.5, 12), At("pipe-to-ground", 3.5, 0.5, 4), .. Pipes(4, 0, 6, 0), At("storage-tank", 7.5, 2.5),
    ];

    /// <summary>The overextended line of pictures 46 to 55, with what is on it.</summary>
    private static List<BlueprintEntity> Long() =>
    [
        .. Pipes(-170, 0, -13, 0), At("pipe-to-ground", -11.5, 0.5, 12), At("pipe-to-ground", -6.5, 0.5, 4), .. Pipes(-6, 0, -2, 0),
        At("boiler", 0.5, 0), .. Pipes(2, 0, 170, 0), At("storage-tank", 7.5, 2.5), At("chemical-plant", 13.5, 2.5, 0, "sulfuric-acid"),
    ];

    [TestMethod]
    public void ExtentsAreTheGames()
    {
        Assert.AreEqual(17, Shown(On(Shapes(), -4, 0)), "03: with pipes to ground and a tank");
        Assert.AreEqual(10, Shown(On([.. Pipes(-5, 0, 4, 0), .. Pipes(-3, -3, -3, -1), .. Pipes(-3, 1, -3, 3)], 0, 0)), "41");
        List<BlueprintEntity> plant = [At("electromagnetic-plant", 0, 0, 0, "supercapacitor")];
        foreach (var (x, y, way, _, open) in FluidPort.Placed(plant[0], Load().Find("electromagnetic-plant")!, Load()).ToList())
            if (open)
                for (int k = 1; k <= 3; k++) { var (sx, sy) = FluidPort.Step(way); plant.Add(At("pipe", x + sx * k + 0.5, y + sy * k + 0.5)); }
        Assert.AreEqual(10, Shown(Of(plant).At(0).Single(n => n.Fluids[0] == "electrolyte")), "10: through a plant 4 wide");
        var two = On([.. Pipes(-6, 0, -3, 0), At("electromagnetic-plant", 0, 0, 0, "supercapacitor"), At("electromagnetic-plant", 4, 0, 0, "supercapacitor", mirror: true)], -5, 0);
        Assert.AreEqual(11.49, two.Extent!.Value, 0.02, "37, measured");
        Assert.AreEqual(12, Shown(two), "37, shown: rounded up");
        Assert.AreEqual(7, Shown(On([.. Pipes(-5, 0, -2, 0), At("boiler", 0.5, 0)], -4, 0)), "39: a boiler with nothing past it");
        BlueprintEntity[] valve = [.. Pipes(0, 1, 0, 4), .. Pipes(0, -4, 0, -1), At("one-way-valve", 0.5, 0.5)];
        Assert.AreEqual(5, Shown(On(valve, 0, 3)), "29: a valve's plain side");
        Assert.AreEqual(4, Shown(On(valve, 0, -3)), "30: its output side");
        Assert.AreEqual(3, Shown(On([.. Pipes(-1, 3, -1, 5), At("oil-refinery", 0.5, 0.5, 0, "advanced-oil-processing")], -1, 4)), "22: a refinery it ends at");
        var line = On(Long(), 3, 0);
        Assert.AreEqual(340.58, line.Extent!.Value, 0.01, "46 to 55, measured");
        Assert.IsTrue(line.Overextended);
    }

    [TestMethod]
    public void AMachineCountsWhereFluidPassesThroughItEachWayItFaces()
    {
        // A thruster and a reactor, with three pipes at each connection of one fluid: pictures 56 and 57.
        foreach (var (name, x, y, fluid, across, along) in new[] { ("thruster", 0.0, 0.5, "thruster-fuel", 9.58, 0.0), ("fusion-reactor", 0.0, 0.0, "fluoroketone-cold", 11.58, 5.8) })
            foreach (int direction in new[] { 0, 4, 8, 12 })
            {
                if (name == "thruster" && direction != 0) continue; // it faces one way only
                List<BlueprintEntity> all = [At(name, x, y, direction)];
                foreach (var (px, py, way, port, _) in FluidPort.Placed(all[0], Load().Find(name)!, Load()).ToList())
                    if (port.Filter == fluid)
                        for (int k = 1; k <= 3; k++) { var (sx, sy) = FluidPort.Step(way); all.Add(At("pipe", px + sx * k + 0.5, py + sy * k + 0.5)); }
                var n = Of(all).At(0).Single(m => m.Fluids[0] == fluid && m.Buildings.Count > 1);
                Assert.IsTrue(n.Through.Contains(0));
                Assert.AreEqual(across, n.Extent!.Value, 0.02, $"{name} facing {direction}");
            }
        // A steam engine lies the way it faces; a pump ends the line.
        Assert.AreEqual(7, Shown(On([.. Pipes(-2, 0, -1, 0), At("steam-engine", 2.5, 0.5, 4)], -1, 0)));
        Assert.AreEqual(2, Shown(On([.. Pipes(-2, 0, -1, 0), At("pump", 1, 0.5, 4)], -1, 0)));
    }

    [TestMethod]
    public void ThreeHundredAndTwentyTilesWorkAndOneMoreDoesnt()
    {
        var fits = On([.. Pipes(-160, 0, 159, 0)], 0, 0);
        Assert.AreEqual(319.58, fits.Extent!.Value, 0.01);
        Assert.IsFalse(fits.Overextended);
        Assert.AreEqual(0, fits.Marks.Count);
        foreach (var (over, upright) in new[] { (On([.. Pipes(-160, 0, 160, 0)], 0, 0), false), (On([.. Pipes(0, -160, 0, 160)], 0, 0), true) })
        {
            Assert.IsTrue(over.Overextended);
            Assert.AreEqual(321, Shown(over));
            Assert.AreEqual(upright ? "0.5,-159.5 0.5,160.5" : "-159.5,0.5 160.5,0.5", Marks(over), "43: the last pipe at each end");
        }
        Assert.IsFalse(On([.. Pipes(-100, 0, 99, 0), .. Pipes(-100, 1, -100, 199)], 0, 0).Overextended, "45: an L of 200 by 200, 399 pipes");
    }

    private static string Marks(PipeNetwork n) => string.Join(" ", n.Marks.Select(m => FormattableString.Invariant($"{m.X},{m.Y}")));

    [TestMethod]
    public void TheMarksAreTheFirstPipesPastTheLimitFromEachEnd()
    {
        Assert.AreEqual("-149.5,0.5 150.5,0.5", Marks(On([.. Pipes(-170, 0, 170, 0)], 0, 0)), "55");
        Assert.AreEqual("0.5,-149.5 0.5,150.5", Marks(On([.. Pipes(0, -170, 0, 170)], 0, 0)), "upright");
        Assert.AreEqual("-149.5,0.5 150.5,0.5", Marks(On(Long(), 3, 0)), "with a boiler and a tank on it");
        // An L, its left side a column of pipes: the topmost of those tied.
        Assert.AreEqual("0.5,0.5 320.5,0.5", Marks(On([.. Pipes(0, 0, 320, 0), .. Pipes(0, 1, 0, 50)], 5, 0)));
        // Past twice the limit the two change sides: first is still the one further left.
        Assert.AreEqual("320.5,0.5 380.5,0.5", Marks(On([.. Pipes(0, 0, 700, 0)], 5, 0)));
        // A tank where the limit falls is marked at its centre: at the left end, reached from the right.
        var tank = On([At("storage-tank", 1.5, 1.5), .. Pipes(3, 2, 321, 2)], 5, 2);
        Assert.AreEqual("1.5,1.5 320.5,2.5", Marks(tank));
    }

    [TestMethod]
    public void NoExtentWhereFluidsMeetOrMachinesJoinDirectly()
    {
        // Two fluids at a supercapacitor plant, on a line far too long: mixed says so first.
        var entities = new List<BlueprintEntity>(Pipes(-400, 0, -3, 0))
        {
            At("electromagnetic-plant", 0, 0, 0, "supercapacitor"),
            PipeNetworkTests.At("infinity-pipe", -400.5, 0.5, more: j => j["infinity_settings"] = new JsonObject { ["name"] = "holmium-solution" }),
        };
        var mixed = On(entities, -10, 0);
        Assert.IsTrue(mixed.Mixed);
        Assert.IsNull(mixed.Extent);
        Assert.IsFalse(mixed.Overextended);
        StringAssert.DoesNotMatch(Status(entities, 0), new("extent"));
        // One plant's output straight into the next one's input: nothing the fluid is in.
        BlueprintEntity[] plants = [At("chemical-plant", 1.5, 1.5, 0, "sulfuric-acid"), At("chemical-plant", 1.5, 4.5, 0, "sulfuric-acid")];
        foreach (var n in Of(plants).All)
        {
            Assert.AreEqual(0, n.Through.Count);
            Assert.IsNull(n.Extent);
            Assert.IsFalse(n.Overextended);
        }
    }

    [TestMethod]
    public void TheLimitIsTheLeastOfItsOwnBoxes()
    {
        Assert.AreEqual(320, Load().PipelineExtent);
        Assert.AreEqual(320, Load().LeastPipelineExtent);
        // The game's data with some boxes' own limits, as a mod would set them.
        var limited = Limited(("storage-tank", "storage-tank", "fluid_box"), ("assembling-machine", "chemical-plant", "fluid_boxes"), ("thruster", "thruster", "fuel_fluid_box"));
        Assert.AreEqual(5, limited.LeastPipelineExtent);
        var tank = On(Shapes(), -4, 0, limited);
        Assert.AreEqual(5, tank.Limit);
        Assert.IsTrue(tank.Overextended, "a tank in the line");
        var plant = On([.. Pipes(-6, 0, 1, 0), At("chemical-plant", 1.5, 2.5, 0, "sulfuric-acid")], 0, 0, limited);
        Assert.IsTrue(plant.Buildings.Count > 8);
        Assert.AreEqual(320, plant.Limit, "a machine it ends at doesn't count");
        List<BlueprintEntity> thruster = [At("thruster", 0, 0.5)];
        foreach (var (x, y, way, _, _) in FluidPort.Placed(thruster[0], Load().Find("thruster")!, Load()).ToList())
        {
            var (sx, sy) = FluidPort.Step(way);
            thruster.Add(At("pipe", x + sx + 0.5, y + sy + 0.5));
        }
        var lines = Of(thruster, limited).At(0);
        Assert.AreEqual(5, lines.Single(n => n.Fluids[0] == "thruster-fuel").Limit);
        Assert.AreEqual(320, lines.Single(n => n.Fluids[0] == "thruster-oxidizer").Limit, "the other fluid's box is another pipeline's");
    }

    /// <summary>The user's own dump with a limit of 5 tiles put on some prototypes' fluid boxes.</summary>
    private static Prototypes Limited(params (string Type, string Name, string Key)[] boxes)
    {
        var raw = JsonNode.Parse(File.ReadAllText(Prototypes.DefaultDumpPath!))!;
        foreach (var (type, name, key) in boxes)
            foreach (var box in raw[type]![name]![key] is JsonArray many ? many.OfType<JsonObject>() : [raw[type]![name]![key]!.AsObject()])
                box["max_pipeline_extent"] = 5;
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, raw.ToJsonString());
            return Prototypes.Load(file);
        }
        finally { File.Delete(file); }
    }

    [TestMethod]
    public void NetworksAreWorkedOutOnlyWhenSomethingReachesTooFar()
    {
        int asked = 0;
        IReadOnlyList<PipeNetwork> Over(params BlueprintEntity[] entities) =>
            PipeNetworks.Overextended(entities, Load(), () => { asked++; return Of(entities); });
        Assert.AreEqual(0, Over([.. Pipes(-160, 0, 159, 0)]).Count);
        Assert.AreEqual(0, Over([At("transport-belt", -900.5, 0.5), At("transport-belt", 900.5, 0.5), .. Pipes(0, 0, 5, 0)]).Count);
        Assert.AreEqual(0, Over().Count);
        Assert.AreEqual(0, asked);
        Assert.AreEqual(0, Over([.. Pipes(-300, 0, -200, 0), .. Pipes(200, 0, 300, 0)]).Count, "far apart, each short enough");
        Assert.AreEqual(1, asked);
        // Two, by where their first marks stand.
        Assert.AreEqual("-159.5,0.5 160.5,0.5 | -0.5,9.5 310.5,9.5", string.Join(" | ", Over([.. Pipes(-10, 9, 319, 9), .. Pipes(-160, 0, 160, 0)]).Select(Marks)));
        // A pipe taken from the middle mends it, and put back breaks it again.
        var line = Pipes(-170, 0, 170, 0).ToList();
        Assert.AreEqual(1, Over([.. line]).Count);
        Assert.AreEqual(0, Over([.. line.Where(e => e.X != 0.5)]).Count);
    }

    [TestMethod]
    public void TheStatusBarGivesTheExtent()
    {
        Assert.AreEqual("Pipeline: no known fluid, 21 pipes, 1 tank, extent 17/320", Status(Shapes(), 0));
        var line = Pipes(-170, 0, 170, 0).ToList();
        Assert.AreEqual("Pipeline overextended: no known fluid, 341 pipes, extent 341/320", Status(line, 0));
        // A pump between a line too long and a short one: both nameless, then one with a boiler that says water.
        List<BlueprintEntity> pump = [At("pump", 172, 0.5, 4), .. line, .. Pipes(173, 0, 175, 0)];
        Assert.AreEqual("Pipelines: no known fluid (overextended, 341/320)", Status(pump, 0));
        pump.Add(At("boiler", 177.5, 0));
        Assert.IsTrue(Status(pump, 0) is "Pipelines: water, no known fluid (overextended, 341/320)" or "Pipelines: no known fluid (overextended, 341/320), water", Status(pump, 0));
        pump[0] = PipeNetworkTests.At("pump", 172, 0.5, 4, more: j => j["fluid_filter"] = new JsonObject { ["name"] = "water" });
        Assert.IsTrue(Status(pump, 0) is "Pipelines: water, water (overextended, 341/320)" or "Pipelines: water (overextended, 341/320), water", Status(pump, 0));
        Assert.IsNull(PipeStatus.Notice(0));
        Assert.AreEqual("1 pipeline overextended", PipeStatus.Notice(1));
        Assert.AreEqual("2 pipelines overextended", PipeStatus.Notice(2));
    }
}
