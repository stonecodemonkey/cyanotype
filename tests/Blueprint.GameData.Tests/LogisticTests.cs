using System.Text.Json.Nodes;
using Blueprint.Format;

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
    public void StepFourBsStillSlotsAreTheGameDatas()
    {
        var data = Load();
        var tower = data.Find("agricultural-tower")!.Slots!;
        Assert.AreEqual((3, 2), (tower.Input, tower.Output)); // as the game's window shows them
        var silo = data.Find("rocket-silo")!.Slots!;
        Assert.AreEqual((20, 20), (silo.Trash, silo.Rocket));
        var packs = data.Find("lab")!.Slots!.Packs!;
        Assert.AreEqual("automation-science-pack", packs[0]);
        Assert.AreEqual(12, packs.Count); // the lab-set-research screenshot's row
        Assert.AreEqual(39, data.Find("asteroid-collector")!.InventorySize);
        Assert.AreEqual(1, data.Find("gun-turret")!.InventorySize);
    }

    [TestMethod]
    public void TheSpeakersInstrumentsAreCountedAsTheGameCountsThem()
    {
        var instruments = Load().Instruments("programmable-speaker");
        Assert.AreEqual("alarms", instruments[0].Name);
        Assert.AreEqual("drum-kit", instruments[2].Name); // instrument_id 2, as the game's window named it for the probe
        Assert.AreEqual("snare-2", instruments[2].Notes[3]);
        Assert.AreEqual("__base__/sound/programmable-speaker/kit-01.ogg", instruments[2].Sounds[0]); // played when picked
    }

    [TestMethod]
    [DataRow("arithmetic-combinator", """{"control_behavior":{"arithmetic_conditions":{"second_constant":0,"operation":"*"}}}""")]
    [DataRow("decider-combinator", """{"control_behavior":{"decider_conditions":{"conditions":[{}],"outputs":[{}],"else_outputs":[]}}}""")]
    [DataRow("selector-combinator", """{"control_behavior":{"operation":"select","select_max":true,"index_constant":0}}""")]
    [DataRow("constant-combinator", """{"control_behavior":{"sections":{"sections":[{"index":1}]}}}""")]
    [DataRow("programmable-speaker", """{"parameters":{"playback_volume":1,"playback_mode":"local","allow_polyphony":false,"volume_controlled_by_signal":false},"alert_parameters":{"show_alert":false,"show_on_map":true,"alert_message":""}}""")]
    [DataRow("display-panel", """{}""")]
    public void APlacedBuildingGetsWhatTheGameWritesOnPlacing(string type, string expected)
    {
        var entity = new System.Text.Json.Nodes.JsonObject();
        PlacedDefaults.Apply(entity, type);
        Assert.AreEqual(expected, entity.ToJsonString());
    }

    [TestMethod]
    public void TechnologiesComeInTheGamesOrderWithTheInfiniteOnesMarked()
    {
        var data = Load();
        Assert.IsTrue(data.Technologies.Count > 100);
        Assert.IsTrue(data.Technology("automation")!.Icon.Count > 0);
        Assert.IsFalse(data.Technology("automation")!.Infinite);
        Assert.IsTrue(data.Technology("mining-productivity-3")!.Infinite);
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

    /// <summary>A chest's group and a roboport's of one name are two groups (docs/world-export.md §5).</summary>
    [TestMethod]
    public void RoboportsKeepTheirGroupsApart()
    {
        static BlueprintEntity Holder(string name) => new((JsonObject)JsonNode.Parse(
            """{"name":"NAME","request_filters":{"sections":[{"index":1,"filters":[{"index":1,"name":"pipe","count":1}],"group":"Mall"}]}}""".Replace("NAME", name))!);
        var (chest, buffer, hub, port, combinator) = (Holder("requester-chest"), Holder("buffer-chest"), Holder("space-platform-hub"), Holder("roboport"), Holder("constant-combinator"));
        BlueprintEntity[] all = [chest, port, buffer, hub, combinator];
        CollectionAssert.AreEqual(new[] { chest, buffer, hub, combinator }, LogisticGroups.SharedWith(Load(), all, chest));
        CollectionAssert.AreEqual(new[] { port }, LogisticGroups.SharedWith(Load(), all, port));
        Assert.AreEqual(("Mall", 1), Requests.Groups(LogisticGroups.SharedWith(Load(), all, port).Select(e => e.Json)).Single());
    }
}
