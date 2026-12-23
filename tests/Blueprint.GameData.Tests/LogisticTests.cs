namespace Blueprint.GameData.Tests;

/// <summary>What the logistic windows read from the game data (m4-design §4.7, §5.5, §5.6).</summary>
[TestClass]
public sealed class LogisticTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    [TestMethod]
    [DataRow("requester-chest", "requester", 20, 0)]
    [DataRow("buffer-chest", "buffer", 20, 0)]
    [DataRow("storage-chest", "storage", 0, 1)]
    [DataRow("active-provider-chest", "active-provider", 0, 0)]
    [DataRow("passive-provider-chest", "passive-provider", 0, 0)]
    public void LogisticChestsAreToldApartByTheirMode(string name, string mode, int trash, int filters)
    {
        var logistic = Load().Find(name)!.Logistic!;
        Assert.AreEqual(mode, logistic.Mode);
        Assert.AreEqual(trash, logistic.TrashSlots);
        Assert.AreEqual(filters, logistic.FilterSlots);
        Assert.AreEqual(mode is "requester" or "buffer", logistic.Requests);
    }

    [TestMethod]
    public void TheRoboportHasSevenRobotAndSevenRepairSlotsAndRequests()
    {
        var logistic = Load().Find("roboport")!.Logistic!;
        Assert.AreEqual((7, 7), (logistic.RobotSlots, logistic.MaterialSlots));
        Assert.IsTrue(logistic.Requests);
        Assert.IsNull(Load().Find("iron-chest")!.Logistic);
    }

    /// <summary>The user's exports (2026-12-23): each request's planet is its item's default import location, else nauvis.</summary>
    [TestMethod]
    public void ThePadAndHubHaveRequestsAndTheBaysAddToTheirInventory()
    {
        var data = Load();
        var pad = data.Find("cargo-landing-pad")!;
        Assert.AreEqual("landing-pad", pad.Logistic!.Mode);
        Assert.AreEqual(20, pad.Logistic.TrashSlots);
        Assert.AreEqual(80, pad.InventorySize);
        var hub = data.Find("space-platform-hub")!;
        Assert.AreEqual("hub", hub.Logistic!.Mode);
        Assert.IsTrue(hub.Logistic.Requests && pad.Logistic.Requests);
        Assert.AreEqual(20, data.Find("cargo-bay")!.InventoryBonus);
    }

    [TestMethod]
    [DataRow("steel-furnace", 1, 0, 1, 1)]
    [DataRow("electric-furnace", 0, 0, 1, 1)]
    [DataRow("recycler", 0, 0, 1, 12)]
    [DataRow("boiler", 1, 0, 0, 0)]
    [DataRow("nuclear-reactor", 1, 1, 0, 0)]
    public void StillInventoriesAreTheGameDatas(string name, int fuel, int burnt, int source, int result)
    {
        var slots = Load().Find(name)!.Slots;
        Assert.AreEqual((fuel, burnt, source, result), (slots?.Fuel ?? 0, slots?.Burnt ?? 0, slots?.Source ?? 0, slots?.Result ?? 0));
    }

    [TestMethod]
    [DataRow("artificial-yumako-soil", "gleba")]
    [DataRow("ice-platform", "aquilo")]
    [DataRow("tesla-ammo", "fulgora")]
    [DataRow("destroyer-capsule", "nauvis")]
    [DataRow("stone-brick", "nauvis")]
    public void ARequestIsImportedFromItsItemsDefaultPlanet(string item, string planet) =>
        Assert.AreEqual(planet, Load().Settings.Item(item)!.ImportFrom);

    [TestMethod]
    public void OnlyRobotsCanBeRequestedOfARoboport()
    {
        var settings = Load().Settings;
        Assert.IsTrue(settings.Item("construction-robot")!.Robot);
        Assert.IsTrue(settings.Item("logistic-robot")!.Robot);
        Assert.IsFalse(settings.Item("repair-pack")!.Robot);
        Assert.AreEqual(50, settings.Item("construction-robot")!.StackSize);
    }
}
