namespace Blueprint.GameData.Tests;

/// <summary>
/// The signal picker's tabs, against the user's screenshots of every tab of the game's "Select a signal"
/// window (2.1 with Space Age, 2026-12-20).
/// </summary>
[TestClass]
public sealed class SignalCatalogTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    private static SignalGroup Tab(string name) => Load().Signals.Groups.Single(g => g.Name == name);

    private static List<SignalChoice> All(string tab) => Tab(tab).Rows.SelectMany(r => r).ToList();

    [TestMethod]
    public void TheTabsAreTheGamesInItsOrder()
    {
        var names = Load().Signals.Groups.Select(g => g.Name).ToList();
        CollectionAssert.IsSubsetOf(new[] { "logistics", "production", "intermediate-products", "space", "combat", "fluids", "signals", "enemies", "environment", "other" }, names);
        Assert.IsLessThan(names.IndexOf("production"), names.IndexOf("logistics"));
        Assert.IsLessThan(names.IndexOf("signals"), names.IndexOf("fluids"));
        Assert.AreEqual("other", names[^1]);
    }

    [TestMethod]
    public void EnemiesAndEnvironmentHoldWhatNoItemPlaces()
    {
        Assert.HasCount(31, All("enemies"));                      // as the game's tab: 31
        var environment = All("environment");
        Assert.HasCount(81, environment);
        Assert.IsTrue(environment.Any(s => s is { Type: "entity", Name: "tree-01" }));
        Assert.IsTrue(environment.Any(s => s is { Type: "entity", Name: "crude-oil" }));
        Assert.IsFalse(environment.Any(s => s.Name.EndsWith("-remnants")));   // not in the Factoriopedia
        Assert.IsNull(Load().Signals.Find("entity", "assembling-machine-2"));  // its item stands for it
    }

    [TestMethod]
    public void RecipesWithTheirOwnIconsAreOffered()
    {
        var signals = Load().Signals;
        Assert.IsNotNull(signals.Find("recipe", "advanced-oil-processing"));
        Assert.IsNotNull(signals.Find("recipe", "water-barrel"));
        Assert.IsNotNull(signals.Find("recipe", "empty-water-barrel"));
        Assert.IsNull(signals.Find("recipe", "iron-gear-wheel"));  // the item's icon: the item stands for it
        Assert.IsNull(signals.Find("recipe", "iron-plate"));
    }

    [TestMethod]
    public void TheSignalsTabAndUnsorted()
    {
        var signals = All("signals").Select(s => s.Name).ToList();
        Assert.AreEqual("signal-everything", signals[0]);
        CollectionAssert.IsSubsetOf(new[] { "signal-anything", "signal-each", "signal-0", "signal-A", "signal-red", "signal-check" }, signals);
        var other = All("other");
        Assert.AreEqual(4, other.Count(s => s.Name.EndsWith("-parameter")));
        CollectionAssert.IsSubsetOf(new[] { "normal", "uncommon", "rare", "epic", "legendary" },
            other.Where(s => s.Type == "quality").Select(s => s.Name).ToList());
        Assert.IsTrue(other.Any(s => s is { Type: "entity", Name: "curved-rail-a" }));
        Assert.AreEqual(7, All("space").Count(s => s.Type == "space-location"));
    }

    [TestMethod]
    public void EnableIfOffersAnythingAndEverythingNotEach()
    {
        var names = Load().Signals.GroupsFor(new HashSet<string> { "signal-everything", "signal-anything" })
            .Single(g => g.Name == "signals").Rows[0].Select(s => s.Name).ToList();
        CollectionAssert.AreEqual(new[] { "signal-everything", "signal-anything" }, names);
    }
}
