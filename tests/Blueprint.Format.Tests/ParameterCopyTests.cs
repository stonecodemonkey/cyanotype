using System.Text.Json.Nodes;

namespace Blueprint.Format.Tests;

/// <summary>Parameters in copies, C4 (docs/blueprint-parameters.md §7).</summary>
[TestClass]
public sealed class ParameterCopyTests
{
    private const string Source = """
        {"entities":[
          {"entity_number":1,"name":"assembling-machine-3","position":{"x":1.5,"y":1.5},"recipe":"parameter-0"},
          {"entity_number":2,"name":"requester-chest","position":{"x":4.5,"y":0.5},"request_filters":{"sections":[{"index":1,"filters":[
            {"index":1,"name":"parameter-1","quality":"normal","comparator":"=","count":7}]}]}},
          {"entity_number":3,"name":"train-stop","position":{"x":8,"y":0},"station":"Load [item=parameter-2]"},
          {"entity_number":4,"name":"transport-belt","position":{"x":10.5,"y":0.5}}],
         "parameters":[
           {"type":"id","name":"Product","id":"parameter-0","quality-condition":{"quality":"normal","comparator":"="}},
           {"type":"number","number":"3","variable":"x","not-parametrised":true},
           {"type":"id","id":"parameter-1","ingredient-of":"parameter-0"},
           {"type":"number","number":"7","formula":"p1_s * x","dependent":true},
           {"type":"number","number":"9"}],
         "item":"blueprint","version":1}
        """;

    private static Blueprint Parse(string json) => new(JsonNode.Parse(json)!.AsObject());

    private static HeldBlueprint CopyOf(Blueprint b, params int[] numbers) =>
        HeldBlueprint.Copy(b, b.Entities.Where(e => numbers.Contains(e.EntityNumber)), []);

    private static string[] Ids(JsonArray? rows) => rows!.Select(r => r!["id"]?.GetValue<string>() ?? "#" + r!["number"]!.GetValue<string>()).ToArray();

    [TestMethod]
    public void ACopyTakesTheRowsItsSitesNeedAndWhatThoseDependOn()
    {
        var b = Parse(Source);
        CollectionAssert.AreEqual(new[] { "parameter-0", "#3", "parameter-1", "#7" }, Ids(CopyOf(b, 2).Parameters),
            "the chest's parameter-1 and its count 7; 7's formula reads p1 and x; parameter-1 depends on parameter-0");
        CollectionAssert.AreEqual(new[] { "parameter-0" }, Ids(CopyOf(b, 1).Parameters), "9 is held nowhere; 3 is unticked");
        Assert.IsNull(CopyOf(b, 4).Parameters, "a belt needs none");
        var bare = CopyOf(b, 3).Parameters!;
        Assert.AreEqual(1, bare.Count);
        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse("""{"type":"id","id":"parameter-2"}"""), bare[0]), "no row: the bare row the game writes");
    }

    [TestMethod]
    public void TheClipboardStringIsParametrised()
    {
        var b = Parse(Source);
        var json = BlueprintString.Decode(CopyOf(b, 2).Encode())["blueprint"]!.AsObject();
        Assert.AreEqual(4, json["parameters"]!.AsArray().Count);
        var keys = json.Select(p => p.Key).ToList();
        Assert.IsTrue(keys.IndexOf("parameters") == keys.IndexOf("item") - 1, string.Join(",", keys));
    }

    [TestMethod]
    public void PlacingACopyInItsOwnBlueprintChangesNothing()
    {
        var b = Parse(Source);
        var held = CopyOf(b, 1, 2, 3);
        var merge = ParameterMerge.Plan(b.Json, held.Parameters, held.Entities.Select(e => e.Json), held.Schedules, out string? refusal);
        Assert.IsNull(refusal);
        Assert.IsFalse(merge!.Renumbers);
        Assert.IsNull(merge.Rows, "every row is already there");
    }

    [TestMethod]
    public void ACopyIsRenumberedWhereItsNumbersClash()
    {
        var b = Parse(Source);
        var held = CopyOf(b, 1, 2, 3);
        var target = JsonNode.Parse("""
            {"entities":[{"entity_number":1,"name":"fast-inserter","position":{"x":0.5,"y":0.5},"filters":[{"index":1,"name":"parameter-0"}]}],
             "parameters":[{"type":"id","name":"Other","id":"parameter-0"},{"type":"number","number":"1","variable":"x"}],
             "item":"blueprint","version":1}
            """)!.AsObject();
        var merge = ParameterMerge.Plan(target, held.Parameters, held.Entities.Select(e => e.Json), held.Schedules, out _)!;
        Assert.AreEqual(3, merge.Map[0], "0 is the target's own: the lowest number free of the target and the copy");
        Assert.AreEqual(1, merge.Map[1], "1 is free: kept");
        Assert.AreEqual(2, merge.Map[2]);
        Assert.AreEqual("x_2", merge.Renamed["x"]);

        var rows = merge.Rows!;
        CollectionAssert.AreEqual(new[] { "parameter-0", "#1", "parameter-3", "#3", "parameter-1", "#7", "parameter-2" }, Ids(rows));
        Assert.AreEqual("parameter-3", rows[4]!["ingredient-of"]!.GetValue<string>());
        Assert.AreEqual("x_2", rows[3]!["variable"]!.GetValue<string>());
        Assert.AreEqual("p1_s * x_2", rows[5]!["formula"]!.GetValue<string>());

        var machine = merge.Place(held.Entities[0].Json, entity: true);
        Assert.AreEqual("parameter-3", machine["recipe"]!.GetValue<string>());
        Assert.AreEqual("assembling-machine-3", machine["name"]!.GetValue<string>());
        Assert.AreEqual("Load [item=parameter-2]", merge.Place(held.Entities[2].Json, entity: true)["station"]!.GetValue<string>());
        Assert.AreEqual("parameter-0", held.Entities[0].Json["recipe"]!.GetValue<string>(), "the hand keeps its own numbers");
    }

    [TestMethod]
    public void MoreThanTenParametersAreRefused()
    {
        var b = Parse(Source);
        var held = CopyOf(b, 1, 2, 3);
        var full = new JsonObject
        {
            ["parameters"] = new JsonArray(Enumerable.Range(0, 9).Select(n => (JsonNode)new JsonObject { ["type"] = "id", ["name"] = "T" + n, ["id"] = "parameter-" + n }).ToArray()),
        };
        Assert.IsNull(ParameterMerge.Plan(full, held.Parameters, held.Entities.Select(e => e.Json), held.Schedules, out string? refusal));
        Assert.AreEqual(ParameterMerge.TooMany, refusal);
    }

    private static IEnumerable<JsonObject> Plain(JsonNode? node)
    {
        if (node?["blueprint"] is JsonObject b) yield return b;
        if (node?["blueprint_book"]?["blueprints"] is JsonArray slots)
            foreach (var slot in slots)
                foreach (var inner in Plain(slot)) yield return inner;
    }

    /// <summary>The user's library: each parametrised blueprint copied whole goes back into itself unchanged, and into an empty blueprint with its rows.</summary>
    [TestMethod]
    public void EveryParametrisedBlueprintCopiesBackIntoItselfUnchanged()
    {
        const string library = @"C:\My\factorio\blueprints";
        if (!Directory.Exists(library)) Assert.Inconclusive("No library at " + library);
        int count = 0;
        foreach (string path in Directory.EnumerateFiles(library, "*.txt", SearchOption.AllDirectories))
        {
            JsonNode root;
            try { root = BlueprintString.Decode(File.ReadAllText(path).Trim()); }
            catch (FormatException) { continue; }
            foreach (var json in Plain(root))
            {
                if (json["parameters"] is not JsonArray) continue;
                var b = new Blueprint(json);
                var held = HeldBlueprint.Of(b);
                var self = ParameterMerge.Plan(json, held.Parameters, held.Entities.Select(e => e.Json), held.Schedules, out string? refusal);
                Assert.IsNull(refusal, path);
                if (self is null) continue;
                Assert.IsFalse(self.Renumbers, path);
                Assert.IsNull(self.Rows, path + ": " + self.Rows?.ToJsonString());
                var empty = ParameterMerge.Plan(new JsonObject(), held.Parameters, held.Entities.Select(e => e.Json), held.Schedules, out refusal);
                Assert.IsFalse(empty!.Renumbers, path);
                Assert.AreEqual(held.Parameters?.Count ?? 0, empty.Rows?.Count ?? 0, path);
                count++;
            }
        }
        Assert.IsGreaterThan(0, count);
    }

    [TestMethod]
    public void ACopyWithoutParametersPlansNothing()
    {
        var b = Parse(Source);
        var held = CopyOf(b, 4);
        Assert.IsNull(ParameterMerge.Plan(b.Json, held.Parameters, held.Entities.Select(e => e.Json), held.Schedules, out string? refusal));
        Assert.IsNull(refusal);
    }
}
