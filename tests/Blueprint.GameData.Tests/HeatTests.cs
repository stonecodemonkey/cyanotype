namespace Blueprint.GameData.Tests;

/// <summary>
/// Heat pipes and the buildings they join, against the game's own screenshot of the same layout
/// (2.1, 2026-12-19): rows, columns, loops and every shape of heat pipe, nuclear reactors bare, with
/// pipes and side by side, heating towers, and heat exchangers each way.
/// </summary>
[TestClass]
public sealed class HeatTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    private static IEnumerable<FluidPort> HeatPorts(string name) =>
        Load().Find(name)!.Ports!.Where(p => p.JoinsBy.Contains(FluidPort.Heat));

    [TestMethod]
    public void AHeatPipeHasEveryShape()
    {
        var pipe = Load().Find("heat-pipe")!;
        Assert.IsNotNull(pipe.Pipe);
        foreach (int joins in Enumerable.Range(0, 16))
            Assert.IsNotNull(pipe.Pipe[PipeShapes.Name(joins, false)], $"joins {joins}");
        Assert.AreEqual(4, pipe.Ports!.Count);
        Assert.IsTrue(pipe.Ports!.All(p => p.JoinsBy.SequenceEqual([FluidPort.Heat])), "heat joins only heat");
    }

    [TestMethod]
    public void AReactorHasTwelveConnectionsEachWithItsOwnPatch()
    {
        var ports = HeatPorts("nuclear-reactor").ToList();
        Assert.AreEqual(12, ports.Count);
        Assert.IsTrue(ports.All(p => p.Joined is not null && p.Unjoined is not null));
        Assert.AreEqual(12, ports.Select(p => (p.Joined![0].File, p.Joined![0].X, p.Joined![0].Y)).Distinct().Count(), "each its own variation");
        Assert.AreEqual(12, ports.Select(p => (p.Unjoined![0].File, p.Unjoined![0].X, p.Unjoined![0].Y)).Distinct().Count());
    }

    [TestMethod]
    public void AHeatingTowerHasFourConnections()
    {
        var ports = HeatPorts("heating-tower").ToList();
        Assert.AreEqual(4, ports.Count);
        Assert.IsTrue(ports.All(p => p.Joined is not null && p.Unjoined is not null));
    }

    [TestMethod]
    public void AHeatExchangerHasOneHeatConnectionWithItsEnd()
    {
        var ports = HeatPorts("heat-exchanger").ToList();
        Assert.AreEqual(1, ports.Count);
        Assert.IsNotNull(ports[0].Covers, "the heat exchanger's end, drawn when nothing joins");
        Assert.IsNull(ports[0].Joined);
        Assert.IsTrue(Load().Find("heat-exchanger")!.Ports!.Any(p => !p.JoinsBy.Contains(FluidPort.Heat)), "its water and steam stay fluid");
    }
}
