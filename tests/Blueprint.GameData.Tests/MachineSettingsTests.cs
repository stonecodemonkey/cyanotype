namespace Blueprint.GameData.Tests;

/// <summary>
/// What a building's settings window offers, against the game's own answers (2.1, 2026-12-19:
/// <c>set_recipe</c> for every recipe and <c>can_insert</c> for every module, on every crafting machine,
/// drill, lab and beacon; the designer agreed with all 421).
/// </summary>
[TestClass]
public sealed class MachineSettingsTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    private static IEnumerable<string> Offered(string machine) =>
        Load().Settings.RecipesFor(Load().Find(machine)!).SelectMany(g => g.Rows).SelectMany(r => r);

    private static bool Takes(string machine, string module, string? recipe = null)
    {
        var p = Load();
        return MachineSettings.Takes(p.Find(machine)!.Machine!, p.Settings.Module(module)!, recipe is null ? null : p.Settings.Recipe(recipe));
    }

    [TestMethod]
    public void AMachineOffersTheRecipesItsCategoriesMake()
    {
        var assembler = Offered("assembling-machine-2").ToHashSet();
        Assert.Contains("iron-gear-wheel", assembler);
        Assert.Contains("electronic-circuit", assembler);
        Assert.DoesNotContain("iron-plate", assembler);       // smelting
        Assert.DoesNotContain("plastic-bar", assembler);      // chemistry
        Assert.DoesNotContain("infinity-chest", assembler);   // hidden: the game's window never offers it
        Assert.DoesNotContain("parameter-0", assembler);      // a blueprint parameter
        Assert.Contains("plastic-bar", Offered("chemical-plant").ToHashSet());
        Assert.Contains("basic-oil-processing", Offered("oil-refinery").ToHashSet());
    }

    [TestMethod]
    public void FixedAndSelfPickingMachinesOfferNone()
    {
        Assert.AreEqual("rocket-part", Load().Find("rocket-silo")!.Machine!.FixedRecipe);
        Assert.IsFalse(Offered("rocket-silo").Any());
        Assert.IsFalse(Offered("electric-furnace").Any());
    }

    [TestMethod]
    public void ModulesGoWhereTheGameLetsThem()
    {
        Assert.IsTrue(Takes("assembling-machine-3", "productivity-module"));
        Assert.IsTrue(Takes("assembling-machine-3", "productivity-module", "iron-gear-wheel"));
        Assert.IsFalse(Takes("assembling-machine-3", "productivity-module", "iron-chest")); // the recipe doesn't allow it
        Assert.IsTrue(Takes("assembling-machine-3", "quality-module", "iron-chest"));
        Assert.IsTrue(Takes("beacon", "speed-module"));      // its small loss of quality doesn't count
        Assert.IsFalse(Takes("beacon", "quality-module"));
        Assert.IsFalse(Takes("beacon", "productivity-module"));
        Assert.IsFalse(Takes("lab", "quality-module"));      // a lab names no effects: all but quality
        Assert.IsTrue(Takes("electric-mining-drill", "quality-module")); // a drill names none: every kind
        Assert.IsFalse(Takes("oil-refinery", "quality-module"));
        Assert.IsFalse(Takes("recycler", "productivity-module"));
    }

    [TestMethod]
    public void QualitiesAreTheGamesInOrder() =>
        CollectionAssert.AreEqual(new[] { "normal", "uncommon", "rare", "epic", "legendary" },
            Load().Settings.Qualities.Select(q => q.Name).ToArray());
}
