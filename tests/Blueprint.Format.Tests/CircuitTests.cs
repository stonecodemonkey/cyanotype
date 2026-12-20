using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Blueprint.Format.Tests;

/// <summary>
/// Signals, conditions, networks and the logistic condition, written as the game's own export writes them
/// (2.1, 2026-12-20: each set by script on an inserter, a lamp, a chest, a belt and a drill, then exported).
/// </summary>
[TestClass]
public sealed class CircuitTests
{
    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static BlueprintEntity Inserter() =>
        new((JsonObject)JsonNode.Parse("""{"entity_number":1,"name":"inserter","position":{"x":0.5,"y":0.5},"direction":4}""")!);

    private static string Cb(BlueprintEntity e) => e.Json["control_behavior"]?.ToJsonString(Plain) ?? "none";

    private static readonly SignalId Iron = new("item", "iron-plate");

    [TestMethod]
    public void ASignalLeavesOutTheItemTypeAndNormalQuality()
    {
        Assert.AreEqual("""{"name":"iron-plate"}""", Iron.ToJson().ToJsonString());
        Assert.AreEqual("""{"name":"iron-plate","quality":"rare"}""", (Iron with { Quality = "rare" }).ToJson().ToJsonString());
        Assert.AreEqual("""{"type":"virtual","name":"signal-A"}""", new SignalId("virtual", "signal-A").ToJson().ToJsonString());
        Assert.AreEqual(Iron, SignalId.Read(JsonNode.Parse("""{"name":"iron-plate"}""")));
    }

    [TestMethod]
    public void AConditionIsWrittenAsTheGameWritesIt()
    {
        var e = Inserter();
        ControlBehavior.SetCondition(e, new Condition(Iron, "<", null, 0));
        Assert.AreEqual("""{"circuit_condition":{"first_signal":{"name":"iron-plate"},"constant":0,"comparator":"<"}}""", Cb(e)); // 0 too
        ControlBehavior.SetCondition(e, new Condition(new SignalId("virtual", "signal-A"), ">", new SignalId("fluid", "water"), 9));
        Assert.AreEqual("""{"circuit_condition":{"first_signal":{"type":"virtual","name":"signal-A"},"second_signal":{"type":"fluid","name":"water"},"comparator":">"}}""", Cb(e)); // a second signal drops the constant
        ControlBehavior.SetCondition(e, Condition.Empty);
        Assert.AreEqual("none", Cb(e)); // nothing to write: control_behavior goes with it
    }

    [TestMethod]
    public void ComparatorsAreTheGamesCharacters()
    {
        CollectionAssert.AreEqual(new[] { ">", "<", "=", "≥", "≤", "≠" }, Condition.Comparators); // the game's list, in its order
        Assert.AreEqual("≥", Condition.Read(JsonNode.Parse("""{"comparator":">="}""")).Comparator);
        Assert.AreEqual("<", Condition.Read(JsonNode.Parse("""{"first_signal":{"name":"iron-plate"}}""")).Comparator);
    }

    [TestMethod]
    public void EnableIfIsWrittenOnlyWhenOnAndGoesWhereTheGameWritesIt()
    {
        var e = Inserter();
        e.Quality = "rare";
        ControlBehavior.SetBool(e, ControlBehavior.EnableKey("inserter"), true);
        ControlBehavior.SetCondition(e, new Condition(Iron, ">", null, 5));
        Assert.AreEqual("""{"entity_number":1,"name":"inserter","position":{"x":0.5,"y":0.5},"direction":4,"control_behavior":{"circuit_enabled":true,"circuit_condition":{"first_signal":{"name":"iron-plate"},"constant":5,"comparator":">"}},"quality":"rare"}""",
            e.Json.ToJsonString(Plain));
        ControlBehavior.SetBool(e, "circuit_enabled", false);
        Assert.AreEqual("""{"circuit_condition":{"first_signal":{"name":"iron-plate"},"constant":5,"comparator":">"}}""", Cb(e)); // the condition stays, as in the game
        Assert.AreEqual("circuit_condition_enabled", ControlBehavior.EnableKey("logistic-container"));
    }

    [TestMethod]
    public void NetworksAreWrittenFirstAndOnlyWhenNotBoth()
    {
        var e = Inserter();
        ControlBehavior.SetBool(e, "circuit_enabled", true);
        ControlBehavior.SetNetworks(e, "input_networks", new Networks(true, false));
        Assert.AreEqual("""{"input_networks":{"red":true,"green":false},"circuit_enabled":true}""", Cb(e));
        ControlBehavior.SetNetworks(e, "output_networks", new Networks(false, true));
        Assert.AreEqual("""{"input_networks":{"red":true,"green":false},"output_networks":{"red":false,"green":true},"circuit_enabled":true}""", Cb(e));
        Assert.AreEqual(new Networks(false, true), ControlBehavior.GetNetworks(e, "output_networks"));
        ControlBehavior.SetNetworks(e, "input_networks", Networks.Both);
        ControlBehavior.SetNetworks(e, "output_networks", Networks.Both);
        Assert.AreEqual("""{"circuit_enabled":true}""", Cb(e));
        Assert.AreEqual(Networks.Both, ControlBehavior.GetNetworks(e, "input_networks"));
    }

    [TestMethod]
    public void TheLogisticConditionStaysWhenConnectIsOff()
    {
        var e = Inserter();
        ControlBehavior.SetBool(e, "connect_to_logistic_network", true);
        ControlBehavior.SetCondition(e, new Condition(Iron, ">", null, 100), "logistic_condition");
        Assert.AreEqual("""{"connect_to_logistic_network":true,"logistic_condition":{"first_signal":{"name":"iron-plate"},"constant":100,"comparator":">"}}""", Cb(e));
        ControlBehavior.SetBool(e, "connect_to_logistic_network", false);
        Assert.AreEqual("""{"logistic_condition":{"first_signal":{"name":"iron-plate"},"constant":100,"comparator":">"}}""", Cb(e));
    }

    [TestMethod]
    public void AWireIsTakenAwayEitherWayRoundAndUndoPutsItBack()
    {
        var blueprint = new Blueprint((JsonObject)JsonNode.Parse("""{"item":"blueprint","entities":[],"wires":[[1,5,2,5],[2,1,3,1],[1,2,2,2]]}""")!);
        var remove = new RemoveWires([new BlueprintWire(3, 1, 2, 1)]);   // listed as [2,1,3,1]
        remove.Do(blueprint);
        Assert.AreEqual("[[1,5,2,5],[1,2,2,2]]", blueprint.Json["wires"]!.ToJsonString());
        remove.Undo(blueprint);
        Assert.AreEqual("[[1,5,2,5],[2,1,3,1],[1,2,2,2]]", blueprint.Json["wires"]!.ToJsonString());
    }

    [TestMethod]
    public void FieldsTheDesignerDoesntKnowAreKept()
    {
        var e = new BlueprintEntity((JsonObject)JsonNode.Parse("""{"entity_number":1,"name":"small-lamp","position":{"x":0.5,"y":0.5},"control_behavior":{"use_colors":true,"rgb_signal":{"type":"virtual","name":"signal-white"}}}""")!);
        ControlBehavior.SetBool(e, "circuit_enabled", true);
        ControlBehavior.SetBool(e, "circuit_enabled", false);
        Assert.AreEqual("""{"use_colors":true,"rgb_signal":{"type":"virtual","name":"signal-white"}}""", Cb(e));
    }
}
