using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>
/// The equipment grid (docs/vehicles.md §9, stage V3): sizes by quality, the fit rules, and what placing and taking out
/// write to <c>grid</c> and <c>items</c>, against the game's own exports (tools/vehicles-grid, grid-results.txt in
/// game-reference\windows\vehicles).
/// </summary>
[TestClass]
public sealed class VehicleGridTests
{
    private const string Results = @"C:\My\factorio\game-reference\windows\vehicles\grid-results.txt";
    private static Prototypes? _prototypes;
    private static readonly Dictionary<string, JsonObject> Exports = [];
    private static readonly List<string> Notes = [];

    [ClassInitialize]
    public static void Load(TestContext _)
    {
        if (Prototypes.DefaultDumpPath is { } dump) _prototypes = Prototypes.Load(dump);
        if (!File.Exists(Results)) return;
        foreach (var line in File.ReadAllLines(Results))
        {
            var parts = line.Split(' ', 3);
            if (parts[0] == "EXPORT")
                Exports[parts[1]] = (JsonObject)BlueprintString.Decode(parts[2])["blueprint"]!["entities"]![0]!.DeepClone();
            else if (parts[0] == "NOTE") Notes.Add(line);
        }
    }

    private static Prototypes Protos => _prototypes ?? throw new AssertInconclusiveException("No prototype dump.");

    private static JsonObject Export(string name) =>
        Exports.TryGetValue(name, out var e) ? e : throw new AssertInconclusiveException("No game export " + name);

    private static EquipmentGridSize Grid(string vehicle) => Protos.Find(vehicle)?.Car?.Grid ?? throw new AssertFailedException(vehicle + " has no grid");

    private static void Settle(BlueprintEntity e) =>
        EquipmentGrid.SettleItems(e, n => Protos.Equipment(n)?.Item, Protos.EquipmentItems.Contains,
            Protos.Settings.MenuKey, q => Protos.Settings.Quality(q)?.Level);

    private static BlueprintEntity Fresh(string name, string? quality = null)
    {
        var json = new JsonObject { ["entity_number"] = 1, ["name"] = name, ["position"] = new JsonObject { ["x"] = 0, ["y"] = 0 } };
        if (quality is not null) json["quality"] = quality;
        return new BlueprintEntity(json);
    }

    [TestMethod]
    public void GridsGrowWithQualityAsTheGameSays()
    {
        int checkedSizes = 0;
        foreach (var note in Notes.Where(n => n.StartsWith("NOTE size ")))
        {
            // NOTE size tank normal level 0 grid 6x8
            var p = note.Split(' ');
            var wh = p[7].Split('x');
            var size = Grid(p[2]).At(Protos.Settings.Quality(p[3]));
            Assert.AreEqual((int.Parse(wh[0]), int.Parse(wh[1])), size, note);
            checkedSizes++;
        }
        if (checkedSizes == 0) Assert.Inconclusive("No game sizes.");
        Assert.AreEqual(10, checkedSizes);
    }

    [TestMethod]
    public void PlacingInTheGamesOrderWritesTheGamesGridAndItems()
    {
        var game = Export("tank-order");
        var e = Fresh("tank");
        foreach (var p in EquipmentGrid.Pieces(game))
        {
            EquipmentGrid.Place(e, p.Name, p.Quality, p.X, p.Y);
            Settle(e);
        }
        Assert.IsTrue(JsonNode.DeepEquals(game["grid"], e.Json["grid"]), e.Json["grid"]!.ToJsonString());
        Assert.IsTrue(JsonNode.DeepEquals(game["items"], e.Json["items"]), e.Json["items"]!.ToJsonString());
    }

    [TestMethod]
    public void FuelComesBeforeEquipmentAsInTheGame()
    {
        var game = Export("tank-fuel");
        var e = Fresh("tank");
        // The fuel first, as a window edit writes it, then the piece.
        e.Json["items"] = new JsonArray(game["items"]![0]!.DeepClone());
        foreach (var p in EquipmentGrid.Pieces(game)) EquipmentGrid.Place(e, p.Name, p.Quality, p.X, p.Y);
        Settle(e);
        Assert.IsTrue(JsonNode.DeepEquals(game["items"], e.Json["items"]), e.Json["items"]!.ToJsonString());
        // The other way round sorts the same.
        var f = Fresh("tank");
        foreach (var p in EquipmentGrid.Pieces(game)) EquipmentGrid.Place(f, p.Name, p.Quality, p.X, p.Y);
        Settle(f);
        ((JsonArray)f.Json["items"]!).Add(game["items"]![0]!.DeepClone());
        Settle(f);
        Assert.IsTrue(JsonNode.DeepEquals(game["items"], f.Json["items"]), f.Json["items"]!.ToJsonString());
    }

    [TestMethod]
    public void SettlingTheGamesExportsChangesNothing()
    {
        foreach (var name in new[] { "tank-order", "tank-fuel", "tank-ghost-equipment", "spidertron-legendary", "paste-ghost" })
        {
            var game = Export(name);
            var e = new BlueprintEntity((JsonObject)game.DeepClone());
            var items = e.Json["items"];
            Settle(e);
            Assert.IsTrue(JsonNode.DeepEquals(game, e.Json), name);
            Assert.AreSame(items, e.Json["items"], name + ": an unchanged items is left as it was");
        }
    }

    [TestMethod]
    public void TakingOutRecountsAndTheLastTakesGridAndItemsAway()
    {
        var e = new BlueprintEntity((JsonObject)Export("tank-order").DeepClone());
        // Take out one battery (index 1): two become one.
        EquipmentGrid.Remove(e, 1);
        Settle(e);
        var battery = ((JsonArray)e.Json["items"]!).OfType<JsonObject>().Single(i => (string?)i["id"]!["name"] == "battery-equipment");
        Assert.AreEqual(1, (int)battery["items"]!["grid_count"]!);
        while (EquipmentGrid.Pieces(e.Json).Count > 0)
        {
            EquipmentGrid.Remove(e, 0);
            Settle(e);
        }
        Assert.IsNull(e.Json["grid"]);
        Assert.IsNull(e.Json["items"]);
    }

    [TestMethod]
    public void TakingOutKeepsFuelAndOtherItems()
    {
        var e = new BlueprintEntity((JsonObject)Export("tank-fuel").DeepClone());
        EquipmentGrid.Remove(e, 0);
        Settle(e);
        Assert.IsNull(e.Json["grid"]);
        var items = (JsonArray)e.Json["items"]!;
        Assert.AreEqual(1, items.Count);
        Assert.AreEqual("coal", (string?)items[0]!["id"]!["name"]);
    }

    [TestMethod]
    public void EntriesOfOneItemMergeAndMisorderedItemsSort()
    {
        var e = new BlueprintEntity((JsonObject)Export("tank-fuel").DeepClone());
        var items = (JsonArray)e.Json["items"]!;
        var coal = items[0]!;
        items.RemoveAt(0);
        items.Add(coal);
        // A second coal entry in slot 2 and wood after it: merged into the first, wood after coal by menu order.
        items.Add(JsonNode.Parse("""{"id":{"name":"coal"},"items":{"in_inventory":[{"inventory":1,"stack":1,"count":5}]}}"""));
        items.Insert(0, JsonNode.Parse("""{"id":{"name":"wood"},"items":{"in_inventory":[{"inventory":1,"stack":2,"count":5}]}}"""));
        Settle(e);
        var names = ((JsonArray)e.Json["items"]!).Select(i => (string?)i!["id"]!["name"]).ToList();
        CollectionAssert.AreEqual(new[] { "wood", "coal", "solar-panel-equipment" }, names,
            "wood (a[wood]) comes before coal (b[coal]) in raw-resource");
        var places = (JsonArray)e.Json["items"]![1]!["items"]!["in_inventory"]!;
        Assert.AreEqual(2, places.Count);
        Assert.AreEqual(0, (int)places[0]!["stack"]!);
        Assert.AreEqual(1, (int)places[1]!["stack"]!);
    }

    [TestMethod]
    public void QualitiesSortByLevel()
    {
        var e = Fresh("spidertron");
        EquipmentGrid.Place(e, "battery-equipment", "legendary", 0, 0);
        EquipmentGrid.Place(e, "battery-equipment", "uncommon", 1, 0);
        EquipmentGrid.Place(e, "battery-equipment", null, 2, 0);
        Settle(e);
        var qualities = ((JsonArray)e.Json["items"]!).Select(i => (string?)i!["id"]!["quality"]).ToList();
        CollectionAssert.AreEqual(new[] { null, "uncommon", "legendary" }, qualities);
    }

    [TestMethod]
    public void UnknownPiecesCountForNothingAndUnknownItemsGoLast()
    {
        var e = Fresh("tank");
        EquipmentGrid.Place(e, "some-mod-equipment", null, 0, 0);
        EquipmentGrid.Place(e, "battery-equipment", null, 1, 0);
        ((JsonArray?)e.Json["items"] ?? (JsonArray)(e.Json["items"] = new JsonArray()))
            .Add(JsonNode.Parse("""{"id":{"name":"some-mod-equipment"},"items":{"grid_count":1}}"""));
        Settle(e);
        var items = (JsonArray)e.Json["items"]!;
        Assert.AreEqual(2, items.Count);
        Assert.AreEqual("battery-equipment", (string?)items[0]!["id"]!["name"]);
        Assert.AreEqual("some-mod-equipment", (string?)items[1]!["id"]!["name"]);
        Assert.AreEqual(1, (int)items[1]!["items"]!["grid_count"]!, "an item the game data doesn't know keeps its count");
    }

    [TestMethod]
    public void FitRules()
    {
        var grid = Grid("tank");
        var size = grid.At(null);
        Assert.AreEqual((6, 8), size);
        var shield = Protos.Equipment("energy-shield-equipment")!;
        var exo = Protos.Equipment("exoskeleton-equipment")!;
        Assert.AreEqual((2, 2), (shield.Width, shield.Height));
        Assert.AreEqual((2, 4), (exo.Width, exo.Height));
        var none = new HashSet<(int, int)>();
        Assert.IsTrue(grid.Fits(shield, 0, 0, size, none));
        Assert.IsTrue(grid.Fits(shield, 4, 6, size, none));
        Assert.IsFalse(grid.Fits(shield, 5, 0, size, none), "past the right edge");
        Assert.IsFalse(grid.Fits(shield, 0, 7, size, none), "past the bottom");
        Assert.IsFalse(grid.Fits(shield, -1, 0, size, none));
        Assert.IsFalse(grid.Fits(exo, 0, 5, size, none));
        Assert.IsFalse(grid.Fits(shield, 0, 0, size, new HashSet<(int, int)> { (1, 1) }), "over another piece");
        Assert.IsFalse((grid with { Locked = true }).Fits(shield, 0, 0, size, none), "a locked grid takes nothing");
        Assert.IsFalse((grid with { Categories = ["other"] }).Fits(shield, 0, 0, size, none), "a category it doesn't take");
        // A legendary tank's grid takes the shield at its far corner.
        var big = grid.At(Protos.Settings.Quality("legendary"));
        Assert.IsTrue(grid.Fits(shield, big.Width - 2, big.Height - 2, big, none));
    }

    [TestMethod]
    public void AManualShapeCoversOnlyItsPoints()
    {
        var art = new EquipmentArt(3, 2, null) { Categories = ["armor"], Points = [(0, 0), (2, 1)] };
        CollectionAssert.AreEqual(new[] { (0, 0), (2, 1) }, art.Cells().ToArray());
        var grid = Grid("tank");
        Assert.IsTrue(grid.Fits(art, 0, 0, (6, 8), new HashSet<(int, int)> { (1, 0), (0, 1) }), "the shape's gaps are free");
        Assert.IsFalse(grid.Fits(art, 0, 0, (6, 8), new HashSet<(int, int)> { (2, 1) }));
        Assert.AreEqual(6, new EquipmentArt(3, 2, null).Cells().Count());
    }

    [TestMethod]
    public void EquipmentItemsAndPieceItemsComeFromTheGameData()
    {
        Assert.AreEqual("battery-equipment", Protos.Settings.Item("battery-equipment")!.PlacesEquipment);
        Assert.AreEqual("battery-equipment", Protos.Equipment("battery-equipment")!.Item);
        Assert.IsTrue(Protos.EquipmentItems.Contains("solar-panel-equipment"));
        Assert.IsFalse(Protos.EquipmentItems.Contains("coal"));
        Assert.IsNull(Protos.Settings.Item("coal")!.PlacesEquipment);
        CollectionAssert.Contains(Grid("spidertron").Categories.ToList(), "armor");
    }

    [TestMethod]
    public void GhostCursorSelectionOffersTheEquipmentInTheCombatGroup()
    {
        // Ghost cursor selection lists every item by the game's groups (§9.2 1): the equipment is in combat.
        var combat = Protos.Signals.Groups.Single(g => g.Name == "combat");
        var items = combat.Rows.SelectMany(r => r).Where(s => s.Type == "item").Select(s => s.Name).ToHashSet();
        foreach (var name in new[] { "battery-equipment", "solar-panel-equipment", "energy-shield-equipment", "exoskeleton-equipment", "personal-roboport-equipment" })
            Assert.IsTrue(items.Contains(name), name);
    }

    [TestMethod]
    public void TheLegendarySpidertronKeepsAPiecePastTheNormalGrid()
    {
        var game = Export("spidertron-legendary");
        var p = EquipmentGrid.Pieces(game).Single();
        var exo = Protos.Equipment(p.Name)!;
        var grid = Grid("spidertron");
        Assert.IsFalse(grid.Fits(exo, p.X, p.Y, grid.At(null), new HashSet<(int, int)>()), "outside the normal 10×6");
        Assert.IsTrue(grid.Fits(exo, p.X, p.Y, grid.At(Protos.Settings.Quality("legendary")), new HashSet<(int, int)>()));
    }
}
