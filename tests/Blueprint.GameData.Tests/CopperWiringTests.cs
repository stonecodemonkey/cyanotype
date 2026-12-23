namespace Blueprint.GameData.Tests;

/// <summary>Copper wire by hand (m4-design-step6 §3): who takes it, how far it reaches, and a power switch's two sides.</summary>
[TestClass]
public sealed class CopperWiringTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    private static EntityInfo Info(string name) => Load().Find(name)!;

    [TestMethod]
    public void PolesAndTheSwitchTakeCopper()
    {
        Assert.IsTrue(CopperWiring.Takes(Info("small-electric-pole")));
        Assert.IsTrue(CopperWiring.Takes(Info("substation")));
        Assert.IsTrue(CopperWiring.Takes(Info("power-switch")));
        Assert.IsFalse(CopperWiring.Takes(Info("inserter")));
        Assert.IsFalse(CopperWiring.Takes(Info("arithmetic-combinator")));
        Assert.AreEqual(10, CopperWiring.Reach(Info("power-switch")), "the switch's wire_max_distance");
    }

    [DataTestMethod]
    [DataRow("small-electric-pole", "small-electric-pole", 7.5, 7.6)]
    [DataRow("big-electric-pole", "big-electric-pole", 32, 32.1)]
    [DataRow("power-switch", "big-electric-pole", 10, 10.1)]       // the smaller reach rules
    [DataRow("power-switch", "small-electric-pole", 7.5, 7.6)]
    [DataRow("power-switch", "power-switch", 10, 10.1)]
    public void ReachIsCentreToCentre(string a, string b, double inside, double outside)
    {
        Assert.IsTrue(CopperWiring.InReach(Info(a), 0, 0, Info(b), inside, 0));
        Assert.IsFalse(CopperWiring.InReach(Info(a), 0, 0, Info(b), outside, 0));
    }

    [TestMethod]
    public void QualityGrowsAPolesCopperReach()
    {
        double legendary = Load().Settings.Quality("legendary")!.PoleReachBonus;
        Assert.IsTrue(CopperWiring.InReach(Info("small-electric-pole"), 0, 0, Info("small-electric-pole"), 17.5, 0, legendary, legendary));
        Assert.IsFalse(CopperWiring.InReach(Info("small-electric-pole"), 0, 0, Info("small-electric-pole"), 17.5, 0, legendary, 0));
    }

    [TestMethod]
    public void TheSwitchSideNearerTheCursor()
    {
        var sw = Info("power-switch");
        Assert.AreEqual(CopperWiring.Left, CopperWiring.Connector(sw, -0.6, 0));
        Assert.AreEqual(CopperWiring.Right, CopperWiring.Connector(sw, 0.6, 0));
        Assert.AreEqual(CopperWiring.Left, CopperWiring.Connector(Info("medium-electric-pole"), 0.6, 0), "a pole has one copper connector");
        var points = sw.WirePoints![0];
        Assert.IsTrue(points[CopperWiring.Left].X < 0 && points[CopperWiring.Right].X > 0, "left and right copper points read from the prototype");
    }
}
