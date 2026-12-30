using System.Buffers.Binary;
using System.Text.Json;
using Blueprint.GameData;

namespace Blueprint.GameData.Tests;

/// <summary>Sprite layers read from the real dump, checked against the real PNGs (sizes from their headers).</summary>
[TestClass]
public sealed class GraphicsTests
{
    private static Prototypes? _prototypes;
    private static FactorioInstall? _install;

    [ClassInitialize]
    public static void Load(TestContext _)
    {
        _install = FactorioInstall.Find();
        if (Prototypes.DefaultDumpPath is { } dump) _prototypes = Prototypes.Load(dump);
    }

    private static Prototypes Protos => _prototypes ?? throw new AssertInconclusiveException("No prototype dump.");
    private static FactorioInstall Install => _install ?? throw new AssertInconclusiveException("Factorio not found.");

    [TestMethod]
    public void EveryOrdinaryPlaceableEntityHasSprites()
    {
        var missing = Protos.Placeable
            .Where(e => !EntityGraphics.SpecialTypes.Contains(e.Type) && e.Sprites is null)
            .Select(e => $"{e.Name} ({e.Type})")
            .ToList();
        Assert.IsEmpty(missing, "no sprites for: " + string.Join(", ", missing));
    }

    [TestMethod]
    public void EveryLayerLiesInsideItsFile()
    {
        var problems = new List<string>();
        var sizes = new Dictionary<string, (int W, int H)?>();
        foreach (var e in Protos.Placeable)
        {
            foreach (var set in new[] { e.Sprites, e.PlatformSprites })
            for (int dir = 0; dir < 4 && set is not null; dir++)
            {
                foreach (var l in set[dir])
                {
                    if (!sizes.TryGetValue(l.File, out var size)) sizes[l.File] = size = PngSize(l.File);
                    if (size is null) problems.Add($"{e.Name}: missing {l.File}");
                    else if (l.X < 0 || l.Y < 0 || l.X + l.Width > size.Value.W || l.Y + l.Height > size.Value.H)
                        problems.Add($"{e.Name} dir {dir}: {l.X},{l.Y} {l.Width}x{l.Height} outside {size.Value.W}x{size.Value.H} of {l.File}");
                }
            }
        }
        Assert.IsEmpty(problems, string.Join("\n", problems.Distinct().Take(40)));
    }

    [TestMethod]
    public void AssemblerHasBaseAnimationAndShadow()
    {
        var layers = Protos.Find("assembling-machine-2")!.Sprites![0];
        Assert.HasCount(3, layers);
        StringAssert.EndsWith(layers[0].File, "assembling-machine-2-base.png");
        StringAssert.EndsWith(layers[1].File, "assembling-machine-2-anim.png");
        Assert.AreEqual((0, 0), (layers[1].X, layers[1].Y), "frame 0 of the animation");
        Assert.IsTrue(layers[2].Shadow);
        Assert.AreEqual(0.5, layers[0].Scale);
        Assert.AreEqual(100 / 32.0, layers[0].TilesWide, 1e-9);
    }

    [TestMethod]
    public void DirectionsPickTheRightPicture()
    {
        var tank = Protos.Find("storage-tank")!.Sprites!;
        Assert.AreEqual(0, tank[0][0].X, "north: frame 0 of the 2-frame sheet");
        Assert.AreEqual(tank[0][0].Width, tank[1][0].X, "east: frame 1");
        Assert.AreEqual(tank[0][0].X, tank[2][0].X, "south looks like north");

        var combinator = Protos.Find("constant-combinator")!.Sprites!;
        Assert.AreNotEqual(combinator[0][0].X, combinator[1][0].X, "east is its own picture");

        var drill = Protos.Find("electric-mining-drill")!.Sprites!;
        // Its integration patch comes first, under the body, and turns with it too.
        StringAssert.EndsWith(drill[0][0].File, "-N-integration.png");
        StringAssert.EndsWith(drill[0].First(l => !l.File.Contains("integration")).File, "-N.png");
        StringAssert.EndsWith(drill[3].First(l => !l.File.Contains("integration")).File, "-W.png");

        var engine = Protos.Find("steam-engine")!.Sprites!;
        Assert.AreEqual(engine[0][0].File, engine[2][0].File, "a steam engine has north and east only");
        Assert.AreNotEqual(engine[0][0].File, engine[1][0].File);
    }

    [TestMethod]
    public void AlwaysDrawnPartsAreIncluded()
    {
        // The electric mining drill's body and front are always-drawn working visualisations.
        var drill = Protos.Find("electric-mining-drill")!.Sprites!;
        string[] Files(int dir) => drill[dir].Select(l => Path.GetFileName(l.File)).ToArray();
        CollectionAssert.Contains(Files(0), "electric-mining-drill.png");
        CollectionAssert.Contains(Files(1), "electric-mining-drill-horizontal.png");
        CollectionAssert.Contains(Files(1), "electric-mining-drill-E-front.png");
        CollectionAssert.DoesNotContain(Files(0), "electric-mining-drill-horizontal.png");

        // A part given for some directions only is drawn only there (the foundry's stubs, which its fluid boxes switch on).
        var foundry = Protos.Find("foundry")!.Switched!["output-pipe"].Layers;
        CollectionAssert.Contains(foundry[0].Select(l => Path.GetFileName(l.File)).ToArray(), "foundry-pipe-connections-north.png");
        CollectionAssert.DoesNotContain(foundry[1].Select(l => Path.GetFileName(l.File)).ToArray(), "foundry-pipe-connections-north.png");
    }

    [TestMethod]
    public void TurretsHaveTheirBase()
    {
        foreach (string name in new[] { "gun-turret", "laser-turret", "tesla-turret", "rocket-turret", "railgun-turret", "flamethrower-turret" })
        {
            var files = Protos.Find(name)!.Sprites![0].Select(l => Path.GetFileName(l.File)).ToArray();
            Assert.IsTrue(files.Any(f => f.Contains("base", StringComparison.Ordinal)), $"{name}: {string.Join(", ", files)}");
        }
    }

    [TestMethod]
    public void CargoBayHasItsPlatformLook()
    {
        var bay = Protos.Find("cargo-bay")!;
        string Files(IReadOnlyList<SpriteLayer> layers) => string.Join(", ", layers.Select(l => Path.GetFileName(l.File)));
        StringAssert.Contains(Files(bay.PlatformSprites![0]), "platform-cargo-bay");
        Assert.DoesNotContain("platform-cargo-bay", Files(bay.Sprites![0]));
        Assert.IsNull(Protos.Find("assembling-machine-2")!.PlatformSprites);
    }

    [TestMethod]
    public void HubsBaysAndPadsHaveConnectionPieces()
    {
        foreach (string name in new[] { "space-platform-hub", "cargo-bay", "cargo-landing-pad" })
        {
            var set = Protos.Find(name)!.Connections;
            Assert.IsNotNull(set, name);
            Assert.HasCount(12, set.Pieces, name);
            // All neighbours present but the three above: the top wall.
            CollectionAssert.AreEqual(new[] { 1 }, set.Mapping[0b1111_1000], name);
            Assert.IsNotEmpty(set.BridgeHorizontalWide, name);
            Assert.IsNotEmpty(set.BridgeCrossing, name);
        }
        var bay = Protos.Find("cargo-bay")!;
        string File(ConnectionSet set) => Path.GetFileName(set.Pieces[0][0][0][0].File);
        StringAssert.StartsWith(File(bay.PlatformConnections!), "platform-");
        StringAssert.StartsWith(File(bay.Connections!), "planet-");
    }

    [TestMethod]
    public void TurretsFaceTheirDirection()
    {
        // Folded turrets are RotatedAnimations, one row per direction, north first, clockwise.
        var gun = Protos.Find("gun-turret")!.Sprites!;
        var north = gun[0].Single(l => l.File.EndsWith("gun-turret-raising.png"));
        var east = gun[1].Single(l => l.File.EndsWith("gun-turret-raising.png"));
        var south = gun[2].Single(l => l.File.EndsWith("gun-turret-raising.png"));
        Assert.AreEqual(north.Y + north.Height, east.Y, "east is the second row");
        Assert.AreEqual(north.Y + 2 * north.Height, south.Y, "south the third");
        // The artillery cannon (the wagon's images) has 256 directions over several files: south is in a later file than north.
        var artillery = Protos.Find("artillery-turret")!.Sprites!;
        string barrel(int dir) => artillery[dir].First(l => l.File.Contains("cannon-barrel") && !l.Shadow).File;
        Assert.AreNotEqual(barrel(0), barrel(2));
    }

    [TestMethod]
    public void PicturesKeepTheirRenderLayers()
    {
        Assert.AreEqual(RenderLayers.Object, RenderLayers.Of("object"));
        var hub = Protos.Find("space-platform-hub")!.Sprites![0];
        Assert.IsTrue(hub.Any(l => l.Layer == RenderLayers.Of("lower-object-above-shadow")));
        // The closed cover over the hub's hatches.
        Assert.IsTrue(hub.Any(l => l.File.Contains("upper-hatch-back", StringComparison.Ordinal) && l.Layer == RenderLayers.Of("above-inserters")));
        Assert.IsTrue(Protos.Find("cargo-bay")!.Sprites![0].Any(l => l.File.EndsWith("shared-bay-hatch.png", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void WirePointsComeFromTheDump()
    {
        var pole = Protos.Find("medium-electric-pole")!.WirePoints![0];
        Assert.IsTrue(pole.ContainsKey(5) && pole.ContainsKey(1) && pole.ContainsKey(2));
        Assert.IsLessThan(-2, pole[5].Y, "a pole's copper wire hangs from its top");
        var decider = Protos.Find("decider-combinator")!.WirePoints!;
        Assert.IsTrue(decider[0].ContainsKey(3) && decider[0].ContainsKey(4), "combinator outputs");
        Assert.AreNotEqual(decider[0][1], decider[1][1], "points turn with the entity");
        Assert.IsTrue(Protos.Find("bulk-inserter")!.WirePoints![0].ContainsKey(1));
        Assert.IsNull(Protos.Find("solar-panel")!.WirePoints);
    }

    [TestMethod]
    public void CircuitConnectorsComeFromTheDump()
    {
        var tank = Protos.Find("storage-tank")!.CircuitConnector!;
        Assert.IsTrue(tank[0].Any(l => l.File.Contains("circuit-connector") && !l.Shadow), "the connector's box");
        Assert.IsNotEmpty(Protos.Find("pump")!.CircuitConnector![1]);
        var inserter = Protos.Find("inserter")!.CircuitConnector![0];
        Assert.IsTrue(inserter.Any(l => l.Shadow), "an inserter's connector has shadows");
        Assert.IsNull(Protos.Find("solar-panel")!.CircuitConnector);
    }

    [TestMethod]
    public void TilesHaveTheirArt()
    {
        var platform = Protos.TileArtOf("space-platform-foundation")!;
        Assert.IsTrue(platform.Main.Any(v => v.Size == 1));
        Assert.IsNotNull(Protos.TileArtOf("refined-concrete")!.Material);
        foreach (var name in new[] { "space-platform-foundation", "refined-concrete", "landfill", "stone-path" })
        {
            var art = Protos.TileArtOf(name)!;
            foreach (var v in art.Main.Append(art.Material).OfType<TileVariants>())
                Assert.IsNotNull(PngSize(v.File), $"{name}: {v.File}");
        }
    }

    [TestMethod]
    public void PlatformEdgesComeFromTheUndersideSheets()
    {
        var edges = Protos.TileArtOf("space-platform-foundation")!.Edges!;
        Assert.HasCount(5, edges.Background);
        Assert.AreEqual(8, edges.Background[EdgeKind.Side].TileHeight);
        Assert.IsNotNull(edges.Hole);
        // Tiles on a planet draw nothing into the unknown ground around them.
        Assert.IsNull(Protos.TileArtOf("refined-concrete")!.Edges);

        // Every direction of every kind, at every variant, lies inside its sheet.
        foreach (var kind in Enum.GetValues<EdgeKind>())
        {
            int rows = kind switch { EdgeKind.O => 1, EdgeKind.DoubleSide => 2, _ => 4 };
            var sheet = kind == EdgeKind.O ? edges.Hole : edges.Background[kind];
            for (int row = 0; row < rows; row++)
                for (int x = 0; x < 40; x++)
                {
                    var l = edges.Layer(new TileEdges.Piece(x, 0, kind, row))!;
                    var size = PngSize(l.File)!.Value;
                    Assert.IsTrue(l.X + l.Width <= size.Item1 && l.Y + l.Height <= size.Item2, $"{kind} row {row}: {l.File}");
                }
        }
    }

    [TestMethod]
    public void BuildingsTurnAsTheGameTurnsThem()
    {
        var expected = new Dictionary<string, int>
        {
            ["iron-chest"] = 0, ["solar-panel"] = 0, ["small-electric-pole"] = 0, ["pipe"] = 0, ["stone-wall"] = 0,
            ["assembling-machine-2"] = 4, ["chemical-plant"] = 4, ["transport-belt"] = 4, ["inserter"] = 4,
            ["gun-turret"] = 0, ["storage-tank"] = 2, ["gate"] = 2, ["railgun-turret"] = 8, ["rail-signal"] = 16,
            ["thruster"] = 0,
        };
        foreach (var (name, directions) in expected)
            Assert.AreEqual(directions, Protos.Find(name)!.Directions, name);
        Assert.AreEqual(2, Protos.Find("cargo-landing-pad")!.BuildGrid);
        // Once placed, as the game's own rotate turned each one (the capture of 2026-12-19).
        var placed = new Dictionary<string, PlacedTurn>
        {
            ["transport-belt"] = PlacedTurn.Full, ["inserter"] = PlacedTurn.Full, ["chemical-plant"] = PlacedTurn.Full,
            ["storage-tank"] = PlacedTurn.Full, ["splitter"] = PlacedTurn.Flip, ["underground-belt"] = PlacedTurn.Flip,
            ["pump"] = PlacedTurn.Flip, ["boiler"] = PlacedTurn.Flip, ["decider-combinator"] = PlacedTurn.Flip,
            ["flamethrower-turret"] = PlacedTurn.Flip, ["assembling-machine-2"] = PlacedTurn.NeedsRecipe,
            ["straight-rail"] = PlacedTurn.None, ["rail-signal"] = PlacedTurn.None, ["train-stop"] = PlacedTurn.None,
            ["railgun-turret"] = PlacedTurn.None, ["steam-engine"] = PlacedTurn.None, ["offshore-pump"] = PlacedTurn.None,
            ["iron-chest"] = PlacedTurn.None,
        };
        foreach (var (name, turn) in placed)
            Assert.AreEqual(turn, Protos.Find(name)!.PlacedTurn, name);
        Assert.AreEqual(1, Protos.Find("assembling-machine-2")!.BuildGrid);
    }

    [TestMethod]
    public void ThePaletteFollowsTheGamesGroups()
    {
        var palette = Protos.Palette;
        Assert.AreEqual("logistics", palette[0].Name, "the game's first tab");
        var logistics = palette[0].Rows.SelectMany(r => r).Select(i => i.Entity).ToList();
        CollectionAssert.Contains(logistics, "transport-belt");
        CollectionAssert.Contains(logistics, "wooden-chest");
        Assert.IsLessThan(logistics.IndexOf("transport-belt"), logistics.IndexOf("wooden-chest"), "storage comes before belts");
        var all = palette.SelectMany(g => g.Rows).SelectMany(r => r).ToList();
        CollectionAssert.DoesNotContain(all.Select(i => i.Entity).ToList(), "construction-robot");
        CollectionAssert.Contains(all.Select(i => i.Entity).ToList(), "car"); // in since docs/vehicles.md
        Assert.IsTrue(all.All(i => (i.Tile is not null || i.Module || Protos.Find(i.Entity)!.Placeable) && i.Icon.Count > 0));
        // Modules, as the game's Set ghost cursor has them: production's module row.
        var production = palette.First(g => g.Name == "production").Rows.SelectMany(r => r).ToList();
        Assert.IsTrue(production.Any(i => i.Module && i.Item == "speed-module"));
        Assert.AreEqual(0, all.Count(i => i.Module && i.Entity.Length > 0));
        // Tiles too, in their groups: platform foundation is on the space tab, concrete with the terrain.
        Assert.IsTrue(all.Any(i => i.Tile?.Tile == "space-platform-foundation"));
        Assert.IsTrue(all.Any(i => i.Tile?.Tile == "concrete"));
    }

    [TestMethod]
    public void SpecialTypesWaitForTheirRenderers()
    {
        Assert.IsNull(Protos.Find("transport-belt")!.Sprites);
        Assert.IsNull(Protos.Find("inserter")!.Sprites);
        Assert.IsNull(Protos.Find("pipe")!.Sprites);
    }

    [TestMethod]
    public void LightsAndGlowsAreLeftOut()
    {
        var offenders = Protos.Placeable.Where(e => e.Sprites is not null)
            .SelectMany(e => e.Sprites!.SelectMany(d => d).Select(l => (e.Name, File: Path.GetFileNameWithoutExtension(l.File))))
            .Select(x => (x.Name, File: x.File.Replace("lightning", "", StringComparison.OrdinalIgnoreCase)))
            .Where(x => x.File.Contains("light", StringComparison.OrdinalIgnoreCase) || x.File.Contains("glow", StringComparison.OrdinalIgnoreCase))
            // a train stop's lights are glows its picture shows by day (m5-plan C4: light1 and light2's picture)
            .Where(x => !(x.Name == "train-stop" && x.File.StartsWith("train-stop-", StringComparison.Ordinal) && !x.File.Contains("red", StringComparison.Ordinal)))
            .Select(x => $"{x.Name}: {x.File}")
            .Distinct()
            .ToList();
        Assert.IsEmpty(offenders, string.Join(", ", offenders));
        // The beacon draws only its always-drawn parts.
        Assert.IsGreaterThanOrEqualTo(2, Protos.Find("beacon")!.Sprites![0].Count);
    }

    [TestMethod]
    public void KnowsTileColoursAndQualityIcons()
    {
        Assert.AreEqual(((byte)49, (byte)48, (byte)45), Protos.TileColor("refined-concrete"));
        Assert.IsNotNull(Protos.TileColor("space-platform-foundation"));
        Assert.IsNull(Protos.TileColor("no-such-tile"));
        Assert.AreEqual("__quality__/graphics/icons/quality-uncommon.png", Protos.QualityIcon("uncommon")!.Path);
        Assert.IsNull(Protos.QualityIcon("normal"));
        Assert.AreEqual("__base__/graphics/icons/quality-normal.png", Protos.QualityMark("normal")!.Path, "normal's grey dot, for filters (quality-filters §5)");
    }

    [TestMethod]
    public void ReadsTintsInBothScales()
    {
        var layer = SpriteReader.ReadLayer(JsonDocument.Parse("""{"filename":"a.png","size":8,"tint":[255,128,0]}""").RootElement, 0)!;
        Assert.AreEqual(1, layer.Tint.R, 1e-9);
        Assert.AreEqual(128 / 255.0, layer.Tint.G, 1e-9);
        Assert.AreEqual(1, layer.Tint.A, 1e-9);
        layer = SpriteReader.ReadLayer(JsonDocument.Parse("""{"filename":"a.png","size":[8,4],"tint":{"r":0.5,"g":0.8,"b":1}}""").RootElement, 0)!;
        Assert.AreEqual(new Tint(0.5, 0.8, 1, 1), layer.Tint);
        Assert.AreEqual((8, 4), (layer.Width, layer.Height));
    }

    [TestMethod]
    public void Direction4FromSixteen()
    {
        CollectionAssert.AreEqual(new[] { 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 0, 0 },
            Enumerable.Range(0, 16).Select(SpriteReader.Direction4).ToArray());
    }

    /// <summary>A PNG's size from its IHDR chunk: bytes 16-23, big-endian.</summary>
    private static (int, int)? PngSize(string gamePath)
    {
        using var s = Install.Open(gamePath);
        if (s is null) return null;
        Span<byte> header = stackalloc byte[24];
        s.ReadExactly(header);
        return (BinaryPrimitives.ReadInt32BigEndian(header[16..]), BinaryPrimitives.ReadInt32BigEndian(header[20..]));
    }

    [TestMethod]
    public void AnIntegrationPatchIsDrawnUnderTheBuilding()
    {
        // As a mod's wagon reader has it: the game's empty sprite, its art in the patch.
        using var doc = JsonDocument.Parse("""
            {"sprites":{"filename":"__core__/graphics/empty.png","width":1,"height":1},
             "integration_patch":{"filename":"__mod__/graphics/reader.png","width":128,"height":128,"scale":0.5},
             "integration_patch_render_layer":"floor-mechanics"}
            """);
        var layers = EntityGraphics.Read("constant-combinator", doc.RootElement)!;
        var patch = layers[0][0];
        Assert.AreEqual("__mod__/graphics/reader.png", patch.File, "first, under the rest");
        Assert.AreEqual(RenderLayers.Of("floor-mechanics"), patch.Layer);

        using var decals = JsonDocument.Parse("""
            {"picture":{"filename":"__mod__/a.png","width":32,"height":32},
             "integration_patch":{"filename":"__mod__/p.png","width":32,"height":32},"integration_patch_render_layer":"decals"}
            """);
        Assert.AreEqual(RenderLayers.Of("floor"), EntityGraphics.Read("container", decals.RootElement)![0][0].Layer, "a layer below the floor draws with the floor");
    }

    [TestMethod]
    public void TheRadarsPatchIsReadFromTheDump()
    {
        if (_prototypes?.Find("radar")?.Sprites is not { } radar) { Assert.Inconclusive("no dump"); return; }
        Assert.IsTrue(radar[0].Any(l => l.Layer == RenderLayers.Of("lower-object")), "its patch, in lower-object");
    }
}
