using System.Text.Json.Nodes;

namespace Blueprint.Format.Tests;

/// <summary>The parametrised build, C3 (docs/blueprint-parameters.md §6), on the shape of the user's upcycler (§9).</summary>
[TestClass]
public sealed class ParameterBuildTests
{
    /// <summary>A few recipes, with the ingredients already in the game's order (GameData tests that order).</summary>
    private sealed class Facts : IParameterFacts
    {
        private static readonly Dictionary<string, (double Time, (string, string, double)[] Ingredients)> Recipes = new()
        {
            ["chemical-science-pack"] = (24, [("item", "sulfur", 1), ("item", "advanced-circuit", 3), ("item", "engine-unit", 2)]),
            ["electric-engine-unit"] = (10, [("item", "electronic-circuit", 2), ("item", "engine-unit", 1), ("fluid", "lubricant", 15)]),
            ["iron-gear-wheel"] = (0.5, [("item", "iron-plate", 2)]),
        };

        public IReadOnlyList<(string Type, string Name, double Amount)>? Ingredients(string recipe) => Recipes.TryGetValue(recipe, out var r) ? r.Ingredients : null;
        public string? DefaultRecipe(string type, string name) => Recipes.ContainsKey(name) ? name : null;
        public double? CraftingTime(string recipe) => Recipes.TryGetValue(recipe, out var r) ? r.Time : null;
        public int? StackSize(string item) => item == "lubricant" ? null : item == "engine-unit" ? 50 : 200;
        public int? RocketCapacity(string item) => item == "iron-gear-wheel" ? 1000 : null;
    }

    private static string Row(int k) =>
        $$"""{"type":"id","id":"parameter-{{k}}","quality-condition":{"quality":"normal","comparator":"="},"ingredient-of":"parameter-0"}""";

    private static string Formula(int k) =>
        $$"""{"type":"number","number":"5","formula":"min(p{{k}}_s, p0_i{{k}}/p0_t*60)","dependent":true}""";

    private static string Request(int k) =>
        $$"""{"index":{{k}},"name":"parameter-{{k}}","quality":"normal","comparator":"=","count":5}""";

    private static readonly string Upcycler = $$$"""
        {"entities":[
          {"entity_number":1,"name":"assembling-machine-3","position":{"x":1.5,"y":1.5},"recipe":"parameter-0"},
          {"entity_number":2,"name":"bulk-inserter","position":{"x":3.5,"y":0.5},"filters":[
            {"index":1,"name":"parameter-1","quality":"normal","comparator":"="},{"index":2,"name":"parameter-2","quality":"normal","comparator":"="},
            {"index":3,"name":"parameter-3","quality":"normal","comparator":"="},{"index":4,"name":"parameter-4","quality":"normal","comparator":"="},
            {"index":5,"name":"parameter-1","quality":"uncommon","comparator":"="}]},
          {"entity_number":3,"name":"requester-chest","position":{"x":4.5,"y":0.5},"request_filters":{"sections":[{"index":1,"filters":[
            {{{Request(1)}}},{{{Request(2)}}},{{{Request(3)}}},{{{Request(4)}}}]}]}}],
         "parameters":[
           {"type":"id","name":"Product to upcycle","id":"parameter-0","quality-condition":{"quality":"normal","comparator":"="}},
           {{{Row(1)}}},{{{Row(2)}}},{{{Row(3)}}},{{{Row(4)}}},
           {{{Formula(1)}}},{{{Formula(2)}}},{{{Formula(3)}}},{{{Formula(4)}}}],
         "item":"blueprint","version":1}
        """;

    private static Blueprint Parse(string json) => new(JsonNode.Parse(json)!.AsObject());

    private static BuildResult Build(string json, string type, string name, string quality = "normal") =>
        ParameterBuild.Resolve(Parse(json), new Dictionary<int, BuildValue> { [0] = new(type, name, quality) }, new Dictionary<int, long>(), new Facts());

    private static JsonObject Entity(BuildResult r, int i) => r.Blueprint.Entities[i].Json;

    private static string[] Names(JsonNode? list) => list!.AsArray().Select(f => f!["name"]!.GetValue<string>()).ToArray();

    [TestMethod]
    public void OnlyIndependentTickedRowsAreAskedFor()
    {
        var slots = ParameterBuild.Slots(Parse(Upcycler));
        Assert.AreEqual(1, slots.Count, "Ingredient of rows and formula rows are worked out, not asked");
        Assert.AreEqual("Product to upcycle", slots[0].Label);
        Assert.AreEqual(0, slots[0].Parameter);
        Assert.AreEqual(1, slots[0].Sites.Count, "the assembler's recipe");

        var numbers = ParameterBuild.Slots(Parse("""
            {"parameters":[{"type":"number","number":"7"},{"type":"number","number":"8","not-parametrised":true},
              {"type":"number","number":"9","formula":"1","dependent":true},{"type":"id","id":"iron-plate","parameter":false}]}
            """));
        Assert.AreEqual(1, numbers.Count, "a ticked number row without a formula");
        Assert.AreEqual(7, numbers[0].Number);
        Assert.AreEqual("7", numbers[0].Label);
    }

    [TestMethod]
    public void IngredientsGoInOrderTheFirstRowsNumberBindsAndAMissingIngredientEmptiesItsSites()
    {
        var r = Build(Upcycler, "item", "chemical-science-pack");
        Assert.AreEqual("chemical-science-pack", Entity(r, 0)["recipe"]!.GetValue<string>(), "an item's recipe in a recipe site");
        CollectionAssert.AreEqual(new[] { "sulfur", "advanced-circuit", "engine-unit", "sulfur" }, Names(Entity(r, 1)["filters"]),
            "parameter-4, a fourth ingredient of three, loses its filter");
        Assert.AreEqual("uncommon", Entity(r, 1)["filters"]![3]!["quality"]!.GetValue<string>(), "a site keeps its own quality");
        var requests = Entity(r, 2)["request_filters"]!["sections"]![0]!["filters"]!;
        CollectionAssert.AreEqual(new[] { "sulfur", "advanced-circuit", "engine-unit" }, Names(requests));
        Assert.IsTrue(requests.AsArray().All(f => f!["count"]!.GetValue<long>() == 2),
            "every 5 takes the first row's 1/24*60 = 2.5, rounded down (§9 Q1, Q3)");
        Assert.IsNull(r.Blueprint.Json["parameters"], "everything resolved: no rows placed");
        Assert.AreEqual(0, r.Unresolved.Count);
        Assert.AreEqual("parameter-0", Parse(Upcycler).Entities[0].Json["recipe"]!.GetValue<string>(), "the blueprint given is untouched");
    }

    [TestMethod]
    public void AFluidGoesIntoRequestsButAnItemOnlySiteKeepsItsPlaceholder()
    {
        var r = Build(Upcycler, "item", "electric-engine-unit");
        CollectionAssert.AreEqual(new[] { "electronic-circuit", "engine-unit", "parameter-3", "electronic-circuit" }, Names(Entity(r, 1)["filters"]));
        var requests = Entity(r, 2)["request_filters"]!["sections"]![0]!["filters"]!.AsArray();
        Assert.AreEqual("lubricant", requests[2]!["name"]!.GetValue<string>());
        Assert.AreEqual("fluid", requests[2]!["type"]!.GetValue<string>());
        Assert.AreEqual(12, requests[0]!["count"]!.GetValue<long>(), "min(200, 2/10*60)");
        Assert.IsTrue(r.Unresolved.Contains(3));
        Assert.IsTrue(r.Messages.Any(m => m.Contains("lubricant")), r.Messages.FirstOrDefault());
        var rows = Parameters.Rows(r.Blueprint.Json);
        CollectionAssert.AreEqual(new[] { "parameter-0", "parameter-3" }, rows.Select(x => x.Id).ToArray(),
            "the placeholder left and the row it depends on stay with what is placed");
    }

    [TestMethod]
    public void APickedQualityGoesToSitesAtNormal()
    {
        var r = Build(Upcycler, "item", "chemical-science-pack", "legendary");
        Assert.AreEqual("legendary", Entity(r, 0)["recipe_quality"]!.GetValue<string>());
        Assert.AreEqual("legendary", Entity(r, 1)["filters"]![0]!["quality"]!.GetValue<string>(), "an ingredient takes its source's quality, as the game's build did");
        Assert.AreEqual("uncommon", Entity(r, 1)["filters"]![3]!["quality"]!.GetValue<string>(), "a site at another quality keeps it");
    }

    [TestMethod]
    public void AnUnchosenSlotKeepsItsPlaceholdersAndItsRows()
    {
        var r = ParameterBuild.Resolve(Parse(Upcycler), new Dictionary<int, BuildValue>(), new Dictionary<int, long>(), new Facts());
        Assert.AreEqual("parameter-0", Entity(r, 0)["recipe"]!.GetValue<string>());
        Assert.AreEqual("parameter-1", Entity(r, 1)["filters"]![0]!["name"]!.GetValue<string>());
        Assert.AreEqual(5, Entity(r, 2)["request_filters"]!["sections"]![0]!["filters"]![0]!["count"]!.GetValue<long>());
        Assert.AreEqual(9, Parameters.Rows(r.Blueprint.Json).Count, "every row waits on parameter-0");
        CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3, 4 }, r.Unresolved.ToArray());
        Assert.AreEqual(0, r.Messages.Count, "waiting for a slot is no failure");
    }

    [TestMethod]
    public void ATypedNumberFeedsAVariableAndAFormulaBelow()
    {
        const string json = """
            {"entities":[{"entity_number":1,"name":"constant-combinator","position":{"x":0.5,"y":0.5},"control_behavior":{"sections":{"sections":[{"index":1,"filters":[
              {"index":1,"name":"iron-plate","quality":"normal","comparator":"=","count":10},
              {"index":2,"name":"copper-plate","quality":"normal","comparator":"=","count":20},
              {"index":3,"name":"parameter-0","quality":"normal","comparator":"=","count":30}]}]}}}],
             "parameters":[
               {"type":"number","number":"10","name":"Count","variable":"x"},
               {"type":"id","id":"parameter-0"},
               {"type":"number","number":"20","formula":"x * 2.75 + p0_r","dependent":true},
               {"type":"number","number":"30","formula":"p0_s","dependent":true}],
             "item":"blueprint","version":1}
            """;
        var slots = ParameterBuild.Slots(Parse(json));
        Assert.AreEqual(2, slots.Count);
        var r = ParameterBuild.Resolve(Parse(json), new Dictionary<int, BuildValue> { [0] = new("item", "iron-gear-wheel") },
            new Dictionary<int, long> { [0] = 4 }, new Facts(), range: _ => (0, 100));
        var f = Entity(r, 0)["control_behavior"]!["sections"]!["sections"]![0]!["filters"]!.AsArray();
        Assert.AreEqual(4, f[0]!["count"]!.GetValue<long>(), "the typed number");
        Assert.AreEqual(100, f[1]!["count"]!.GetValue<long>(), "floor(4*2.75 + 1000) = 1011, clamped to the site's range");
        Assert.AreEqual("iron-gear-wheel", f[2]!["name"]!.GetValue<string>());
        Assert.AreEqual(100, f[2]!["count"]!.GetValue<long>(), "its stack size, 200, clamped");
    }

    [TestMethod]
    public void AFormulaThatCantBeWorkedOutKeepsItsNumberAndSaysSo()
    {
        const string json = """
            {"entities":[{"entity_number":1,"name":"constant-combinator","position":{"x":0.5,"y":0.5},"control_behavior":{"sections":{"sections":[{"index":1,"filters":[
              {"index":1,"name":"parameter-0","quality":"normal","comparator":"=","count":30}]}]}}}],
             "parameters":[{"type":"id","id":"parameter-0"},{"type":"number","number":"30","formula":"p0_r","dependent":true}],
             "item":"blueprint","version":1}
            """;
        var r = ParameterBuild.Resolve(Parse(json), new Dictionary<int, BuildValue> { [0] = new("item", "iron-plate") },
            new Dictionary<int, long>(), new Facts());
        var f = Entity(r, 0)["control_behavior"]!["sections"]!["sections"]![0]!["filters"]![0]!;
        Assert.AreEqual("iron-plate", f["name"]!.GetValue<string>());
        Assert.AreEqual(30, f["count"]!.GetValue<long>());
        Assert.IsTrue(r.Messages.Single().Contains("p0_r"), r.Messages.Single());
    }

    [TestMethod]
    public void APickAfterTheHandTurnedAndMovedKeepsTheTurn()
    {
        var blueprint = Parse(Upcycler);
        var held = HeldBlueprint.Of(blueprint);
        held.KeepParameters(blueprint.Json["parameters"]!.AsArray());
        held.Rotate(0, 0, clockwise: true, e => (e.Direction + 4) % 16);
        held.Move(10, 0);
        var before = held.Entities.Select(e => (e.X, e.Y, e.Direction)).ToList();

        var r = ParameterBuild.Resolve(held.Unresolved()!, new Dictionary<int, BuildValue> { [0] = new("item", "chemical-science-pack") },
            new Dictionary<int, long>(), new Facts());
        held.TakeResolved(r.Blueprint);
        CollectionAssert.AreEqual(before, held.Entities.Select(e => (e.X, e.Y, e.Direction)).ToList(), "the buildings stay where the hand put them");
        Assert.AreEqual("chemical-science-pack", held.Entities[0].Json["recipe"]!.GetValue<string>());

        r = ParameterBuild.Resolve(held.Unresolved()!, new Dictionary<int, BuildValue> { [0] = new("item", "electric-engine-unit") },
            new Dictionary<int, long>(), new Facts());
        held.TakeResolved(r.Blueprint);
        Assert.AreEqual("electric-engine-unit", held.Entities[0].Json["recipe"]!.GetValue<string>(), "a second pick starts again from the placeholders");
    }

    [TestMethod]
    public void ATagTakesItsValueAndAnEmptiedTagGoes()
    {
        const string json = """
            {"entities":[{"entity_number":1,"name":"train-stop","position":{"x":1,"y":1},
              "station":"[item=parameter-0] to [item=parameter-1] [item=parameter-2]"}],
             "parameters":[{"type":"id","id":"parameter-0"},{"type":"id","id":"parameter-1","ingredient-of":"parameter-0"},
               {"type":"id","id":"parameter-2","ingredient-of":"parameter-0"}],
             "item":"blueprint","version":1}
            """;
        var r = Build(json, "item", "iron-gear-wheel", "rare");
        Assert.AreEqual("[item=iron-gear-wheel,quality=rare] to [item=iron-plate,quality=rare] ", Entity(r, 0)["station"]!.GetValue<string>());
    }
}
