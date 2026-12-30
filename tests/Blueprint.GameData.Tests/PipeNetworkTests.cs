using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>
/// Pipe networks (docs/pipe-network.md §2 and §6.1) on the real game data: what joins what, what fluid passes through, the
/// fluid each network carries, and which connections are odd where two fluids meet. The answers are the game's own (§3);
/// <see cref="PipeNetworkGameCheck"/> compares every building with them.
/// </summary>
[TestClass]
public sealed class PipeNetworkTests
{
    private static Prototypes? _prototypes;

    internal static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    internal static BlueprintEntity At(string name, double x, double y, int direction = 0, string? recipe = null, bool mirror = false, Action<JsonObject>? more = null)
    {
        var json = new JsonObject { ["entity_number"] = 1, ["name"] = name, ["position"] = new JsonObject { ["x"] = x, ["y"] = y } };
        if (direction != 0) json["direction"] = direction;
        if (mirror) json["mirror"] = true;
        if (recipe is not null) json["recipe"] = recipe;
        more?.Invoke(json);
        return new BlueprintEntity(json);
    }

    private static PipeNetworks Of(params BlueprintEntity[] entities) => PipeNetworks.Build(entities, Load());

    /// <summary>Each network's buildings, by their places in the list: "0,1,2 | 2,3".</summary>
    private static string Networks(PipeNetworks n) =>
        string.Join(" | ", n.All.Select(x => string.Join(",", x.Buildings.Order())).Order(StringComparer.Ordinal));

    private static BlueprintEntity Pipe(double x, double y) => At("pipe", x, y);

    private static IEnumerable<BlueprintEntity> Row(int from, int to, double y) => Enumerable.Range(from, to - from + 1).Select(x => Pipe(x + 0.5, y));

    [TestMethod]
    public void PipesJoinAndALonePipeHasNoNetwork()
    {
        Assert.AreEqual("0,1", Networks(Of(Pipe(0.5, 0.5), Pipe(1.5, 0.5), Pipe(3.5, 0.5))));
        Assert.AreEqual(0, Of(Pipe(0.5, 0.5)).At(0).Count);
        Assert.AreEqual(0, Of(Pipe(0.5, 0.5), Pipe(1.5, 0.5))!.All[0].Fluids.Count, "nothing says what it carries");
    }

    [TestMethod]
    public void FluidPassesThroughATankAndBesideAHeatPipeNothing()
    {
        // A tank facing north: connections at its top left (north and west) and bottom right (east and south).
        Assert.AreEqual("0,1,2", Networks(Of(Pipe(0.5, -0.5), At("storage-tank", 1.5, 1.5), Pipe(3.5, 2.5))));
        Assert.AreEqual("", Networks(Of(At("heat-pipe", 0.5, 0.5), At("heat-pipe", 1.5, 0.5))));
    }

    [TestMethod]
    public void SteamPassesARowOfEnginesAndWaterARowOfBoilers()
    {
        var engines = Of(At("steam-engine", 1.5, 2.5), At("steam-engine", 1.5, 7.5), At("steam-engine", 1.5, 12.5));
        Assert.AreEqual("0,1,2", Networks(engines));
        Assert.AreEqual("steam", engines.All[0].Fluids.Single());
        Assert.AreEqual(3, engines.All[0].Through.Count);
        // Boilers side by side pass water; each one's steam goes its own way.
        var boilers = Of(At("boiler", 1.5, 1), At("boiler", 4.5, 1), Pipe(1.5, -0.5), Pipe(4.5, -0.5));
        Assert.AreEqual("0,1 | 0,2 | 1,3", Networks(boilers));
        Assert.AreEqual("steam,steam,water", string.Join(",", boilers.All.Select(n => n.Fluids.Single()).Order()));
        Assert.AreEqual(2, boilers.At(0).Count);
        Assert.IsFalse(boilers.All.Single(n => n.Buildings.Contains(2)).Through.Contains(0), "a boiler's steam only starts there");
    }

    [TestMethod]
    public void PlasmaGoesFromAReactorToAGeneratorAndOnToTheNext()
    {
        var pair = Of(At("fusion-reactor", 0, 0), At("fusion-generator", -0.5, -5.5));
        Assert.AreEqual("0,1", Networks(pair));
        Assert.AreEqual("fusion-plasma", pair.All[0].Fluids.Single());
        Assert.AreEqual(1, Of(At("fusion-generator", 0.5, 2.5), At("fusion-generator", 1.5, 7.5)).All.Count(n => n.Fluids[0] == "fusion-plasma"),
            "end to end, a tile across, its output to the other's input");
        Assert.AreEqual("", Networks(Of(At("fusion-generator", 1.5, 2.5), At("fusion-generator", 4.5, 2.5))), "side by side");
        Assert.AreEqual("", Networks(Of(At("fusion-generator", 1.5, 2.5), Pipe(1.5, -0.5))), "plasma doesn't join a pipe");
    }

    [TestMethod]
    public void TwoInputsOrTwoOutputsFaceToFaceDontJoin()
    {
        // Chemical plants: inputs on the side they face from (south, facing north: outputs north), measured in game.
        BlueprintEntity Plant(double y, int direction) => At("chemical-plant", 1.5, y, direction, "light-oil-cracking");
        var inputs = Load().Find("chemical-plant")!.Ports!.Where(p => p.FlowDirection == PipeFlow.In).Select(p => p.Place(0, false).Way).Distinct().Single();
        Assert.AreEqual("", Networks(Of(Plant(1.5, 0), Plant(4.5, 8))), "the same sides together");
        Assert.AreEqual("", Networks(Of(Plant(1.5, 8), Plant(4.5, 0))), "the other sides together");
        Assert.AreEqual("0,1", Networks(Of(Plant(1.5, 0), Plant(4.5, 0))).Split(" | ")[0], "an output to an input");
        Assert.IsTrue(inputs is 0 or 2);
    }

    [TestMethod]
    public void APumpEndsANetworkOnEachSideAndNamesBothItsFluid()
    {
        var line = Of(Pipe(0.5, 0.5), At("pump", 0.5, 2), Pipe(0.5, 3.5));
        Assert.AreEqual("0,1 | 1,2", Networks(line));
        Assert.AreEqual(0, line.All.Sum(n => n.Through.Count(b => b == 1)));
        var filtered = Of(Pipe(0.5, 0.5), At("pump", 0.5, 2, more: j => j["fluid_filter"] = "water"), Pipe(0.5, 3.5));
        Assert.IsTrue(filtered.All.All(n => n.Fluids.Single() == "water"));
    }

    [TestMethod]
    public void AValvesPlainSideIsInItsNetworkAndItsOutputInAnother()
    {
        var line = Of(Pipe(0.5, 0.5), At("one-way-valve", 0.5, 1.5), Pipe(0.5, 2.5));
        Assert.AreEqual("0,1 | 1,2", Networks(line));
        Assert.IsTrue(line.At(2).Single().Through.Contains(1), "facing north, it lets fluid out to the north");
        Assert.IsFalse(line.At(0).Single().Through.Contains(1));
    }

    [TestMethod]
    public void AnInfinityPipeNamesItsFluid() =>
        Assert.AreEqual("lubricant", Of(Pipe(0.5, 0.5), At("infinity-pipe", 1.5, 0.5, more: j => j["infinity_settings"] = new JsonObject { ["name"] = "lubricant" }))
            .All.Single().Fluids.Single());

    private static BlueprintEntity Under(double x, double y, int direction) => At("pipe-to-ground", x, y, direction);

    [TestMethod]
    public void APipeToGroundTakesTheNearestOneFacingBackWithinReach()
    {
        // Facing west (12) its line runs east; facing east (4), west.
        Assert.AreEqual("0,1", Networks(Of(Under(0.5, 0.5, 12), Under(10.5, 0.5, 4))));
        Assert.AreEqual("", Networks(Of(Under(0.5, 0.5, 12), Under(11.5, 0.5, 4))), "past its reach");
        Assert.AreEqual("0,1", Networks(Of(Under(0.5, 0.5, 12), Under(4.5, 0.5, 4), Under(8.5, 0.5, 4))), "the nearest");
        Assert.AreEqual("1,2", Networks(Of(Under(0.5, 0.5, 12), Under(3.5, 0.5, 12), Under(8.5, 0.5, 4))), "one facing the same way blocks");
        Assert.AreEqual("0,2", Networks(Of(Under(0.5, 0.5, 12), Under(3.5, 0.5, 0), Under(8.5, 0.5, 4))), "one lying across doesn't");
        Assert.AreEqual("", Networks(Of(Under(0.5, 0.5, 4), Pipe(-0.5, 0.5))), "nothing joins its back");
    }

    [TestMethod]
    public void AGapInThePlatformsFoundationBreaksThePair()
    {
        BlueprintEntity[] pair = [Under(0.5, 0.5, 12), Under(5.5, 0.5, 4)];
        Assert.AreEqual(1, PipeNetworks.Build(pair, Load(), (_, _) => true).All.Count);
        Assert.AreEqual(0, PipeNetworks.Build(pair, Load(), (x, _) => x != 3).All.Count);
    }

    /// <summary>
    /// The case that prompted this: a supercapacitor plant (its inputs west at the lower middle, east at the upper middle)
    /// with electrolyte coming from the west, and a line of holmium solution on the east.
    /// </summary>
    private static List<BlueprintEntity> Case(int direction = 0, bool mirror = false) =>
    [
        At("electromagnetic-plant", 2, 2, direction, "supercapacitor", mirror),
        At("infinity-pipe", -0.5, 2.5, more: j => j["infinity_settings"] = new JsonObject { ["name"] = "electrolyte" }),
        Pipe(4.5, 1.5), Pipe(5.5, 1.5),
        At("infinity-pipe", 6.5, 1.5, more: j => j["infinity_settings"] = new JsonObject { ["name"] = "holmium-solution" }),
    ];

    [TestMethod]
    public void APlantBetweenTwoLinesJoinsThemIntoOneMixedNetwork()
    {
        var n = Of([.. Case()]);
        var network = n.All.Single();
        Assert.AreEqual("0,1,2,3,4", string.Join(",", network.Buildings.Order()));
        Assert.IsTrue(network.Mixed);
        Assert.AreEqual("electrolyte,holmium-solution", string.Join(",", network.Fluids.Order()));
        // One against one on the holmium line: a tie, so both are odd; nothing is on the electrolyte's side.
        Assert.AreEqual("0,4", string.Join(",", network.Odd.Select(c => c.Building).Order()));

        // Two buildings saying holmium solution: the plant's connection there is the odd one, and only that.
        var two = Case();
        two.Add(At("infinity-pipe", 5.5, 0.5, more: j => j["infinity_settings"] = new JsonObject { ["name"] = "holmium-solution" }));
        var odd = Of([.. two]).All.Single().Odd.Single();
        Assert.AreEqual((0, 1), (odd.Building, odd.Way), odd.ToString());
        Assert.AreEqual("electrolyte", odd.Fluid);
    }

    [TestMethod]
    public void TheLinePassingUndergroundOrThePlantFlippedLeavesTwoNetworks()
    {
        var passing = Case();
        passing[2] = At("pipe-to-ground", 4.5, 1.5, 0); // its open end north, not at the plant
        Assert.IsTrue(Of([.. passing]).All.All(n => !n.Mixed));

        // Flipped with H, its inputs are on other tiles and touch neither line; so with V.
        foreach (bool horizontal in new[] { true, false })
        {
            var (direction, mirror) = Flipping.Flip(Load().Find("electromagnetic-plant")!, 0, false, true, horizontal);
            var flipped = Of([.. Case(direction, mirror)]);
            Assert.IsTrue(flipped.All.All(n => !n.Mixed && !n.Buildings.Contains(0)), horizontal ? "H" : "V");
        }
    }

    private static string? Status(int building, params BlueprintEntity[] entities) =>
        PipeStatus.Of(Of(entities).At(building), b => Load().Find(entities[b].Name)?.Type);

    [TestMethod]
    public void TheStatusBarNamesTheFluidAndCountsWhatIsJoined()
    {
        Assert.IsNull(Status(0, Pipe(0.5, 0.5)));
        Assert.AreEqual("Pipeline: no known fluid, 3 pipes, extent 3/320", Status(0, [.. Row(0, 2, 0.5)]));
        Assert.AreEqual("Pipeline: no known fluid, 1 pipe, 1 tank, extent 4/320", Status(0, Pipe(0.5, -0.5), At("storage-tank", 1.5, 1.5)));
        Assert.AreEqual("Pipeline: steam, 2 machines, extent 10/320", Status(0, At("steam-engine", 1.5, 2.5), At("steam-engine", 1.5, 7.5)));
        Assert.AreEqual("Pipeline: electrolyte and holmium solution meet, 4 pipes, 1 machine", Status(0, [.. Case()]));
        // A boiler with a pipe at its steam and one at its water; then a pump, whose two sides nothing names.
        Assert.AreEqual("Pipelines: water, steam", Status(0, At("boiler", 1.5, 1), Pipe(-0.5, 1.5), Pipe(1.5, -0.5)));
        Assert.AreEqual("Pipelines: no known fluid", Status(1, Pipe(0.5, 0.5), At("pump", 0.5, 2), Pipe(0.5, 3.5)));
    }

    [TestMethod]
    public void ColoursAreTheGames()
    {
        static string Hex(Tint c) => $"{Math.Round(c.R * 255)},{Math.Round(c.G * 255)},{Math.Round(c.B * 255)}";
        Assert.AreEqual("204,204,204", Hex(Load().NetworkColor("steam")));
        Assert.AreEqual("204,204,204", Hex(Load().NetworkColor("crude-oil")));
        Assert.AreEqual("127,127,127", Hex(Load().NetworkColor(null)));
        // Water: base (0, 0.34, 0.6), full saturation less a tenth.
        Assert.AreEqual("20,124,204", Hex(Load().NetworkColor("water")));
    }

    [TestMethod]
    public void TheArtIsThere()
    {
        var p = Load();
        foreach (string name in new[] { "pipe", "infinity-pipe" })
            foreach (string shape in PipeShapes.Names)
                Assert.IsTrue(p.Find(name)!.Pipe!.Line(shape, false) is not null && p.Find(name)!.Pipe!.Line(shape, true) is not null, $"{name} {shape}");
        Assert.AreEqual(4, p.Find("pipe-to-ground")!.UnderpipeLine!.Count(l => l.Count == 1));
        Assert.AreEqual(4, p.Find("pipe-to-ground")!.UnderpipeBadLine!.Count(l => l.Count == 1));
        Assert.IsTrue(p.NetworkArrow is not null && p.NetworkArrowBothWays is not null && p.NetworkUnderground is not null && p.FluidMixing is not null);
    }
}
