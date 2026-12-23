using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.Format.Tests;

/// <summary>Edits made in the Fields view (docs/mod-support.md §6.3): only the field edited changes.</summary>
[TestClass]
public sealed class FieldEditsTests
{
    // Odd spacing and number forms on purpose: whatever isn't edited must come back exactly as it came in.
    private const string Entity = """
        {"entity_number":1,"name":"ratio-combinator","position":{"x":0.5,"y":1.0},"direction":4,
         "control_behavior":{"arithmetic_conditions":{"second_constant":1e3,"operation":"*"}},
         "tags":{"ratio_source":"-- a\nA = iron / 2\n","alerts":false,"n":5.0,"nested":{"list":[1,2.5,null],"words":["a","b"]}}}
        """;

    private static JsonObject Parse() => JsonNode.Parse(Entity)!.AsObject();

    [TestMethod]
    public void OnlyTagsAreEditable()
    {
        Assert.IsTrue(FieldEdits.Editable(["tags", "ratio_source"]));
        Assert.IsTrue(FieldEdits.Editable(["tags", "nested", "list", 1]));
        Assert.IsFalse(FieldEdits.Editable(["tags"]));
        Assert.IsFalse(FieldEdits.Editable(["control_behavior", "arithmetic_conditions", "operation"]));
        Assert.IsFalse(FieldEdits.Editable(["position", "x"]));
    }

    [TestMethod]
    public void AnEditChangesOnlyItsFieldByteForByte()
    {
        var json = Parse();
        string before = json.ToJsonString();
        Assert.IsTrue(FieldEdits.Set(json, ["tags", "nested", "list", 1], JsonValue.Create(7L)));
        string after = json.ToJsonString();
        // The same text, but for the one value: 1e3 and 5.0 untouched, key order kept.
        Assert.AreEqual(before.Replace("[1,2.5,null]", "[1,7,null]"), after);
        StringAssert.Contains(after, "\"second_constant\":1e3");
        StringAssert.Contains(after, "\"n\":5.0");
    }

    [TestMethod]
    public void SettingAKeyKeepsItsPlace()
    {
        var json = Parse();
        FieldEdits.Set(json, ["tags", "alerts"], JsonValue.Create(true));
        var keys = json["tags"]!.AsObject().Select(p => p.Key).ToList();
        CollectionAssert.AreEqual(new[] { "ratio_source", "alerts", "n", "nested" }, keys);
    }

    [TestMethod]
    [DataRow("5", "5")]
    [DataRow(" -12 ", "-12")]
    [DataRow("2.5", "2.5")]
    [DataRow("5.0", "5")]
    [DataRow("1e3", "1000")]
    public void NumbersAreWrittenAsTheGameWritesThem(string typed, string written)
    {
        Assert.IsTrue(FieldEdits.TryNumber(typed, wholeOnly: false, out var value));
        Assert.AreEqual(written, value!.ToJsonString());
    }

    [TestMethod]
    [DataRow("abc", false)]
    [DataRow("", false)]
    [DataRow("NaN", false)]
    [DataRow("2.5", true)]
    public void NotANumberIsRefused(string typed, bool wholeOnly)
    {
        Assert.IsFalse(FieldEdits.TryNumber(typed, wholeOnly, out _));
    }

    [TestMethod]
    public void TextIsWrittenWithLfOnly() => Assert.AreEqual("a\nb\nc", FieldEdits.Lf("a\r\nb\rc"));

    [TestMethod]
    public void PathsReadAsInATooltip() => Assert.AreEqual("tags.nested.list[2]", FieldEdits.Text(["tags", "nested", "list", 2]));

    [TestMethod]
    public void AMissingParentIsNotCreated()
    {
        var json = Parse();
        string before = json.ToJsonString();
        Assert.IsFalse(FieldEdits.Set(json, ["tags", "nope", "x"], JsonValue.Create(1)));
        Assert.AreEqual(before, json.ToJsonString());
    }

    [TestMethod]
    public void ALearnedFieldTheBuildingLacksMakesTagsOnTheWay()
    {
        var json = JsonNode.Parse("""{"name":"ratio-billboard-medium","position":{"x":0.5,"y":0.5}}""")!.AsObject();
        Assert.IsTrue(FieldEdits.SetCreating(json, ["tags", "ratio_source"], JsonValue.Create("-- a")));
        Assert.IsTrue(FieldEdits.SetCreating(json, ["tags", "deep", "flag"], JsonValue.Create(true)));
        Assert.AreEqual("""{"name":"ratio-billboard-medium","position":{"x":0.5,"y":0.5},"tags":{"ratio_source":"-- a","deep":{"flag":true}}}""", json.ToJsonString());
    }

    [TestMethod]
    public void SetCreatingGoesNowhereElse()
    {
        var json = Parse();
        string before = json.ToJsonString();
        Assert.IsFalse(FieldEdits.SetCreating(json, ["control_behavior", "x"], JsonValue.Create(1)), "only under tags");
        Assert.IsFalse(FieldEdits.SetCreating(json, ["tags", "ratio_source", "x"], JsonValue.Create(1)), "text is in the way");
        Assert.IsFalse(FieldEdits.SetCreating(json, ["tags", "nested", "list", 9], JsonValue.Create(1)), "no such item");
        Assert.AreEqual(before, json.ToJsonString());
    }
}
