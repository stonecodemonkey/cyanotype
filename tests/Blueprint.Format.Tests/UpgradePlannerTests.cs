using System.Text.Json.Nodes;

namespace Blueprint.Format.Tests;

/// <summary>The upgrade planner's settings (toolbar-design §3), against the planner export run's string, and its module
/// settings (docs/upgrade-modules.md), against the module probe's cases A to AL (§3.1).</summary>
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
    private static string? Next(string name) => name switch
    {
        "fast-inserter" => "bulk-inserter",
        "assembling-machine-2" => "assembling-machine-3",
        _ => null,
    };

    private static UpgradeSettings Settings() => UpgradeSettings.Read((JsonObject)JsonNode.Parse(Probe)!);

    /// <summary>A planner from its mappers' JSON, as the game writes them.</summary>
    private static UpgradeSettings Planner(params string[] mappers) =>
        UpgradeSettings.Read((JsonObject)JsonNode.Parse($$"""{"settings":{"mappers":[{{string.Join(",", mappers)}}]},"item":"upgrade-planner"}""")!);

    /// <summary>Slots from "name" or "name:quality", null for an empty one.</summary>
    private static ModuleInSlot?[] Slots(params string?[] slots) =>
        slots.Select(s => s is null ? (ModuleInSlot?)null : s.Split(':') is var p ? new ModuleInSlot(p[0], p.Length > 1 ? p[1] : "normal") : null).ToArray();

    private static string Show(IReadOnlyList<ModuleInSlot?>? slots) =>
        slots is null ? "unchanged" : string.Join(", ", slots.Select(s => s is { } m ? m.Quality == "normal" ? m.Name : $"{m.Name}:{m.Quality}" : "-"));

    private static string Plan(UpgradeSettings s, ModuleInSlot?[] slots, string building = "assembling-machine-3", string quality = "normal",
        int count = 4, IReadOnlyList<(string?, string?)>? mapperSlots = null, bool reverse = false, Func<string, bool>? takes = null) =>
        Show(s.PlanModules(building, quality, count, slots, mapperSlots, reverse, takes ?? (_ => true), Level));

    private const string S1 = "speed-module", S2 = "speed-module-2", S3 = "speed-module-3", E1 = "efficiency-module", P1 = "productivity-module";
    private static bool NoProductivity(string module) => !module.StartsWith("productivity");

    private static string Module(string from, string to, string fromExtra = "", string toExtra = "", int index = 0) =>
        $$"""{"from":{"type":"item","name":"{{from}}"{{fromExtra}}},"to":{"type":"item","name":"{{to}}"{{toExtra}}},"index":{{index}}}""";

    private static string Building(string from, string? to, string fromExtra = "", string toExtra = "", int index = 0) =>
        to is null
            ? $$"""{"from":{"type":"entity","name":"{{from}}"{{fromExtra}}},"index":{{index}}}"""
            : $$"""{"from":{"type":"entity","name":"{{from}}"{{fromExtra}}},"to":{"type":"entity","name":"{{to}}"{{toExtra}}},"index":{{index}}}""";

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
        Assert.AreEqual(("fast-transport-belt", "normal"), Pick(s.Upgrade("transport-belt", "epic", Level, Allowed, Next)));  // no To quality: normal (AA)
        Assert.AreEqual(("assembling-machine-2", "rare"), Pick(s.Upgrade("assembling-machine-1", "normal", Level, Allowed, Next)));
        Assert.IsNull(s.Upgrade("assembling-machine-1", "uncommon", Level, Allowed, Next));                                       // "= normal" only
        Assert.AreEqual(("locomotive", "legendary"), Pick(s.Upgrade("locomotive", "normal", Level, Allowed, Next)));
        Assert.IsNull(s.Upgrade("locomotive", "legendary", Level, Allowed, Next));                                                // nothing changes
        Assert.IsNull(s.Upgrade("stone-wall", "normal", Level, Allowed, Next));                                                   // refused by the rule
        Assert.IsNull(s.Upgrade("pipe", "normal", Level, Allowed, Next));
        Assert.IsNull(s.Upgrade("speed-module", "normal", Level, Allowed, Next));                                                 // modules aren't buildings
    }

    private static (string, string)? Pick((string Name, string Quality, UpgradeMapper Mapper)? up) => up is { } u ? (u.Name, u.Quality) : null;

    [TestMethod]
    public void ShiftDragGoesBack()
    {
        var s = Settings();
        Assert.AreEqual(("transport-belt", "normal"), s.Downgrade("fast-transport-belt", "normal", Allowed, Next));
        Assert.IsNull(s.Downgrade("fast-transport-belt", "rare", Allowed, Next));                                               // the To means normal (§5.5)
        Assert.AreEqual(("assembling-machine-1", "normal"), s.Downgrade("assembling-machine-2", "rare", Allowed, Next));
        Assert.IsNull(s.Downgrade("assembling-machine-2", "normal", Allowed, Next));                                              // the To names rare
        Assert.IsNull(s.Downgrade("transport-belt", "normal", Allowed, Next));
    }

    [TestMethod]
    public void AFromWithNoToFollowsNextUpgradeAtItsOwnQuality()
    {
        var planner = new JsonObject { ["settings"] = null };
        UpgradeSettings.SetSide(planner, 0, "from", "entity", "fast-inserter", null);
        var s = UpgradeSettings.Read(planner);
        Assert.AreEqual(("bulk-inserter", "normal"), Pick(s.Upgrade("fast-inserter", "normal", Level, Allowed, Next)));
        Assert.AreEqual(("fast-inserter", "normal"), s.Downgrade("bulk-inserter", "normal", Allowed, Next));
        // AB: a rare AM2 with no To became a rare AM3.
        var ab = Planner(Building("assembling-machine-2", null));
        Assert.AreEqual(("assembling-machine-3", "rare"), Pick(ab.Upgrade("assembling-machine-2", "rare", Level, Allowed, Next)));
        Assert.AreEqual(("bulk-inserter", "rare"), Pick(s.Upgrade("fast-inserter", "rare", Level, Allowed, Next)));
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

    // ---- The module settings' JSON (§1, §4.7; the user's planner, §7) ----

    [TestMethod]
    public void ReadsTheModuleSettings()
    {
        var s = Planner(
            Module(S1, S2, ""","module_filter":{"name":"assembling-machine-3","quality":"normal","comparator":"="}""", ""","module_limit":8"""),
            Building("assembling-machine-2", "assembling-machine-3", "", ""","module_slots":[{"name":"speed-module-2"},{},{"name":"efficiency-module","quality":"rare"}]""", index: 8),
            Module(S2, S3, "", ""","module_limit":0""", index: 9));
        var m = s.Mappers[0];
        Assert.AreEqual(ItemFilter.Of("assembling-machine-3", "normal", "="), m.ModuleFilter);
        Assert.AreEqual(8, m.ModuleLimit);
        Assert.IsNull(m.ModuleSlots);
        CollectionAssert.AreEqual(new (string?, string?)[] { ("speed-module-2", null), (null, null), ("efficiency-module", "rare") }, s.Mappers[1].ModuleSlots!.ToArray());
        Assert.IsNull(s.Mappers[2].ModuleLimit);                                                                                   // N: 0 is no limit
    }

    [TestMethod]
    public void WritesTheModuleSettingsInTheGamesOrder()
    {
        var planner = new JsonObject { ["settings"] = null, ["item"] = "upgrade-planner" };
        UpgradeSettings.SetSide(planner, 0, "to", "item", S2, null);
        UpgradeSettings.SetSide(planner, 0, "from", "item", S1, null);
        UpgradeSettings.SetModuleLimit(planner, 0, 8);
        UpgradeSettings.SetModuleFilter(planner, 0, ItemFilter.Of("assembling-machine-3", "normal", "="));
        UpgradeSettings.SetSide(planner, 0, "to", "item", S3, "rare");                                                             // keeps the limit
        Assert.AreEqual(
            """{"settings":{"mappers":[{"from":{"type":"item","name":"speed-module","module_filter":{"name":"assembling-machine-3","quality":"normal","comparator":"="}},"to":{"type":"item","name":"speed-module-3","quality":"rare","module_limit":8},"index":0}]},"item":"upgrade-planner"}""",
            planner.ToJsonString());
        UpgradeSettings.SetModuleFilter(planner, 0, ItemFilter.Of("beacon", null));
        UpgradeSettings.SetModuleLimit(planner, 0, 0);
        Assert.AreEqual(
            """{"settings":{"mappers":[{"from":{"type":"item","name":"speed-module","module_filter":{"name":"beacon"}},"to":{"type":"item","name":"speed-module-3","quality":"rare"},"index":0}]},"item":"upgrade-planner"}""",
            planner.ToJsonString());
        UpgradeSettings.SetModuleFilter(planner, 0, ItemFilter.Of("assembling-machine-3", "rare", "≥"));
        Assert.AreEqual("≥", planner["settings"]!["mappers"]![0]!["from"]!["module_filter"]!["comparator"]!.GetValue<string>());
    }

    [TestMethod]
    public void ModuleSlotsWriteEveryEntryEvenAllEmpty()
    {
        var planner = new JsonObject { ["settings"] = null, ["item"] = "upgrade-planner" };
        UpgradeSettings.SetSide(planner, 8, "from", "entity", "assembling-machine-2", "normal");
        UpgradeSettings.SetSide(planner, 8, "to", "entity", "assembling-machine-3", null);
        UpgradeSettings.SetModuleSlots(planner, 8, [(null, null), (UpgradeSettings.EmptyModuleSlot, null), (null, null), (null, null)]);
        Assert.AreEqual(
            """{"settings":{"mappers":[{"from":{"type":"entity","name":"assembling-machine-2","quality":"normal","comparator":"="},"to":{"type":"entity","name":"assembling-machine-3","module_slots":[{},{},{},{}]},"index":8}]},"item":"upgrade-planner"}""",
            planner.ToJsonString());
        UpgradeSettings.SetModuleSlots(planner, 8, [(S2, "normal"), (E1, "rare")]);
        StringAssert.Contains(planner.ToJsonString(), """ "module_slots":[{"name":"speed-module-2"},{"name":"efficiency-module","quality":"rare"}]""".TrimStart());
        UpgradeSettings.SetModuleSlots(planner, 8, null);
        Assert.IsFalse(planner.ToJsonString().Contains("module_slots"));
    }

    [TestMethod]
    public void ASideChangingKindDropsItsModuleKeys()
    {
        var planner = (JsonObject)JsonNode.Parse($$"""{"settings":{"mappers":[{{Module(S1, S2, ""","module_filter":{"name":"beacon"}""", ""","module_limit":2""")}},{{Building("assembling-machine-2", "assembling-machine-3", "", ""","module_slots":[{}]""", index: 1)}}]},"item":"upgrade-planner"}""")!;
        UpgradeSettings.SetSide(planner, 0, "from", "entity", "assembling-machine-1", null);
        UpgradeSettings.SetSide(planner, 0, "to", "entity", "assembling-machine-2", null);
        UpgradeSettings.SetSide(planner, 1, "to", "item", S2, null);
        UpgradeSettings.SetSide(planner, 1, "to", "entity", "assembling-machine-3", null);                                       // back again: still none
        string json = planner.ToJsonString();
        foreach (var key in new[] { "module_filter", "module_limit", "module_slots" }) Assert.IsFalse(json.Contains(key), key);
        // The same kind keeps them.
        var keptMapper = Module(S1, S2, ""","module_filter":{"name":"beacon"}""", ""","module_limit":2""");
        var kept = (JsonObject)JsonNode.Parse("{\"settings\":{\"mappers\":[" + keptMapper + "]}}")!;
        UpgradeSettings.SetSide(kept, 0, "from", "item", E1, null);
        UpgradeSettings.SetSide(kept, 0, "to", "item", S3, null);
        StringAssert.Contains(kept.ToJsonString(), "module_filter");
        StringAssert.Contains(kept.ToJsonString(), "module_limit");
    }

    // ---- The box's modules: the probe's cases (§3.1) ----

    [TestMethod]
    public void A_AModulePairChangesEachSlotInPlace() =>
        Assert.AreEqual("speed-module-2, speed-module-2", Plan(Planner(Module(S1, S2)), Slots(S1, S1), "assembling-machine-2", count: 2));

    [TestMethod]
    public void B_CountLimitTakesSlotsInOrder()
    {
        var s = Planner(Module(S1, S2, "", ""","module_limit":2"""));
        Assert.AreEqual("speed-module-2, speed-module-2, speed-module, speed-module", Plan(s, Slots(S1, S1, S1, S1)));
        Assert.AreEqual("speed-module-2, efficiency-module, speed-module-2, efficiency-module", Plan(s, Slots(S1, E1, S1, E1)));
    }

    [TestMethod]
    public void C_TheLimitCountsTheToAlreadyThere() =>
        Assert.AreEqual("speed-module-2, speed-module-2, speed-module, speed-module",
            Plan(Planner(Module(S1, S2, "", ""","module_limit":2""")), Slots(S2, S1, S1, S1)));

    [TestMethod]
    public void D_E_W_X_TheEntityFilter()
    {
        var d = Planner(Module(S1, S2, ""","module_filter":{"name":"assembling-machine-3"}"""));
        Assert.AreEqual("unchanged", Plan(d, Slots(S1, S1), "assembling-machine-2", count: 2));
        Assert.AreEqual("speed-module-2, -, -, -", Plan(d, Slots(S1)));
        var e = Planner(Module(S1, S2, ""","module_filter":{"name":"assembling-machine-3","quality":"rare","comparator":"≥"}"""));
        Assert.AreEqual("unchanged", Plan(e, Slots(S1), quality: "normal"));
        Assert.AreEqual("speed-module-2, -, -, -", Plan(e, Slots(S1), quality: "rare"));
        Assert.AreEqual("speed-module-2, -, -, -", Plan(e, Slots(S1), quality: "legendary"));
        var w = Planner(Module(S1, S2, ""","module_filter":{"name":"assembling-machine-3","quality":"normal","comparator":"="}"""));
        Assert.AreEqual("speed-module-2, -, -, -", Plan(w, Slots(S1), quality: "normal"));
        Assert.AreEqual("unchanged", Plan(w, Slots(S1), quality: "rare"));
        var x = Planner(Module(S1, S2, ""","module_filter":{"name":"beacon"}"""));
        Assert.AreEqual("speed-module-2", Plan(x, Slots(S1), "beacon", count: 1));
        Assert.AreEqual("unchanged", Plan(x, Slots(S1)));
    }

    [TestMethod]
    public void F_G_H_ModuleSlotsReplaceEveryModule()
    {
        (string?, string?)[] f = [(S2, null), (null, null), (P1, null), (E1, "rare")];
        Assert.AreEqual("speed-module-2, -, productivity-module, efficiency-module:rare", Plan(Planner(), Slots(S1, S1), "assembling-machine-2", count: 4, mapperSlots: f));
        // G: on a quality-only upgrade; H: with no change of building at all, an empty machine too.
        var g = Planner(Building("assembling-machine-3", "assembling-machine-3", "", ""","quality":"rare","module_slots":[{"name":"speed-module-2"},{"name":"speed-module-2"},{},{}]"""));
        var up = g.Upgrade("assembling-machine-3", "normal", Level, Allowed, Next)!.Value;
        Assert.AreEqual(("assembling-machine-3", "rare"), (up.Name, up.Quality));
        Assert.AreEqual("speed-module-2, speed-module-2, -, -", Plan(g, Slots(S1, S1, S1, S1), mapperSlots: up.Mapper.ModuleSlots));
        var h = Planner(Building("assembling-machine-2", "assembling-machine-2", "", ""","module_slots":[{"name":"speed-module-2"},{"name":"speed-module-2"}]"""));
        var same = h.Upgrade("assembling-machine-2", "normal", Level, Allowed, Next)!.Value;
        Assert.AreEqual(("assembling-machine-2", "normal"), (same.Name, same.Quality));
        Assert.AreEqual("speed-module-2, speed-module-2", Plan(h, Slots(S1, S1), count: 2, mapperSlots: same.Mapper.ModuleSlots));
        Assert.AreEqual("speed-module-2, speed-module-2", Plan(h, Slots(), count: 2, mapperSlots: same.Mapper.ModuleSlots));
        Assert.AreEqual("unchanged", Plan(h, Slots(S2, S2), count: 2, mapperSlots: same.Mapper.ModuleSlots));
    }

    [TestMethod]
    public void I_J_SlotsTheBuildingRefusesOrHasNotStayEmpty()
    {
        Assert.AreEqual("-, -, speed-module, -",
            Plan(Planner(), Slots(S1, S1), count: 4, mapperSlots: [(P1, null), (P1, null), (S1, null), (null, null)], takes: NoProductivity));
        Assert.AreEqual("speed-module, speed-module", Plan(Planner(), Slots(), "assembling-machine-1", count: 2, mapperSlots: [(S1, null), (S1, null), (S1, null), (S1, null)]));
    }

    [TestMethod]
    public void K_L_ABuildingMapperAndAModuleMapper()
    {
        var k = Planner(Building("assembling-machine-2", "assembling-machine-3"), Module(S1, S2, index: 1));
        Assert.AreEqual("speed-module-2, speed-module-2, -, -", Plan(k, Slots(S1, S1), "assembling-machine-2"));
        // L: with slots the slots win.
        Assert.AreEqual("efficiency-module, efficiency-module, -, -",
            Plan(k, Slots(S1, S1), "assembling-machine-2", mapperSlots: [(E1, null), (E1, null), (null, null), (null, null)]));
    }

    [TestMethod]
    public void M_N_TheLimitWithAToQualityAndZero()
    {
        Assert.AreEqual("speed-module-2:rare, speed-module-2:rare, speed-module-2:rare, speed-module",
            Plan(Planner(Module(S1, S2, "", ""","quality":"rare","module_limit":3""")), Slots(S1, S1, S1, S1)));
        Assert.AreEqual("speed-module-2, speed-module-2, speed-module-2, speed-module-2",
            Plan(Planner(Module(S1, S2, "", ""","module_limit":0""")), Slots(S1, S1, S1, S1)));
    }

    [TestMethod]
    public void Q_R_S_TheModulesQualities()
    {
        Assert.AreEqual("speed-module, speed-module-2, speed-module:rare, speed-module-2",
            Plan(Planner(Module(S1, S2, ""","quality":"uncommon","comparator":"=" """.TrimEnd())), Slots(S1, S1 + ":uncommon", S1 + ":rare", S1 + ":uncommon")));
        Assert.AreEqual("speed-module, speed-module-2, speed-module-2, speed-module-2",
            Plan(Planner(Module(S1, S2, ""","quality":"rare","comparator":"≥" """.TrimEnd())), Slots(S1, S1 + ":rare", S1 + ":epic", S1 + ":legendary")));
        Assert.AreEqual("speed-module-2, speed-module-2, speed-module-2, -",
            Plan(Planner(Module(S1, S2)), Slots(S1 + ":rare", S1, S1 + ":legendary", null)));
    }

    [TestMethod]
    public void T_AD_LowestQualityFirstAndOtherQualitiesDontCount()
    {
        var t = Planner(Module(S1, S2, "", ""","module_limit":2"""));
        Assert.AreEqual("speed-module-2:rare, speed-module-2, speed-module-2, speed-module", Plan(t, Slots(S2 + ":rare", S1, S1, S1)));
        Assert.AreEqual("speed-module:rare, speed-module-2, speed-module:rare, speed-module-2", Plan(t, Slots(S1 + ":rare", S1, S1 + ":rare", S1)));
        var ad = Planner(Module(S1, S2, "", ""","quality":"rare","module_limit":1"""));
        Assert.AreEqual("speed-module:epic, speed-module-2:rare", Plan(ad, Slots(S1 + ":epic", S1), count: 2));
    }

    [TestMethod]
    public void U_AE_AF_ModuleMappersActInTurnEachSlotOnce()
    {
        var u = Planner(Module(S1, S3, "", ""","module_limit":2"""), Module(S2, S3, "", ""","module_limit":2""", index: 1));
        Assert.AreEqual("speed-module-3, speed-module-2, speed-module-3, speed-module-2", Plan(u, Slots(S1, S2, S1, S2)));
        var ae = Planner(Module(S1, S3, "", ""","module_limit":2"""), Module(S2, S3, "", ""","module_limit":4""", index: 1));
        Assert.AreEqual("speed-module-3, speed-module-3, speed-module-3, speed-module-3", Plan(ae, Slots(S1, S2, S1, S2)));
        var af = Planner(Module(S1, S2), Module(S2, S3, index: 1));
        Assert.AreEqual("speed-module-2, speed-module-3, speed-module-2, speed-module-3", Plan(af, Slots(S1, S2, S1, S2)));
    }

    [TestMethod]
    public void V_AL_ARefusedToChangesNothing()
    {
        Assert.AreEqual("unchanged", Plan(Planner(Module(S1, P1)), Slots(S1, S1, S1, S1), takes: NoProductivity));
        Assert.AreEqual("productivity-module, productivity-module, productivity-module, productivity-module", Plan(Planner(Module(S1, P1)), Slots(S1, S1, S1, S1)));
        Assert.AreEqual("unchanged", Plan(Planner(Module(UpgradeSettings.EmptyModuleSlot, P1)), Slots(), takes: NoProductivity));
    }

    [TestMethod]
    public void AA_ABuildingToWithNoQualityGivesNormal() =>
        Assert.AreEqual(("assembling-machine-3", "normal"),
            Pick(Planner(Building("assembling-machine-2", "assembling-machine-3")).Upgrade("assembling-machine-2", "rare", Level, Allowed, Next)));

    [TestMethod]
    public void AC_TheFilterMatchesTheBuildingBefore()
    {
        var s = Planner(Building("assembling-machine-2", "assembling-machine-3"),
            Module(S1, S2, ""","module_filter":{"name":"assembling-machine-3"}""", index: 1));
        Assert.AreEqual("unchanged", Plan(s, Slots(S1, S1), "assembling-machine-2"));
    }

    [TestMethod]
    public void AH_FewerSlotsDropTheHigherOnes() =>
        Assert.AreEqual("speed-module, efficiency-module", Plan(Planner(Building("assembling-machine-3", "assembling-machine-2")), Slots(S1, E1, S2, S3), count: 2));

    [TestMethod]
    public void AJ_AK_EmptyModuleSlot()
    {
        const string Empty = UpgradeSettings.EmptyModuleSlot;
        Assert.AreEqual("-, speed-module-2, -, -", Plan(Planner(Module(S1, Empty)), Slots(S1, S2, S1, null)));
        var ak = Planner(Module(Empty, S2, "", ""","module_limit":2"""));
        Assert.AreEqual("speed-module, speed-module-2, speed-module-2, -", Plan(ak, Slots(S1, null, null, null)));
        Assert.AreEqual("speed-module-2, speed-module-2, -, -", Plan(ak, Slots(S2, null, null, null)));
        Assert.AreEqual("speed-module-2, speed-module-2, -, -", Plan(ak, Slots()));
    }

    // ---- The designer's readings (§5.3, §5.5, §8.2) ----

    [TestMethod]
    public void AMapperWithSlotsAndAnUnchangedToStopsLaterMappers()
    {
        var s = Planner(Building("assembling-machine-2", "assembling-machine-2", "", ""","module_slots":[{}]"""),
            Building("assembling-machine-2", "assembling-machine-3", index: 1));
        var up = s.Upgrade("assembling-machine-2", "normal", Level, Allowed, Next)!.Value;
        Assert.AreEqual(("assembling-machine-2", 0), (up.Name, up.Mapper.Index));
    }

    [TestMethod]
    public void EmptyModuleSlotIgnoresTheLimitAndItsOwnQuality()
    {
        const string Empty = UpgradeSettings.EmptyModuleSlot;
        Assert.AreEqual("-, -, -, -", Plan(Planner(Module(S1, Empty, "", ""","module_limit":1""")), Slots(S1, S1, S1, S1)));
        Assert.AreEqual("-, -, -, -", Plan(Planner(Module(S1, Empty, "", ""","quality":"rare" """.TrimEnd())), Slots(S1, S1, S1, S1)));
        Assert.AreEqual("speed-module-2, -", Plan(Planner(Module(Empty, S2, ""","quality":"rare","comparator":"=" """.TrimEnd(), ""","module_limit":1""")), Slots(), count: 2));
    }

    [TestMethod]
    public void AModuleMapperWithNoToDoesNothingAndAnEmptiedSlotStaysEmpty()
    {
        var noTo = Planner("""{"from":{"type":"item","name":"speed-module"},"index":0}""");
        Assert.AreEqual("unchanged", Plan(noTo, Slots(S1)));
        var s = Planner(Module(S1, UpgradeSettings.EmptyModuleSlot), Module(UpgradeSettings.EmptyModuleSlot, S2, index: 1));
        Assert.AreEqual("-, speed-module-2", Plan(s, Slots(S1, null), count: 2));
    }

    [TestMethod]
    public void ShiftDragTakesModulesBack()
    {
        // The To at the To's quality (normal when it names none) goes back to the From, at the From's "=" quality, else normal.
        var plain = Planner(Module(S1, S2, "", ""","module_limit":1"""));
        Assert.AreEqual("speed-module, speed-module-2:rare, speed-module", Plan(plain, Slots(S2, S2 + ":rare", S2), count: 3, reverse: true));
        var quality = Planner(Module(S1, S2, ""","quality":"uncommon","comparator":"=" """.TrimEnd(), ""","quality":"rare" """.TrimEnd()));
        Assert.AreEqual("speed-module:uncommon, speed-module-2", Plan(quality, Slots(S2 + ":rare", S2), count: 2, reverse: true));
        var above = Planner(Module(S1, S2, ""","quality":"uncommon","comparator":"≥" """.TrimEnd()));
        Assert.AreEqual("speed-module", Plan(above, Slots(S2), count: 1, reverse: true));
        // Emptied slots can't be known again; the filter matches the building before; Module slots don't apply.
        Assert.AreEqual("unchanged", Plan(Planner(Module(S1, UpgradeSettings.EmptyModuleSlot)), Slots(null, null), count: 2, reverse: true));
        var filtered = Planner(Module(S1, S2, ""","module_filter":{"name":"assembling-machine-3"}"""));
        Assert.AreEqual("unchanged", Plan(filtered, Slots(S2), "assembling-machine-2", count: 1, reverse: true));
        Assert.AreEqual("speed-module", Plan(filtered, Slots(S2), count: 1, reverse: true));
        Assert.AreEqual("unchanged", Plan(Planner(), Slots(S2), count: 1, mapperSlots: [(S3, null)], reverse: true));
    }

    // ---- The edit (§5.4) ----

    private static readonly Dictionary<string, string> MenuKeys = new()
    {
        [S1] = "a-a", [S2] = "a-b", [S3] = "a-c", [E1] = "c-a", [P1] = "b-a",
    };

    private static UpgradeEntities Edit(string description, params UpgradeChange[] changes) =>
        new(description, changes, n => MenuKeys.GetValueOrDefault(n), q => Levels.TryGetValue(q, out int l) ? l : null);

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
        history.Apply(Edit("Upgraded", new UpgradeChange(bp.Entities[0], "assembling-machine-2", "rare", 4, Slots(S2 + ":rare"))));
        var e = (JsonObject)json["blueprint"]!["entities"]![0]!;
        Assert.AreEqual("assembling-machine-2", e["name"]!.GetValue<string>());
        Assert.AreEqual("rare", e["quality"]!.GetValue<string>());
        Assert.AreEqual("iron-gear-wheel", e["recipe"]!.GetValue<string>());
        Assert.AreEqual("""[{"id":{"name":"speed-module-2","quality":"rare"},"items":{"in_inventory":[{"inventory":4,"stack":0}]}}]""", e["items"]!.ToJsonString());
        history.Undo();
        Assert.AreEqual(before, json.ToJsonString());
        history.Redo();
        Assert.AreEqual("assembling-machine-2", ((JsonObject)json["blueprint"]!["entities"]![0]!)["name"]!.GetValue<string>());
    }

    [TestMethod]
    public void ItemsSplitMergeAndSortInMenuOrder()
    {
        var json = (JsonObject)JsonNode.Parse("""
            {"blueprint":{"item":"blueprint","entities":[
              {"entity_number":1,"name":"assembling-machine-3","position":{"x":0.5,"y":0.5},
               "items":[{"id":{"name":"speed-module"},"items":{"in_inventory":[{"inventory":4,"stack":0},{"inventory":4,"stack":1},{"inventory":4,"stack":2}]}},
                        {"id":{"name":"speed-module-2"},"items":{"in_inventory":[{"inventory":2,"stack":0},{"inventory":4,"stack":3}]}}]},
              {"entity_number":2,"name":"assembling-machine-2","position":{"x":4.5,"y":0.5},"items":[{"id":{"name":"speed-module"},"items":{"in_inventory":[{"inventory":4,"stack":0}]}}]}],"version":1}}
            """)!;
        var bp = new BlueprintFile(json).Blueprints[0].Blueprint;
        string untouched = bp.Entities[1].Json.ToJsonString();
        // Limit 2 of speed 2 with one already there: slot 0 to speed 2; slot 2 to a rare efficiency; slot 3 emptied.
        new EditHistory(bp).Apply(Edit("Changed modules", new UpgradeChange(bp.Entities[0], "assembling-machine-3", "normal", 4, Slots(S2, S1, E1 + ":rare", null))));
        Assert.AreEqual(
            """[{"id":{"name":"speed-module"},"items":{"in_inventory":[{"inventory":4,"stack":1}]}},{"id":{"name":"speed-module-2"},"items":{"in_inventory":[{"inventory":2,"stack":0},{"inventory":4,"stack":0}]}},{"id":{"name":"efficiency-module","quality":"rare"},"items":{"in_inventory":[{"inventory":4,"stack":2}]}}]""",
            bp.Entities[0].Json["items"]!.ToJsonString(), bp.Entities[0].Json["items"]!.ToJsonString());
        Assert.AreEqual(untouched, bp.Entities[1].Json.ToJsonString());
    }

    [TestMethod]
    public void ABuildingWithNoItemsGetsThem()
    {
        var json = (JsonObject)JsonNode.Parse("""{"blueprint":{"item":"blueprint","entities":[{"entity_number":1,"name":"assembling-machine-2","position":{"x":0.5,"y":0.5}}],"version":1}}""")!;
        var bp = new BlueprintFile(json).Blueprints[0].Blueprint;
        new EditHistory(bp).Apply(Edit("Changed modules", new UpgradeChange(bp.Entities[0], "assembling-machine-2", "normal", 4, Slots(S2, P1))));
        Assert.AreEqual(
            """[{"id":{"name":"speed-module-2"},"items":{"in_inventory":[{"inventory":4,"stack":0}]}},{"id":{"name":"productivity-module"},"items":{"in_inventory":[{"inventory":4,"stack":1}]}}]""",
            bp.Entities[0].Json["items"]!.ToJsonString());
    }
}
