using System.Text.Json.Nodes;

namespace Blueprint.Format.Tests;

/// <summary>Blueprint parameters, C1 (docs/blueprint-parameters.md §3, §4): rows kept key for key, and the sites.</summary>
[TestClass]
public sealed class ParametersTests
{
    private static Blueprint Parse(string json) => new(JsonNode.Parse(json)!.AsObject());

    // Rows as the library holds them (§1), with a key the designer doesn't know.
    private const string LibraryRows = """
        [{"type":"id","name":"Output","id":"electronic-circuit","parameter":false},
         {"type":"id","name":"What Item ?","id":"parameter-0","quality-condition":{"quality":"normal","comparator":"="}},
         {"type":"id","id":"parameter-3","ingredient-of":"parameter-0"},
         {"type":"id","id":"parameter-4","quality-condition":{"quality":"normal","comparator":"="},"product-of":"parameter-0"},
         {"type":"number","number":"20","name":"How Much ?"},
         {"type":"number","number":"1","formula":"min(100,p1_s,p0_i1/p0_t*60)","dependent":true},
         {"type":"number","not-parametrised":true,"number":"200","name":"Request size"},
         {"type":"number","number":"0","name":"How many?","variable":"want","future-key":7}]
        """;

    [TestMethod]
    public void RowsAreReadAndWrittenBackKeyForKey()
    {
        var blueprint = JsonNode.Parse("""{"entities":[],"parameters":""" + LibraryRows + ""","item":"blueprint"}""")!.AsObject();
        var rows = Parameters.Rows(blueprint);
        Assert.AreEqual(8, rows.Count);
        var back = Parameters.RowsNode(rows.Select(r => new ParameterRow(r.Json)))!;
        Assert.AreEqual(JsonNode.Parse(LibraryRows)!.ToJsonString(), back.ToJsonString(), "same keys, same order, same values");

        Assert.IsFalse(rows[0].Ticked);
        Assert.AreEqual("electronic-circuit", rows[0].Id);
        Assert.IsTrue(rows[1].Ticked);
        Assert.AreEqual(0, rows[1].ParameterNumber);
        Assert.AreEqual("parameter-0", rows[2].IngredientOfSource);
        CollectionAssert.AreEqual(new[] { "product-of" }, rows[3].OtherDependencies.ToArray(), "kept, not resolved (§3.1)");
        Assert.IsTrue(rows[4].IsNumber && rows[4].Ticked && rows[4].Number == "20");
        Assert.IsTrue(rows[5].Dependent);
        Assert.AreEqual("min(100,p1_s,p0_i1/p0_t*60)", rows[5].Formula);
        Assert.IsFalse(rows[6].Ticked);
        Assert.AreEqual("want", rows[7].Variable);
        Assert.IsNull(Parameters.RowsNode([]), "no rows: the key goes");
    }

    [TestMethod]
    public void NewRowsTakeTheGamesKeyOrderAndAnEditKeepsTheRowsOwn()
    {
        Assert.AreEqual("""{"type":"id","name":"Item","id":"parameter-2","quality-condition":{"quality":"normal","comparator":"="},"ingredient-of":"parameter-0"}""",
            ParameterRow.NewId("parameter-2", "Item", ingredientOf: "parameter-0").Json.ToJsonString());
        Assert.AreEqual("""{"type":"id","id":"iron-plate","parameter":false}""", ParameterRow.NewId("iron-plate", ticked: false).Json.ToJsonString());
        Assert.AreEqual("""{"type":"number","number":"5","name":"N","variable":"x","formula":"x*2","dependent":true}""",
            ParameterRow.NewNumber(5, "N", "x", "x*2").Json.ToJsonString());
        Assert.AreEqual("""{"type":"number","number":"7","not-parametrised":true}""", ParameterRow.NewNumber(7, ticked: false).Json.ToJsonString());

        // The library's own order (not-parametrised before number) is kept when a name is added.
        var row = new ParameterRow(JsonNode.Parse("""{"type":"number","not-parametrised":true,"number":"200"}""")!.AsObject());
        row.Put("name", "Request size");
        Assert.AreEqual("""{"type":"number","not-parametrised":true,"number":"200","name":"Request size"}""", row.Json.ToJsonString());
    }

    [TestMethod]
    public void PlaceholdersAreTheTenNamesAndTheLowestFreeIsTaken()
    {
        Assert.IsTrue(Parameters.IsPlaceholder("parameter-0") && Parameters.IsPlaceholder("parameter-9"));
        Assert.IsFalse(Parameters.IsPlaceholder("parameter-10") || Parameters.IsPlaceholder("parameter") || Parameters.IsPlaceholder("iron-plate"));
        Assert.AreEqual(7, Parameters.PlaceholderNumber("parameter-7"));
        Assert.AreEqual(2, Parameters.LowestFree(new HashSet<int> { 0, 1, 3 }));
        Assert.AreEqual(-1, Parameters.LowestFree(Enumerable.Range(0, 10).ToHashSet()));

        var blueprint = Parse("""
            {"entities":[{"entity_number":1,"name":"fast-inserter","position":{"x":0.5,"y":0.5},"filters":[{"index":1,"name":"parameter-1"}]}],
             "parameters":[{"type":"id","id":"parameter-0"}]}
            """);
        var used = Parameters.UsedNumbers(blueprint.Json, ParameterSites.Collect(blueprint));
        Assert.AreEqual(2, Parameters.LowestFree(used), "a row's number and a site's number are both taken");
    }

    [TestMethod]
    public void RichTextTagsNameTheirTypeAndQuality()
    {
        var m = RichText.Tag.Match("Go [virtual-signal=signal-A,quality=rare] now");
        Assert.AreEqual("virtual", RichText.TypeOf(m.Groups[1].Value));
        Assert.AreEqual("signal-A", m.Groups[2].Value);
        Assert.AreEqual("rare", m.Groups[3].Value);
        Assert.AreEqual("space-location", RichText.TypeOf("planet"));
        Assert.AreEqual("asteroid-chunk", RichText.TypeOf(RichText.Tag.Match("[asteroid-chunk=oxide-asteroid-chunk]").Groups[1].Value));
        Assert.AreEqual("virtual-signal", RichText.TagOf("virtual"));
    }

    // One of each site of §4's tables, each with its own value.
    private const string EverySite = """
        {"entities":[
         {"entity_number":1,"name":"assembling-machine-2","position":{"x":1.5,"y":1.5},"recipe":"iron-gear-wheel","recipe_quality":"rare",
          "items":[{"id":{"name":"speed-module"},"items":{"in_inventory":[{"inventory":4,"stack":0}]}}],
          "control_behavior":{"read_working":true,"working_signal":{"name":"iron-chest"},"circuit_condition":{"first_signal":{"name":"barrel"},"constant":32,"comparator":"<"}}},
         {"entity_number":2,"name":"splitter","position":{"x":5,"y":0.5},"filter":{"name":"copper-cable","quality":"normal","comparator":"="}},
         {"entity_number":3,"name":"bulk-inserter","position":{"x":7.5,"y":0.5},"filters":[{"index":2,"name":"plastic-bar","quality":"rare","comparator":"="}],
          "override_stack_size":2,"control_behavior":{"logistic_condition":{"first_signal":{"name":"pipe-to-ground"},"second_signal":{"name":"pipe"},"comparator":">"}}},
         {"entity_number":4,"name":"requester-chest","position":{"x":9.5,"y":0.5},"request_filters":{"sections":[{"index":1,"group":"[item=copper-plate] Group",
          "filters":[{"index":1,"name":"iron-stick","quality":"normal","comparator":"=","count":111,"max_count":222}]}]}},
         {"entity_number":5,"name":"constant-combinator","position":{"x":11.5,"y":0.5},"player_description":"Note [item=burner-inserter] and [virtual-signal=signal-each]",
          "control_behavior":{"sections":{"sections":[{"index":1,"filters":[
           {"index":1,"name":"battery","quality":"normal","comparator":"=","count":13},
           {"index":2,"type":"fluid","name":"lubricant","quality":"normal","comparator":"=","count":14}]}]}}},
         {"entity_number":6,"name":"arithmetic-combinator","position":{"x":13.5,"y":1},"control_behavior":{"arithmetic_conditions":{
          "first_signal":{"type":"virtual","name":"signal-each"},"second_constant":21,"first_constant":22,"operation":"*","output_signal":{"name":"accumulator"}}}},
         {"entity_number":7,"name":"decider-combinator","position":{"x":15.5,"y":1},"control_behavior":{"decider_conditions":{
          "conditions":[{"first_signal":{"name":"rail"},"constant":23,"comparator":">"},{"first_signal":{"type":"virtual","name":"signal-anything"},"second_signal":{"name":"locomotive"}}],
          "outputs":[{"signal":{"name":"cargo-wagon"},"copy_count_from_input":false,"constant":24},{"signal":{"name":"fluid-wagon"},"copy_count_from_input":false}],
          "else_outputs":[{"signal":{"name":"train-stop"},"copy_count_from_input":false,"constant":25}]}}},
         {"entity_number":8,"name":"selector-combinator","position":{"x":17.5,"y":1},"control_behavior":{"operation":"select","index_signal":{"name":"rail-signal"}}},
         {"entity_number":9,"name":"display-panel","position":{"x":19.5,"y":0.5},"text":"Hello [item=small-lamp]","icon":{"name":"medium-electric-pole"},
          "control_behavior":{"parameters":[{"condition":{"first_signal":{"name":"big-electric-pole"},"constant":26,"comparator":"="},"icon":{"name":"substation"},"text":"[item=radar] go"}]}},
         {"entity_number":10,"name":"programmable-speaker","position":{"x":21.5,"y":0.5},
          "parameters":{"playback_volume":1,"volume_controlled_by_signal":true,"volume_signal_id":{"name":"stone-furnace"}},
          "alert_parameters":{"show_alert":true,"icon_signal_id":{"name":"steel-furnace"}}},
         {"entity_number":11,"name":"cargo-wagon","position":{"x":25,"y":1},"orientation":0.25,"inventory":{"filters":[{"index":1,"name":"sulfur"}]}},
         {"entity_number":12,"name":"train-stop","position":{"x":31,"y":3},"direction":4,"station":"[item=storage-tank] Unload","manual_trains_limit":29,"priority":30},
         {"entity_number":13,"name":"asteroid-collector","position":{"x":35.5,"y":1.5},"chunk-filter":[{"index":1,"name":"metallic-asteroid-chunk"}]},
         {"entity_number":14,"name":"small-lamp","position":{"x":38.5,"y":0.5},"control_behavior":{"use_colors":true,"color_mode":1,"red_signal":{"name":"pumpjack"}}}],
         "schedules":[{"locomotives":[99],"schedule":{
          "records":[{"station":"[item=iron-chest] Depot","wait_conditions":[
           {"type":"item_count","compare_type":"and","condition":{"first_signal":{"name":"iron-ore"},"constant":77,"comparator":">"}},
           {"type":"time","compare_type":"or","ticks":1234},{"type":"damage_taken","compare_type":"and","damage":500}]}],
          "group":"[item=pipe] Group",
          "interrupts":[{"name":"[item=copper-ore] Refuel","conditions":[{"type":"fuel_item_count_any","compare_type":"and","condition":{"first_signal":{"name":"coal"},"constant":10,"comparator":"<"}}],
           "targets":[{"station":"[item=stone] Fuel","wait_conditions":[{"type":"time","compare_type":"and","ticks":600}]}]}]}}],
         "description":"Sites [item=wooden-chest]","icons":[{"signal":{"name":"transport-belt"},"index":1}]}
        """;

    [TestMethod]
    public void EverySiteOfTheTablesIsFoundWithItsContextAndNothingElse()
    {
        var sites = ParameterSites.Collect(Parse(EverySite));
        var found = sites.Select(s => s.Context + "|" + (s.Kind == SiteKind.Number ? "#" : s.Type + ":") + s.Value + (s.Quality != "normal" ? "@" + s.Quality : "")).ToList();
        string[] expected =
        [
            "Recipe|recipe:iron-gear-wheel@rare", "Signal|item:iron-chest", "in circuit condition|item:barrel", "in circuit condition|#32",
            "Filter|item:copper-cable",
            "Filter 2|item:plastic-bar@rare", "Stack size|#2", "in circuit condition|item:pipe-to-ground", "in circuit condition|item:pipe",
            "Name|item:copper-plate", "Request|item:iron-stick", "Request|#111", "Request|#222",
            "Description|item:burner-inserter", "Signal|item:battery", "Signal|#13", "Signal|fluid:lubricant", "Signal|#14",
            "in|#21", "in|#22", "in|item:accumulator",
            "in|item:rail", "in|#23", "in|item:locomotive", "Output|item:cargo-wagon", "Output|#24", "Output|item:fluid-wagon", "Output|item:train-stop", "Output|#25",
            "Signal|item:rail-signal",
            "Description|item:small-lamp", "Signal|item:medium-electric-pole", "in circuit condition|item:big-electric-pole", "in circuit condition|#26",
            "Signal|item:substation", "Description|item:radar",
            "Signal|item:stone-furnace", "Signal|item:steel-furnace",
            "Inventory filter 1|item:sulfur",
            "Name|item:storage-tank", "Train stop limit|#29", "Train stop priority|#30",
            "Filter 1|asteroid-chunk:metallic-asteroid-chunk",
            "Signal|item:pumpjack",
            "Schedule entry|item:iron-chest", "Wait condition|item:iron-ore", "Wait condition|#77", "Wait condition|#1234", "Wait condition|#500",
            "Train group|item:pipe", "Interrupt|item:copper-ore", "Interrupt|item:coal", "Interrupt|#10", "Interrupt|item:stone", "Interrupt|#600",
        ];
        CollectionAssert.AreEquivalent(expected, found, string.Join("\n", found));
        Assert.IsFalse(found.Any(f => f.Contains("speed-module") || f.Contains("wooden-chest") || f.Contains("transport-belt")),
            "modules, the description and the icons are not sites (§4.1)");
        Assert.IsFalse(found.Any(f => f.Contains("signal-each") || f.Contains("signal-anything")), "special signals are not rows");
    }

    [TestMethod]
    public void OnlyTheGamesOwnBuildingsGiveSites()
    {
        var blueprint = Parse("""
            {"entities":[{"entity_number":1,"name":"fast-inserter","position":{"x":0.5,"y":0.5},"filters":[{"index":1,"name":"coal"}]},
             {"entity_number":2,"name":"ratio-combinator","position":{"x":2.5,"y":0.5},"control_behavior":{"circuit_condition":{"first_signal":{"name":"coal"},"constant":5}}}]}
            """);
        var sites = ParameterSites.Collect(blueprint, name => name != "ratio-combinator");
        Assert.AreEqual(1, sites.Count);
        Assert.AreEqual("fast-inserter", sites[0].Owner!.Name);
    }

    [TestMethod]
    public void AnUpcyclersPlaceholdersAndRepeatedNumbersAreFoundInOrder()
    {
        // The library's upcycler (§1, §9): five ingredient placeholders requested ×5 each, in two chests.
        string Chest(int n, string quality) => "{\"entity_number\":" + n + ",\"name\":\"requester-chest\",\"position\":{\"x\":" + n + ".5,\"y\":0.5},\"request_filters\":{\"sections\":[{\"index\":1,\"filters\":["
            + string.Join(",", Enumerable.Range(1, 5).Select(k => "{\"index\":" + k + ",\"name\":\"parameter-" + k + "\",\"quality\":\"" + quality + "\",\"comparator\":\"=\",\"count\":5}"))
            + "]}]}}";
        var blueprint = Parse("{\"entities\":[" + Chest(1, "normal") + "," + Chest(2, "legendary")
            + ",{\"entity_number\":3,\"name\":\"assembling-machine-3\",\"position\":{\"x\":5.5,\"y\":1.5},\"recipe\":\"parameter-0\",\"recipe_quality\":\"normal\"}]}");
        var sites = ParameterSites.Collect(blueprint);
        Assert.AreEqual(10, sites.Count(s => s.Kind == SiteKind.Number && s.Number == 5));
        Assert.AreEqual(2, sites.Count(s => s.Name == "parameter-3"));
        Assert.AreEqual("legendary", sites.Where(s => s.Name == "parameter-1").Last().Quality);
        Assert.AreEqual(SiteKind.Recipe, sites.Single(s => s.Name == "parameter-0").Kind);
        CollectionAssert.AreEqual(new[] { "parameter-1", "5", "parameter-2", "5" }, sites.Take(4).Select(s => s.Value).ToArray(), "buildings in their order, each entry's id then its count");
    }
}
