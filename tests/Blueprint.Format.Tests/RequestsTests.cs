using System.Text.Json.Nodes;

namespace Blueprint.Format.Tests;

/// <summary>Logistic sections, written as the game's own exports write them (the user's, 2026-12-23).</summary>
[TestClass]
public sealed class RequestsTests
{
    private static JsonObject Json(string json) => (JsonObject)JsonNode.Parse(json)!;

    private const string NewRequester = """{"entity_number":1,"name":"requester-chest","position":{"x":0.5,"y":0.5},"request_filters":{"sections":[{"index":1}]}}""";

    [TestMethod]
    public void ARequestIsWrittenAsTheGamesWindowWritesIt()
    {
        var e = Json(NewRequester);
        Requests.SetFilter(e, 0, 1, "artificial-yumako-soil", "normal", "=", 100, null, "gleba");
        Requests.SetFilter(e, 0, 2, "ice-platform", "normal", "=", 100, null, "aquilo");
        Assert.AreEqual("""{"sections":[{"index":1,"filters":[{"index":1,"name":"artificial-yumako-soil","quality":"normal","comparator":"=","count":100,"import_from":"gleba"},{"index":2,"name":"ice-platform","quality":"normal","comparator":"=","count":100,"import_from":"aquilo"}]}]}""",
            e["request_filters"]!.ToJsonString());
    }

    [TestMethod]
    public void TheSameRequestAgainWritesNothing()
    {
        // An older request without quality or import_from: confirmed unchanged, it stays as it came.
        var e = Json("""{"name":"requester-chest","request_filters":{"sections":[{"index":1,"filters":[{"index":3,"name":"iron-plate","count":50,"x-mod":7}]}]}}""");
        string before = e.ToJsonString();
        Requests.SetFilter(e, 0, 3, "iron-plate", null, null, 50, null, "nauvis");
        Assert.AreEqual(before, e.ToJsonString());
    }

    [TestMethod]
    public void AnEditedRequestKeepsItsOtherKeysAndItsPlanetWhileTheItemIsTheSame()
    {
        var e = Json("""{"name":"requester-chest","request_filters":{"sections":[{"index":1,"filters":[{"index":1,"name":"iron-plate","quality":"normal","comparator":"=","count":50,"import_from":"vulcanus","x-mod":7}]}]}}""");
        Requests.SetFilter(e, 0, 1, "iron-plate", "rare", "=", 10, 200, "nauvis");
        Assert.AreEqual("""{"index":1,"name":"iron-plate","quality":"rare","comparator":"=","count":10,"max_count":200,"import_from":"vulcanus","x-mod":7}""",
            Requests.FiltersOf(e, 0)![0]!.ToJsonString());
        // A new item takes its own planet.
        Requests.SetFilter(e, 0, 1, "tesla-ammo", "normal", "=", 10, null, "fulgora");
        Assert.AreEqual("""{"index":1,"name":"tesla-ammo","quality":"normal","comparator":"=","count":10,"import_from":"fulgora","x-mod":7}""",
            Requests.FiltersOf(e, 0)![0]!.ToJsonString());
    }

    [TestMethod]
    public void AnyQualityWritesNeitherQualityNorComparator()
    {
        var e = Json(NewRequester);
        Requests.SetFilter(e, 0, 1, "iron-plate", null, null, 0, 100, "nauvis");
        Assert.AreEqual("""{"index":1,"name":"iron-plate","count":0,"max_count":100,"import_from":"nauvis"}""", Requests.FiltersOf(e, 0)![0]!.ToJsonString());
    }

    [TestMethod]
    public void RequestsKeepTheirSlotsInOrder()
    {
        var e = Json(NewRequester);
        Requests.SetFilter(e, 0, 4, "coal", "normal", "=", 1, null, "nauvis");
        Requests.SetFilter(e, 0, 2, "stone", "normal", "=", 1, null, "nauvis");
        var read = Requests.Read(e)[0];
        CollectionAssert.AreEqual(new[] { 2, 4 }, read.Filters.Keys.Order().ToArray());
        Assert.AreEqual(2, Requests.Read(e)[0].Filters.Values.Min(f => f.Index));
        Assert.AreEqual("stone", ((JsonObject)Requests.FiltersOf(e, 0)![0]!)["name"]!.GetValue<string>());
    }

    [TestMethod]
    public void ClearingTheLastRequestLeavesTheEmptySection()
    {
        var e = Json(NewRequester);
        Requests.SetFilter(e, 0, 1, "stone-brick", "normal", "=", 1, null, "nauvis");
        Requests.ClearFilter(e, 0, 1);
        Assert.AreEqual(NewRequester, e.ToJsonString());
    }

    [TestMethod]
    public void SectionsAreAddedAndDeletedAsTheGameNumbersThem()
    {
        var e = Json(NewRequester);
        Requests.AddSection(e);
        Requests.AddSection(e);
        Requests.SetGroup(e, 2, "kit", 1);
        Requests.DeleteSection(e, 0);
        Assert.AreEqual("""{"sections":[{"index":1},{"index":2,"group":"kit"}]}""", e["request_filters"]!.ToJsonString());
        // With every section gone, sections is left out; request_filters keeps what else it holds, or goes.
        Requests.SetFlag(e, "trash_not_requested", true);
        Requests.DeleteSection(e, 0);
        Requests.DeleteSection(e, 0);
        Assert.AreEqual("""{"trash_not_requested":true}""", e["request_filters"]!.ToJsonString());
        Requests.SetFlag(e, "trash_not_requested", false);
        Assert.IsNull(e["request_filters"]);
    }

    [TestMethod]
    public void AnOlderBuildingWithoutSectionsGetsTheFirstOnItsFirstRequest()
    {
        var e = Json("""{"entity_number":1,"name":"roboport","position":{"x":0,"y":0}}""");
        Assert.IsEmpty(Requests.Read(e));
        Requests.SetFilter(e, 0, 1, "construction-robot", "normal", "=", 50, null, "nauvis");
        Assert.AreEqual("""{"sections":[{"index":1,"filters":[{"index":1,"name":"construction-robot","quality":"normal","comparator":"=","count":50,"import_from":"nauvis"}]}]}""",
            e["request_filters"]!.ToJsonString());
    }

    [TestMethod]
    public void GroupMultiplierAndActiveAreWrittenInTheGamesOrderOnlyWhenNotDefault()
    {
        var e = Json(NewRequester);
        Requests.SetActive(e, 0, false);
        Requests.SetFilter(e, 0, 1, "coal", "normal", "=", 5, null, "nauvis");
        Requests.SetGroup(e, 0, "GroupX[item=construction-robot]", 1.5);
        Assert.AreEqual("""{"index":1,"filters":[{"index":1,"name":"coal","quality":"normal","comparator":"=","count":5,"import_from":"nauvis"}],"group":"GroupX[item=construction-robot]","multiplier":1.5,"active":false}""",
            Requests.Sections(e)![0]!.ToJsonString());
        Requests.SetGroup(e, 0, null, 5);
        Requests.SetActive(e, 0, true);
        Assert.AreEqual("""{"index":1,"filters":[{"index":1,"name":"coal","quality":"normal","comparator":"=","count":5,"import_from":"nauvis"}],"multiplier":5}""",
            Requests.Sections(e)![0]!.ToJsonString());
        Assert.AreEqual(5, Requests.Read(e)[0].Multiplier);
    }

    [TestMethod]
    public void GroupsAreCountedAcrossChestsAndConstantCombinators()
    {
        var chest = Json("""{"name":"requester-chest","request_filters":{"sections":[{"index":1,"group":"kit"},{"index":2,"group":"fuel"}]}}""");
        var combinator = Json("""{"name":"constant-combinator","control_behavior":{"sections":{"sections":[{"index":1,"group":"kit"}]}}}""");
        CollectionAssert.AreEqual(new[] { ("kit", 2), ("fuel", 1) }, Requests.Groups([chest, combinator]).ToArray());
        CollectionAssert.AreEqual(new[] { (chest, 0), (combinator, 0) }, Requests.InGroup([chest, combinator], "kit").ToArray());
    }

    [TestMethod]
    public void TheMultiplierShowsAsTheGameShowsIt()
    {
        Assert.AreEqual("5", Requests.MultiplierText(5));
        Assert.AreEqual("1.50", Requests.MultiplierText(1.5));
    }

    [TestMethod]
    public void FlagsAreWrittenOnlyWhenTrue()
    {
        var e = Json(NewRequester);
        Requests.SetFlag(e, "request_from_buffers", true);
        Assert.AreEqual("""{"sections":[{"index":1}],"request_from_buffers":true}""", e["request_filters"]!.ToJsonString());
        Assert.IsTrue(Requests.Flag(e, "request_from_buffers"));
        Requests.SetFlag(e, "request_from_buffers", false);
        Assert.AreEqual(NewRequester, e.ToJsonString());
    }
}
