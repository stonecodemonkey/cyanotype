using System.Text.Json.Nodes;

namespace Blueprint.Format.Tests;

/// <summary>
/// Combinator settings read and written back exactly as the game wrote them (its exports in tools/m4-probe-5,
/// 2026-12-23): keys, order and the defaults it leaves out.
/// </summary>
[TestClass]
public sealed class CombinatorTests
{
    [TestMethod]
    [DataRow("""{"second_constant":0,"operation":"*"}""")]
    [DataRow("""{"first_signal":{"type":"virtual","name":"signal-A"},"second_constant":5,"operation":"+","output_signal":{"type":"virtual","name":"signal-B"},"first_signal_networks":{"red":true,"green":false}}""")]
    [DataRow("""{"first_signal":{"type":"virtual","name":"signal-each"},"second_signal":{"type":"virtual","name":"signal-B"},"operation":"%","output_signal":{"type":"virtual","name":"signal-each"},"second_signal_networks":{"red":false,"green":true}}""")]
    [DataRow("""{"first_constant":7,"second_signal":{"type":"virtual","name":"signal-C"},"operation":"<<","output_signal":{"type":"virtual","name":"signal-D"}}""")]
    public void ArithmeticComesBackAsTheGameWroteIt(string json)
    {
        var o = (JsonObject)JsonNode.Parse(json)!;
        var copy = new JsonObject();
        Arithmetic.Read(o).WriteTo(copy);
        Assert.AreEqual(o.ToJsonString(), copy.ToJsonString());
    }

    [TestMethod]
    [DataRow("""{}""")]
    [DataRow("""{"first_signal":{"type":"virtual","name":"signal-A"},"constant":5,"comparator":">","first_signal_networks":{"red":true,"green":false}}""")]
    [DataRow("""{"first_signal":{"type":"virtual","name":"signal-B"},"second_signal":{"type":"virtual","name":"signal-C"},"comparator":"≤","second_signal_networks":{"red":false,"green":true}}""")]
    [DataRow("""{"first_signal":{"type":"virtual","name":"signal-anything"},"comparator":"≠","compare_type":"and"}""")]
    [DataRow("""{"first_signal":{"name":"plastic-bar","quality":"legendary"},"constant":7}""")]
    public void DeciderConditionsComeBackAsTheGameWroteThem(string json)
    {
        var o = (JsonObject)JsonNode.Parse(json)!;
        var copy = new JsonObject();
        DeciderCondition.Read(o).WriteTo(copy);
        Assert.AreEqual(o.ToJsonString(), copy.ToJsonString());
    }

    [TestMethod]
    [DataRow("""{}""")]
    [DataRow("""{"signal":{"type":"virtual","name":"signal-C"},"copy_count_from_input":false,"constant":3}""")]
    [DataRow("""{"signal":{"type":"virtual","name":"signal-D"},"networks":{"red":false,"green":true}}""")]
    [DataRow("""{"signal":{"type":"virtual","name":"signal-E"},"copy_count_from_input":false}""")]
    public void DeciderOutputsComeBackAsTheGameWroteThem(string json)
    {
        var o = (JsonObject)JsonNode.Parse(json)!;
        var copy = new JsonObject();
        DeciderOutput.Read(o).WriteTo(copy);
        Assert.AreEqual(o.ToJsonString(), copy.ToJsonString());
    }

    [TestMethod]
    public void AnEditKeepsKeysTheDesignerDoesntKnowAfterItsOwn()
    {
        var o = (JsonObject)JsonNode.Parse("""{"mod_key":1,"second_constant":0,"operation":"*"}""")!;
        (Arithmetic.Read(o) with { Operation = "+" }).WriteTo(o);
        Assert.AreEqual("""{"second_constant":0,"operation":"+","mod_key":1}""",
            o.ToJsonString(new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    }

    [TestMethod]
    public void AConstantCombinatorsSignalCarriesItsType()
    {
        var e = (JsonObject)JsonNode.Parse("""{"name":"constant-combinator","control_behavior":{"sections":{"sections":[{"index":1}]}}}""")!;
        Requests.SetFilter(e, 0, 2, "signal-A", "normal", "=", -3, null, null, type: "virtual");
        Assert.AreEqual("""{"index":1,"filters":[{"index":2,"type":"virtual","name":"signal-A","quality":"normal","comparator":"=","count":-3}]}""",
            Requests.Sections(e)![0]!.ToJsonString());
        Assert.AreEqual("virtual", Requests.Read(e)[0].Filters[2].Type);
    }
}
