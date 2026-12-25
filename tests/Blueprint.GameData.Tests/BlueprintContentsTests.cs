using System.Text.Json.Nodes;

namespace Blueprint.GameData.Tests;

/// <summary>
/// Default icons and components (docs/blueprint-setup.md §3.3, §3.5), against the game's own answers: the eight groups
/// of tools/blueprint-setup-session and the ten of tools/blueprint-setup-check (2026-12-25).
/// </summary>
[TestClass]
public sealed class BlueprintContentsTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    private static IEnumerable<string> Many(params (string Name, int Count)[] parts) => parts.SelectMany(p => Enumerable.Repeat(p.Name, p.Count));

    [TestMethod]
    [DataRow("D1", "transport-belt:10,inserter:3,assembling-machine-1:1", "", "transport-belt,assembling-machine-1")]
    [DataRow("D2", "transport-belt:6,inserter:5,wooden-chest:4,small-electric-pole:3,pipe:2,assembling-machine-1:1", "", "assembling-machine-1,transport-belt")]
    [DataRow("D3", "steel-chest:3,wooden-chest:3,iron-chest:3", "", "wooden-chest,iron-chest")]
    [DataRow("D4", "", "concrete:12,stone-path:4", "concrete")]
    [DataRow("D5", "straight-rail:6,locomotive:1", "", "rail")]
    [DataRow("D6", "assembling-machine-2:1,transport-belt:1", "", "assembling-machine-2")]
    [DataRow("D7", "inserter:2", "concrete:20", "inserter")]
    [DataRow("D8", "big-electric-pole:1", "", "big-electric-pole")]
    [DataRow("G1", "transport-belt:1,inserter:1", "", "transport-belt")]
    [DataRow("G2", "straight-rail:4,locomotive:1", "", "rail,locomotive")]
    [DataRow("G3", "assembling-machine-1:1,transport-belt:4", "", "assembling-machine-1,transport-belt")]
    [DataRow("G4", "assembling-machine-1:1,transport-belt:5", "", "assembling-machine-1,transport-belt")]
    [DataRow("G5", "assembling-machine-1:2,transport-belt:9", "", "assembling-machine-1,transport-belt")]
    [DataRow("G6", "curved-rail-a:2,straight-rail:2", "", "rail")]
    [DataRow("G7", "inserter:1", "concrete:200", "inserter")]
    [DataRow("G8", "big-electric-pole:1,inserter:3", "", "big-electric-pole")]
    [DataRow("G9", "big-electric-pole:1,transport-belt:2", "", "big-electric-pole,transport-belt")]
    [DataRow("G10", "transport-belt:3,underground-belt:2", "", "transport-belt,underground-belt")]
    public void DefaultIconsAreTheGames(string group, string entities, string tiles, string expected)
    {
        static (string, int)[] Parse(string text) => text.Length == 0 ? []
            : text.Split(',').Select(p => p.Split(':')).Select(p => (p[0], int.Parse(p[1]))).ToArray();
        var icons = DefaultIcons.For(Many(Parse(entities)), Many(Parse(tiles)), Load());
        Assert.AreEqual(expected, string.Join(",", icons), group);
    }

    [TestMethod]
    public void AnEmptyBlueprintHasNoIcons() => Assert.IsEmpty(DefaultIcons.For([], [], Load()));

    [TestMethod]
    public void ComponentsCountModulesWithTheBuildingsAndTilesAfter()
    {
        // components-modules.png: two speed and two efficiency modules first, then the beacon and the assembler.
        var entities = new[]
        {
            (JsonObject)JsonNode.Parse("""{"name":"assembling-machine-2","items":[{"id":{"name":"speed-module"},"items":{"in_inventory":[{"inventory":4,"stack":0},{"inventory":4,"stack":1}]}}]}""")!,
            (JsonObject)JsonNode.Parse("""{"name":"beacon","items":[{"id":{"name":"efficiency-module"},"items":{"in_inventory":[{"inventory":1,"stack":0},{"inventory":1,"stack":1}]}}]}""")!,
            (JsonObject)JsonNode.Parse("""{"name":"curved-rail-a","quality":"rare"}""")!,
        };
        var list = Components.For(entities, ["concrete", "concrete", "stone-path"], Load());
        var prototypes = Load();
        int curve = prototypes.Items.PlaceCount("curved-rail-a");
        Assert.IsGreaterThan(1, curve, "a curved rail takes several rails");
        var expected = new List<Component>
        {
            new("speed-module", null, 2, false), new("efficiency-module", null, 2, false),
            new("rail", "rare", curve, false), new("beacon", null, 1, false), new("assembling-machine-2", null, 1, false),
            new("concrete", null, 2, true), new("stone-brick", null, 1, true),
        };
        // Equal counts go by item order; check the counts and the groups rather than the game's exact module order.
        CollectionAssert.AreEquivalent(expected, list.ToList());
        Assert.IsTrue(list.Take(5).All(c => !c.Tile) && list.Skip(5).All(c => c.Tile));
        Assert.IsTrue(list.Select(c => c.Count).Take(5).SequenceEqual(list.Select(c => c.Count).Take(5).OrderByDescending(c => c)));
    }
}
