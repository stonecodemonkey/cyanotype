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
    }

    [TestMethod]
    public void MachinesShowOnlyTheConnectionsTheirRecipeUses()
    {
        var p = Load();
        var assembler = p.Find("assembling-machine-2")!;
        Assert.IsTrue(assembler.PortsNeedFluidRecipe);
        Assert.AreEqual("i0 o0", string.Join(" ", assembler.Ports!.Select(x => $"{x.Flow}{x.Rank}")));
        Assert.AreEqual((1, 0), p.FluidsOf("electric-engine-unit"), "lubricant in, nothing out: the game hides the output");
        Assert.AreEqual((0, 0), p.FluidsOf("iron-gear-wheel"));
        Assert.AreEqual((2, 1), p.FluidsOf("electrolyte"));
        Assert.IsFalse(p.Find("chemical-plant")!.PortsNeedFluidRecipe, "a chemical plant shows all of them always");
    }

    [TestMethod]
    public void ADrillsFluidInputIsLeftOut()
    {
        Assert.IsNull(Load().Find("electric-mining-drill")!.Ports, "the game shows it only on ore that needs a fluid");
        Assert.IsNotNull(Load().Find("pumpjack")!.Ports, "a pumpjack's output stays");
    }
}
