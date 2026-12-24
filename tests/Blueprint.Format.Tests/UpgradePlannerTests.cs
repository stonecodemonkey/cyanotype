using System.Text.Json.Nodes;

namespace Blueprint.Format.Tests;

/// <summary>The upgrade planner's settings (toolbar-design §3), against the planner export run's string.</summary>
[TestClass]
public sealed class UpgradePlannerTests
{
    // Part of the game's own export (planner-probe, 2026-12-23).
    private const string Probe = """
        {"settings":{"mappers":[
          {"from":{"type":"entity","name":"transport-belt"},"to":{"type":"entity","name":"fast-transport-belt"},"index":0},
          {"from":{"type":"entity","name":"assembling-machine-1","quality":"normal","comparator":"="},"to":{"type":"entity","name":"assembling-machine-2","quality":"rare"},"index":1},
          {"from":{"type":"entity","name":"locomotive"},"to":{"type":"entity","name":"locomotive","quality":"legendary"},"index":2},
          {"from":{"type":"item","name":"speed-module"},"to":{"type":"item","name":"speed-module-2"},"index":3},
          {"from":{"type":"entity","name":"stone-wall"},"to":{"type":"entity","name":"gate"},"index":4},
          {"from":{"type":"entity","name":"inserter"},"to":{"type":"entity","name":"fast-inserter"},"index":39}],
          "description":"A description"},
         "item":"upgrade-planner","label":"Probe upgrade","version":562954250223620}
        """;

    private static readonly Dictionary<string, int> Levels = new() { ["normal"] = 0, ["uncommon"] = 1, ["rare"] = 2, ["epic"] = 3, ["legendary"] = 5 };
    private static int Level(string q) => Levels[q];
    private static bool Allowed(string from, string to) => !(from == "stone-wall" && to == "gate");
    private static string? Next(string name) => name == "fast-inserter" ? "bulk-inserter" : null;

    private static UpgradeSettings Settings() => UpgradeSettings.Read((JsonObject)JsonNode.Parse(Probe)!);

    [TestMethod]
    public void ReadsTheGamesMappers()
    {
        var s = Settings();
        Assert.AreEqual(6, s.Mappers.Count);
        Assert.AreEqual(39, s.Mappers[^1].Index);
        Assert.AreEqual("rare", s.Mappers[1].ToQuality);
        Assert.AreEqual("item", s.Mappers[3].FromType);
    }

    [TestMethod]
    public void UpgradesByTheFirstMapperThatMatches()
    {
        var s = Settings();
        Assert.AreEqual(("fast-transport-belt", "epic"), s.Upgrade("transport-belt", "epic", Level, Allowed, Next));        // To keeps the quality
        Assert.AreEqual(("assembling-machine-2", "rare"), s.Upgrade("assembling-machine-1", "normal", Level, Allowed, Next));
        Assert.IsNull(s.Upgrade("assembling-machine-1", "uncommon", Level, Allowed, Next));                                 // "= normal" only
        Assert.AreEqual(("locomotive", "legendary"), s.Upgrade("locomotive", "normal", Level, Allowed, Next));
        Assert.IsNull(s.Upgrade("locomotive", "legendary", Level, Allowed, Next));                                          // nothing changes
        Assert.IsNull(s.Upgrade("stone-wall", "normal", Level, Allowed, Next));                                             // refused by the rule
        Assert.IsNull(s.Upgrade("pipe", "normal", Level, Allowed, Next));
    }

    [TestMethod]
    public void ShiftDragGoesBack()
    {
        var s = Settings();
        Assert.AreEqual(("transport-belt", "normal"), s.Downgrade("fast-transport-belt", "normal", Allowed, Next));
        Assert.AreEqual(("assembling-machine-1", "normal"), s.Downgrade("assembling-machine-2", "rare", Allowed, Next));
        Assert.IsNull(s.Downgrade("assembling-machine-2", "normal", Allowed, Next));                                        // the To names rare
        Assert.IsNull(s.Downgrade("transport-belt", "normal", Allowed, Next));
    }

    [TestMethod]
    public void AFromWithNoToFollowsNextUpgrade()
    {
        var planner = new JsonObject { ["settings"] = null };
        UpgradeSettings.SetSide(planner, 0, "from", "entity", "fast-inserter", null);
        var s = UpgradeSettings.Read(planner);
        Assert.AreEqual(("bulk-inserter", "normal"), s.Upgrade("fast-inserter", "normal", Level, Allowed, Next));
        Assert.AreEqual(("fast-inserter", "normal"), s.Downgrade("bulk-inserter", "normal", Allowed, Next));
    }

    [TestMethod]
    public void ModulesMapAsItems()
    {
        var s = Settings();
        Assert.AreEqual(("speed-module-2", "normal"), s.UpgradeModule("speed-module", "normal", Level));
        Assert.AreEqual(("speed-module", "normal"), s.DowngradeModule("speed-module-2", "normal"));
        Assert.IsNull(s.Upgrade("speed-module", "normal", Level, Allowed, Next));
    }

    [TestMethod]
    public void SetSideWritesAsTheGameDoesAndClearsBackToNull()
    {
        var planner = new JsonObject { ["settings"] = null, ["item"] = "upgrade-planner" };
        UpgradeSettings.SetSide(planner, 2, "to", "entity", "fast-inserter", "rare");
        UpgradeSettings.SetSide(planner, 2, "from", "entity", "inserter", "normal");
        UpgradeSettings.SetSide(planner, 0, "from", "entity", "transport-belt", null);
        Assert.AreEqual(
            """{"settings":{"mappers":[{"from":{"type":"entity","name":"transport-belt"},"index":0},{"from":{"type":"entity","name":"inserter","quality":"normal","comparator":"="},"to":{"type":"entity","name":"fast-inserter","quality":"rare"},"index":2}]},"item":"upgrade-planner"}""",
            planner.ToJsonString());
        UpgradeSettings.SetSide(planner, 2, "from", null, null, null);
        UpgradeSettings.SetSide(planner, 2, "to", null, null, null);
        UpgradeSettings.SetSide(planner, 0, "from", null, null, null);
        Assert.AreEqual("""{"settings":null,"item":"upgrade-planner"}""", planner.ToJsonString());
    }

    [TestMethod]
    public void UpgradingKeepsEverythingElseAndUndoes()
    {
        var json = (JsonObject)JsonNode.Parse("""
            {"blueprint":{"item":"blueprint","entities":[
              {"entity_number":1,"name":"assembling-machine-1","position":{"x":0.5,"y":0.5},"recipe":"iron-gear-wheel",
               "items":[{"id":{"name":"speed-module"},"items":{"in_inventory":[{"inventory":4,"stack":0}]}}]}],"version":1}}
            """)!;
        var file = new BlueprintFile(json);
        var bp = file.Blueprints[0].Blueprint;
        string before = json.ToJsonString();
        var history = new EditHistory(bp);
        var modules = new Dictionary<(string, string), (string, string)> { [("speed-module", "normal")] = ("speed-module-2", "rare") };
        history.Apply(new UpgradeEntities("Upgraded", [(bp.Entities[0], "assembling-machine-2", "rare", modules)]));
        var e = (JsonObject)json["blueprint"]!["entities"]![0]!;
        Assert.AreEqual("assembling-machine-2", e["name"]!.GetValue<string>());
        Assert.AreEqual("rare", e["quality"]!.GetValue<string>());
        Assert.AreEqual("iron-gear-wheel", e["recipe"]!.GetValue<string>());
        Assert.AreEqual("speed-module-2", e["items"]![0]!["id"]!["name"]!.GetValue<string>());
        history.Undo();
        Assert.AreEqual(before, json.ToJsonString());
        history.Redo();
        Assert.AreEqual("assembling-machine-2", ((JsonObject)json["blueprint"]!["entities"]![0]!)["name"]!.GetValue<string>());
    }
}
