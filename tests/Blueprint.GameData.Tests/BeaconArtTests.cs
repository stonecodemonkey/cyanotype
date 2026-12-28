namespace Blueprint.GameData.Tests;

/// <summary>A beacon's modules in its picture: the game's sheet for each slot holds the empty slot, then tiers 1 to 3.</summary>
[TestClass]
public sealed class BeaconArtTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    private static List<SpriteLayer> Layers(params string?[] modules)
    {
        var p = Load();
        return p.Find("beacon")!.Beacon!.Layers(modules.Select(m => m is null ? null : p.Settings.Module(m)));
    }

    [TestMethod]
    public void AnEmptyBeaconShowsItsTwoEmptySlots()
    {
        var layers = Layers(null, null);
        Assert.HasCount(2, layers);
        Assert.IsTrue(layers.All(l => l.X == 0 && l.Tint.IsWhite && l.File.Contains("module-slot")));
    }

    [TestMethod]
    [DataRow("speed-module", 1)]
    [DataRow("speed-module-2", 2)]
    [DataRow("speed-module-3", 3)]
    [DataRow("efficiency-module-3", 3)]
    public void AModuleTakesItsTiersPicturesInItsColours(string module, int tier)
    {
        var layers = Layers(module, null);
        Assert.HasCount(4, layers); // the slot, the box and its lights by day, and the other slot, empty
        Assert.AreEqual(tier * layers[0].Width, layers[0].X, "the slot's sheet starts with the empty one");
        Assert.AreEqual((tier - 1) * layers[1].Width, layers[1].X, "the box's sheet starts with tier 1");
        var info = Load().Settings.Module(module)!;
        Assert.AreEqual(info.BeaconTints["primary"], layers[1].Tint);
        Assert.AreEqual(info.BeaconTints["secondary"], layers[2].Tint);
        Assert.AreEqual(0, layers[3].X);
    }

    [TestMethod]
    public void ModulesLieOverTheBaseAndUnderTheMast()
    {
        var body = Load().Find("beacon")!.Sprites![0];
        var modules = Layers("speed-module-3", "speed-module-3");
        Assert.IsTrue(body.First(l => l.File.Contains("bottom")).Layer < modules.Min(l => l.Layer));
        Assert.IsTrue(body.First(l => l.File.Contains("top")).Layer > modules.Max(l => l.Layer));
    }

    [TestMethod]
    public void AModuleWithNoArtForBeaconsShowsNothing() => Assert.HasCount(1, Layers("productivity-module", null));
}
