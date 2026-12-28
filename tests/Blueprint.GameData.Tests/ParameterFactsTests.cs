using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>What the parametrised build reads from the game data (docs/blueprint-parameters.md §6.2, §6.3), checked against §9.</summary>
[TestClass]
public sealed class ParameterFactsTests
{
    private static Prototypes? _prototypes;

    private static MachineSettings Settings()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return (_prototypes ??= Prototypes.Load(dump)).Settings;
    }

    private static string[] Order(string recipe) => Settings().IngredientsInGameOrder(recipe)!.Select(i => i.Name).ToArray();

    [TestMethod]
    public void IngredientsComeInTheGamesOrderItemsThenFluids()
    {
        // What the game's build gave in §9 Q2, neither in the data's order.
        CollectionAssert.AreEqual(new[] { "sulfur", "advanced-circuit", "engine-unit" }, Order("chemical-science-pack"));
        CollectionAssert.AreEqual(new[] { "electronic-circuit", "engine-unit", "lubricant" }, Order("electric-engine-unit"));
        var amounts = Settings().IngredientsInGameOrder("chemical-science-pack")!.Select(i => i.Amount).ToArray();
        CollectionAssert.AreEqual(new[] { 1.0, 3, 2 }, amounts, "each amount travels with its ingredient");
        Assert.IsNull(Settings().IngredientsInGameOrder("no-such-recipe"));
    }

    [TestMethod]
    public void AnItemsRecipeIsItsOwnNameElseTheFirstThatIsntRecycling()
    {
        var s = Settings();
        Assert.AreEqual("iron-gear-wheel", s.DefaultRecipe("item", "iron-gear-wheel"));
        Assert.AreEqual("basic-oil-processing", s.DefaultRecipe("fluid", "petroleum-gas"), "no recipe of its name: the first making it");
        Assert.AreEqual("iron-plate", s.DefaultRecipe("item", "iron-plate"), "not iron-plate-recycling");
        Assert.IsNull(s.DefaultRecipe("item", "no-such-item"));
    }

    [TestMethod]
    public void RocketCapacityIsTheLiftOverAnExplicitWeight()
    {
        var s = Settings();
        Assert.AreEqual(1_000_000, s.RocketLiftWeight);
        Assert.AreEqual(4000, s.RocketCapacity("copper-cable"), "weight 250");
        Assert.IsNull(s.RocketCapacity("iron-gear-wheel"), "no explicit weight: not worked out (§6.3)");
        Assert.IsNull(s.RocketCapacity("no-such-item"));
    }

    private sealed class Facts(MachineSettings s) : IParameterFacts
    {
        public IReadOnlyList<(string Type, string Name, double Amount)>? Ingredients(string recipe) => s.IngredientsInGameOrder(recipe);
        public string? DefaultRecipe(string type, string name) => s.DefaultRecipe(type, name);
        public double? CraftingTime(string recipe) => s.Recipe(recipe)?.Energy;
        public int? StackSize(string item) => s.Item(item)?.StackSize;
        public int? RocketCapacity(string item) => s.RocketCapacity(item);
    }

    private static IEnumerable<JsonObject> Plain(JsonNode? node)
    {
        if (node?["blueprint"] is JsonObject b) yield return b;
        if (node?["blueprint_book"]?["blueprints"] is JsonArray slots)
            foreach (var slot in slots)
                foreach (var inner in Plain(slot)) yield return inner;
    }

    /// <summary>
    /// Every parametrised blueprint in the user's library, however many it holds now: each built with a value in every slot works out without
    /// failing, and every placeholder left is one the build says it couldn't resolve.
    /// </summary>
    [TestMethod]
    public void EveryParametrisedBlueprintInTheLibraryBuilds()
    {
        const string library = @"C:\My\factorio\blueprints";
        if (!Directory.Exists(library)) Assert.Inconclusive("No library at " + library);
        var facts = new Facts(Settings());
        int built = 0;
        foreach (string path in Directory.EnumerateFiles(library, "*.txt", SearchOption.AllDirectories))
        {
            JsonNode root;
            try { root = BlueprintString.Decode(File.ReadAllText(path).Trim()); }
            catch (FormatException) { continue; }
            foreach (var json in Plain(root))
            {
                if (json["parameters"] is not JsonArray) continue;
                var blueprint = new Format.Blueprint(json);
                var ids = new Dictionary<int, BuildValue>();
                foreach (var slot in ParameterBuild.Slots(blueprint).Where(s => !s.IsNumber))
                    ids[slot.Parameter] = slot.Sites.Count > 0 && slot.Sites.All(x => x.Kind == SiteKind.Recipe)
                        ? new BuildValue("recipe", "iron-gear-wheel") : new BuildValue("item", "electric-engine-unit");
                var result = ParameterBuild.Resolve(blueprint, ids, new Dictionary<int, long>(), facts);
                foreach (var site in ParameterSites.Collect(result.Blueprint))
                    if (Parameters.PlaceholderNumber(site.Name) is int p and >= 0)
                        Assert.IsTrue(result.Unresolved.Contains(p), $"{path}: parameter-{p} left in {site.Context} but not reported");
                built++;
            }
        }
        if (built == 0) Assert.Inconclusive("No parametrised blueprints in " + library);
    }
}
