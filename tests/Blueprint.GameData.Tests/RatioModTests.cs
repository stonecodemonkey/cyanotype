namespace Blueprint.GameData.Tests;

/// <summary>The Ratio mod's files as the designer's Ratio window reads them (m4-design-step6 §5), from the user's install.</summary>
[TestClass]
public sealed class RatioModTests
{
    private static RatioMod Load()
    {
        if (FactorioInstall.Find() is not { } install || RatioMod.Load(install) is not { } mod) { Assert.Inconclusive("No Ratio mod installed."); return null!; }
        return mod;
    }

    [TestMethod]
    public void LibraryHasTheModsThirteenScripts()
    {
        var mod = Load();
        Assert.AreEqual(13, mod.Library.Count);
        Assert.AreEqual("Latch: on below low, off at high", mod.Library[0].Title);
        Assert.IsTrue(mod.Library[0].Source.StartsWith("-- Latch:", StringComparison.Ordinal), "the long string's first newline dropped");
        Assert.IsFalse(mod.Library.Any(s => s.Source.Contains('\r')));
    }

    [TestMethod]
    public void ReferenceHasItsGroupsAndEntries()
    {
        var mod = Load();
        CollectionAssert.AreEqual(new[] { "Maths", "Aggregates", "Signals and quality", "Temporal", "Game data", "Globals" }, mod.Groups.ToArray());
        Assert.AreEqual(73, mod.Builtins.Count);
        var abs = mod.Builtins.First(b => b.Name == "abs");
        Assert.AreEqual(("Maths", "abs(x)", 2, "abs(net)"), (abs.Group, abs.Signature, abs.Milestone, abs.Example));
        Assert.IsTrue(mod.Current > 0);
    }

    [TestMethod]
    public void WordsComeFromTheModsLocale()
    {
        var mod = Load();
        Assert.AreEqual("Ratio combinator #7", mod.Text("ratio-gui.title", 7));
        Assert.AreEqual("Ghost: not built yet", mod.Text("ratio-status.ghost"));
    }

    [TestMethod]
    public void LiteralsAreTheMods()
    {
        var known = new HashSet<(string, string)> { ("item", "iron-plate"), ("virtual", "signal-A"), ("item", "rocket-fuel"), ("recipe", "rocket-fuel"),
            ("fluid", "water"), ("recipe", "iron-gear-wheel"), ("item", "iron-gear-wheel"), ("entity", "assembling-machine-1"), ("item", "assembling-machine-1") };
        bool Exists(string t, string n) => known.Contains((t, n));
        Assert.AreEqual("#iron-plate", RatioLiteral.Of("item", "iron-plate", "normal", Exists));
        Assert.AreEqual("#iron-plate@rare", RatioLiteral.Of("item", "iron-plate", "rare", Exists));
        Assert.AreEqual("#A", RatioLiteral.Of("virtual", "signal-A", null, Exists));
        Assert.AreEqual("#water", RatioLiteral.Of("fluid", "water", null, Exists));
        Assert.AreEqual("#recipe:rocket-fuel", RatioLiteral.Of("recipe", "rocket-fuel", null, Exists), "an item of that name is found first");
        Assert.AreEqual("#entity:assembling-machine-1", RatioLiteral.Of("entity", "assembling-machine-1", null, Exists));
        Assert.AreEqual("#quality:rare", RatioLiteral.Of("quality", "rare", null, Exists));
    }
}
