using System.Text.Json;

namespace Blueprint.GameData.Tests;

/// <summary>
/// The coverage table (docs/m4-design.md §5.12) in both directions: every type the palette places has a row,
/// and every type the runtime API's <c>BlueprintEntity</c> stores fields for has a row or takes the fallback
/// on purpose, so neither a new game version nor a mod adds a building without a window.
/// </summary>
[TestClass]
public sealed class WindowCoverageTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    [TestMethod]
    public void EveryPaletteTypeHasARow()
    {
        var p = Load();
        var missing = p.Palette
            .SelectMany(g => g.Rows).SelectMany(r => r)
            .Where(i => i.Tile is null && !i.Module)
            .Select(i => p.Find(i.Entity)!)
            .Where(e => !WindowCoverage.Types.ContainsKey(e.Type))
            .Select(e => $"{e.Type} ({e.Name})")
            .Distinct().Order().ToList();
        Assert.AreEqual(0, missing.Count, "no row: " + string.Join(", ", missing));
    }

    [TestMethod]
    public void EveryBuildingWithModuleSlotsShowsThemInItsWindow()
    {
        var with = Load().WithModuleSlots.ToList();
        Assert.IsTrue(with.Any(e => e.Name == "beacon"));
        var missing = with.Where(e => !WindowCoverage.ShowModules.Contains(WindowCoverage.For(e.Type, e.Name).Kind)).Select(e => e.Name).ToList();
        Assert.AreEqual(0, missing.Count, "no module slots in the window: " + string.Join(", ", missing));
    }

    [TestMethod]
    public void EveryBlueprintTypeOfTheApiIsCovered()
    {
        var install = FactorioInstall.Find();
        if (install is null) Assert.Inconclusive("No Factorio install.");
        var path = Path.Combine(install.InstallPath, "doc-html", "runtime-api.json");
        if (!File.Exists(path)) Assert.Inconclusive("No runtime-api.json.");

        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var entity = doc.RootElement.GetProperty("concepts").EnumerateArray()
            .Single(c => c.GetProperty("name").GetString() == "BlueprintEntity");
        var types = entity.GetProperty("type").GetProperty("variant_parameter_groups").EnumerateArray()
            .Select(g => g.GetProperty("name").GetString()!).ToList();
        Assert.IsTrue(types.Count > 50, "the API lists its types");

        var missing = types.Where(t => !WindowCoverage.Types.ContainsKey(t) && !WindowCoverage.FallbackTypes.Contains(t)).ToList();
        Assert.AreEqual(0, missing.Count, "neither a row nor the fallback list: " + string.Join(", ", missing));
    }

    [TestMethod]
    public void ModsBuildingsTakeTheirTypesWindow()
    {
        // mod-support §8 step 0: nothing by name; the Ratio mod's buildings are their types.
        Assert.AreEqual(WindowKind.ArithmeticCombinator, WindowCoverage.For("arithmetic-combinator", "ratio-combinator").Kind);
        Assert.AreEqual(WindowKind.ArithmeticCombinator, WindowCoverage.For("arithmetic-combinator", "arithmetic-combinator").Kind);
        Assert.AreEqual(WindowKind.Lamp, WindowCoverage.For("lamp", "ratio-billboard-xl").Kind);
        Assert.AreEqual(WindowKind.ConstantCombinator, WindowCoverage.For("constant-combinator", "ratio-wagon-reader").Kind);
        Assert.AreEqual(WindowKind.Fallback, WindowCoverage.For("some-mod-type", "some-mod-building").Kind);
    }
}
