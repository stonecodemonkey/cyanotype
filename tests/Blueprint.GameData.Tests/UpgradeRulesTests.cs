namespace Blueprint.GameData.Tests;

/// <summary>
/// The upgrade planner's rule (toolbar-design §3, "Which To is allowed", from the API's UpgradeItemPrototype page),
/// against the groups worked out from the user's game data (2026-12-23).
/// </summary>
[TestClass]
public sealed class UpgradeRulesTests
{
    private static Prototypes? _prototypes;

    private static UpgradeRules Rules()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return (_prototypes ??= Prototypes.Load(dump)).Upgrades;
    }

    [DataTestMethod]
    [DataRow("transport-belt", "fast-transport-belt")]
    [DataRow("transport-belt", "turbo-transport-belt")]
    [DataRow("express-underground-belt", "underground-belt")]
    [DataRow("splitter", "express-splitter")]
    [DataRow("assembling-machine-1", "assembling-machine-3")]
    [DataRow("stone-furnace", "steel-furnace")]
    [DataRow("burner-inserter", "bulk-inserter")]
    [DataRow("inserter", "fast-inserter")]
    [DataRow("wooden-chest", "steel-chest")]
    [DataRow("small-electric-pole", "medium-electric-pole")]
    [DataRow("steam-engine", "steam-turbine")]
    [DataRow("locomotive", "locomotive")]           // quality only
    [DataRow("long-handed-inserter", "long-handed-inserter")]
    public void Allowed(string from, string to) => Assert.IsTrue(Rules().Allowed(from, to), $"{from} -> {to}");

    [DataTestMethod]
    [DataRow("stone-wall", "gate")]                 // the gate's mask adds train
    [DataRow("pipe", "pipe-to-ground")]             // different boxes
    [DataRow("long-handed-inserter", "fast-inserter")]
    [DataRow("transport-belt", "underground-belt")] // belts and undergrounds never mix
    [DataRow("small-electric-pole", "big-electric-pole")]
    [DataRow("assembling-machine-1", "chemical-plant")]
    public void Refused(string from, string to) => Assert.IsFalse(Rules().Allowed(from, to), $"{from} -> {to}");

    [TestMethod]
    public void TargetsAreTheGroupAndItself()
    {
        var targets = Rules().TargetsFor("transport-belt");
        CollectionAssert.Contains(targets.ToList(), "transport-belt");
        CollectionAssert.Contains(targets.ToList(), "express-transport-belt");
        CollectionAssert.DoesNotContain(targets.ToList(), "underground-belt");
        CollectionAssert.AreEqual(new[] { "locomotive" }, Rules().TargetsFor("locomotive").ToArray());
    }

    [TestMethod]
    public void NextUpgradeIsTheGames()
    {
        Assert.AreEqual("fast-transport-belt", Rules().NextUpgrade("transport-belt"));
        Assert.AreEqual("assembling-machine-2", Rules().NextUpgrade("assembling-machine-1"));
        Assert.IsNull(Rules().NextUpgrade("locomotive"));
    }

    /// <summary>The module settings' lists (docs/upgrade-modules.md §4.3, §4.4): Count limit runs 1 to the most module
    /// slots, the cryogenic plant's 8; the Entity filter offers every building with module slots, the beacon included.</summary>
    [TestMethod]
    public void ModuleSettingsLists()
    {
        Rules();
        var p = _prototypes!;
        Assert.AreEqual(8, p.MostModuleSlots);
        var names = p.WithModuleSlots.Select(e => e.Name).ToHashSet();
        foreach (var n in new[] { "assembling-machine-2", "assembling-machine-3", "beacon", "lab", "electric-mining-drill", "electric-furnace", "chemical-plant", "oil-refinery", "centrifuge", "rocket-silo" })
            Assert.IsTrue(names.Contains(n), n);
        if (p.Find("cryogenic-plant") is { } cryo) Assert.AreEqual(8, Prototypes.ModuleSlots(cryo));
        foreach (var n in new[] { "assembling-machine-1", "stone-furnace", "burner-mining-drill", "transport-belt" })
            Assert.IsFalse(names.Contains(n), n);
    }
}
