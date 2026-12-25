using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.Format.Tests;

/// <summary>Item filters read by the API's rules and written as the game writes them (docs/quality-filters.md §4, §5).</summary>
[TestClass]
public sealed class ItemFiltersTests
{
    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static JsonObject Obj(string json) => JsonNode.Parse(json)!.AsObject();

    [TestMethod]
    public void ReadsByTheApisRules()
    {
        Assert.AreEqual(new ItemFilter("iron-plate", "normal", "="), ItemFilters.Read(JsonValue.Create("iron-plate")), "a bare string: normal, =");
        Assert.AreEqual(new ItemFilter("iron-plate", null, null), ItemFilters.Read(Obj("""{"index":1,"name":"iron-plate"}""")), "no quality: any");
        Assert.AreEqual(new ItemFilter("iron-plate", null, null), ItemFilters.Read(Obj("""{"name":"iron-plate","comparator":">"}""")), "no quality: any, whatever the comparator");
        Assert.AreEqual(new ItemFilter("iron-plate", "rare", "="), ItemFilters.Read(Obj("""{"name":"iron-plate","quality":"rare"}""")), "no comparator: =");
        Assert.AreEqual(new ItemFilter(null, "uncommon", "≥"), ItemFilters.Read(Obj("""{"index":1,"quality":"uncommon","comparator":"≥"}""")), "quality only");
        Assert.AreEqual("≥", ItemFilters.Read(Obj("""{"name":"a","quality":"rare","comparator":">="}"""))!.Value.Comparator);
        Assert.AreEqual("≤", ItemFilters.Read(Obj("""{"name":"a","quality":"rare","comparator":"<="}"""))!.Value.Comparator);
        Assert.AreEqual("≠", ItemFilters.Read(Obj("""{"name":"a","quality":"rare","comparator":"!="}"""))!.Value.Comparator);
        Assert.IsNull(ItemFilters.Read(Obj("""{"index":3}""")), "neither item nor quality: no filter");
        Assert.IsNull(ItemFilters.Read(null));
    }

    [TestMethod]
    public void ReadsASparseListByIndex()
    {
        var list = JsonNode.Parse("""[{"index":3,"name":"coal","quality":"normal","comparator":"="},{"index":1,"quality":"rare","comparator":">"},{"index":2}]""");
        var filters = ItemFilters.ReadList(list);
        CollectionAssert.AreEqual(new[] { 1, 3 }, filters.Keys.ToArray());
        Assert.IsTrue(filters[1].QualityOnly);
    }

    [TestMethod]
    public void WritesEachKindsShape()
    {
        var inserter = new JsonArray();
        ItemFilters.SetAt(inserter, 2, ItemFilter.Of("coal", "normal"), ItemFilters.Indexed);
        ItemFilters.SetAt(inserter, 1, ItemFilter.Of(null, "uncommon", "≥"), ItemFilters.Indexed);
        ItemFilters.SetAt(inserter, 3, ItemFilter.Of("stone", null), ItemFilters.Indexed);
        Assert.AreEqual("""[{"index":1,"quality":"uncommon","comparator":"≥"},{"index":2,"name":"coal","quality":"normal","comparator":"="},{"index":3,"name":"stone"}]""",
            inserter.ToJsonString(Plain), "normal and = written; quality only; Any quality writes neither");

        var splitter = new JsonObject();
        ItemFilters.Set(splitter, ItemFilter.Of(null, "normal", ">"), ItemFilters.Single);
        Assert.AreEqual("""{"quality":"normal","comparator":">"}""", splitter.ToJsonString(Plain));
        ItemFilters.Set(splitter, ItemFilter.Of("iron-plate", "rare", ">="), ItemFilters.Single);
        Assert.AreEqual("""{"name":"iron-plate","quality":"rare","comparator":"≥"}""", splitter.ToJsonString(Plain), "an edit writes the symbol");

        var planner = new JsonArray();
        ItemFilters.SetAt(planner, 0, ItemFilter.Of("inserter", null), ItemFilters.Deconstruction);
        ItemFilters.SetAt(planner, 1, ItemFilter.Of("inserter", "rare"), ItemFilters.Deconstruction);
        Assert.AreEqual("""[{"name":"inserter","index":0},{"name":"inserter","quality":"rare","comparator":"=","index":1}]""", planner.ToJsonString(Plain));
        ItemFilters.SetAt(planner, 0, ItemFilter.Of("inserter", "epic", ">"), ItemFilters.Deconstruction);
        Assert.AreEqual("""{"name":"inserter","quality":"epic","comparator":">","index":0}""", planner[0]!.ToJsonString(Plain), "a quality added to {name, index} goes before index");
    }

    [TestMethod]
    public void AnEditKeepsTheFiltersOtherKeysInPlace()
    {
        var list = JsonNode.Parse("""[{"index":1,"type":"item","name":"coal","quality":"rare","comparator":">=","extra":7}]""")!.AsArray();
        ItemFilters.SetAt(list, 1, ItemFilter.Of("stone", null), ItemFilters.Indexed);
        Assert.AreEqual("""[{"index":1,"type":"item","name":"stone","extra":7}]""", list.ToJsonString(Plain));
        ItemFilters.SetAt(list, 1, ItemFilter.Of("stone", "epic", "<"), ItemFilters.Indexed);
        Assert.AreEqual("""[{"index":1,"type":"item","name":"stone","quality":"epic","comparator":"<","extra":7}]""", list.ToJsonString(Plain));
        ItemFilters.SetAt(list, 1, ItemFilter.Of(null, "epic", "<"), ItemFilters.Indexed);
        Assert.AreEqual("""[{"index":1,"type":"item","quality":"epic","comparator":"<","extra":7}]""", list.ToJsonString(Plain));
        ItemFilters.SetAt(list, 1, null, ItemFilters.Indexed);
        Assert.AreEqual("[]", list.ToJsonString(Plain));
    }

    [TestMethod]
    public void TheMarkRule()
    {
        // §5's table.
        Assert.AreEqual(new FilterMarks(null, null, false), ItemFilters.Marks(true, "normal", "="), "= normal: nothing");
        Assert.AreEqual(new FilterMarks(null, "rare", false), ItemFilters.Marks(true, "rare", "="), "= rare: the rare mark");
        Assert.AreEqual(new FilterMarks("≥", "normal", false), ItemFilters.Marks(true, "normal", "≥"), "≥ normal: ≥ and the grey dot");
        Assert.AreEqual(new FilterMarks("≥", "rare", false), ItemFilters.Marks(true, "rare", ">="), "≥ rare");
        Assert.AreEqual(new FilterMarks(null, null, true), ItemFilters.Marks(true, null, null), "Any quality: its own mark alone");
        Assert.AreEqual(new FilterMarks(null, "normal", false), ItemFilters.Marks(false, "normal", "="), "quality only, = normal: the grey dot");
        Assert.AreEqual(new FilterMarks("≥", "rare", false), ItemFilters.Marks(false, "rare", "≥"), "quality only, ≥ rare");
    }

    [TestMethod]
    public void TheUnchangedRule()
    {
        Assert.IsTrue(ItemFilters.Unchanged(null, null));
        Assert.IsFalse(ItemFilters.Unchanged(null, ItemFilter.Of(null, "rare", ">")));
        Assert.IsTrue(ItemFilters.Unchanged(ItemFilter.Of("coal", "rare", ">="), ItemFilter.Of("coal", "rare", "≥")), "ASCII and symbol are the same");
        Assert.IsFalse(ItemFilters.Unchanged(ItemFilter.Of("coal", "rare", "="), ItemFilter.Of("coal", "rare", ">")), "the comparator alone changed");
        Assert.IsFalse(ItemFilters.Unchanged(ItemFilter.Of("coal", "normal"), ItemFilter.Of("coal", null)), "normal is not Any quality");
        Assert.IsTrue(ItemFilters.Unchanged(new ItemFilter("coal", null, null), ItemFilter.Of("coal", null)));
    }

    [TestMethod]
    public void Tooltips()
    {
        static string Pretty(string s) => char.ToUpperInvariant(s[0]) + s[1..].Replace('-', ' ');
        Assert.AreEqual("Iron plate", ItemFilters.Describe(ItemFilter.Of("iron-plate", "normal"), Pretty));
        Assert.AreEqual("Iron plate (rare)", ItemFilters.Describe(ItemFilter.Of("iron-plate", "rare"), Pretty));
        Assert.AreEqual("Iron plate (≥ rare)", ItemFilters.Describe(ItemFilter.Of("iron-plate", "rare", "≥"), Pretty));
        Assert.AreEqual("Iron plate (any quality)", ItemFilters.Describe(ItemFilter.Of("iron-plate", null), Pretty));
        Assert.AreEqual("Any item (≥ rare)", ItemFilters.Describe(ItemFilter.Of(null, "rare", "≥"), Pretty));
        Assert.AreEqual("Any item (normal)", ItemFilters.Describe(ItemFilter.Of(null, "normal"), Pretty));
    }
}
