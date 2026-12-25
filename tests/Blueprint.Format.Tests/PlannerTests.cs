using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.Format.Tests;

/// <summary>The deconstruction planner's settings, as the planner export run showed the game writes them (toolbar-design §3).</summary>
[TestClass]
public sealed class PlannerTests
{
    private static JsonObject Fresh() => JsonNode.Parse("""{"settings":null,"item":"deconstruction-planner","version":562954250223620}""")!.AsObject();

    // The game's own export with every setting changed (tools/planner-probe), without its label, description and icons.
    private static JsonObject AllSet() => JsonNode.Parse("""
        {"settings":{"entity_filter_mode":1,"entity_filters":[{"name":"wooden-chest","index":0},{"name":"transport-belt","index":1}],
         "trees_and_rocks_only":true,"tile_filter_mode":1,"tile_selection_mode":3,
         "tile_filters":[{"name":"stone-path","index":0},{"name":"concrete","index":2}]},
         "item":"deconstruction-planner","version":562954250223620}
        """)!.AsObject();

    private static int Level(string quality) => quality switch { "uncommon" => 1, "rare" => 2, "epic" => 3, "legendary" => 5, _ => 0 };

    private static readonly BlueprintTile[] SomeTiles = [new("stone-path", 0, 0), new("concrete", 1, 0), new("refined-concrete", 2, 0)];

    private static (List<string> Entities, List<string> Tiles) Box(DeconstructionSettings s, params (string Name, string Type)[] entities)
    {
        var (e, t) = s.Choose(entities, x => (x.Name, (string?)x.Type, "normal"), SomeTiles, Level);
        return (e.Select(x => x.Name).ToList(), t.Select(x => x.Name).ToList());
    }

    [TestMethod]
    public void ReadsTheGamesSettings()
    {
        var s = DeconstructionSettings.Read(AllSet());
        Assert.IsTrue(s.EntityBlacklist);
        CollectionAssert.AreEquivalent(new[] { "wooden-chest", "transport-belt" }, s.EntityFilters.Values.Select(f => f.Name).ToArray());
        Assert.AreEqual("concrete", s.TileFilters[2]);
        Assert.IsTrue(s.TreesAndRocksOnly);
        Assert.AreEqual(DeconstructionSettings.TileMode.Only, s.Tiles);
        var fresh = DeconstructionSettings.Read(Fresh());
        Assert.IsFalse(fresh.EntityBlacklist);
        Assert.IsEmpty(fresh.EntityFilters);
        Assert.AreEqual(DeconstructionSettings.TileMode.Normal, fresh.Tiles);
    }

    [TestMethod]
    public void AFreshPlannerTakesEveryBuildingAndTilesOnlyWithoutBuildings()
    {
        var s = DeconstructionSettings.Read(Fresh());
        var (entities, tiles) = Box(s, ("inserter", "inserter"), ("iron-chest", "container"));
        CollectionAssert.AreEqual(new[] { "inserter", "iron-chest" }, entities);
        Assert.IsEmpty(tiles, "normal: no tiles with buildings in the box");
        Assert.HasCount(3, Box(s).Tiles, "normal: the tiles when the box has no buildings");
    }

    [TestMethod]
    public void WhitelistAndBlacklistFilterBuildingsAndTiles()
    {
        var planner = Fresh();
        DeconstructionSettings.SetFilter(planner, "entity_filters", 3, "inserter");
        var white = DeconstructionSettings.Read(planner);
        CollectionAssert.AreEqual(new[] { "inserter" }, Box(white, ("inserter", "inserter"), ("iron-chest", "container")).Entities);

        DeconstructionSettings.SetMode(planner, "entity_filter_mode", 1);
        var black = DeconstructionSettings.Read(planner);
        CollectionAssert.AreEqual(new[] { "iron-chest" }, Box(black, ("inserter", "inserter"), ("iron-chest", "container")).Entities);

        DeconstructionSettings.SetFilter(planner, "tile_filters", 0, "concrete");
        DeconstructionSettings.SetMode(planner, "tile_selection_mode", (int)DeconstructionSettings.TileMode.Always);
        var tiles = DeconstructionSettings.Read(planner);
        CollectionAssert.AreEqual(new[] { "concrete" }, Box(tiles, ("inserter", "inserter")).Tiles, "always: tiles with buildings, by the whitelist");
    }

    [TestMethod]
    public void TileModesNeverAndOnly()
    {
        var planner = Fresh();
        DeconstructionSettings.SetMode(planner, "tile_selection_mode", (int)DeconstructionSettings.TileMode.Never);
        Assert.IsEmpty(Box(DeconstructionSettings.Read(planner)).Tiles);
        DeconstructionSettings.SetMode(planner, "tile_selection_mode", (int)DeconstructionSettings.TileMode.Only);
        var only = Box(DeconstructionSettings.Read(planner), ("inserter", "inserter"));
        Assert.IsEmpty(only.Entities);
        Assert.HasCount(3, only.Tiles);
    }

    [TestMethod]
    public void TreesAndRocksOnlyTakesTreesRocksAndPlantsAndNoTiles()
    {
        var planner = Fresh();
        DeconstructionSettings.SetTreesAndRocksOnly(planner, true);
        var (entities, tiles) = Box(DeconstructionSettings.Read(planner), ("inserter", "inserter"), ("yumako-tree", "plant"), ("huge-rock", "simple-entity"));
        CollectionAssert.AreEqual(new[] { "yumako-tree", "huge-rock" }, entities);
        Assert.IsEmpty(tiles);
    }

    [TestMethod]
    public void SettingsAreWrittenAsTheGameWritesThemAndGoBackToNullWhenCleared()
    {
        var planner = Fresh();
        DeconstructionSettings.SetFilter(planner, "entity_filters", 1, "transport-belt");
        DeconstructionSettings.SetFilter(planner, "entity_filters", 0, "wooden-chest");
        DeconstructionSettings.SetMode(planner, "entity_filter_mode", 1);
        Assert.AreEqual("""{"entity_filters":[{"name":"wooden-chest","index":0},{"name":"transport-belt","index":1}],"entity_filter_mode":1}""",
            planner["settings"]!.ToJsonString());
        DeconstructionSettings.SetFilter(planner, "entity_filters", 0, null);
        DeconstructionSettings.SetFilter(planner, "entity_filters", 1, null);
        DeconstructionSettings.SetMode(planner, "entity_filter_mode", 0);
        Assert.IsTrue(JsonNode.DeepEquals(Fresh(), planner), planner.ToJsonString());
    }

    [TestMethod]
    public void ChangeJsonUndoesAndRedoesTheWholeObject()
    {
        var planner = AllSet();
        string before = planner.ToJsonString();
        var history = new EditHistory(new Blueprint(planner));
        history.Apply(new ChangeJson("Cleared a filter", p => DeconstructionSettings.SetFilter(p, "entity_filters", 0, null)));
        string after = planner.ToJsonString();
        Assert.AreNotEqual(before, after);
        history.Undo();
        Assert.AreEqual(before, planner.ToJsonString());
        history.Redo();
        Assert.AreEqual(after, planner.ToJsonString());
    }

    [TestMethod]
    public void EntityFiltersWithAQualityAreWrittenAndHonoured()
    {
        // docs/quality-filters.md §4: {name, index} at Any quality, {name, quality, comparator, index} with one (the game's export).
        var planner = Fresh();
        DeconstructionSettings.SetEntityFilter(planner, 1, ItemFilter.Of("inserter", "rare", "≥"));
        DeconstructionSettings.SetEntityFilter(planner, 0, ItemFilter.Of("iron-chest", null));
        Assert.AreEqual("""[{"name":"iron-chest","index":0},{"name":"inserter","quality":"rare","comparator":"≥","index":1}]""",
            planner["settings"]!["entity_filters"]!.ToJsonString(new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        var white = DeconstructionSettings.Read(planner);
        Assert.IsTrue(white.TakesEntity("inserter", "inserter", "epic", Level), "≥ rare takes epic");
        Assert.IsFalse(white.TakesEntity("inserter", "inserter", "uncommon", Level), "≥ rare leaves uncommon");
        Assert.IsTrue(white.TakesEntity("iron-chest", "container", "legendary", Level), "Any quality takes every quality");
        Assert.IsFalse(white.TakesEntity("wooden-chest", "container", "normal", Level), "not listed");
        DeconstructionSettings.SetMode(planner, "entity_filter_mode", 1);
        var black = DeconstructionSettings.Read(planner);
        Assert.IsFalse(black.TakesEntity("inserter", "inserter", "rare", Level));
        Assert.IsTrue(black.TakesEntity("inserter", "inserter", "normal", Level), "blacklist: normal is not ≥ rare");
        DeconstructionSettings.SetEntityFilter(planner, 0, null);
        DeconstructionSettings.SetEntityFilter(planner, 1, null);
        DeconstructionSettings.SetMode(planner, "entity_filter_mode", 0);
        Assert.IsNull(planner["settings"], "emptied settings go back to null");
    }

    [TestMethod]
    public void AFilterNamingNoBuildingIsKeptAndIgnored()
    {
        var planner = JsonNode.Parse("""{"settings":{"entity_filters":[{"index":0,"quality":"rare","comparator":">"}]},"item":"deconstruction-planner"}""")!.AsObject();
        var s = DeconstructionSettings.Read(planner);
        Assert.IsNull(s.EntityFilters[0].Name);
        Assert.IsTrue(s.TakesEntity("inserter", "inserter", "normal", Level), "ignored: a whitelist with no named filter takes everything");
    }
}
