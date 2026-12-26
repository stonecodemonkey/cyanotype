using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>The upgrade planner's box over underground pairs (docs/upgrade-modules.md §5.6), against the game data.</summary>
[TestClass]
public sealed class UpgradeBoxTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Protos()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    /// <summary>A row of undergrounds facing east: (name, x, exit, quality).</summary>
    private static Format.Blueprint Row(params (string Name, double X, bool Exit, string? Quality)[] belts)
    {
        var entities = new JsonArray();
        int n = 0;
        foreach (var (name, x, exit, quality) in belts)
        {
            var json = new JsonObject
            {
                ["entity_number"] = ++n, ["name"] = name, ["position"] = new JsonObject { ["x"] = x, ["y"] = 0.5 },
                ["direction"] = 4, ["type"] = exit ? "output" : "input",
            };
            if (quality is not null) new BlueprintEntity(json).Quality = quality;
            entities.Add(json);
        }
        return new BlueprintFile(new JsonObject { ["blueprint"] = new JsonObject { ["item"] = "blueprint", ["entities"] = entities, ["version"] = 1 } }).Blueprints[0].Blueprint;
    }

    private static UpgradeSettings Planner(string from, string? fromQuality, string to)
    {
        var planner = new JsonObject { ["settings"] = null };
        UpgradeSettings.SetSide(planner, 0, "from", "entity", from, fromQuality);
        UpgradeSettings.SetSide(planner, 0, "to", "entity", to, null);
        return UpgradeSettings.Read(planner);
    }

    private static string Changes(Format.Blueprint bp, UpgradeSettings s, params int[] inBox) =>
        string.Join("; ", UpgradeBox.Choose(bp, inBox.Select(i => bp.Entities[i]), s, Protos(), down: false)
            .Select(c => $"{c.Entity.X}:{c.Name}").OrderBy(t => t, StringComparer.Ordinal));

    private const string Basic = "underground-belt", Fast = "fast-underground-belt", Express = "express-underground-belt";

    [TestMethod]
    public void EitherEndBringsItsPartnerOnce()
    {
        var bp = Row((Basic, 0.5, false, null), (Basic, 3.5, true, null));
        var s = Planner(Basic, null, Fast);
        Assert.AreEqual("0.5:fast-underground-belt; 3.5:fast-underground-belt", Changes(bp, s, 0));
        Assert.AreEqual("0.5:fast-underground-belt; 3.5:fast-underground-belt", Changes(bp, s, 1));
        Assert.AreEqual("0.5:fast-underground-belt; 3.5:fast-underground-belt", Changes(bp, s, 0, 1));
    }

    [TestMethod]
    public void ALoneEndChangesAlone() =>
        Assert.AreEqual("0.5:fast-underground-belt", Changes(Row((Basic, 0.5, false, null)), Planner(Basic, null, Fast), 0));

    [TestMethod]
    public void APartnerNoMapperTakesStays() =>
        Assert.AreEqual("0.5:express-underground-belt",
            Changes(Row((Fast, 0.5, false, null), (Fast, 3.5, true, "rare")), Planner(Fast, "normal", Express), 0));

    [TestMethod]
    public void AWeavePairsByName()
    {
        var bp = Row((Basic, 0.5, false, null), (Fast, 1.5, false, null), (Fast, 3.5, true, null), (Basic, 5.5, true, null));
        Assert.AreEqual("0.5:fast-underground-belt; 5.5:fast-underground-belt", Changes(bp, Planner(Basic, null, Fast), 0));
    }

    [TestMethod]
    public void ALongPairChangesAtBothEnds() =>
        Assert.AreEqual("18.5:underground-belt; 25.5:underground-belt",
            Changes(Row((Express, 18.5, false, null), (Express, 25.5, true, null)), Planner(Express, null, Basic), 1));

    [TestMethod]
    public void AWeaveTakesTheInnerPairByItsOwnMapper()
    {
        var planner = new JsonObject { ["settings"] = null };
        UpgradeSettings.SetSide(planner, 0, "from", "entity", Basic, null);
        UpgradeSettings.SetSide(planner, 0, "to", "entity", Fast, null);
        UpgradeSettings.SetSide(planner, 1, "from", "entity", Fast, "normal");
        UpgradeSettings.SetSide(planner, 1, "to", "entity", Express, null);
        var bp = Row((Basic, 0.5, false, null), (Fast, 1.5, false, null), (Fast, 3.5, true, null), (Basic, 5.5, true, null));
        Assert.AreEqual("0.5:fast-underground-belt; 1.5:express-underground-belt; 3.5:express-underground-belt; 5.5:fast-underground-belt",
            Changes(bp, UpgradeSettings.Read(planner), 0));
    }

    // ---- Module mappers on a building being upgraded: judged first on the building as it is (§8.4) ----

    private const string S1 = "speed-module", S2 = "speed-module-2", S3 = "speed-module-3", P1 = "productivity-module";

    private static string Modules(string planner, params string[] modules)
    {
        var entity = new JsonObject
        {
            ["entity_number"] = 1, ["name"] = "assembling-machine-2", ["position"] = new JsonObject { ["x"] = 1.5, ["y"] = 1.5 },
            ["recipe"] = "iron-gear-wheel",
        };
        var e = new BlueprintEntity(entity);
        for (int k = 0; k < modules.Length; k++) e.SetSlot(4, k, modules[k]);
        var bp = new BlueprintFile(new JsonObject { ["blueprint"] = new JsonObject { ["item"] = "blueprint", ["entities"] = new JsonArray(entity), ["version"] = 1 } }).Blueprints[0].Blueprint;
        var settings = UpgradeSettings.Read((JsonObject)JsonNode.Parse(planner)!);
        var change = UpgradeBox.Choose(bp, [bp.Entities[0]], settings, Protos(), down: false).Single();
        return change.Name + ": " + (change.Slots is null ? "unchanged" : string.Join(", ", change.Slots.Select(x => x?.Name ?? "-")));
    }

    private const string Up = """{"from":{"type":"entity","name":"assembling-machine-2"},"to":{"type":"entity","name":"assembling-machine-3"},"index":0}""";
    private const string Fill = """{"from":{"type":"item","name":"empty-module-slot","module_filter":{"name":"assembling-machine-3"}},"to":{"type":"item","name":"productivity-module","module_limit":1},"index":9}""";

    private static string PlannerJson(params string[] mappers) => "{\"settings\":{\"mappers\":[" + string.Join(",", mappers) + "]}}";

    [TestMethod]
    public void NothingMatchingTheBuildingBeforeChangesNothing() =>
        // BA: filters naming the building after only: no module change at all.
        Assert.AreEqual("assembling-machine-3: unchanged", Modules(PlannerJson(Up,
            """{"from":{"type":"item","name":"speed-module","module_filter":{"name":"assembling-machine-3"}},"to":{"type":"item","name":"speed-module-3"},"index":1}""", Fill), S1, S1));

    [TestMethod]
    public void AChangeBeforeMakesThePlanAgainAfter()
    {
        // BJ: an unfiltered pair changes something, so the fill filtered to the building after applies too.
        Assert.AreEqual("assembling-machine-3: speed-module-3, speed-module-3, productivity-module, -", Modules(PlannerJson(Up,
            """{"from":{"type":"item","name":"speed-module"},"to":{"type":"item","name":"speed-module-3"},"index":1}""", Fill), S1, S1));
        // Region 2: a pair filtered to the building before starts it; the plan after comes from the same modules.
        Assert.AreEqual("assembling-machine-3: speed-module-3, speed-module-3, productivity-module, -", Modules(PlannerJson(Up,
            """{"from":{"type":"item","name":"speed-module","module_filter":{"name":"assembling-machine-3"}},"to":{"type":"item","name":"speed-module-3"},"index":1}""",
            """{"from":{"type":"item","name":"speed-module","module_filter":{"name":"assembling-machine-2"}},"to":{"type":"item","name":"speed-module-2"},"index":2}""", Fill), S1, S1));
    }
}
