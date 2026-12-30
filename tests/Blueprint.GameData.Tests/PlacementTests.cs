namespace Blueprint.GameData.Tests;

/// <summary>The game's placement rules, read from the prototype dump: surface conditions, tiles, tile rules.</summary>
[TestClass]
public sealed class PlacementTests
{
    private static Prototypes? _protos;

    private static Prototypes Protos()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null || !File.Exists(dump)) Assert.Inconclusive("No prototype dump.");
        return _protos ??= Prototypes.Load(dump);
    }

    /// <summary>A space platform with foundation on the given cells and empty space everywhere else.</summary>
    private static Func<int, int, CollisionMask?> Platform(Prototypes p, IEnumerable<(int X, int Y)> foundation)
    {
        var cells = foundation.ToHashSet();
        var floor = p.TileMask("space-platform-foundation")!.Value;
        return (x, y) => cells.Contains((x, y)) ? floor : p.EmptySpace;
    }

    private static IEnumerable<(int, int)> Square(int left, int top, int right, int bottom) =>
        from x in Enumerable.Range(left, right - left + 1) from y in Enumerable.Range(top, bottom - top + 1) select (x, y);

    private static PlacementCheck Check(Prototypes p, string name, double x, double y, int direction, string surface,
        Func<int, int, CollisionMask?> tiles) =>
        Placement.Check(p.Find(name)!, x, y, direction, p.FindSurface(surface)!, tiles, p.Layers,
            surface == "space-platform" ? p.TileMask("space-platform-foundation") : null);

    private static readonly Func<int, int, CollisionMask?> Unknown = (_, _) => null;

    [TestMethod]
    public void SurfacesAreThePlanetsThenThePlatform()
    {
        var p = Protos();
        Assert.AreEqual("nauvis", p.Surfaces[0].Name);
        Assert.AreEqual("space-platform", p.Surfaces[^1].Name);
        Assert.IsTrue(p.Surfaces[^1].Platform);
        Assert.AreEqual(10, p.FindSurface("nauvis")!.Properties["gravity"]); // the default fills in
        Assert.AreEqual(0, p.FindSurface("space-platform")!.Properties["pressure"]);
    }

    [TestMethod]
    public void SurfaceConditionsRefuse()
    {
        var p = Protos();
        var floor = Platform(p, Square(-5, -5, 5, 5));
        Assert.AreEqual(Verdict.Refused, Check(p, "iron-chest", 0.5, 0.5, 0, "space-platform", floor).Verdict); // needs gravity
        Assert.AreEqual(Verdict.Allowed, Check(p, "iron-chest", 0.5, 0.5, 0, "nauvis", Unknown).Verdict);
        Assert.AreEqual(Verdict.Refused, Check(p, "thruster", 0, 0.5, 0, "nauvis", Unknown).Verdict);        // needs no pressure
        Assert.AreEqual(Verdict.Refused, Check(p, "stone-furnace", 1, 1, 0, "space-platform", floor).Verdict);
        StringAssert.Contains(Check(p, "iron-chest", 0.5, 0.5, 0, "space-platform", floor).Why, "gravity");
    }

    [TestMethod]
    public void OffTheFoundationIsNotBuildableYet()
    {
        var p = Protos();
        Assert.AreEqual(Verdict.Allowed, Check(p, "assembling-machine-1", 0.5, 0.5, 0, "space-platform", Platform(p, Square(-1, -1, 1, 1))).Verdict);
        var gap = Check(p, "assembling-machine-1", 0.5, 0.5, 0, "space-platform", Platform(p, Square(-1, -1, 1, 0)));
        Assert.AreEqual(Verdict.NotBuildableYet, gap.Verdict);
        StringAssert.Contains(gap.Why, "foundation");
        // The bottom row is missing: force build lays those three cells.
        CollectionAssert.AreEquivalent(new[] { (-1, 1), (0, 1), (1, 1) }, gap.Missing!.ToList());
        // A planet's ground beyond the blueprint's tiles is unknown, so it passes.
        Assert.AreEqual(Verdict.Allowed, Check(p, "assembling-machine-1", 0.5, 0.5, 0, "nauvis", Unknown).Verdict);
    }

    [TestMethod]
    public void AThrusterNeedsFoundationUnderItAndSpaceBehindIt()
    {
        var p = Protos();
        // A thruster facing north at (0, 0.5): its body covers cells -2..1 across and -2..2 down; it blows south.
        var body = Square(-2, -2, 1, 2).ToList();
        Assert.AreEqual(Verdict.Allowed, Check(p, "thruster", 0, 0.5, 0, "space-platform", Platform(p, body)).Verdict);
        // Foundation in the flame path: refused, force build or not, with the footprint and the path marked.
        var blocked = Check(p, "thruster", 0, 0.5, 0, "space-platform", Platform(p, body.Concat(Square(-2, 3, 1, 3))));
        Assert.AreEqual(Verdict.Refused, blocked.Verdict);
        StringAssert.Contains(blocked.Why, "empty space behind it");
        Assert.HasCount(2, blocked.Marks!);
        // Over empty space: it waits for foundation under it, which force build lays (5 rows of 4).
        var floating = Check(p, "thruster", 0, 0.5, 0, "space-platform", Platform(p, []));
        Assert.AreEqual(Verdict.NotBuildableYet, floating.Verdict);
        Assert.HasCount(20, floating.Missing!);
        // Turned east, the space it needs is to the west.
        var east = Square(-2, -2, 2, 1).ToList();
        Assert.AreEqual(Verdict.Allowed, Check(p, "thruster", 0.5, 0, 4, "space-platform", Platform(p, east)).Verdict);
        Assert.AreEqual(Verdict.Refused,
            Check(p, "thruster", 0.5, 0, 4, "space-platform", Platform(p, east.Concat(Square(-4, -2, -4, 1)))).Verdict);
    }

    [TestMethod]
    public void AnAsteroidCollectorReachesOverTheEdge()
    {
        var p = Protos();
        // At (0.5, 0.5) facing north: foundation under its lower part, empty space ahead.
        Assert.AreEqual(Verdict.Allowed, Check(p, "asteroid-collector", 0.5, 0.5, 0, "space-platform", Platform(p, Square(-1, 0, 1, 1))).Verdict);
        Assert.AreEqual(Verdict.Refused,
            Check(p, "asteroid-collector", 0.5, 0.5, 0, "space-platform", Platform(p, Square(-1, -2, 1, 1))).Verdict);
        // Its lower part over empty space: force build lays foundation there.
        var floating = Check(p, "asteroid-collector", 0.5, 0.5, 0, "space-platform", Platform(p, Square(-1, 0, 1, 0)));
        Assert.AreEqual(Verdict.NotBuildableYet, floating.Verdict);
        Assert.IsNotNull(floating.Missing);
    }

    [TestMethod]
    public void TilesGoWhereTheirItemsAllow()
    {
        var p = Protos();
        var tiles = p.Palette.SelectMany(g => g.Rows).SelectMany(r => r).Where(i => i.Tile is not null).ToDictionary(i => i.Item, i => i.Tile!);
        (string, CollisionMask)? On(string tile) => (tile, p.TileMask(tile)!.Value);
        var foundation = tiles["space-platform-foundation"];
        Assert.IsTrue(foundation.CanGoOn(On("empty-space"), p.CanBeCovered));
        Assert.IsFalse(foundation.CanGoOn(null, p.CanBeCovered), "a planet's ground isn't empty space");
        Assert.IsFalse(tiles["concrete"].CanGoOn(On("empty-space"), p.CanBeCovered));
        Assert.IsFalse(tiles["concrete"].CanGoOn(On("space-platform-foundation"), p.CanBeCovered), "platform foundation can't be covered");
        Assert.IsTrue(tiles["concrete"].CanGoOn(On("grass-1"), p.CanBeCovered));
        Assert.IsFalse(tiles["concrete"].CanGoOn(On("water"), p.CanBeCovered));
        Assert.IsTrue(tiles["landfill"].CanGoOn(On("water"), p.CanBeCovered));
        Assert.IsFalse(tiles["landfill"].CanGoOn(On("grass-1"), p.CanBeCovered));
        Assert.IsTrue(tiles["landfill"].CanGoOn(null, p.CanBeCovered), "unknown ground: assumed fit");
    }

    [TestMethod]
    public void TheStarterPlatformIsTheHubOnItsFoundation()
    {
        var p = Protos();
        var starter = p.Starter;
        Assert.IsNotNull(starter, "Space Age's starter pack");
        Assert.AreEqual("space-platform-hub", starter.Hub);
        Assert.HasCount(100, starter.Tiles);
        var floor = Platform(p, starter.Tiles.Select(t => (t.X, t.Y)));
        Assert.AreEqual(Verdict.Allowed, Check(p, starter.Hub, 0, 0, 0, "space-platform", floor).Verdict);
    }

    [TestMethod]
    public void FoundationMayNotCloseAHole()
    {
        // A ring with one gap: filling the gap would shut the middle cell off from space.
        var ring = Square(0, 0, 2, 2).Where(c => c != (1, 1) && c != (1, 0)).ToHashSet();
        var laid = PlatformHoles.Lay(ring, [(1, 0)], out var closing);
        Assert.IsEmpty(laid);
        CollectionAssert.AreEqual(new[] { (1, 0) }, closing.ToList());
        // Filling the middle first is fine, and then the gap too.
        laid = PlatformHoles.Lay(ring, [(1, 1), (1, 0)], out closing);
        Assert.HasCount(2, laid);
        Assert.IsEmpty(closing);
        // A hole already there may be filled.
        var donut = Square(0, 0, 2, 2).Where(c => c != (1, 1)).ToHashSet();
        Assert.HasCount(1, PlatformHoles.Lay(donut, [(1, 1)], out _));
        // A plain square brush on open space lays everything.
        Assert.HasCount(64, PlatformHoles.Lay(new HashSet<(int, int)>(), Square(0, 0, 7, 7), out _));
    }

    [TestMethod]
    public void BoxesTurnClockwise()
    {
        var north = new Box(-1, -3, 2, 0);
        Assert.AreEqual(new Box(0, -1, 3, 2), Placement.Turn(north, 1));
        Assert.AreEqual(new Box(-2, 0, 1, 3), Placement.Turn(north, 2));
        Assert.AreEqual(new Box(-3, -2, 0, 1), Placement.Turn(north, 3));
    }

    [TestMethod]
    public void MasksCollideOnASharedLayer()
    {
        var p = Protos();
        var belt = p.Find("transport-belt")!.Rules!.Mask;
        var inserter = p.Find("inserter")!.Rules!.Mask;
        var elevated = p.Find("elevated-straight-rail")?.Rules?.Mask;
        Assert.IsTrue(belt.Collides(inserter));
        if (elevated is { } rail) Assert.IsFalse(rail.Collides(belt)); // elevated rails pass over buildings
    }

    [TestMethod]
    public void MiningTakesEachBuildingsOwnTimeByHand()
    {
        var p = Protos();
        Assert.AreEqual(0.5, p.MiningSpeed); // the character's
        Assert.AreEqual(TimeSpan.FromSeconds(0.2), p.MiningDuration(p.Find("transport-belt")!));
        Assert.AreEqual(TimeSpan.FromSeconds(0.4), p.MiningDuration(p.Find("assembling-machine-1")!));
        Assert.AreEqual(TimeSpan.FromSeconds(2), p.MiningDuration(p.Find("rocket-silo")!));
        if (p.Find("space-platform-hub") is { } hub) Assert.IsNull(p.MiningDuration(hub)); // the hub can't be mined
        foreach (var info in p.Placeable.Where(e => e.Name is not ("space-platform-hub" or "captive-biter-spawner")))
            Assert.IsNotNull(info.MiningTime, info.Name);
    }

    [TestMethod]
    public void RollingStockIsInThePaletteKeepsOffPlatformsAndCollidesOnlyWithTrains()
    {
        var p = Protos();
        var items = p.Palette.SelectMany(g => g.Rows).SelectMany(r => r).Select(i => i.Item).ToHashSet();
        foreach (var name in new[] { "locomotive", "cargo-wagon", "fluid-wagon", "artillery-wagon" })
        {
            Assert.IsTrue(items.Contains(name), name + " in the palette");
            var info = p.Find(name)!;
            Assert.IsNotNull(info.Train, name);
            // m5-plan §5 B4: gravity keeps it off a platform; its mask meets a gate's and another vehicle's, not track's.
            Assert.AreEqual(Verdict.Refused, Check(p, name, 0.5, 0.5, 0, "space-platform", Platform(p, Square(-3, -3, 3, 3))).Verdict, name);
            var mask = info.Rules!.Mask;
            Assert.IsTrue(mask.Collides(p.Find("gate")!.Rules!.Mask), name + " and a gate");
            Assert.IsTrue(mask.Collides(p.Find("locomotive")!.Rules!.Mask), name + " and a locomotive");
            Assert.IsFalse(mask.Collides(p.Find("straight-rail")!.Rules!.Mask), name + " and track");
            Assert.IsFalse(mask.Collides(p.Find("iron-chest")!.Rules!.Mask), name + " and a chest beside the track");
        }
    }

    [TestMethod]
    public void TrainStopsRailSupportsAndCargoBaysAreOnTheTwoTileGrid()
    {
        // m5-plan C4: the API forces build_grid_size to 2 for these, which is why the dump leaves it out.
        var p = Protos();
        foreach (var name in new[] { "train-stop", "cargo-bay" })
        {
            if (p.Find(name) is not { } info) continue; // the cargo bay needs Space Age
            Assert.AreEqual(2, info.BuildGrid, name);
            Assert.AreEqual(2, info.PasteGrid, name);
        }
        // The rail support pastes on 2 but keeps grid 1 in hand: the library's supports stand on mixed parities.
        if (p.Find("rail-support") is { } support) { Assert.AreEqual(1, support.BuildGrid); Assert.AreEqual(2, support.PasteGrid); }
        // The stop's hand footprint is its 2 by 2 tiles round a 1 by 1 collision box, so the hand's snap
        // (left edge on the grid, centre half a footprint in) lands on odd coordinates, where the game puts stops.
        var stop = p.Find("train-stop")!;
        Assert.AreEqual((2.0, 2.0), stop.HandFootprint);
        foreach (double x in new[] { -3.7, -0.2, 0, 0.9, 1.5, 2.49, 7.1, 40.6 })
        {
            double left = Math.Round((x - 1) / 2) * 2, centre = left + 1;
            Assert.AreEqual(1, Math.Abs(centre % 2), $"cursor {x} gives {centre}");
        }
        Assert.IsNull(p.Find("straight-rail")!.HandFootprint);
    }

    [TestMethod]
    [DataRow("offshore-pump", 0.5, 1)]            // 1 by 1 tiles round a box 1.2 by 1.35, off its position
    [DataRow("railgun-turret", 0.5, 1)]           // 3 by 5, its box 4 long
    [DataRow("landing-pad-unloading-bay", 0.0, 2)] // 4 by 4 on the 2-tile grid, its box 4.8 long
    [DataRow("cargo-bay", 0.0, 2)]
    [DataRow("pipe-to-ground", 0.5, 1)]           // its box a little off its position
    [DataRow("assembling-machine-1", 0.5, 1)]
    [DataRow("storage-tank", 0.5, 1)]
    [DataRow("substation", 0.0, 1)]
    public void ABuildingInHandStandsOnItsTiles(string name, double rest, int grid)
    {
        if (Protos().Find(name) is not { } info) { Assert.Inconclusive($"No {name} in this game data."); return; }
        foreach (int direction in new[] { 0, 4, 8, 12 })
            foreach (double cursor in new[] { -7.8, -0.2, 0.1, 3.49, 12.7 })
            {
                var (x, y) = Placement.Snap(info, cursor, cursor, direction);
                foreach (double v in new[] { x, y })
                {
                    Assert.AreEqual(0, Math.IEEERemainder(v - rest, grid), 1e-9, $"{name} facing {direction}, cursor {cursor}: {x}, {y}");
                    Assert.IsTrue(Math.Abs(v - cursor) <= grid / 2.0 + 1e-9, $"{name} follows the cursor");
                }
            }
    }

    [TestMethod]
    public void AnOffCentreBoxTurnsWithItsBuilding()
    {
        // The pump's box reaches out over the water: ahead of it whichever way it faces.
        var box = Protos().Find("offshore-pump")!.CollisionBox;
        Assert.IsTrue(-box.Top > box.Bottom);
        Assert.AreEqual(-box.Top, Placement.Facing(box, 4).Right);
        Assert.AreEqual(-box.Top, Placement.Facing(box, 8).Bottom);
        Assert.AreEqual(box.Top, Placement.Facing(box, 12).Left);
    }

    [TestMethod]
    public void PlacingAVehicleWritesWhatTheGameWrites()
    {
        // m5-plan §5 B1: enable_logistics_while_moving before orientation; a cargo wagon's inventory null; auto targeting on.
        static string Placed(string type)
        {
            var json = new System.Text.Json.Nodes.JsonObject
            {
                ["entity_number"] = 1, ["name"] = type, ["position"] = new System.Text.Json.Nodes.JsonObject { ["x"] = 0.5, ["y"] = 2 },
                ["orientation"] = 0.25,
            };
            PlacedDefaults.Apply(json, type);
            return json.ToJsonString();
        }
        Assert.AreEqual("""{"entity_number":1,"name":"locomotive","position":{"x":0.5,"y":2},"enable_logistics_while_moving":false,"orientation":0.25}""", Placed("locomotive"));
        Assert.AreEqual("""{"entity_number":1,"name":"cargo-wagon","position":{"x":0.5,"y":2},"enable_logistics_while_moving":false,"orientation":0.25,"inventory":null}""", Placed("cargo-wagon"));
        Assert.AreEqual("""{"entity_number":1,"name":"artillery-wagon","position":{"x":0.5,"y":2},"enable_logistics_while_moving":false,"orientation":0.25,"artillery_auto_targeting":true}""", Placed("artillery-wagon"));
        Assert.AreEqual("""{"entity_number":1,"name":"fluid-wagon","position":{"x":0.5,"y":2},"enable_logistics_while_moving":false,"orientation":0.25}""", Placed("fluid-wagon"));
    }
}
