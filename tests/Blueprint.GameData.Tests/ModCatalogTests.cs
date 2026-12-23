namespace Blueprint.GameData.Tests;

/// <summary>Which buildings are which mod's (docs/mod-support.md §3).</summary>
[TestClass]
public sealed class ModCatalogTests
{
    private static ModCatalog.InstalledMod Mod(string name, string[]? entities = null, string[]? items = null, params string[] deps) =>
        new(name, name, "1.0.0", @"C:\mods\" + name, false, deps)
        {
            EntityNames = new HashSet<string>(entities ?? []),
            ItemNames = new HashSet<string>(items ?? []),
        };

    [TestMethod]
    public void AGameNameStaysTheGamesWhateverAModsLocaleSays()
    {
        var catalog = ModCatalog.Assign(new HashSet<string> { "assembling-machine-1" },
            [Mod("renamer", ["assembling-machine-1"])],
            [("assembling-machine-1", "assembling-machine-1", "__base__/graphics/icons/assembling-machine-1.png")]);
        Assert.IsNull(catalog.OwnerOf("assembling-machine-1"));
        Assert.AreEqual(0, catalog.Mods.Count, "a mod with no buildings of its own has no entry");
        Assert.AreEqual(0, catalog.OtherBuildings.Count);
    }

    [TestMethod]
    public void TheLocaleFindsABuildingWithTheGamesArt()
    {
        // The Ratio combinator's icon is the base game's arithmetic combinator, tinted.
        var catalog = ModCatalog.Assign(new HashSet<string>(), [Mod("ratio", ["ratio-combinator"])],
            [("ratio-combinator", "ratio-combinator", "__base__/graphics/icons/arithmetic-combinator.png")]);
        Assert.AreEqual("ratio", catalog.OwnerOf("ratio-combinator"));
    }

    [TestMethod]
    public void TheItemsNameIsEnough()
    {
        var catalog = ModCatalog.Assign(new HashSet<string>(), [Mod("m", items: ["thing-item"])], [("thing", "thing-item", null)]);
        Assert.AreEqual("m", catalog.OwnerOf("thing"));
    }

    [TestMethod]
    public void ArtAloneFindsItsModAndNoRuleLeavesItWithOtherMods()
    {
        var catalog = ModCatalog.Assign(new HashSet<string>(), [Mod("artist")],
            [("painted", "painted", "__artist__/icons/painted.png"), ("stray", "stray", "__base__/icons/x.png"), ("ghostly", "ghostly", "__absent__/x.png")]);
        Assert.AreEqual("artist", catalog.OwnerOf("painted"));
        CollectionAssert.AreEqual(new[] { "ghostly", "stray" }, catalog.OtherBuildings.ToArray());
    }

    [TestMethod]
    public void TheModLoadedLastWins()
    {
        // "b" needs "z", so z loads first and b last, though z sorts after b by name.
        var order = ModCatalog.LoadOrder([Mod("b", ["shared"], null, "z >= 1.0"), Mod("z", ["shared"]), Mod("a")]);
        CollectionAssert.AreEqual(new[] { "a", "z", "b" }, order.Select(m => m.Name).ToArray());
        var catalog = ModCatalog.Assign(new HashSet<string>(), order, [("shared", "shared", null)]);
        Assert.AreEqual("b", catalog.OwnerOf("shared"));
    }

    [TestMethod]
    [DataRow("base >= 2.0", "base")]
    [DataRow("? some-mod", "some-mod")]
    [DataRow("(?) hidden-optional >= 1.2.3", "hidden-optional")]
    [DataRow("! enemy", null)]
    [DataRow("~ no-order", null)]
    [DataRow("plain", "plain")]
    public void DependenciesNameTheModTheyOrder(string dependency, string? expected) =>
        Assert.AreEqual(expected, ModCatalog.DependencyName(dependency));

    [TestMethod]
    public void TheUsersInstallGivesRatioFiveBuildings()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null || FactorioInstall.Find() is not { } install) { Assert.Inconclusive("No install or dump."); return; }
        var prototypes = Prototypes.Load(dump);
        if (prototypes.Find("ratio-combinator") is null) { Assert.Inconclusive("The Ratio mod isn't in this dump."); return; }
        var catalog = ModCatalog.Build(install, prototypes);
        var ratio = catalog.Find("ratio-combinator");
        Assert.IsNotNull(ratio, "found by info.json, from its unversioned, linked folder");
        CollectionAssert.AreEquivalent(
            new[] { "ratio-combinator", "ratio-billboard-medium", "ratio-billboard-large", "ratio-billboard-xl", "ratio-wagon-reader" },
            ratio.Buildings.ToArray());
        Assert.AreEqual(0, catalog.OtherBuildings.Count, "every other building is the game's: " + string.Join(", ", catalog.OtherBuildings));
        Assert.IsFalse(prototypes.Blueprintable.ContainsKey("ratio-output-red"), "a hidden, not-blueprintable helper");
        Assert.IsTrue(prototypes.Blueprintable.ContainsKey("curved-rail-a"), "rails placed through a rail planner");
    }

    [TestMethod]
    public void FieldLabelsComeFromSettingNamesAndGuiSectionsOnly()
    {
        string[] file =
        [
            "[mod-setting-name]", "ratio-game-alerts=Show game alerts",
            "[ratio-gui]", "source=Program", "title=Ratio combinator #__1__", "colored=[color=red]Stop[/color]",
            "[entity-name]", "notes=Not a label",
        ];
        var labels = ModCatalog.LabelTexts([file]);
        Assert.AreEqual("Show game alerts", ModCatalog.LabelFor(labels, "ratio_game_alerts"), "_ matched as -");
        Assert.AreEqual("Program", ModCatalog.LabelFor(labels, "source"));
        Assert.IsNull(ModCatalog.LabelFor(labels, "title"), "a parameter makes it a message");
        Assert.IsNull(ModCatalog.LabelFor(labels, "colored"), "rich text makes it a message");
        Assert.IsNull(ModCatalog.LabelFor(labels, "notes"), "not a section labels come from");
        Assert.IsNull(ModCatalog.LabelFor(labels, "ratio_source"), "an exact match only");
    }
}
