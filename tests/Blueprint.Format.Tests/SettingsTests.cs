using System.Text.Json.Nodes;

namespace Blueprint.Format.Tests;

/// <summary>A building's recipe and modules, written as the game's own export writes them (2.1, 2026-12-19).</summary>
[TestClass]
public sealed class SettingsTests
{
    private static BlueprintEntity Entity(string json) => new((JsonObject)JsonNode.Parse(json)!);

    [TestMethod]
    public void ARecipeIsWrittenWithItsQualityAndClearedWithIt()
    {
        var e = Entity("""{"entity_number":1,"name":"assembling-machine-2","position":{"x":1.5,"y":1.5},"direction":4}""");
        e.Recipe = "iron-gear-wheel";
        Assert.AreEqual("""{"entity_number":1,"name":"assembling-machine-2","position":{"x":1.5,"y":1.5},"direction":4,"recipe":"iron-gear-wheel","recipe_quality":"normal"}""",
            e.Json.ToJsonString());
        e.RecipeQuality = "uncommon";
        e.Quality = "rare";
        Assert.AreEqual("""{"entity_number":1,"name":"assembling-machine-2","position":{"x":1.5,"y":1.5},"direction":4,"quality":"rare","recipe":"iron-gear-wheel","recipe_quality":"uncommon"}""",
            e.Json.ToJsonString());
        e.Recipe = null;
        Assert.AreEqual("""{"entity_number":1,"name":"assembling-machine-2","position":{"x":1.5,"y":1.5},"direction":4,"quality":"rare"}""", e.Json.ToJsonString());
    }

    [TestMethod]
    public void ModulesAreWrittenAsTheGameWritesThem()
    {
        var e = Entity("""{"entity_number":1,"name":"assembling-machine-3","position":{"x":9.5,"y":1.5},"recipe":"advanced-circuit","recipe_quality":"normal"}""");
        e.SetSlot(4, 2, "productivity-module");
        e.SetSlot(4, 1, "speed-module");
        e.SetSlot(4, 3, "productivity-module");
        e.SetSlot(4, 0, "speed-module");
        // The game's export of the same machine (speed in the first two slots, productivity in the last two) lists
        // speed first; written in another order, the entries keep the order they were made in.
        Assert.AreEqual("""{"entity_number":1,"name":"assembling-machine-3","position":{"x":9.5,"y":1.5},"recipe":"advanced-circuit","recipe_quality":"normal","items":[{"id":{"name":"productivity-module"},"items":{"in_inventory":[{"inventory":4,"stack":2},{"inventory":4,"stack":3}]}},{"id":{"name":"speed-module"},"items":{"in_inventory":[{"inventory":4,"stack":0},{"inventory":4,"stack":1}]}}]}""",
            e.Json.ToJsonString());
        var slots = e.Slots(4);
        Assert.AreEqual(("speed-module", (string?)null), slots[0]);
        Assert.AreEqual(("productivity-module", (string?)null), slots[3]);

        e.SetSlot(4, 2, "speed-module", "legendary"); // replaces what was there
        Assert.AreEqual(("speed-module", (string?)"legendary"), e.Slots(4)[2]);
        foreach (int slot in new[] { 0, 1, 2, 3 }) e.SetSlot(4, slot, null);
        Assert.IsFalse(e.Json.ContainsKey("items"));
    }

    [TestMethod]
    public void OtherInventoriesAreKept()
    {
        var e = Entity("""{"entity_number":1,"name":"x","position":{"x":0,"y":0},"items":[{"id":{"name":"coal"},"items":{"in_inventory":[{"inventory":1,"stack":0,"count":5}]}}]}""");
        e.SetSlot(4, 0, "speed-module");
        e.SetSlot(4, 0, null);
        Assert.AreEqual("""{"entity_number":1,"name":"x","position":{"x":0,"y":0},"items":[{"id":{"name":"coal"},"items":{"in_inventory":[{"inventory":1,"stack":0,"count":5}]}}]}""", e.Json.ToJsonString());
    }
}
