using System.Text.Json;
using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>The World export mod's files (docs/world-export.md §4 and §5). Every name here is made up.</summary>
[TestClass]
public sealed class WorldExportTests
{
    private string _root = "";

    [TestInitialize]
    public void Make()
    {
        _root = Path.Combine(Path.GetTempPath(), "bpd-world-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Folder);
    }

    [TestCleanup]
    public void Remove() => Directory.Delete(_root, recursive: true);

    private string Folder => Path.Combine(_root, "script-output", "world-export");

    private static readonly DateTime Noon = new(2026, 1, 2, 12, 0, 0, DateTimeKind.Utc);

    private string Write(string file, string text, int minutes = 0)
    {
        string path = Path.Combine(Folder, file);
        File.WriteAllText(path, text);
        File.SetLastWriteTimeUtc(path, Noon.AddMinutes(minutes));
        return path;
    }

    private static string Export(string body = "", string name = "\"Test world\"", string id = "w-1", int version = 1) =>
        $$"""{"format":"world-export","format_version":{{version}},"save":{"id":"{{id}}","name":{{name}},"tick":9}{{(body.Length > 0 ? "," + body : "")}}}""";

    private static WorldSave Parse(string body) => WorldSave.Parse(Export(body), "test.json", Noon)!;

    private static void Same(string expected, JsonNode? actual) =>
        Assert.AreEqual(JsonNode.Parse(expected)!.ToJsonString(), actual?.ToJsonString()); // key order counts

    // ---- §5: into a blueprint's JSON ----

    [TestMethod]
    public void StationNamesAreRead()
    {
        var save = Parse("""
            "train_stops":[{"name":"Ore [item=iron-ore]","count":2,"stops":[{"surface":"nauvis","limit":2,"limit_by_circuit":false}]},{"name":"Smelter","count":1}]
            """);
        CollectionAssert.AreEqual(new[] { "Ore [item=iron-ore]", "Smelter" }, save.Stations.ToArray());
        Assert.AreEqual("w-1", save.Id);
        Assert.AreEqual("Test world", save.Name);
        Assert.AreEqual(Noon, save.Exported);
    }

    [TestMethod]
    [DataRow("\"artillery_range_modifier\":0.9", 0.9)]
    [DataRow("\"artillery_range_modifier\":0", 0.0)]
    [DataRow("\"artillery_range_modifier\":3", 3.0)]
    [DataRow("\"artillery_range_modifier\":-0.3", null)]
    [DataRow("\"artillery_range_modifier\":\"0.9\"", null)]
    [DataRow("\"artillery_range_modifier\":null", null)]
    [DataRow("", null)]
    public void ArtillerysResearchIsADecimal(string body, double? modifier) => Assert.AreEqual(modifier, Parse(body).ArtilleryRange);

    [TestMethod]
    public void AnInterruptTakesItsFirstVersion()
    {
        var save = Parse("""
            "interrupts":[{"name":"Refuel","versions":[
              {"trains":3,"inside_interrupt":true,
               "conditions":[{"compare_type":"and","condition":{"comparator":"<","constant":10,"first_signal":{"name":"coal","type":"item","quality":"normal"}},"type":"fuel_item_count_any"}],
               "targets":[{"station":"Fuel","wait_conditions":[{"compare_type":"and","ticks":120,"type":"inactivity"}]}]},
              {"trains":1,"inside_interrupt":false,"conditions":[],"targets":[]}]}]
            """);
        Same("""
            {"name":"Refuel",
             "conditions":[{"type":"fuel_item_count_any","compare_type":"and","condition":{"first_signal":{"name":"coal"},"constant":10,"comparator":"<"}}],
             "targets":[{"station":"Fuel","wait_conditions":[{"type":"inactivity","compare_type":"and","ticks":120}]}],
             "inside_interrupt":true}
            """, save.Interrupts["Refuel"]);
    }

    [TestMethod]
    public void EmptyListsLeaveTheirKeysOut()
    {
        var save = Parse("""
            "interrupts":[{"name":"Bare","versions":[{"trains":1,"inside_interrupt":false,"conditions":[],"targets":[{"station":"A","wait_conditions":[]}]}]},
                          {"name":"Barer","versions":[{"trains":1,"inside_interrupt":false,"conditions":[],"targets":[]}]}],
            "train_groups":[{"name":"Empty","trains":1,"records":[],"interrupts":[]}]
            """);
        Same("""{"name":"Bare","targets":[{"station":"A"}],"inside_interrupt":false}""", save.Interrupts["Bare"]);
        Same("""{"name":"Barer","inside_interrupt":false}""", save.Interrupts["Barer"]);
        Same("""{"group":"Empty"}""", save.Schedule("Empty"));
    }

    [TestMethod]
    [DataRow("""{"type":"any_planet_import_zero","compare_type":"or","planet":"gleba"}""", """{"type":"any_planet_import_zero","compare_type":"or","planet":{"name":"gleba"}}""")]
    [DataRow("""{"type":"request_satisfied","compare_type":"and","item":{"name":"steel-plate","quality":"rare"}}""", """{"type":"request_satisfied","compare_type":"and","condition":{"name":"steel-plate","quality":"rare"}}""")]
    [DataRow("""{"type":"request_satisfied","compare_type":"and","item":{"name":"steel-plate","quality":"normal"}}""", """{"type":"request_satisfied","compare_type":"and","condition":{"name":"steel-plate"}}""")]
    [DataRow("""{"type":"specific_destination_full","compare_type":"and","station":"Smelter"}""", """{"type":"specific_destination_full","compare_type":"and","station":"Smelter"}""")]
    [DataRow("""{"type":"damage_taken","compare_type":"and","damage":500}""", """{"type":"damage_taken","compare_type":"and","damage":500}""")]
    [DataRow("""{"type":"circuit","compare_type":"and","condition":{"comparator":"≥","first_signal":{"name":"signal-A","type":"virtual"},"second_signal":{"name":"water","type":"fluid"}}}""",
        """{"type":"circuit","compare_type":"and","condition":{"first_signal":{"type":"virtual","name":"signal-A"},"second_signal":{"type":"fluid","name":"water"},"comparator":"≥"}}""")]
    [DataRow("""{"type":"full"}""", """{"type":"full","compare_type":"and"}""")]
    public void AConditionBecomesABlueprints(string exported, string expected)
    {
        var save = Parse($$"""
            "interrupts":[{"name":"I","versions":[{"trains":1,"inside_interrupt":false,"conditions":[{{exported}}],"targets":[]}]}]
            """);
        Same(expected, save.Interrupts["I"]["conditions"]![0]);
    }

    private const string Groups = """
        "interrupts":[{"name":"Refuel","versions":[{"trains":1,"inside_interrupt":false,"conditions":[{"type":"fuel_full","compare_type":"and"}],"targets":[]}]}],
        "train_groups":[{"name":"Iron","trains":2,"interrupts":["Refuel","Unknown"],
          "records":[{"station":"Ore","wait_conditions":[{"type":"full","compare_type":"and"}]},{"station":null,"wait_conditions":[]},{"station":"Smelter","wait_conditions":[]}]}]
        """;

    [TestMethod]
    public void ATrainGroupBringsItsSchedule()
    {
        // The rail stop has no form in a blueprint, and an interrupt the file only names is left out.
        Same("""
            {"records":[{"station":"Ore","wait_conditions":[{"type":"full","compare_type":"and"}]},{"station":"Smelter"}],
             "group":"Iron",
             "interrupts":[{"name":"Refuel","conditions":[{"type":"fuel_full","compare_type":"and"}],"inside_interrupt":false}]}
            """, Parse(Groups).Schedule("Iron"));
        Assert.IsNull(Parse(Groups).Schedule("Copper"));
    }

    [TestMethod]
    public void TheBlueprintsOwnInterruptWinsInAGroup()
    {
        var own = ScheduleEdits.NewInterrupt("Refuel");
        var schedule = Parse(Groups).Schedule("Iron", name => name == "Refuel" ? own : null)!;
        Same("""[{"name":"Refuel","inside_interrupt":false}]""", schedule["interrupts"]);
    }

    [TestMethod]
    public void EachScheduleIsANewCopy()
    {
        var save = Parse(Groups);
        save.Schedule("Iron")!["records"]!.AsArray().Clear();
        Assert.HasCount(2, save.Schedule("Iron")!["records"]!.AsArray());
    }

    [TestMethod]
    public void ALogisticGroupBringsItsRequests()
    {
        var save = Parse("""
            "logistic_groups":[
              {"name":"Mall","kind":"roboport","members":1,"items":[{"name":"construction-robot","type":"item","quality":"normal","comparator":"=","min":50}]},
              {"name":"Mall","kind":"with_trash","members":2,"items":[
                {"name":"iron-plate","type":"item","quality":"normal","comparator":"=","min":100,"max":200,"minimum_delivery_count":10,"import_from":"vulcanus","request_from":"all"},
                {"name":"signal-A","type":"virtual","min":-5,"request_from":"planet"},
                {"name":"copper-plate","max":4000000000}]},
              {"name":"Nothing","kind":"with_trash","members":1,"items":[]},
              {"name":"Odd","kind":"something-new","members":1,"items":[]}]
            """);
        Assert.HasCount(3, save.LogisticGroups);
        Assert.IsTrue(save.LogisticGroups[0].Roboport);
        Assert.IsFalse(save.LogisticGroups[1].Roboport);
        Same("""
            [{"index":1,"name":"iron-plate","quality":"normal","comparator":"=","count":100,"max_count":200,"minimum_delivery_count":10,"import_from":"vulcanus","request_from":"all"},
             {"index":2,"type":"virtual","name":"signal-A","count":-5},
             {"index":3,"name":"copper-plate","count":0,"max_count":4000000000}]
            """, save.LogisticGroups[1].Filters);
        Assert.IsEmpty(save.LogisticGroups[2].Filters);
        // The designer reads them back as requests.
        Assert.AreEqual(100, RequestFilter.Read(save.LogisticGroups[1].Filters[0])!.Count);
    }

    // ---- §4: what can be wrong ----

    [TestMethod]
    [DataRow("")]
    [DataRow("{\"format\":\"world-exp")]
    [DataRow("[]")]
    [DataRow("null")]
    [DataRow("{\"format\":\"something-else\",\"format_version\":1}")]
    [DataRow("{\"format\":\"world-export\"}")]
    [DataRow("{\"format\":\"world-export\",\"format\":\"world-export\",\"format_version\":1}")]
    public void WhatIsNotAnExportIsSkipped(string text)
    {
        Write("bad.json", text);
        Assert.IsEmpty(new WorldExport(_root).Saves());
    }

    [TestMethod]
    public void WrongPartsAreLeftOutAndTheRestUsed()
    {
        var save = Parse("""
            "new_key":{"a":1},"interrupts":"none",
            "train_stops":[5,{"count":1},{"name":7},{"name":"Good","extra":true}],
            "train_groups":[{"name":"G","records":[{"station":"A","wait_conditions":{}},"x"],"interrupts":[1,null]}],
            "logistic_groups":[{"name":"L","kind":"with_trash","items":[{"min":5},{"name":"pipe","min":"many"}]},null]
            """);
        CollectionAssert.AreEqual(new[] { "Good" }, save.Stations.ToArray());
        Same("""{"records":[{"station":"A"}],"group":"G"}""", save.Schedule("G"));
        Same("""[{"index":1,"name":"pipe","count":0}]""", save.LogisticGroups[0].Filters);
        Assert.IsEmpty(save.Interrupts);
    }

    [TestMethod]
    public void NoFolderOrNoInstallIsNoSaves()
    {
        Assert.IsEmpty(new WorldExport(Path.Combine(_root, "nowhere")).Saves());
        Assert.IsEmpty(new WorldExport(null).Saves());
    }

    [TestMethod]
    public void TheLastGoodCopyStaysWhileAFileIsHalfWritten()
    {
        var world = new WorldExport(_root);
        Write("a.json", Export("\"train_stops\":[{\"name\":\"One\"}]"));
        Assert.AreEqual("One", world.Saves().Single().Stations.Single());
        Write("a.json", "{\"format\":\"wor", minutes: 1);
        Assert.AreEqual("One", world.Saves().Single().Stations.Single());
        Assert.AreEqual(Noon, world.Saves().Single().Exported);
        Write("a.json", Export("\"train_stops\":[{\"name\":\"Two\"}]"), minutes: 2);
        Assert.AreEqual("Two", world.Saves().Single().Stations.Single());
    }

    [TestMethod]
    public void ALockedFileIsReadOnceItIsFree()
    {
        var world = new WorldExport(_root);
        string path = Write("a.json", Export());
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None)) Assert.IsEmpty(world.Saves());
        Assert.HasCount(1, world.Saves());
    }

    [TestMethod]
    public void AFileIsReadAgainOnlyWhenItChanged()
    {
        var world = new WorldExport(_root);
        string path = Write("a.json", Export());
        var first = world.Saves().Single();
        Assert.AreSame(first, world.Saves().Single());
        File.SetLastWriteTimeUtc(path, Noon.AddMinutes(5));
        Assert.AreNotSame(first, world.Saves().Single());
        File.Delete(path);
        Assert.IsEmpty(world.Saves());
    }

    // ---- §3: which save ----

    [TestMethod]
    public void TheLastExportedThatCanBeUsedIsTaken()
    {
        Write("old.json", Export(name: "\"Old\"", id: "w-old"));
        Write("new.json", Export(name: "null", id: "w-new"), minutes: 1);
        Write("later.json", Export(name: "\"Later\"", version: 2), minutes: 2);
        var saves = new WorldExport(_root).Saves();
        CollectionAssert.AreEqual(new[] { "Later", null, "Old" }, saves.Select(s => s.Name).ToArray());
        Assert.IsTrue(saves[0].NeedsNewer);

        Assert.AreEqual("w-new", WorldExport.Choose(saves, WorldChoice.Last)!.Id);
        Assert.IsNull(WorldExport.Choose(saves, WorldChoice.None));
        Assert.AreEqual("w-old", WorldExport.Choose(saves, WorldChoice.Of(saves[2]))!.Id);
        // One gone, or in a format this can't read, falls back to the last exported.
        Assert.AreEqual("w-new", WorldExport.Choose(saves, new WorldChoice(WorldChoiceKind.Save, "w-old", "Renamed"))!.Id);
        Assert.AreEqual("w-new", WorldExport.Choose(saves, WorldChoice.Of(saves[0]))!.Id);
        Assert.IsNull(WorldExport.Choose([], WorldChoice.Last));
    }

    [TestMethod]
    [DataRow(0, "just now")]
    [DataRow(-90, "just now")] // a clock set back
    [DataRow(1, "1 minute ago")]
    [DataRow(59, "59 minutes ago")]
    [DataRow(60, "1 hour ago")]
    [DataRow(1439, "23 hours ago")]
    [DataRow(1440, "1 day ago")]
    [DataRow(4000, "2 days ago")]
    public void TheLineSaysHowOldTheExportIs(int minutes, string ago)
    {
        Assert.AreEqual($"Test world, exported {ago}", Parse("\"train_stops\":[]").Label(Noon.AddMinutes(minutes)));
        Assert.AreEqual($"Unnamed (w-1), exported {ago}", WorldSave.Parse(Export(name: "null"), "a.json", Noon)!.Label(Noon.AddMinutes(minutes)));
    }

    /// <summary>The exports on this machine, if any: nothing in them is left out. Only counts are shown, never names.</summary>
    [TestMethod]
    public void TheExportsOnThisMachineAreReadWhole()
    {
        var saves = new WorldExport(FactorioInstall.DefaultUserDataPath).Saves().Where(s => !s.NeedsNewer).ToList();
        if (saves.Count == 0) Assert.Inconclusive("No world export on this machine.");
        foreach (var save in saves)
        {
            using var raw = JsonDocument.Parse(File.ReadAllText(save.File));
            int Count(string key) => raw.RootElement.GetProperty(key).GetArrayLength();
            Assert.AreEqual(Count("train_stops"), save.Stations.Count);
            Assert.AreEqual(Count("train_groups"), save.TrainGroups.Count);
            Assert.AreEqual(Count("interrupts"), save.Interrupts.Count);
            Assert.AreEqual(Count("logistic_groups"), save.LogisticGroups.Count);
            Assert.AreEqual(raw.RootElement.GetProperty("logistic_groups").EnumerateArray().Sum(g => g.GetProperty("items").GetArrayLength()),
                save.LogisticGroups.Sum(g => g.Filters.Count));
            foreach (var group in raw.RootElement.GetProperty("train_groups").EnumerateArray())
            {
                var schedule = save.Schedule(group.GetProperty("name").GetString()!)!;
                Assert.HasCount(group.GetProperty("interrupts").GetArrayLength(), ScheduleEdits.List(schedule, ScheduleEdits.Interrupts));
                Assert.HasCount(group.GetProperty("records").EnumerateArray().Count(r => r.GetProperty("station").ValueKind == JsonValueKind.String),
                    ScheduleEdits.List(schedule, ScheduleEdits.Records));
            }
        }
    }
}
