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

    private const string StarterHub = """{"entity_number":1,"name":"space-platform-hub","position":{"x":0,"y":0},"request_filters":{"sections":[{"index":1},{"index":2,"active":false}],"request_from_buffers":true},"request_missing_construction_materials":true,"providing_to_other_platforms":false}""";

    [TestMethod]
    public void AnOrbitalRequestWritesItsPayloadPlanetAndSourceAsTheGameDoes()
    {
        var e = Json(StarterHub);
        // The planet, the default source, isn't written; a payload is written while ticked (m4-design-space §6 B2).
        Requests.SetFilter(e, 0, 1, "iron-plate", "normal", "=", 400, 800, "nauvis", new OrbitalFields(100, "vulcanus", "planet"));
        Assert.AreEqual("""{"index":1,"name":"iron-plate","quality":"normal","comparator":"=","count":400,"max_count":800,"minimum_delivery_count":100,"import_from":"vulcanus"}""",
            Requests.FiltersOf(e, 0)![0]!.ToJsonString());
        Requests.SetFilter(e, 0, 1, "iron-plate", "normal", "=", 400, 800, "nauvis", new OrbitalFields(null, "vulcanus", "platforms"));
        Assert.AreEqual("""{"index":1,"name":"iron-plate","quality":"normal","comparator":"=","count":400,"max_count":800,"import_from":"vulcanus","request_from":"platforms"}""",
            Requests.FiltersOf(e, 0)![0]!.ToJsonString());
        var read = RequestFilter.Read(Requests.FiltersOf(e, 0)![0]);
        Assert.AreEqual("platforms", read!.RequestFrom);
        Assert.IsNull(read.MinimumDelivery);
    }

    [TestMethod]
    public void TheSameOrbitalRequestAgainWritesNothing()
    {
        var e = Json(StarterHub);
        Requests.SetFilter(e, 1, 3, "rocket-fuel", "rare", "=", 50, null, "nauvis", new OrbitalFields(10, "nauvis", "all"));
        string before = e.ToJsonString();
        Requests.SetFilter(e, 1, 3, "rocket-fuel", "rare", "=", 50, null, "nauvis", new OrbitalFields(10, "nauvis", "all"));
        Assert.AreEqual(before, e.ToJsonString());
        // The second section stays inactive, as the starter pack wrote it.
        Assert.IsFalse(Requests.Read(e)[1].Active);
    }

    // ---- Joining a group (docs/world-export.md §2) ----

    private static JsonObject InKit(string item) => Json(
        """{"name":"requester-chest","request_filters":{"sections":[{"index":1,"filters":[{"index":1,"name":"ITEM","count":1}],"group":"kit"}]}}""".Replace("ITEM", item));

    [TestMethod]
    public void JoiningAGroupTakesTheBlueprintsRequestsBeforeTheSaves()
    {
        var save = JsonNode.Parse("""[{"index":1,"name":"steel-plate","count":9}]""")!.AsArray();
        var (other, mine) = (InKit("coal"), Json("""{"name":"requester-chest"}"""));
        Assert.AreEqual("coal", Requests.JoinFilters([other, mine], mine, 0, "kit", save)![0]!["name"]!.GetValue<string>());
        Assert.AreEqual(save.ToJsonString(), Requests.JoinFilters([mine], mine, 0, "kit", save)!.ToJsonString());
        Assert.AreNotSame(save, Requests.JoinFilters([mine], mine, 0, "kit", save));
        // An empty group clears the section's requests; a new one, or none, keeps them.
        Assert.IsEmpty(Requests.JoinFilters([mine], mine, 0, "kit", [])!);
        Assert.IsNull(Requests.JoinFilters([mine], mine, 0, "new"));
        Assert.IsNull(Requests.JoinFilters([mine], mine, 0, null, save));
    }

    [TestMethod]
    public void NamingTheGroupASectionIsInAlreadyTakesNothingFromTheSave()
    {
        var mine = InKit("coal");
        Assert.IsNull(Requests.JoinFilters([mine], mine, 0, "kit", JsonNode.Parse("""[{"index":1,"name":"steel-plate","count":9}]""")!.AsArray()));
    }
}
