using System.Text.Json;

namespace Blueprint.GameData.Tests;

/// <summary>Turrets' ranges and the shape drawn for them (docs/turret-range.md §2 to §4).</summary>
[TestClass]
public sealed class TurretRangeTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement;

    [TestMethod]
    [DataRow("gun-turret", 18.0, 0.0, 1.0, false)]
    [DataRow("laser-turret", 24.0, 0.0, 1.0, false)]
    [DataRow("tesla-turret", 30.0, 0.0, 1.0, false)]
    [DataRow("rocket-turret", 36.0, 15.0, 1.0, false)]
    [DataRow("flamethrower-turret", 30.0, 6.0, 1.0 / 3, false)]
    [DataRow("railgun-turret", 40.0, 3.5, 0.2, false)]
    [DataRow("artillery-turret", 224.0, 32.0, 1.0, true)]
    [DataRow("artillery-wagon", 224.0, 32.0, 1.0, true)]
    public void TheGamesTurrets(string name, double max, double min, double arc, bool artillery)
    {
        var range = Load().Find(name)!.Range!;
        Assert.AreEqual(max, range.Max, 1e-9);
        Assert.AreEqual(min, range.Min, 1e-9);
        Assert.AreEqual(arc, range.Arc, 1e-4);
        Assert.AreEqual(artillery, range.Artillery);
    }

    [TestMethod]
    [DataRow("radar")]
    [DataRow("beacon")]
    [DataRow("tank")]
    [DataRow("land-mine")]
    [DataRow("cargo-wagon")]
    public void TheseHaveNone(string name) => Assert.IsNull(Load().Find(name)!.Range);

    [TestMethod]
    [DataRow("gun-turret", "legendary", 27.0, 0.0)]
    [DataRow("rocket-turret", "legendary", 54.0, 15.0)]
    [DataRow("artillery-turret", "legendary", 336.0, 32.0)]
    [DataRow("gun-turret", "uncommon", 19.8, 0.0)]
    [DataRow("gun-turret", "a-quality-no-game-has", 18.0, 0.0)]
    public void QualityLengthensTheRangeAndNotTheMinimum(string name, string quality, double max, double min)
    {
        var range = Load().Settings.RangeAt(Load().Find(name)!.Range!, quality);
        Assert.AreEqual(max, range.Max, 1e-9);
        Assert.AreEqual(min, range.Min, 1e-9);
    }

    [TestMethod]
    public void ResearchLengthensOnlyArtillerys()
    {
        var s = Load().Settings;
        Assert.AreEqual(291.2, s.RangeAt(Load().Find("artillery-wagon")!.Range!, "normal", 0.3).Max, 1e-9);
        Assert.AreEqual(18, s.RangeAt(Load().Find("gun-turret")!.Range!, "normal", 0.3).Max, 1e-9);
    }

    [TestMethod]
    [DataRow("""{"attack_parameters":{"range":10}}""", 10.0, 0.0, 1.0)]
    [DataRow("""{"attack_parameters":{"range":10,"min_range":2,"turn_range":0}}""", 10.0, 2.0, 1.0)]
    [DataRow("""{"attack_parameters":{"range":10,"turn_range":-1}}""", 10.0, 0.0, 1.0)]
    [DataRow("""{"attack_parameters":{"range":10,"turn_range":0.75}}""", 10.0, 0.0, 0.5)]
    [DataRow("""{"attack_parameters":{"range":10,"turn_range":0.5}}""", 10.0, 0.0, 0.5)]
    public void MissingFieldsAndArcsMeanWhatTheApiSays(string prototype, double max, double min, double arc) =>
        Assert.AreEqual(new TurretRange(max, min, arc, false), TurretRanges.Read("ammo-turret", Json(prototype), Json("{}")));

    [TestMethod]
    [DataRow("ammo-turret", "{}")]
    [DataRow("ammo-turret", """{"attack_parameters":{"range":0}}""")]
    [DataRow("ammo-turret", """{"attack_parameters":{}}""")]
    [DataRow("artillery-turret", "{}")]
    [DataRow("artillery-turret", """{"gun":"not-there"}""")]
    [DataRow("artillery-turret", """{"gun":"short","attack_parameters":{"range":10}}""")]
    [DataRow("car", """{"attack_parameters":{"range":10}}""")]
    public void WithoutARangeThereIsNone(string type, string prototype) =>
        Assert.IsNull(TurretRanges.Read(type, Json(prototype), Json("""{"gun":{"short":{"attack_parameters":{"range":0}}}}""")));

    [TestMethod]
    public void TheStatusBarSaysWhoseResearch()
    {
        var range = new TurretRange(291.2, 32, 1, true);
        Assert.AreEqual("Artillery range 291.2 tiles, as researched in Main base", TurretRanges.Status(range, "Main base"));
        Assert.AreEqual("Artillery range 224 tiles, without research", TurretRanges.Status(range with { Max = 224 }, null));
    }

    // ---- The shape: whether the nonzero rule fills a point ----

    private static bool Filled(double x, double y, params (TurretRange Range, double X, double Y, int Direction)[] turrets)
    {
        int winding = 0;
        foreach (var t in turrets)
            foreach (var edge in TurretRanges.Edges(t.Range, t.X, t.Y, t.Direction))
                for (int i = 0; i < edge.Count; i++)
                {
                    var (a, b) = (edge[i], edge[(i + 1) % edge.Count]);
                    double side = (b.X - a.X) * (y - a.Y) - (x - a.X) * (b.Y - a.Y);
                    if (a.Y <= y && b.Y > y && side > 0) winding++;
                    else if (a.Y > y && b.Y <= y && side < 0) winding--;
                }
        return winding != 0;
    }

    private static readonly TurretRange Ring = new(36, 15, 1, false), Disc = new(18, 0, 1, false), Flame = new(30, 6, 1.0 / 3, false);

    /// <summary>A point this far from (0.5, 0.5), at an angle clockwise from north.</summary>
    private static (double X, double Y) At(double distance, double degrees) =>
        (0.5 + distance * Math.Sin(degrees * Math.PI / 180), 0.5 - distance * Math.Cos(degrees * Math.PI / 180));

    [TestMethod]
    [DataRow(1.0, false)]
    [DataRow(14.9, false)]
    [DataRow(15.1, true)]
    [DataRow(35.9, true)]
    [DataRow(36.1, false)]
    public void ARingAloneIsClearInTheMiddle(double distance, bool filled)
    {
        foreach (double angle in new[] { 3.0, 50, 95, 170, 260, 345 })
        {
            var (x, y) = At(distance, angle);
            Assert.AreEqual(filled, Filled(x, y, (Ring, 0.5, 0.5, 0)), $"{distance} tiles at {angle}");
        }
    }

    [TestMethod]
    public void WhereTwoOverlapIsFilled()
    {
        Assert.IsTrue(Filled(10, 0.3, (Disc, 0, 0, 0), (Disc, 20, 0, 0)));
        Assert.IsTrue(Filled(25, 0.3, (Ring, 0, 0, 0), (Ring, 50, 0, 0)));
    }

    [TestMethod]
    public void AnotherTurretFillsARingsMiddle()
    {
        Assert.IsTrue(Filled(3, 0.3, (Ring, 0, 0, 0), (Disc, 5, 0, 0)));
        Assert.IsTrue(Filled(20, 0.3, (Ring, 0, 0, 0), (Disc, 5, 0, 0)));
        Assert.IsFalse(Filled(3, 0.3, (Ring, 0, 0, 0), (Ring, 5, 0, 0)));
    }

    [TestMethod]
    [DataRow(0, 0.0)]
    [DataRow(2, 45.0)]
    [DataRow(4, 90.0)]
    [DataRow(8, 180.0)]
    [DataRow(14, 315.0)]
    public void AnArcIsRoundTheWayItFaces(int direction, double facing)
    {
        foreach (var (turn, distance, filled) in new[] { (0.0, 20.0, true), (59, 20, true), (-59, 20, true), (61, 20, false), (-61, 20, false), (180, 20, false), (0, 5.9, false), (0, 6.1, true), (0, 30.1, false) })
        {
            var (x, y) = At(distance, facing + turn);
            Assert.AreEqual(filled, Filled(x, y, (Flame, 0.5, 0.5, direction)), $"{turn} degrees off, {distance} tiles");
        }
    }

    [TestMethod]
    public void AnArcWithoutAMinimumReachesTheTurret()
    {
        Assert.IsTrue(Filled(0.5, 0, (new TurretRange(10, 0, 0.5, false), 0.5, 0.5, 0)));
        Assert.IsFalse(Filled(0.5, 1, (new TurretRange(10, 0, 0.5, false), 0.5, 0.5, 0)));
    }

    [TestMethod]
    public void NothingIsDrawnWhenTheMinimumIsTheRange() => Assert.AreEqual(0, TurretRanges.Edges(new TurretRange(5, 5, 1, false), 0, 0, 0).Count());
}
