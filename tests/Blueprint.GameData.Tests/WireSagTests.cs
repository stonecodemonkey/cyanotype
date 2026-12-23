namespace Blueprint.GameData.Tests;

/// <summary>Wire sag against the game's screenshots (m4-design-step6 §4: the measured table, runs 1 and 2).</summary>
[TestClass]
public sealed class WireSagTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    private static WirePoint Point(string name, int connector) => Load().Find(name)!.WirePoints![0][connector];

    [DataTestMethod]
    [DataRow("small-electric-pole", 5, 2, 0.43)]
    [DataRow("small-electric-pole", 5, 4, 0.66)]   // measured 0.67: the cap
    [DataRow("small-electric-pole", 5, 7, 0.66)]
    [DataRow("medium-electric-pole", 5, 9, 0.66)]
    [DataRow("big-electric-pole", 5, 30, 0.66)]    // measured about 0.64
    [DataRow("iron-chest", 1, 5, 0.28)]            // red: the low end's cap
    [DataRow("iron-chest", 1, 9, 0.28)]
    [DataRow("iron-chest", 2, 9, 0.10)]            // green, lower: measured 0.09
    [DataRow("constant-combinator", 1, 9, 0.30)]   // measured 0.29
    public void SagMatchesTheGame(string name, int connector, double span, double measured)
    {
        var p = Point(name, connector);
        double sag = WireSag.Sag(span, WireSag.Height(p), WireSag.Height(p));
        Assert.AreEqual(measured, sag, 0.025, $"{name} over {span} tiles");
    }

    [TestMethod]
    public void TheShadowBowsBackTowardsTheWire()
    {
        var p = Point("small-electric-pole", 5);
        Assert.AreEqual(1.2, WireSag.Slant(p), 0.05, "the small pole's copper slant");
        var a = p with { };
        var b = p with { Y = p.Y + 7, ShadowY = p.ShadowY + 7 };   // shot 4: 7 tiles down the screen
        double sag = WireSag.Sag(a, b);
        var (x, _) = WireSag.ShadowAt(a, b, sag, 0.5);
        Assert.AreEqual(a.ShadowX - sag * WireSag.Slant(p), x, 1e-9);
        Assert.AreEqual(0.80, a.ShadowX - x, 0.06, "about 0.8 of a tile to the left, as the game's shot 4 (measured 0.85)");
        Assert.AreEqual(0, WireSag.Drop(sag, 0));
        Assert.AreEqual(sag, WireSag.Drop(sag, 0.5), 1e-9);
    }

    [TestMethod]
    public void AWireToACentreHangsStraight() =>
        Assert.AreEqual(0, WireSag.Sag(new WirePoint(0, 0, 0, 0), new WirePoint(5, 0, 5, 0)));
}
