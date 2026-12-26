using System.Text.Json.Nodes;

namespace Blueprint.GameData.Tests;

/// <summary>
/// Copy and paste of settings (docs/m4-design-step6.md §2), each case one the game answered in tools/m4-probe-6 or -6b:
/// the source and target as set there, and what the target's export held after the game's own paste.
/// </summary>
[TestClass]
public sealed class SettingsPasteTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    private static (SettingsPaste.Result Result, JsonObject Target) Paste(string source, string target)
    {
        var p = Load();
        var s = JsonNode.Parse(source)!.AsObject();
        var t = JsonNode.Parse(target)!.AsObject();
        var result = SettingsPaste.Paste(s, p.Find(s["name"]!.GetValue<string>())!, t, p.Find(t["name"]!.GetValue<string>())!, p.Settings, "nauvis");
        return (result, t);
    }

    private static void AssertJson(string expected, JsonObject actual) =>
        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(expected), actual), actual.ToJsonString());

    private const string SpeedModules =
        """[{"id":{"name":"speed-module"},"items":{"in_inventory":[{"inventory":4,"stack":0},{"inventory":4,"stack":1}]}}]""";

    [TestMethod]
    [DataRow("""{"name":"assembling-machine-2","recipe":"iron-gear-wheel","items":SPEED}""", "iron-plate", 125)] // 125.99999999999997, rounded down
    [DataRow("""{"name":"assembling-machine-2","quality":"rare","recipe":"iron-gear-wheel"}""", "iron-plate", 144)]
    [DataRow("""{"name":"assembling-machine-3","recipe":"electronic-circuit"}""", "copper-cable", 225)]
    [DataRow("""{"name":"chemical-plant","recipe":"plastic-bar"}""", "coal", 30)]
    [DataRow("""{"name":"rocket-silo","recipe":"rocket-part"}""", "rocket-fuel", 10)]
    public void AMachineAsksAChestForItsIngredientsAsTheGameCounts(string source, string item, int count)
    {
        var (result, chest) = Paste(source.Replace("SPEED", SpeedModules), """{"name":"requester-chest","request_filters":{"sections":[{"index":1},{"index":2}]}}""");
        Assert.IsTrue(result.Takes);
        var sections = chest["request_filters"]!["sections"]!.AsArray();
        Assert.AreEqual(1, sections.Count, "one section in place of all the chest's");
        var filter = sections[0]!["filters"]!.AsArray().Single(f => f!["name"]!.GetValue<string>() == item)!;
        Assert.AreEqual(count, filter["count"]!.GetValue<long>());
        Assert.AreEqual("nauvis", filter["import_from"]!.GetValue<string>());
    }

    [TestMethod]
    public void ARecipePastesOntoAMachineThatMakesIt()
    {
        var (made, plant) = Paste("""{"name":"assembling-machine-3","recipe":"electronic-circuit","recipe_quality":"normal"}""", """{"name":"electromagnetic-plant"}""");
        Assert.IsTrue(made.Takes && made.RecipeChanged);
        AssertJson("""{"name":"electromagnetic-plant","recipe":"electronic-circuit","recipe_quality":"normal"}""", plant);

        var (gears, _) = Paste("""{"name":"assembling-machine-2","recipe":"iron-gear-wheel","recipe_quality":"normal"}""", """{"name":"electromagnetic-plant"}""");
        Assert.IsFalse(gears.Takes, "an electromagnetic plant makes no gears");
    }

    /// <summary>A placeholder recipe goes to every machine that picks one, as the game's set_recipe took it (blueprint-parameters §3.2).</summary>
    [TestMethod]
    [DataRow("assembling-machine-2")]
    [DataRow("chemical-plant")]
    [DataRow("centrifuge")]
    [DataRow("oil-refinery")]
    [DataRow("electromagnetic-plant")]
    public void APlaceholderRecipePastesOntoEveryMachineThatPicksARecipe(string machine)
    {
        var (result, target) = Paste("""{"name":"assembling-machine-3","recipe":"parameter-0","recipe_quality":"normal"}""", "{\"name\":\"" + machine + "\"}");
        Assert.IsTrue(result.Takes && result.RecipeChanged);
        Assert.AreEqual("parameter-0", target["recipe"]!.GetValue<string>());
    }

    [TestMethod]
    [DataRow("""{"name":"assembling-machine-2"}""")]
    [DataRow("""{"name":"rocket-silo","recipe":"rocket-part","recipe_quality":"normal"}""")]
    public void NoRecipeToPasteClearsTheTargets(string source)
    {
        var (result, target) = Paste(source, """{"name":"assembling-machine-2","recipe":"electronic-circuit","recipe_quality":"normal"}""");
        Assert.IsTrue(result.Takes && result.RecipeChanged);
        AssertJson("""{"name":"assembling-machine-2"}""", target);
    }

    [TestMethod]
    public void AnInserterTakesARecipesItemIngredientsAsFilters()
    {
        var (_, inserter) = Paste("""{"name":"assembling-machine-3","recipe":"processing-unit"}""", """{"name":"inserter"}""");
        AssertJson("""{"name":"inserter","use_filters":true,"filters":[{"index":1,"name":"electronic-circuit","quality":"normal","comparator":"="},{"index":2,"name":"advanced-circuit","quality":"normal","comparator":"="}]}""", inserter);
    }

    [TestMethod]
    public void AnEmptyRequesterLeavesOneEmptySection()
    {
        var (_, chest) = Paste("""{"name":"requester-chest"}""",
            """{"name":"requester-chest","control_behavior":{"circuit_condition_enabled":false},"request_filters":{"sections":[{"index":1,"filters":[{"index":1,"name":"stone","quality":"normal","comparator":"=","count":7}]}]}}""");
        AssertJson("""{"name":"requester-chest","control_behavior":{"circuit_condition_enabled":false},"request_filters":{"sections":[{"index":1}]}}""", chest);
    }

    [TestMethod]
    public void AnInserterWithoutSettingsClearsFiltersButNotTheCondition()
    {
        var (_, inserter) = Paste("""{"name":"fast-inserter"}""",
            """{"name":"fast-inserter","use_filters":true,"filters":[{"index":1,"name":"stone","quality":"normal","comparator":"="}],"control_behavior":{"circuit_enabled":true,"circuit_condition":{"first_signal":{"type":"virtual","name":"signal-Z"},"constant":3,"comparator":"<"}}}""");
        AssertJson("""{"name":"fast-inserter","control_behavior":{"circuit_enabled":true,"circuit_condition":{"first_signal":{"type":"virtual","name":"signal-Z"},"constant":3,"comparator":"<"}}}""", inserter);
    }

    [TestMethod]
    public void FiltersCarryOverWholeWithComparatorsAndQualityOnly()
    {
        // docs/quality-filters.md §4: inserter to inserter and splitter to splitter copy the filter objects whole.
        const string Filters = """[{"index":1,"quality":"uncommon","comparator":"≥"},{"index":2,"name":"coal","quality":"rare","comparator":">="},{"index":3,"name":"stone"}]""";
        var (_, inserter) = Paste("""{"name":"fast-inserter","use_filters":true,"filters":FILTERS}""".Replace("FILTERS", Filters), """{"name":"fast-inserter"}""");
        AssertJson("""{"name":"fast-inserter","use_filters":true,"filters":FILTERS}""".Replace("FILTERS", Filters), inserter);
        var (_, splitter) = Paste("""{"name":"splitter","filter":{"quality":"normal","comparator":">"}}""", """{"name":"splitter"}""");
        AssertJson("""{"name":"splitter","filter":{"quality":"normal","comparator":">"}}""", splitter);
    }

    private const string BeltCondition =
        """{"name":"transport-belt","control_behavior":{"circuit_enabled":true,"circuit_condition":{"first_signal":{"type":"virtual","name":"signal-A"},"constant":7,"comparator":">"}}}""";

    [TestMethod]
    public void AConditionCrossesTypesOntoATargetWithCircuitSettings()
    {
        var (chest, requester) = Paste(BeltCondition, """{"name":"requester-chest","control_behavior":{"circuit_condition_enabled":false}}""");
        Assert.IsTrue(chest.Takes);
        AssertJson("""{"name":"requester-chest","control_behavior":{"circuit_condition_enabled":true,"circuit_condition":{"first_signal":{"type":"virtual","name":"signal-A"},"constant":7,"comparator":">"}}}""", requester);

        var (machine, assembler) = Paste(BeltCondition, """{"name":"assembling-machine-2","recipe":"electronic-circuit","control_behavior":{}}""");
        Assert.IsTrue(machine.Takes);
        Assert.IsTrue(assembler["control_behavior"]!["circuit_enabled"]!.GetValue<bool>());

        var (lamp, _) = Paste(BeltCondition, """{"name":"small-lamp"}""");
        Assert.IsFalse(lamp.Takes, "run 1: a lamp with no circuit settings took nothing from a belt");
    }

    [TestMethod]
    public void APowerSwitchGivesItsConditionTurnedOff()
    {
        var (_, belt) = Paste("""{"name":"power-switch","control_behavior":{"circuit_condition":{"first_signal":{"type":"virtual","name":"signal-A"},"constant":7,"comparator":">"}}}""",
            """{"name":"transport-belt","control_behavior":{"circuit_enabled":true,"circuit_condition":{"first_signal":{"type":"virtual","name":"signal-Z"},"constant":3,"comparator":"<"},"circuit_read_hand_contents":false,"circuit_contents_read_mode":0}}""");
        AssertJson("""{"name":"transport-belt","control_behavior":{"circuit_condition":{"first_signal":{"type":"virtual","name":"signal-A"},"constant":7,"comparator":">"},"circuit_read_hand_contents":false,"circuit_contents_read_mode":0}}""", belt);
    }

    [TestMethod]
    public void ChestsShareTheirLimitAndNothingElse()
    {
        var (_, chest) = Paste("""{"name":"iron-chest","bar":4}""", """{"name":"requester-chest","request_filters":{"sections":[{"index":1}]}}""");
        AssertJson("""{"name":"requester-chest","bar":4,"request_filters":{"sections":[{"index":1}]}}""", chest);
    }

    [TestMethod]
    public void ADisplayPanelShowingMessagesKeepsItsText()
    {
        var (_, panel) = Paste("""{"name":"display-panel","text":"Probe text","always_show":true,"show_in_chart":true}""",
            """{"name":"display-panel","control_behavior":{"parameters":[{"text":"Target text"}]}}""");
        AssertJson("""{"name":"display-panel","control_behavior":{"parameters":[{"text":"Target text"}]},"always_show":true,"show_in_chart":true}""", panel);
    }

    [TestMethod]
    [DataRow("furnace-like", "electric-furnace", "radar")]
    [DataRow("poles", "small-electric-pole", "small-electric-pole")]
    [DataRow("radar", "radar", "radar")]
    public void SomeBuildingsTakeAndGiveNothing(string label, string source, string target)
    {
        var (result, _) = Paste($$"""{"name":"{{source}}"}""", $$"""{"name":"{{target}}"}""");
        Assert.IsFalse(result.Takes, label);
    }

    [TestMethod]
    public void AModsBuildingPastesAsItsTypeAndKeepsItsTags()
    {
        // mod-support §7 and §8 step 0: nothing by name. A Ratio combinator is an arithmetic combinator to the game,
        // so it pastes as one; tags are the mod's own and are never pasted.
        if (Load().Find("ratio-combinator") is null) Assert.Inconclusive("The Ratio mod isn't in this dump.");
        var (result, target) = Paste(
            """{"name":"ratio-combinator","tags":{"ratio_source":"a"},"control_behavior":{"arithmetic_conditions":{"second_constant":5,"operation":"+"}}}""",
            """{"name":"ratio-combinator","tags":{"ratio_source":"b"}}""");
        Assert.IsTrue(result.Takes);
        AssertJson("""{"name":"ratio-combinator","tags":{"ratio_source":"b"},"control_behavior":{"arithmetic_conditions":{"second_constant":5,"operation":"+"}}}""", target);
    }

    [TestMethod]
    public void APrototypeThatRefusesCopyPasteNeitherGivesNorTakes()
    {
        // allow_copy_paste: false in the game data (the Ratio mod's wagon reader, in the user's install).
        if (Load().Find("ratio-wagon-reader") is not { } reader) { Assert.Inconclusive("The Ratio mod isn't in this dump."); return; }
        Assert.IsFalse(reader.AllowCopyPaste);
        Assert.IsTrue(Load().Find("constant-combinator")!.AllowCopyPaste);
        const string Constant = """{"name":"constant-combinator","control_behavior":{"sections":{"sections":[{"index":1,"filters":[{"index":1,"name":"iron-plate","quality":"normal","comparator":"=","count":5}]}]}}}""";
        var (onto, reader1) = Paste(Constant, """{"name":"ratio-wagon-reader"}""");
        Assert.IsFalse(onto.Takes);
        AssertJson("""{"name":"ratio-wagon-reader"}""", reader1);
        var (from, constant) = Paste("""{"name":"ratio-wagon-reader","control_behavior":{"sections":{"sections":[{"index":1}]}}}""", Constant);
        Assert.IsFalse(from.Takes);
        AssertJson(Constant, constant);
    }

    [TestMethod]
    public void RollingStockPastesAsTheSessionFound()
    {
        // m5-plan §5 B6 (the session's item 9): cargo wagon to cargo wagon, the filters and the limit.
        var (cargo, wagon) = Paste(
            """{"name":"cargo-wagon","orientation":0.25,"inventory":{"bar":10,"filters":[{"index":1,"name":"iron-plate","quality":"normal","comparator":"="}]}}""",
            """{"name":"cargo-wagon","orientation":0.75,"inventory":null}""");
        Assert.IsTrue(cargo.Takes);
        AssertJson("""{"name":"cargo-wagon","orientation":0.75,"inventory":{"bar":10,"filters":[{"index":1,"name":"iron-plate","quality":"normal","comparator":"="}]}}""", wagon);
        // Locomotive to locomotive: the colour, written before the fuel.
        var (colour, painted) = Paste("""{"name":"locomotive","orientation":0.25,"color":{"r":0.1,"g":0.9,"b":0.1,"a":1}}""",
            """{"name":"locomotive","orientation":0.25,"items":[]}""");
        Assert.IsTrue(colour.Takes);
        CollectionAssert.AreEqual(new[] { "name", "orientation", "color", "items" }, painted.Select(p => p.Key).ToArray());
        // A train stop to a locomotive: the stop's colour, and copy colour turned off.
        var (stop, locomotive) = Paste("""{"name":"train-stop","station":"A","color":{"r":0.2,"g":0.3,"b":0.9,"a":1}}""",
            """{"name":"locomotive","orientation":0.25}""");
        Assert.IsTrue(stop.Takes);
        AssertJson("""{"name":"locomotive","orientation":0.25,"copy_color_from_train_stop":false,"color":{"r":0.2,"g":0.3,"b":0.9,"a":1}}""", locomotive);
        Assert.AreEqual("copy_color_from_train_stop", locomotive.ElementAt(2).Key);
        // Nothing between a locomotive and a cargo wagon.
        Assert.IsFalse(Paste("""{"name":"locomotive","orientation":0.25,"color":{"r":1,"g":0,"b":0,"a":1}}""", """{"name":"cargo-wagon","orientation":0.25,"inventory":null}""").Result.Takes);
    }

    /// <summary>
    /// Signals (m5-plan C8 item 15): between and within the two kinds, every circuit field they share; a chain signal
    /// made from a rail signal gets its default blue output, a rail signal made from a chain signal drops it.
    /// </summary>
    [TestMethod]
    public void SignalsPasteWhatTheKindsShare()
    {
        const string Rail = """{"name":"rail-signal","position":{"x":0.5,"y":0.5},"direction":4,"control_behavior":{"circuit_close_signal":true,"circuit_condition":{"first_signal":{"type":"virtual","name":"signal-A"},"constant":3,"comparator":">"},"circuit_read_signal":false,"red_output_signal":{"type":"virtual","name":"signal-R"},"orange_output_signal":{"type":"virtual","name":"signal-yellow"},"green_output_signal":{"type":"virtual","name":"signal-green"}}}""";
        const string Chain = """{"name":"rail-chain-signal","position":{"x":2.5,"y":0.5},"direction":4,"control_behavior":{"circuit_close_signal":false,"circuit_read_signal":true,"red_output_signal":{"type":"virtual","name":"signal-red"},"orange_output_signal":{"type":"virtual","name":"signal-yellow"},"green_output_signal":{"type":"virtual","name":"signal-green"},"blue_output_signal":{"type":"virtual","name":"signal-B"}}}""";
        var (result, chain) = Paste(Rail, Chain);
        Assert.IsTrue(result.Takes);
        AssertJson("""{"name":"rail-chain-signal","position":{"x":2.5,"y":0.5},"direction":4,"control_behavior":{"circuit_close_signal":true,"circuit_condition":{"first_signal":{"type":"virtual","name":"signal-A"},"constant":3,"comparator":">"},"circuit_read_signal":false,"red_output_signal":{"type":"virtual","name":"signal-R"},"orange_output_signal":{"type":"virtual","name":"signal-yellow"},"green_output_signal":{"type":"virtual","name":"signal-green"},"blue_output_signal":{"type":"virtual","name":"signal-blue"}}}""", chain);
        var (_, rail) = Paste(Chain, Rail);
        Assert.IsFalse(rail["control_behavior"]!.AsObject().ContainsKey("blue_output_signal"));
        Assert.AreEqual("signal-red", rail["control_behavior"]!["red_output_signal"]!["name"]!.GetValue<string>());
        var (_, same) = Paste(Chain, Chain.Replace("2.5", "4.5"));
        Assert.AreEqual("signal-B", same["control_behavior"]!["blue_output_signal"]!["name"]!.GetValue<string>());
        // a signal with no circuit settings takes none and gains none
        var bare = JsonNode.Parse("""{"name":"rail-signal","direction":4}""")!.AsObject();
        SettingsPaste.FitSignalKind(bare, "rail-chain-signal");
        Assert.IsFalse(bare.ContainsKey("control_behavior"));
    }
}
