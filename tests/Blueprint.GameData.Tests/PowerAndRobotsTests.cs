using System.Globalization;
using System.Text.Json;

namespace Blueprint.GameData.Tests;

/// <summary>What poles power and which roboports make a network (docs/power-and-robots.md §2, §3).</summary>
[TestClass]
public sealed class PowerAndRobotsTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement;

    private static readonly RoboportInfo Game = new(25, 55, 25);

    private static Roboport At(double x, double y, double connection = 25) => new(x, y, Game with { Connection = connection });

    /// <summary>The game's answers for a pole at (0, 0) (tools/power-robots-look): its reach, a building's turned collision box, and whether it was powered.</summary>
    private const string Answers = """
        2.5 0.8515625 -0.1484375 1.1484375 0.1484375 yes
        2.5 1.8515625 -0.1484375 2.1484375 0.1484375 yes
        2.5 2.8515625 -0.1484375 3.1484375 0.1484375 no
        2.5 3.8515625 -0.1484375 4.1484375 0.1484375 no
        2.5 4.8515625 -0.1484375 5.1484375 0.1484375 no
        2.5 -0.1484375 0.8515625 0.1484375 1.1484375 yes
        2.5 -0.1484375 1.8515625 0.1484375 2.1484375 yes
        2.5 -0.1484375 2.8515625 0.1484375 3.1484375 no
        2.5 -0.1484375 3.8515625 0.1484375 4.1484375 no
        2.5 -0.1484375 4.8515625 0.1484375 5.1484375 no
        2.5 0.8515625 0.8515625 1.1484375 1.1484375 yes
        2.5 1.8515625 1.8515625 2.1484375 2.1484375 yes
        2.5 2.8515625 2.8515625 3.1484375 3.1484375 no
        2.5 3.8515625 3.8515625 4.1484375 4.1484375 no
        2.5 4.8515625 4.8515625 5.1484375 5.1484375 no
        3.5 0.8515625 -0.1484375 1.1484375 0.1484375 yes
        3.5 1.8515625 -0.1484375 2.1484375 0.1484375 yes
        3.5 2.8515625 -0.1484375 3.1484375 0.1484375 yes
        3.5 3.8515625 -0.1484375 4.1484375 0.1484375 no
        3.5 4.8515625 -0.1484375 5.1484375 0.1484375 no
        3.5 5.8515625 -0.1484375 6.1484375 0.1484375 no
        3.5 -0.1484375 0.8515625 0.1484375 1.1484375 yes
        3.5 -0.1484375 1.8515625 0.1484375 2.1484375 yes
        3.5 -0.1484375 2.8515625 0.1484375 3.1484375 yes
        3.5 -0.1484375 3.8515625 0.1484375 4.1484375 no
        3.5 -0.1484375 4.8515625 0.1484375 5.1484375 no
        3.5 -0.1484375 5.8515625 0.1484375 6.1484375 no
        3.5 0.8515625 0.8515625 1.1484375 1.1484375 yes
        3.5 1.8515625 1.8515625 2.1484375 2.1484375 yes
        3.5 2.8515625 2.8515625 3.1484375 3.1484375 yes
        3.5 3.8515625 3.8515625 4.1484375 4.1484375 no
        3.5 4.8515625 4.8515625 5.1484375 5.1484375 no
        3.5 5.8515625 5.8515625 6.1484375 6.1484375 no
        2 1.3515625 0.3515625 1.6484375 0.6484375 yes
        2 2.3515625 0.3515625 2.6484375 0.6484375 no
        2 3.3515625 0.3515625 3.6484375 0.6484375 no
        2 4.3515625 0.3515625 4.6484375 0.6484375 no
        2 5.3515625 0.3515625 5.6484375 0.6484375 no
        2 0.3515625 1.3515625 0.6484375 1.6484375 yes
        2 0.3515625 2.3515625 0.6484375 2.6484375 no
        2 0.3515625 3.3515625 0.6484375 3.6484375 no
        2 0.3515625 4.3515625 0.6484375 4.6484375 no
        2 0.3515625 5.3515625 0.6484375 5.6484375 no
        2 1.3515625 1.3515625 1.6484375 1.6484375 yes
        2 2.3515625 2.3515625 2.6484375 2.6484375 no
        2 3.3515625 3.3515625 3.6484375 3.6484375 no
        2 4.3515625 4.3515625 4.6484375 4.6484375 no
        2 5.3515625 5.3515625 5.6484375 5.6484375 no
        2 1.30078125 -0.69921875 3.69921875 1.69921875 yes
        2 2.30078125 -0.69921875 4.69921875 1.69921875 no
        2 3.30078125 -0.69921875 5.69921875 1.69921875 no
        2 4.30078125 -0.69921875 6.69921875 1.69921875 no
        2 5.30078125 -0.69921875 7.69921875 1.69921875 no
        2 -0.69921875 1.30078125 1.69921875 3.69921875 yes
        2 -0.69921875 2.30078125 1.69921875 4.69921875 no
        2 -0.69921875 3.30078125 1.69921875 5.69921875 no
        2 -0.69921875 4.30078125 1.69921875 6.69921875 no
        2 -0.69921875 5.30078125 1.69921875 7.69921875 no
        2 1.30078125 1.30078125 3.69921875 3.69921875 yes
        2 2.30078125 2.30078125 4.69921875 4.69921875 no
        2 3.30078125 3.30078125 5.69921875 5.69921875 no
        2 4.30078125 4.30078125 6.69921875 6.69921875 no
        2 5.30078125 5.30078125 7.69921875 7.69921875 no
        3.5 0.80078125 -1.19921875 3.19921875 1.19921875 yes
        3.5 1.80078125 -1.19921875 4.19921875 1.19921875 yes
        3.5 2.80078125 -1.19921875 5.19921875 1.19921875 yes
        3.5 3.80078125 -1.19921875 6.19921875 1.19921875 no
        3.5 4.80078125 -1.19921875 7.19921875 1.19921875 no
        3.5 5.80078125 -1.19921875 8.19921875 1.19921875 no
        3.5 -1.19921875 0.80078125 1.19921875 3.19921875 yes
        3.5 -1.19921875 1.80078125 1.19921875 4.19921875 yes
        3.5 -1.19921875 2.80078125 1.19921875 5.19921875 yes
        3.5 -1.19921875 3.80078125 1.19921875 6.19921875 no
        3.5 -1.19921875 4.80078125 1.19921875 7.19921875 no
        3.5 -1.19921875 5.80078125 1.19921875 8.19921875 no
        3.5 0.80078125 0.80078125 3.19921875 3.19921875 yes
        3.5 1.80078125 1.80078125 4.19921875 4.19921875 yes
        3.5 2.80078125 2.80078125 5.19921875 5.19921875 yes
        3.5 3.80078125 3.80078125 6.19921875 6.19921875 no
        3.5 4.80078125 4.80078125 7.19921875 7.19921875 no
        3.5 5.80078125 5.80078125 8.19921875 8.19921875 no
        9 7.30078125 -0.69921875 9.69921875 1.69921875 yes
        9 8.30078125 -0.69921875 10.69921875 1.69921875 yes
        9 9.30078125 -0.69921875 11.69921875 1.69921875 no
        9 10.30078125 -0.69921875 12.69921875 1.69921875 no
        9 11.30078125 -0.69921875 13.69921875 1.69921875 no
        9 12.30078125 -0.69921875 14.69921875 1.69921875 no
        9 -0.69921875 7.30078125 1.69921875 9.69921875 yes
        9 -0.69921875 8.30078125 1.69921875 10.69921875 yes
        9 -0.69921875 9.30078125 1.69921875 11.69921875 no
        9 -0.69921875 10.30078125 1.69921875 12.69921875 no
        9 -0.69921875 11.30078125 1.69921875 13.69921875 no
        9 -0.69921875 12.30078125 1.69921875 14.69921875 no
        9 7.30078125 7.30078125 9.69921875 9.69921875 yes
        9 8.30078125 8.30078125 10.69921875 10.69921875 yes
        9 9.30078125 9.30078125 11.69921875 11.69921875 no
        9 10.30078125 10.30078125 12.69921875 12.69921875 no
        9 11.30078125 11.30078125 13.69921875 13.69921875 no
        9 12.30078125 12.30078125 14.69921875 14.69921875 no
        8.5 6.8515625 -0.1484375 7.1484375 0.1484375 yes
        8.5 7.8515625 -0.1484375 8.1484375 0.1484375 yes
        8.5 8.8515625 -0.1484375 9.1484375 0.1484375 no
        8.5 9.8515625 -0.1484375 10.1484375 0.1484375 no
        8.5 10.8515625 -0.1484375 11.1484375 0.1484375 no
        8.5 -0.1484375 6.8515625 0.1484375 7.1484375 yes
        8.5 -0.1484375 7.8515625 0.1484375 8.1484375 yes
        8.5 -0.1484375 8.8515625 0.1484375 9.1484375 no
        8.5 -0.1484375 9.8515625 0.1484375 10.1484375 no
        8.5 -0.1484375 10.8515625 0.1484375 11.1484375 no
        8.5 6.8515625 6.8515625 7.1484375 7.1484375 yes
        8.5 7.8515625 7.8515625 8.1484375 8.1484375 yes
        8.5 8.8515625 8.8515625 9.1484375 9.1484375 no
        8.5 9.8515625 9.8515625 10.1484375 10.1484375 no
        8.5 10.8515625 10.8515625 11.1484375 11.1484375 no
        3.5 1.75 -2.34765625 4.25 2.34765625 yes
        3.5 2.75 -2.34765625 5.25 2.34765625 yes
        3.5 3.75 -2.34765625 6.25 2.34765625 no
        3.5 4.75 -2.34765625 7.25 2.34765625 no
        3.5 5.75 -2.34765625 8.25 2.34765625 no
        3.5 6.75 -2.34765625 9.25 2.34765625 no
        3.5 -1.25 0.65234375 1.25 5.34765625 yes
        3.5 -1.25 1.65234375 1.25 6.34765625 yes
        3.5 -1.25 2.65234375 1.25 7.34765625 yes
        3.5 -1.25 3.65234375 1.25 8.34765625 no
        3.5 -1.25 4.65234375 1.25 9.34765625 no
        3.5 -1.25 5.65234375 1.25 10.34765625 no
        3.5 1.75 0.65234375 4.25 5.34765625 yes
        3.5 2.75 1.65234375 5.25 6.34765625 yes
        3.5 3.75 2.65234375 6.25 7.34765625 no
        3.5 4.75 3.65234375 7.25 8.34765625 no
        3.5 5.75 4.65234375 8.25 9.34765625 no
        3.5 6.75 5.65234375 9.25 10.34765625 no
        3.5 2.80078125 -1.19921875 4.19921875 2.19921875 yes
        3.5 3.80078125 -1.19921875 5.19921875 2.19921875 no
        3.5 4.80078125 -1.19921875 6.19921875 2.19921875 no
        3.5 5.80078125 -1.19921875 7.19921875 2.19921875 no
        3.5 6.80078125 -1.19921875 8.19921875 2.19921875 no
        3.5 -0.19921875 1.80078125 1.19921875 5.19921875 yes
        3.5 -0.19921875 2.80078125 1.19921875 6.19921875 yes
        3.5 -0.19921875 3.80078125 1.19921875 7.19921875 no
        3.5 -0.19921875 4.80078125 1.19921875 8.19921875 no
        3.5 -0.19921875 5.80078125 1.19921875 9.19921875 no
        3.5 2.80078125 1.80078125 4.19921875 5.19921875 yes
        3.5 3.80078125 2.80078125 5.19921875 6.19921875 no
        3.5 4.80078125 3.80078125 6.19921875 7.19921875 no
        3.5 5.80078125 4.80078125 7.19921875 8.19921875 no
        3.5 6.80078125 5.80078125 8.19921875 9.19921875 no
        3.5 0.65234375 -1.25 5.34765625 1.25 yes
        3.5 1.65234375 -1.25 6.34765625 1.25 yes
        3.5 2.65234375 -1.25 7.34765625 1.25 yes
        3.5 3.65234375 -1.25 8.34765625 1.25 no
        3.5 4.65234375 -1.25 9.34765625 1.25 no
        3.5 5.65234375 -1.25 10.34765625 1.25 no
        3.5 -2.34765625 1.75 2.34765625 4.25 yes
        3.5 -2.34765625 2.75 2.34765625 5.25 yes
        3.5 -2.34765625 3.75 2.34765625 6.25 no
        3.5 -2.34765625 4.75 2.34765625 7.25 no
        3.5 -2.34765625 5.75 2.34765625 8.25 no
        3.5 -2.34765625 6.75 2.34765625 9.25 no
        3.5 0.65234375 1.75 5.34765625 4.25 yes
        3.5 1.65234375 2.75 6.34765625 5.25 yes
        3.5 2.65234375 3.75 7.34765625 6.25 no
        3.5 3.65234375 4.75 8.34765625 7.25 no
        3.5 4.65234375 5.75 9.34765625 8.25 no
        3.5 5.65234375 6.75 10.34765625 9.25 no
        3.5 1.80078125 -0.19921875 5.19921875 1.19921875 yes
        3.5 2.80078125 -0.19921875 6.19921875 1.19921875 yes
        3.5 3.80078125 -0.19921875 7.19921875 1.19921875 no
        3.5 4.80078125 -0.19921875 8.19921875 1.19921875 no
        3.5 5.80078125 -0.19921875 9.19921875 1.19921875 no
        3.5 -1.19921875 2.80078125 2.19921875 4.19921875 yes
        3.5 -1.19921875 3.80078125 2.19921875 5.19921875 no
        3.5 -1.19921875 4.80078125 2.19921875 6.19921875 no
        3.5 -1.19921875 5.80078125 2.19921875 7.19921875 no
        3.5 -1.19921875 6.80078125 2.19921875 8.19921875 no
        3.5 1.80078125 2.80078125 5.19921875 4.19921875 yes
        3.5 2.80078125 3.80078125 6.19921875 5.19921875 no
        3.5 3.80078125 4.80078125 7.19921875 6.19921875 no
        3.5 4.80078125 5.80078125 8.19921875 7.19921875 no
        3.5 5.80078125 6.80078125 9.19921875 8.19921875 no
        """;

    [TestMethod]
    public void PoweredIsTheGamesAnswerEveryTime()
    {
        int asked = 0, powered = 0;
        foreach (var row in Answers.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var words = row.Split(' ');
            var n = words[..5].Select(w => double.Parse(w, CultureInfo.InvariantCulture)).ToArray();
            var area = PowerReach.Area(0, 0, new PoleInfo(9, 5, true, n[0]))!.Value;
            Assert.AreEqual(words[5] == "yes", BeaconAreas.Reaches(area, new Box(n[1], n[2], n[3], n[4])), row);
            asked++;
            if (words[5] == "yes") powered++;
        }
        Assert.AreEqual(180, asked);
        Assert.AreEqual(64, powered);
    }

    [TestMethod]
    [DataRow("small-electric-pole", "normal", 2.5)]
    [DataRow("medium-electric-pole", "normal", 3.5)]
    [DataRow("medium-electric-pole", "legendary", 8.5)]
    [DataRow("big-electric-pole", "normal", 2.0)]
    [DataRow("substation", "normal", 9.0)]
    public void PolesReachAsInTheGame(string name, string quality, double reach)
    {
        var p = Load();
        Assert.AreEqual(reach, p.Settings.PoleAt(p.Find(name)!.Pole!, quality).SupplyArea);
    }

    [TestMethod]
    public void QualityNeverTakesAPolePastTheEnginesMost()
    {
        var p = Load();
        Assert.AreEqual(64, p.Settings.PoleAt(new PoleInfo(9, 5, true, 62), "legendary").SupplyArea);
        Assert.AreEqual(0, p.Settings.PoleAt(new PoleInfo(9, 5, true, 0), "legendary").SupplyArea);
        Assert.IsNull(PowerReach.Area(0, 0, new PoleInfo(9, 5, true, 0)));
    }

    [TestMethod]
    [DataRow("assembling-machine-2", true)]
    [DataRow("solar-panel", true)]
    [DataRow("accumulator", true)]
    [DataRow("steam-engine", true)]
    [DataRow("roboport", true)]
    [DataRow("stone-furnace", false)]
    [DataRow("substation", false)]
    [DataRow("power-switch", false)]
    [DataRow("requester-chest", false)]
    public void WhatAPolePowers(string name, bool electric) => Assert.AreEqual(electric, Load().Find(name)!.Electric);

    [TestMethod]
    public void TheGamesRoboport()
    {
        var p = Load();
        Assert.AreEqual(Game, p.Find("roboport")!.Robots);
        Assert.IsNull(p.Find("requester-chest")!.Robots);
    }

    [TestMethod]
    public void MissingFieldsMeanWhatTheApiSays()
    {
        Assert.AreEqual(new RoboportInfo(30, 60, 30), RoboportInfo.Read("roboport", Json("""{"logistics_radius":30,"construction_radius":60}""")));
        Assert.AreEqual(new RoboportInfo(30, 60, 12, false, false), RoboportInfo.Read("roboport", Json(
            """{"logistics_radius":30,"construction_radius":60,"logistics_connection_distance":12,"draw_logistic_radius_visualization":false,"draw_construction_radius_visualization":false}""")));
        Assert.IsNull(RoboportInfo.Read("container", Json("""{"logistics_radius":30}""")));
    }

    [TestMethod]
    public void JoinedUpToFiftyTilesEachWayAsTheGameAnswered()
    {
        for (int d = 46; d <= 54; d++)
            foreach (var (x, y) in new[] { (d, 0), (0, d), (d, d), (-d, d) })
                Assert.AreEqual(d <= 50, RoboportNetworks.Joined(At(0, 0), At(x, y)), $"{x}, {y}");
    }

    [TestMethod]
    public void UnequalDistancesAreAddedTogether()
    {
        Assert.IsTrue(RoboportNetworks.Joined(At(0, 0, 10), At(35, 0)));
        Assert.IsFalse(RoboportNetworks.Joined(At(0, 0, 10), At(36, 0)));
        Assert.IsTrue(RoboportNetworks.Joined(At(35, 0), At(0, 0, 10)));
    }

    [TestMethod]
    public void ANetworkOfOne()
    {
        var (ports, links) = RoboportNetworks.From([At(0, 0), At(0, 52)], 1);
        CollectionAssert.AreEqual(new[] { 1 }, ports.ToArray());
        Assert.AreEqual(0, links.Count);
    }

    /// <summary>The game's own picture (roboport-linked): three in a row and one aside are joined, the one 52 tiles north isn't.</summary>
    [TestMethod]
    public void TheWholeNetworkHoweverFar()
    {
        var all = new[] { At(0, 0), At(40, 0), At(-30, 30), At(80, 0), At(0, -52) };
        for (int start = 0; start < 4; start++)
        {
            var (ports, links) = RoboportNetworks.From(all, start);
            Assert.AreEqual(start, ports[0]);
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, ports.ToArray());
            CollectionAssert.AreEquivalent(new[] { (0, 1), (0, 2), (1, 3) }, links.Select(l => (Math.Min(l.A, l.B), Math.Max(l.A, l.B))).ToArray());
        }
    }

    /// <summary>Every half tile is in exactly one box where a green square covers it and no orange one does, else in none.</summary>
    [TestMethod]
    public void TheCutIsExactAndNothingIsCoveredTwice()
    {
        var random = new Random(7);
        for (int round = 0; round < 40; round++)
        {
            Box Square(int reach) => random.Next(-20, 20) is var x && random.Next(-20, 20) is var y ? new Box(x - reach, y - reach, x + reach, y + reach) : default;
            var green = Enumerable.Range(0, round % 6).Select(_ => Square(11)).ToList();
            var orange = Enumerable.Range(0, round % 5).Select(_ => Square(5)).ToList();
            var left = AreaCut.Without(green, orange);
            static bool In(Box b, double x, double y) => x > b.Left && x < b.Right && y > b.Top && y < b.Bottom;
            for (double x = -32.25; x < 33; x += 0.5)
                for (double y = -32.25; y < 33; y += 0.5)
                    Assert.AreEqual(green.Any(b => In(b, x, y)) && !orange.Any(b => In(b, x, y)) ? 1 : 0, left.Count(b => In(b, x, y)), $"round {round} at {x}, {y}");
        }
    }

    [TestMethod]
    public void EveryPairOfARingOnce()
    {
        var (ports, links) = RoboportNetworks.From([At(0, 0), At(20, 0), At(12, 10)], 2);
        Assert.AreEqual(3, ports.Count);
        Assert.AreEqual(3, links.Select(l => (Math.Min(l.A, l.B), Math.Max(l.A, l.B))).Distinct().Count());
        Assert.AreEqual(3, links.Count);
    }
}
