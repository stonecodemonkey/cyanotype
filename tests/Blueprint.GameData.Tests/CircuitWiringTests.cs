namespace Blueprint.GameData.Tests;

/// <summary>
/// Red and green wire reach, against the game's own <c>can_wire_reach</c> (2.1, 2026-12-20): for each pair,
/// the farthest place the game wired and the next place out, where it refused.
/// </summary>
[TestClass]
public sealed class CircuitWiringTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    private static bool Reaches(string a, double ax, double ay, string b, double bx, double by) =>
        CircuitWiring.InReach(Load().Find(a)!, ax, ay, 0, Load().Find(b)!, bx, by, 0);

    [DataTestMethod]
    [DataRow("inserter", 0.5, 0.5, "inserter", 9.5, 0.5, 10.5, 0.5)]
    [DataRow("inserter", 0.5, 0.5, "inserter", 7.5, 7.5, 8.5, 8.5)]          // 9.9 tiles apart diagonally, yet in reach
    [DataRow("inserter", 0.5, 0.5, "small-electric-pole", 8.5, 0.5, 9.5, 0.5)]
    [DataRow("inserter", 0.5, 0.5, "small-electric-pole", 6.5, 6.5, 7.5, 7.5)]
    [DataRow("inserter", 0.5, 0.5, "medium-electric-pole", 9.5, 0.5, 10.5, 0.5)]
    [DataRow("inserter", 0.5, 0.5, "big-electric-pole", 10, 1, 11, 1)]
    [DataRow("inserter", 0.5, 0.5, "big-electric-pole", 8, 8, 9, 9)]
    [DataRow("inserter", 0.5, 0.5, "substation", 10, 1, 11, 1)]
    [DataRow("small-electric-pole", 0.5, 0.5, "big-electric-pole", 7, 1, 8, 1)]   // two poles: centre to centre
    [DataRow("small-electric-pole", 0.5, 0.5, "big-electric-pole", 5, 5, 6, 6)]
    [DataRow("big-electric-pole", 1, 1, "big-electric-pole", 33, 1, 34, 1)]
    [DataRow("big-electric-pole", 1, 1, "big-electric-pole", 23, 23, 24, 24)]
    [DataRow("power-switch", 1, 1, "inserter", 10.5, 0.5, 11.5, 0.5)]
    [DataRow("power-switch", 1, 1, "big-electric-pole", 13, 1, 14, 1)]           // the power switch reaches 10
    [DataRow("power-switch", 1, 1, "big-electric-pole", 10, 10, 11, 11)]
    [DataRow("assembling-machine-2", 0.5, 0.5, "inserter", 10.5, 0.5, 11.5, 0.5)]
    [DataRow("assembling-machine-2", 0.5, 0.5, "assembling-machine-2", 12.5, 0.5, 13.5, 0.5)]
    [DataRow("assembling-machine-2", 0.5, 0.5, "assembling-machine-2", 9.5, 9.5, 10.5, 10.5)]
    [DataRow("arithmetic-combinator", 0.5, 1, "inserter", 9.5, 0.5, 10.5, 0.5)]
    [DataRow("constant-combinator", 0.5, 0.5, "inserter", 9.5, 0.5, 10.5, 0.5)]
    [DataRow("roboport", 1, 1, "inserter", 11.5, 0.5, 12.5, 0.5)]
    [DataRow("roboport", 1, 1, "inserter", 9.5, 9.5, 10.5, 10.5)]
    public void ReachIsTheGames(string a, double ax, double ay, string b, double inX, double inY, double outX, double outY)
    {
        Assert.IsTrue(Reaches(a, ax, ay, b, inX, inY), "the game wired these");
        Assert.IsFalse(Reaches(a, ax, ay, b, outX, outY), "the game refused these");
    }

    /// <summary>Pass 11: only poles' reach grows with quality (2 a level, legendary 10); the smaller reach still rules.</summary>
    [TestMethod]
    public void QualityGrowsOnlyAPolesReach()
    {
        var p = Load();
        double Bonus(string q) => p.Settings.Quality(q)!.PoleReachBonus;
        Assert.AreEqual(10, Bonus("legendary"));
        Assert.AreEqual(4, Bonus("rare"));
        Assert.AreEqual(17.5, p.Settings.PoleAt(p.Find("small-electric-pole")!.Pole!, "legendary").Reach);
        Assert.AreEqual(42, p.Settings.PoleAt(p.Find("big-electric-pole")!.Pole!, "legendary").Reach);
        var small = p.Find("small-electric-pole")!;
        Assert.IsTrue(CircuitWiring.InReach(small, 0.5, 0.5, 0, small, 17.5, 0.5, 0, Bonus("legendary"), Bonus("legendary")));
        Assert.IsFalse(CircuitWiring.InReach(small, 0.5, 0.5, 0, small, 18.5, 0.5, 0, Bonus("legendary"), Bonus("legendary")));
        Assert.IsTrue(CircuitWiring.InReach(small, 0.5, 0.5, 0, small, 7.5, 0.5, 0, Bonus("legendary"), 0));   // a normal one's 7.5
        Assert.IsFalse(CircuitWiring.InReach(small, 0.5, 0.5, 0, small, 8.5, 0.5, 0, Bonus("legendary"), 0));
        var inserter = p.Find("inserter")!;   // a legendary inserter reaches no farther
        Assert.IsFalse(CircuitWiring.InReach(inserter, 0.5, 0.5, 0, inserter, 10.5, 0.5, 0, Bonus("legendary"), Bonus("legendary")));
        Assert.IsTrue(CircuitWiring.InReach(small, 0.5, 0.5, 0, inserter, 9.5, 0.5, 0, Bonus("legendary"), 0));
        Assert.IsFalse(CircuitWiring.InReach(small, 0.5, 0.5, 0, inserter, 10.5, 0.5, 0, Bonus("legendary"), 0));
    }

    [TestMethod]
    public void ACombinatorsOutputIsTheSideItFaces()
    {
        var wiring = Load().Find("arithmetic-combinator")!.Circuit!;
        Assert.IsTrue(wiring.TwoSided);
        Assert.IsTrue(wiring.IsOutputSide(0, -0.5, 0));   // facing north: the output is the top half
        Assert.IsFalse(wiring.IsOutputSide(0, 0.5, 0));
        Assert.IsTrue(wiring.IsOutputSide(0.5, 0, 4));    // facing east: the right half
        Assert.IsFalse(Load().Find("inserter")!.Circuit!.TwoSided);
        Assert.IsNotNull(Load().Find("stone-furnace")!.Circuit); // furnaces take wire in 2.x
        Assert.IsNull(Load().Find("steam-engine")!.Circuit);     // takes no circuit wire
        Assert.IsNotNull(Load().Find("power-switch")!.Circuit);
    }
}
