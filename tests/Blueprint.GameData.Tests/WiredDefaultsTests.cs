using System.Text.Json.Nodes;

namespace Blueprint.GameData.Tests;

/// <summary>
/// What a building's first red or green wire adds (m4-design principle 6), as the game's own exports wrote it
/// (2026-12-19): each type's fields, and nothing set already overwritten.
/// </summary>
[TestClass]
public sealed class WiredDefaultsTests
{
    private static JsonObject Wired(string type, string name, JsonObject? behavior = null)
    {
        var entity = new JsonObject { ["entity_number"] = 1, ["name"] = name };
        if (behavior is not null) entity["control_behavior"] = behavior;
        WiredDefaults.Apply(entity, type, name);
        return entity;
    }

    [TestMethod]
    public void TheGamesFieldsPerType()
    {
        Assert.AreEqual("""{"stack_control_input_signal":{"type":"virtual","name":"signal-S"}}""",
            Wired("inserter", "fast-inserter")["control_behavior"]!.ToJsonString());
        Assert.AreEqual("""{"circuit_read_hand_contents":false,"circuit_contents_read_mode":0}""",
            Wired("transport-belt", "transport-belt")["control_behavior"]!.ToJsonString());
        Assert.AreEqual("""{"empty_slots_signal":{"type":"virtual","name":"signal-E"}}""",
            Wired("container", "iron-chest")["control_behavior"]!.ToJsonString());
        Assert.AreEqual("""{"empty_slots_signal":{"type":"virtual","name":"signal-E"},"circuit_condition_enabled":false}""",
            Wired("logistic-container", "passive-provider-chest")["control_behavior"]!.ToJsonString());
        Assert.AreEqual(4, ((JsonObject)Wired("lamp", "small-lamp")["control_behavior"]!).Count);
    }

    [TestMethod]
    public void TypesWithNoneAddNothing()
    {
        Assert.IsFalse(Wired("assembling-machine", "assembling-machine-2").ContainsKey("control_behavior"));
    }

    [TestMethod]
    public void WhatIsSetStays()
    {
        var entity = Wired("transport-belt", "transport-belt", new JsonObject { ["circuit_read_hand_contents"] = true });
        Assert.AreEqual("""{"circuit_read_hand_contents":true,"circuit_contents_read_mode":0}""", entity["control_behavior"]!.ToJsonString());
    }
}
