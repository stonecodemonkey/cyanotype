using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>
/// Makes the pieces of the parameters check in the game (docs/blueprint-parameters.md §8 step 6) and the designer's
/// predictions for them. Runs only when tools/parameters-game-check/run.ps1 sets BPD_PARAMETERS_CHECK to a folder.
/// </summary>
[TestClass]
public sealed class ParametersGameCheck
{
    private sealed class Facts(MachineSettings s) : IParameterFacts
    {
        public IReadOnlyList<(string Type, string Name, double Amount)>? Ingredients(string recipe) => s.IngredientsInGameOrder(recipe);
        public string? DefaultRecipe(string type, string name) => s.DefaultRecipe(type, name);
        public double? CraftingTime(string recipe) => s.Recipe(recipe)?.Energy;
        public int? StackSize(string item) => s.Item(item)?.StackSize;
        public int? RocketCapacity(string item) => s.RocketCapacity(item);
    }

    /// <summary>What the tester picks in the game's prompt, by the slots' names.</summary>
    public static readonly (string Slot, BuildValue? Id, long? Number)[] Picks =
    [
        ("Product", new BuildValue("item", "electronic-circuit", "uncommon"), null),
        ("Count", null, 7),
        ("Other", new BuildValue("item", "iron-gear-wheel"), null),
    ];

    private const string Base = """
        {"entities":[
          {"entity_number":1,"name":"assembling-machine-2","position":{"x":1.5,"y":1.5},"recipe":"iron-gear-wheel"},
          {"entity_number":2,"name":"fast-inserter","position":{"x":3.5,"y":0.5},"use_filters":true,"filters":[{"index":1,"name":"iron-plate","quality":"normal","comparator":"="}]},
          {"entity_number":3,"name":"requester-chest","position":{"x":4.5,"y":0.5},"request_filters":{"sections":[{"index":1,"filters":[
            {"index":1,"name":"iron-plate","quality":"normal","comparator":"=","count":40}]}]}},
          {"entity_number":4,"name":"constant-combinator","position":{"x":5.5,"y":0.5},"control_behavior":{"sections":{"sections":[{"index":1,"filters":[
            {"index":1,"name":"iron-gear-wheel","quality":"normal","comparator":"=","count":100}]}]}}}],
         "label":"Parameters check A","item":"blueprint","version":562949958402048}
        """;

    /// <summary>A: made in the Parametrise window's model, as a user would (§5).</summary>
    private static Format.Blueprint MakeA()
    {
        var history = new EditHistory(new Format.Blueprint(JsonNode.Parse(Base)!.AsObject()));
        var draft = ParameterDraft.Open(history.Blueprint);
        DraftRow Row(string value) => draft.Rows.Single(r => r.Original == value);
        var product = Row("iron-gear-wheel");
        draft.SetTicked(product, true);
        product.Name = "Product";
        var plate = Row("iron-plate");
        draft.SetTicked(plate, true);
        plate.IngredientOf = product.Parameter;
        var count = Row("100");
        draft.SetTicked(count, true);
        count.Name = "Count";
        count.Variable = "x";
        var request = Row("40");
        ParameterDraft.SetFormula(request, true);
        request.Formula = "p1_s / 3 + p0_i2 * x"; // the plate's stack over 3, plus ingredient 2's amount times Count: rounding and order
        draft.Rows.Remove(count);
        draft.Rows.Insert(draft.Rows.IndexOf(request), count);
        Assert.AreEqual(0, draft.Problems().Count, string.Join("; ", draft.Problems().Values));
        history.Apply(draft.Confirm(null, null, out _, out _)!);
        return history.Blueprint;
    }

    /// <summary>B: A copied whole and placed into a blueprint with its own parameter-0 (§7), as placing a copy does.</summary>
    private static Format.Blueprint MakeB(Format.Blueprint a)
    {
        var target = new Format.Blueprint(JsonNode.Parse("""
            {"entities":[{"entity_number":1,"name":"fast-inserter","position":{"x":0.5,"y":-3.5},"use_filters":true,
               "filters":[{"index":1,"name":"parameter-0","quality":"normal","comparator":"="}]}],
             "parameters":[{"type":"id","name":"Other","id":"parameter-0","quality-condition":{"quality":"normal","comparator":"="}}],
             "label":"Parameters check B","item":"blueprint","version":562949958402048}
            """)!.AsObject());
        var history = new EditHistory(target);
        var held = HeldBlueprint.Copy(a, a.Entities, []);
        var merge = ParameterMerge.Plan(target.Json, held.Parameters, held.Entities.Select(e => e.Json), held.Schedules, out string? refusal)!;
        Assert.IsNull(refusal);
        Assert.IsTrue(merge.Renumbers);
        var edits = new List<IEdit>
        {
            new AddEntities(target, new Fragment(held.Entities.Select(e => merge.Place(e.Json, entity: true)).ToList(), held.Wires, held.Schedules, held.Stock)),
            new SetKeys("Parameters", [("parameters", merge.Rows)]),
        };
        history.Apply(new CombinedEdit("Placed", [.. edits]));
        return history.Blueprint;
    }

    private static JsonObject Predict(Format.Blueprint b, IParameterFacts facts)
    {
        var ids = new Dictionary<int, BuildValue>();
        var numbers = new Dictionary<int, long>();
        foreach (var slot in ParameterBuild.Slots(b))
        {
            var pick = Picks.Single(p => p.Slot == slot.Label);
            if (slot.IsNumber) numbers[slot.Row] = pick.Number!.Value;
            else ids[slot.Parameter] = pick.Id!;
        }
        var result = ParameterBuild.Resolve(b, ids, numbers, facts);
        Assert.AreEqual(0, result.Messages.Count, string.Join("; ", result.Messages));
        return result.Blueprint.Json;
    }

    [TestMethod]
    public void MakeTheCheck()
    {
        string? folder = Environment.GetEnvironmentVariable("BPD_PARAMETERS_CHECK");
        if (folder is null) Assert.Inconclusive("Only for tools/parameters-game-check.");
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        var facts = new Facts(Prototypes.Load(dump).Settings);
        var a = MakeA();
        var b = MakeB(a);
        Directory.CreateDirectory(folder);
        string Encode(Format.Blueprint x) => BlueprintString.Encode(new JsonObject { ["blueprint"] = x.Json.DeepClone() });
        File.WriteAllText(Path.Combine(folder, "bp.lua"), $"return {{ a = [==[{Encode(a)}]==], b = [==[{Encode(b)}]==] }}\n");
        var predicted = new JsonObject { ["a"] = Predict(a, facts), ["b"] = Predict(b, facts), ["a_made"] = a.Json.DeepClone(), ["b_made"] = b.Json.DeepClone() };
        File.WriteAllText(Path.Combine(folder, "predicted.json"), predicted.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    }
}
