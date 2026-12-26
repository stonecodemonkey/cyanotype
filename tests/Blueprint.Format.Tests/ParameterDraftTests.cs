using System.Text.Json.Nodes;

namespace Blueprint.Format.Tests;

/// <summary>The Parametrise window's model, C2 (docs/blueprint-parameters.md §5), and formulas (§6.3).</summary>
[TestClass]
public sealed class ParameterDraftTests
{
    private static EditHistory History(string json) => new(new Blueprint(JsonNode.Parse(json)!.AsObject()));

    private static DraftRow Row(ParameterDraft draft, string value) => draft.Rows.Single(r => r.Original == value);

    private static IEdit Confirm(ParameterDraft draft) => draft.Confirm(null, null, out _, out _)!;

    private const string Combinator = """
        {"entities":[{"entity_number":1,"name":"constant-combinator","position":{"x":0.5,"y":0.5},"control_behavior":{"sections":{"sections":[{"index":1,"filters":[
          {"index":1,"name":"iron-plate","quality":"normal","comparator":"=","count":100},
          {"index":2,"name":"copper-plate","quality":"rare","comparator":"=","count":200},
          {"index":3,"type":"fluid","name":"water","quality":"normal","comparator":"=","count":300}]}]}}},
         {"entity_number":2,"name":"fast-inserter","position":{"x":2.5,"y":0.5},"filters":[{"index":1,"name":"iron-plate","quality":"normal","comparator":"="}]}],
         "item":"blueprint","version":1}
        """;

    private static JsonArray Filters(EditHistory h) => h.Blueprint.Entities[0].Json["control_behavior"]!["sections"]!["sections"]![0]!["filters"]!.AsArray();

    [TestMethod]
    public void TheRowsAreTheValuesFoundInTheirOrder()
    {
        var draft = ParameterDraft.Open(History(Combinator).Blueprint);
        CollectionAssert.AreEqual(new[] { "iron-plate", "100", "copper-plate", "200", "water", "300" }, draft.Rows.Select(r => r.Original).ToArray());
        Assert.AreEqual(2, Row(draft, "iron-plate").Sites.Count, "the combinator's signal and the inserter's filter");
        Assert.AreEqual("fluid", Row(draft, "water").OriginalType);
        Assert.IsNull(draft.Confirm(null, null, out _, out _), "nothing changed: no edit");
    }

    [TestMethod]
    public void ASwapAndAChainComeOutAsMeantInOnePass()
    {
        var h = History(Combinator);
        var draft = ParameterDraft.Open(h.Blueprint);
        Row(draft, "iron-plate").Value = "copper-plate";
        Row(draft, "copper-plate").Value = "iron-plate";
        Row(draft, "100").Value = "200";
        Row(draft, "200").Value = "400";
        h.Apply(Confirm(draft));
        var f = Filters(h);
        Assert.AreEqual("copper-plate", f[0]!["name"]!.GetValue<string>());
        Assert.AreEqual(200, f[0]!["count"]!.GetValue<long>());
        Assert.AreEqual("iron-plate", f[1]!["name"]!.GetValue<string>());
        Assert.AreEqual("rare", f[1]!["quality"]!.GetValue<string>(), "a replace keeps each site's quality");
        Assert.AreEqual(400, f[1]!["count"]!.GetValue<long>());
        Assert.AreEqual("copper-plate", h.Blueprint.Entities[1].Json["filters"]![0]!["name"]!.GetValue<string>());
        Assert.IsNull(h.Blueprint.Json["parameters"], "a global replace writes no rows");

        h.Undo();
        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(Combinator), h.Blueprint.Json), "one step of undo takes it all back");
    }

    [TestMethod]
    public void TickingWritesThePlaceholderInEachSitesOwnTypeAndARow()
    {
        var h = History(Combinator);
        var draft = ParameterDraft.Open(h.Blueprint);
        Assert.IsTrue(draft.SetTicked(Row(draft, "iron-plate"), true));
        Assert.IsTrue(draft.SetTicked(Row(draft, "water"), true));
        Row(draft, "water").Name = "Fluid";
        Assert.AreEqual(1, Row(draft, "water").Parameter, "the lowest free number");
        Assert.IsTrue(draft.SetTicked(Row(draft, "300"), true));
        h.Apply(Confirm(draft));
        var f = Filters(h);
        Assert.AreEqual("""{"index":3,"type":"fluid","name":"parameter-1","quality":"normal","comparator":"=","count":300}""", f[2]!.ToJsonString());
        Assert.AreEqual("parameter-0", h.Blueprint.Entities[1].Json["filters"]![0]!["name"]!.GetValue<string>());
        Assert.AreEqual("""[{"type":"id","id":"parameter-0","quality-condition":{"quality":"normal","comparator":"="}},"""
            + """{"type":"id","name":"Fluid","id":"parameter-1","quality-condition":{"quality":"normal","comparator":"="}},"""
            + """{"type":"number","number":"300"}]""", h.Blueprint.Json["parameters"]!.ToJsonString());
        Assert.AreEqual(h.Blueprint.Json.IndexOf("item") - 1, h.Blueprint.Json.IndexOf("parameters"), "parameters goes before item");
    }

    [TestMethod]
    public void StoredRowsStayAsTheyWereAndAnUnrowedPlaceholderGetsARow()
    {
        const string json = """
            {"entities":[{"entity_number":1,"name":"fast-inserter","position":{"x":0.5,"y":0.5},"filters":[{"index":1,"name":"parameter-0"},{"index":2,"name":"parameter-3"}]},
             {"entity_number":2,"name":"constant-combinator","position":{"x":2.5,"y":0.5},"control_behavior":{"sections":{"sections":[{"index":1,"filters":[
              {"index":1,"name":"coal","quality":"normal","comparator":"=","count":5},{"index":2,"name":"wood","quality":"normal","comparator":"=","count":5}]}]}}}],
             "parameters":[{"type":"id","name":"A","id":"parameter-0","custom":1},{"type":"number","number":"5","formula":"p0_s","dependent":true},{"type":"number","number":"5","formula":"p0_s*2","dependent":true}]}
            """;
        var h = History(json);
        var draft = ParameterDraft.Open(h.Blueprint);
        Assert.AreEqual(2, draft.Rows[1].Sites.Count, "the first row of a number binds all its sites (§4.2)");
        Assert.AreEqual(0, draft.Rows[2].Sites.Count);
        var unrowed = draft.Rows.Single(r => r.Original == "parameter-3");
        Assert.IsTrue(unrowed.Ticked && unrowed.MustWrite);
        h.Apply(Confirm(draft));
        var rows = h.Blueprint.Json["parameters"]!.AsArray();
        Assert.AreEqual("""{"type":"id","name":"A","id":"parameter-0","custom":1}""", rows[0]!.ToJsonString(), "untouched, unknown key and all");
        Assert.AreEqual("""{"type":"id","id":"parameter-3","quality-condition":{"quality":"normal","comparator":"="}}""", rows[3]!.ToJsonString());
    }

    [TestMethod]
    public void UntickingAStoredRowWaitsForAValueAndTicksFollowTheRules()
    {
        const string json = """
            {"entities":[{"entity_number":1,"name":"fast-inserter","position":{"x":0.5,"y":0.5},"filters":[{"index":1,"name":"parameter-0"}]}],
             "parameters":[{"type":"id","name":"A","id":"parameter-0","quality-condition":{"quality":"normal","comparator":"="}}]}
            """;
        var h = History(json);
        var draft = ParameterDraft.Open(h.Blueprint);
        var row = draft.Rows[0];
        draft.SetTicked(row, false);
        Assert.IsTrue(ParameterDraft.NeedsValue(row));
        Assert.IsTrue(draft.Problems().ContainsKey(row), "Confirm waits for a value");
        row.Value = "coal";
        row.ValueType = "item";
        Assert.AreEqual(0, draft.Problems().Count);
        h.Apply(Confirm(draft));
        Assert.AreEqual("coal", h.Blueprint.Entities[0].Json["filters"]![0]!["name"]!.GetValue<string>());
        Assert.AreEqual("""{"type":"id","name":"A","id":"coal","parameter":false}""", h.Blueprint.Json["parameters"]![0]!.ToJsonString());
    }

    [TestMethod]
    public void AllTenTakenRefusesAnEleventh()
    {
        string filters = string.Join(",", Enumerable.Range(0, 11).Select(i => "{\"index\":" + (i + 1) + ",\"name\":\"item-" + i + "\",\"quality\":\"normal\",\"comparator\":\"=\",\"count\":" + (i + 1) + "}"));
        var draft = ParameterDraft.Open(History("{\"entities\":[{\"entity_number\":1,\"name\":\"constant-combinator\",\"position\":{\"x\":0.5,\"y\":0.5},\"control_behavior\":{\"sections\":{\"sections\":[{\"index\":1,\"filters\":[" + filters + "]}]}}}]}").Blueprint);
        var ids = draft.Rows.Where(r => !r.IsNumber).ToList();
        for (int i = 0; i < 10; i++) Assert.IsTrue(draft.SetTicked(ids[i], true));
        Assert.IsFalse(draft.SetTicked(ids[10], true));
    }

    [TestMethod]
    public void ProblemsAreDependenciesAndVariablesBelowAndBadFormulas()
    {
        var draft = ParameterDraft.Open(History(Combinator).Blueprint);
        var iron = Row(draft, "iron-plate");
        var copper = Row(draft, "copper-plate");
        draft.SetTicked(iron, true);
        draft.SetTicked(copper, true);
        iron.IngredientOf = copper.Parameter;
        Assert.AreEqual("Source of dependency isn't above.", draft.Problems()[iron]);
        iron.IngredientOf = null;
        copper.IngredientOf = iron.Parameter;
        Assert.AreEqual(0, draft.Problems().Count);

        var hundred = Row(draft, "100");
        hundred.FormulaOn = true;
        hundred.Formula = "x*2";
        StringAssert.StartsWith(draft.Problems()[hundred], "x is used, but it is not available");
        Row(draft, "300").Variable = "x";
        Assert.IsTrue(draft.Problems().ContainsKey(hundred), "x is defined below");
        hundred.Formula = "p0_s + p0_i2";
        Assert.IsFalse(draft.Problems().ContainsKey(hundred), "built-ins of a ticked row above");
        hundred.Formula = "p1_s";
        Assert.IsTrue(draft.Problems().ContainsKey(hundred), "copper's row, parameter 1, is below");
        hundred.Formula = "2*(";
        Assert.IsTrue(draft.Problems().ContainsKey(hundred));
        Row(draft, "200").Variable = "2a";
        Assert.IsTrue(draft.Problems().ContainsKey(Row(draft, "200")));
    }

    [TestMethod]
    public void AValueASiteCantHoldIsRefusedAndCounted()
    {
        var h = History(Combinator);
        var draft = ParameterDraft.Open(h.Blueprint);
        var iron = Row(draft, "iron-plate");
        iron.Value = "water";
        iron.ValueType = "fluid";
        var edit = draft.Confirm(null, null, out int refused, out string? first);
        h.Apply(edit!);
        Assert.AreEqual(1, refused, "the inserter's filter takes only items");
        StringAssert.Contains(first, "Filter");
        Assert.AreEqual("""{"index":1,"type":"fluid","name":"water","quality":"normal","comparator":"=","count":100}""", Filters(h)[0]!.ToJsonString());
    }

    [TestMethod]
    public void NumbersAreWrittenAsTheGameWritesThemAndRangesRefuse()
    {
        const string json = """
            {"entities":[{"entity_number":1,"name":"decider-combinator","position":{"x":0.5,"y":1},"control_behavior":{"decider_conditions":{
              "conditions":[{"first_signal":{"name":"coal"},"constant":7,"comparator":">"}],"outputs":[{"signal":{"name":"wood"},"copy_count_from_input":false,"constant":9}]}}},
             {"entity_number":2,"name":"train-stop","position":{"x":5,"y":3},"priority":40}]}
            """;
        var h = History(json);
        var draft = ParameterDraft.Open(h.Blueprint);
        Row(draft, "7").Value = "0";
        Row(draft, "9").Value = "1";
        Row(draft, "40").Value = "300";
        h.Apply(draft.Confirm(null, s => s.Key == "priority" ? (0, 255) : null, out int refused, out _)!);
        var cb = h.Blueprint.Entities[0].Json["control_behavior"]!["decider_conditions"]!;
        Assert.IsNull(cb["conditions"]![0]!["constant"], "a decider condition's 0 is left out");
        Assert.IsNull(cb["outputs"]![0]!["constant"], "a decider output's 1 is left out");
        Assert.AreEqual(1, refused);
        Assert.AreEqual(40, h.Blueprint.Entities[1].Json["priority"]!.GetValue<long>());
    }

    [TestMethod]
    public void TagsAndSchedulesAreRewrittenAndUndone()
    {
        const string json = """
            {"entities":[{"entity_number":1,"name":"train-stop","position":{"x":5,"y":3},"station":"[item=coal,quality=rare] and [item=wood]"}],
             "schedules":[{"locomotives":[9],"schedule":{"records":[{"station":"[item=coal] Depot","wait_conditions":[{"type":"time","compare_type":"or","ticks":600}]}]}}]}
            """;
        var h = History(json);
        var draft = ParameterDraft.Open(h.Blueprint);
        var coal = Row(draft, "coal");
        Assert.AreEqual(2, coal.Sites.Count);
        coal.Value = "water";
        coal.ValueType = "fluid";
        Row(draft, "600").Value = "1200";
        h.Apply(Confirm(draft));
        Assert.AreEqual("[fluid=water,quality=rare] and [item=wood]", h.Blueprint.Entities[0].Json["station"]!.GetValue<string>());
        var record = h.Blueprint.Json["schedules"]![0]!["schedule"]!["records"]![0]!;
        Assert.AreEqual("[fluid=water] Depot", record["station"]!.GetValue<string>());
        Assert.AreEqual(1200, record["wait_conditions"]![0]!["ticks"]!.GetValue<long>());
        h.Undo();
        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(json), h.Blueprint.Json));
        h.Redo();
        Assert.AreEqual("[fluid=water] Depot", h.Blueprint.Json["schedules"]![0]!["schedule"]!["records"]![0]!["station"]!.GetValue<string>());
    }

    [TestMethod]
    public void FormulasReadTheGrammarAndRoundDown()
    {
        double? Eval(string text, Func<string, double?>? lookup = null) =>
            MathExpression.Parse(text, out string? error) is { } e ? e.Evaluate(lookup ?? (_ => null)) : throw new AssertFailedException(error ?? text);
        Assert.AreEqual(14, Eval("2+3*4"));
        Assert.AreEqual(512, Eval("2^3^2"), "^ to the right");
        Assert.AreEqual(-2.5, Eval("-x/4", v => v == "x" ? 10 : null));
        Assert.AreEqual(0x2a5f, Eval("0x2a5f"));
        Assert.AreEqual(4.2e-5, Eval("4.2e-5"));
        Assert.AreEqual(0.6, Eval(".6"));
        Assert.AreEqual(3, Eval("max(1, 3, 2)"));
        Assert.AreEqual(1, Eval("min(100,p1_s,p0_i1/p0_t*60)", v => v switch { "p1_s" => 50, "p0_i1" => 1, "p0_t" => 60, _ => null }));
        Assert.AreEqual(-1, Eval("sign(-4) * abs(-1)"));
        Assert.AreEqual(3, Eval("log2(8)"));
        Assert.AreEqual(1240, Eval("want * sign(want) + (p0_s * 40 * wag) * (1 - sign(want))",
            v => v switch { "want" => 0, "p0_s" => 31, "wag" => 1, _ => null }));
        Assert.IsNull(Eval("p0_s + 1"), "a variable with no value gives no result");

        Assert.IsNull(MathExpression.Parse("max(1)", out _));
        Assert.IsNull(MathExpression.Parse("2*(3", out string? err));
        StringAssert.Contains(err, "at");
        CollectionAssert.AreEqual(new[] { "want", "p0_s" }, MathExpression.Parse("want + p0_s * want", out _)!.Variables.ToArray());

        Assert.AreEqual((0, "i", 12), MathExpression.BuiltInParts("p0_i12"));
        Assert.AreEqual((3, "r", 0), MathExpression.BuiltInParts("p3_r"));
        Assert.IsTrue(MathExpression.IsVariableName("my_var2"));
        Assert.IsFalse(MathExpression.IsVariableName("2a") || MathExpression.IsVariableName("a b") || MathExpression.IsVariableName("p0_s") || MathExpression.IsVariableName("max"));

        Assert.AreEqual(2L, MathExpression.Whole(2.5));
        Assert.AreEqual(7L, MathExpression.Whole(7.5));
        Assert.AreEqual(-3L, MathExpression.Whole(-2.5));
        Assert.AreEqual((long)int.MaxValue, MathExpression.Whole(1e12));
        Assert.IsNull(MathExpression.Whole(double.NaN));
    }

    [TestMethod]
    public void AFormulaTicksItsRowAsTheGamesFormulaRowsAllAre()
    {
        var h = History(Combinator);
        var draft = ParameterDraft.Open(h.Blueprint);
        var row = Row(draft, "100");
        ParameterDraft.SetFormula(row, true);
        row.Formula = "2 * 3";
        Assert.IsTrue(row.Ticked);
        h.Apply(Confirm(draft));
        var written = Parameters.Rows(h.Blueprint.Json).Single(r => r.IsNumber);
        Assert.IsTrue(written.Dependent);
        Assert.IsTrue(written.Ticked, "no not-parametrised on a formula row");

        draft = ParameterDraft.Open(h.Blueprint);
        row = draft.Rows.Single(r => r.Stored?.IsNumber == true);
        draft.SetTicked(row, false);
        Assert.IsFalse(row.FormulaOn, "unticking takes the formula off");
    }
}
