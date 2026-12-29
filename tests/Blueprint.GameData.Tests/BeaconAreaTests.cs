using System.Text.Json;

namespace Blueprint.GameData.Tests;

/// <summary>Which buildings a beacon affects, and how far it reaches (docs/beacon-area.md §2).</summary>
[TestClass]
public sealed class BeaconAreaTests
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
    [DataRow("assembling-machine-2")]
    [DataRow("assembling-machine-3")]
    [DataRow("electric-furnace")]
    [DataRow("foundry")]
    [DataRow("electromagnetic-plant")]
    [DataRow("biochamber")]
    [DataRow("cryogenic-plant")]
    [DataRow("chemical-plant")]
    [DataRow("oil-refinery")]
    [DataRow("centrifuge")]
    [DataRow("crusher")]
    [DataRow("recycler")]
    [DataRow("rocket-silo")]
    [DataRow("lab")]
    [DataRow("biolab")]
    [DataRow("electric-mining-drill")]
    [DataRow("big-mining-drill")]
    [DataRow("pumpjack")]
    public void TheGamesMachinesTakeBeacons(string name) => Assert.IsTrue(Load().Find(name)!.TakesBeacons);

    [TestMethod]
    [DataRow("assembling-machine-1")]
    [DataRow("stone-furnace")]
    [DataRow("steel-furnace")]
    [DataRow("burner-mining-drill")]
    [DataRow("agricultural-tower")]
    [DataRow("captive-biter-spawner")]
    [DataRow("inserter")]
    [DataRow("roboport")]
    [DataRow("beacon")]
    [DataRow("nuclear-reactor")]
    public void TheseTakeNone(string name) => Assert.IsFalse(Load().Find(name)!.TakesBeacons);

    [TestMethod]
    [DataRow("assembling-machine", "{}", false)]
    [DataRow("agricultural-tower", "{}", false)]
    [DataRow("lab", "{}", true)]
    [DataRow("mining-drill", "{}", true)]
    [DataRow("mining-drill", """{"allowed_effects":{}}""", false)]
    [DataRow("mining-drill", """{"allowed_effects":[]}""", false)]
    [DataRow("assembling-machine", """{"allowed_effects":"productivity"}""", true)]
    [DataRow("agricultural-tower", """{"allowed_effects":["speed"]}""", true)]
    [DataRow("lab", """{"effect_receiver":{"uses_beacon_effects":false}}""", false)]
    [DataRow("lab", """{"effect_receiver":{"base_effect":{"productivity":0.5}}}""", true)]
    [DataRow("roboport", """{"allowed_effects":["speed"]}""", false)]
    public void MissingFieldsMeanWhatTheApiSays(string type, string prototype, bool takes) =>
        Assert.AreEqual(takes, BeaconAreas.ReadTakes(type, Json(prototype)));

    [TestMethod]
    public void TheAreaIsTheBoxGrownByTheReach()
    {
        var p = Load();
        var beacon = p.Find("beacon")!;
        Assert.AreEqual(3, beacon.Reach!.Distance);
        Assert.IsNull(p.Find("lab")!.Reach);
        var area = BeaconAreas.Area(0.5, 0.5, beacon.CollisionBox, 3);
        Assert.AreEqual(8.4, area.Width, 0.01); // as measured in the game's window
        Assert.AreEqual(-3.7, area.Left, 0.01);
    }

    [TestMethod]
    [DataRow(4.0, 0.0, true)]
    [DataRow(5.0, 0.0, true)]   // one column in
    [DataRow(6.0, 0.0, false)]  // beside it
    [DataRow(5.0, 5.0, true)]   // one tile in, at the corner
    [DataRow(6.0, 5.0, false)]
    [DataRow(-5.0, -5.0, true)]
    [DataRow(-6.0, 0.0, false)]
    public void ABuildingOneTileInIsReached(double dx, double dy, bool reached)
    {
        var p = Load();
        var box = p.Find("assembling-machine-2")!.CollisionBox;
        var area = BeaconAreas.Area(0, 0, p.Find("beacon")!.CollisionBox, 3);
        Assert.AreEqual(reached, BeaconAreas.Reaches(area, new Box(dx + box.Left, dy + box.Top, dx + box.Right, dy + box.Bottom)));
    }

    [TestMethod]
    public void ARecyclerIsReachedByTheWayItLies()
    {
        var p = Load();
        var box = p.Find("recycler")!.CollisionBox; // 2 by 4, standing
        var area = BeaconAreas.Area(0.5, 0.5, p.Find("beacon")!.CollisionBox, 3);
        Assert.IsFalse(BeaconAreas.Reaches(area, new Box(6 + box.Left, 1 + box.Top, 6 + box.Right, 1 + box.Bottom)));
        Assert.IsTrue(BeaconAreas.Reaches(area, new Box(6 + box.Top, 1 + box.Left, 6 + box.Bottom, 1 + box.Right)));
    }

    [TestMethod]
    public void EdgesThatOnlyTouchDontCount()
    {
        var area = new Box(0, 0, 4, 4);
        Assert.IsFalse(BeaconAreas.Reaches(area, new Box(4, 0, 6, 2)));
        Assert.IsFalse(BeaconAreas.Reaches(area, new Box(4, 4, 6, 6)));
        Assert.IsTrue(BeaconAreas.Reaches(area, new Box(3.9, 3.9, 6, 6)));
    }

    [TestMethod]
    public void ReachGrowsOnlyWhereThePrototypeSaysSo()
    {
        var s = Load().Settings;
        foreach (var q in s.Qualities) Assert.AreEqual(3, s.BeaconReachAt(Load().Find("beacon")!.Reach!, q.Name));
        var grows = BeaconAreas.ReadReach("beacon", Json("""{"supply_area_distance":3,"quality_affects_supply_area_distance":true}"""))!;
        Assert.AreEqual(3, s.BeaconReachAt(grows, "normal"));
        Assert.AreEqual(4, s.BeaconReachAt(grows, "uncommon"));
        Assert.AreEqual(8, s.BeaconReachAt(grows, "legendary"));
        Assert.AreEqual(64, s.BeaconReachAt(grows with { Distance = 62 }, "legendary"));
    }

    /// <summary>Every placement the game answered. Runs only when BPD_BEACON_CHECK names tools/beacon-area-probe's results.json.</summary>
    [TestMethod]
    public void EveryPlacementAgreesWithTheGame()
    {
        string? file = Environment.GetEnvironmentVariable("BPD_BEACON_CHECK");
        if (file is null) Assert.Inconclusive("BPD_BEACON_CHECK isn't set.");
        var p = Load();
        var results = Json(File.ReadAllText(file));
        static Box BoxOf(JsonElement e) => new(e[0].GetDouble(), e[1].GetDouble(), e[2].GetDouble(), e[3].GetDouble());
        var beacon = p.Find("beacon")!;
        var area = BeaconAreas.Area(0.5, 0.5, beacon.CollisionBox, beacon.Reach!.Distance);
        int own = 0;
        var wrong = new List<string>();
        foreach (var row in results.GetProperty("rows").EnumerateArray())
        {
            string name = row.GetProperty("name").GetString()!;
            if (name.StartsWith("bpd-", StringComparison.Ordinal)) continue; // the probe's made-up buildings: below
            own++;
            // The designer's own box, turned as it turns it, not the one the game reports.
            var b = p.Find(name)!.CollisionBox;
            double x = row.GetProperty("x").GetDouble(), y = row.GetProperty("y").GetDouble();
            bool turned = row.GetProperty("direction").GetInt32() == 4;
            var at = turned ? new Box(x + b.Top, y + b.Left, x + b.Bottom, y + b.Right) : new Box(x + b.Left, y + b.Top, x + b.Right, y + b.Bottom);
            if ((p.Find(name)!.TakesBeacons && BeaconAreas.Reaches(area, at)) != row.GetProperty("reached").GetBoolean()) wrong.Add($"{name} {x},{y}");
        }
        Assert.IsGreaterThan(10000, own);
        Assert.IsEmpty(wrong, string.Join("; ", wrong.Take(10)));

        // The made-up ones: the furthest machine centre reached along a row, a tile at a time.
        var am2 = p.Find("assembling-machine-2")!.CollisionBox;
        var small = new Box(-0.7, -0.7, 0.7, 0.7);
        var furthest = results.GetProperty("furthest");
        void Far(string key, Box from, double reach, Box to)
        {
            double far = furthest.GetProperty(key).GetDouble();
            var a = BeaconAreas.Area(0, 0, from, reach);
            Assert.IsTrue(BeaconAreas.Reaches(a, new Box(far + to.Left, to.Top, far + to.Right, to.Bottom)), key);
            Assert.IsFalse(BeaconAreas.Reaches(a, new Box(far + 1 + to.Left, to.Top, far + 1 + to.Right, to.Bottom)), key + ", a tile further");
        }
        Far("beacon > bpd-small-box", beacon.CollisionBox, 3, small);
        Far("bpd-small-beacon > assembling-machine-2", small, 3, am2);
        Far("bpd-small-beacon > bpd-small-box", small, 3, small);
        var grows = beacon.Reach! with { GrowsWithQuality = true };
        Far("bpd-quality-beacon > assembling-machine-2 > uncommon", beacon.CollisionBox, p.Settings.BeaconReachAt(grows, "uncommon"), am2);
        Far("bpd-quality-beacon > assembling-machine-2 > legendary", beacon.CollisionBox, p.Settings.BeaconReachAt(grows, "legendary"), am2);
    }
}
