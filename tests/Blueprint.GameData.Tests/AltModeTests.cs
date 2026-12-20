namespace Blueprint.GameData.Tests;

/// <summary>
/// Alt mode, against the game's screenshots with <c>show_entity_info</c> (2.1, 2026-12-19): where a
/// building's icons go, and which fluid each connection shows.
/// </summary>
[TestClass]
public sealed class AltModeTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    private static AltIcons Alt(string name) => Load().Find(name)!.Alt!;

    [TestMethod]
    [DataRow("assembling-machine-2", 1.0, 0.0, -0.3)]
    [DataRow("chemical-plant", 1.0, 0.0, -0.3)]
    [DataRow("oil-refinery", 2.0, 0.0, -0.3)]
    [DataRow("fast-inserter", 0.5, 0.0, 0.0)]
    [DataRow("splitter", 0.5, 0.0, 0.0)]
    public void RecipeAndFilterIconsGoWhereTheGameDrawsThem(string name, double scale, double x, double y)
    {
        var alt = Alt(name);
        Assert.AreEqual(scale, alt.Scale, 1e-9);
        Assert.AreEqual(x, alt.ShiftX, 1e-9);
        Assert.AreEqual(y, alt.ShiftY, 1e-9);
    }

    // The game's module icons: half a tile, 0.55 apart, each slot in its place (one module in an
    // assembling machine 3 sits at the left of the row).
    [TestMethod]
    [DataRow("assembling-machine-3", 4, 0, -0.825, 0.7)]
    [DataRow("assembling-machine-3", 4, 3, 0.825, 0.7)]
    [DataRow("electric-mining-drill", 3, 0, -0.55, 0.7)]
    [DataRow("electric-mining-drill", 3, 1, 0.0, 0.7)]
    [DataRow("lab", 2, 0, -0.275, 0.9)]
    public void ModulesSitInTheirSlotsPlaces(string name, int slots, int slot, double x, double y)
    {
        var alt = Alt(name);
        Assert.AreEqual(slots, alt.Slots);
        var row = alt.Rows.Single(r => r.Inventory == AltIcons.ModuleInventory(Load().Find(name)!.Type));
        Assert.AreEqual(0.5, row.Scale, 1e-9);
        var (px, py) = row.Place(slot, slots);
        Assert.AreEqual(x, px, 0.005);
        Assert.AreEqual(y, py, 0.005);
    }

    [TestMethod]
    public void ABeaconShowsItsModulesOnlyInItsPicture() => Assert.IsEmpty(Alt("beacon").Rows);

    [TestMethod]
    [DataRow(0, 0.0, -1.55, 0)]
    [DataRow(4, 1.55, 0.0, 1)]
    [DataRow(8, 0.0, 1.55, 2)]
    public void ADrillsArrowIsWhereItDrops(int direction, double x, double y, int way)
    {
        var (ax, ay, aw) = Alt("electric-mining-drill").ResultArrow(direction)!.Value;
        Assert.AreEqual(x, ax, 0.001);
        Assert.AreEqual(y, ay, 0.001);
        Assert.AreEqual(way, aw);
    }

    [TestMethod]
    public void EachConnectionShowsTheFluidTheGameGivesIt()
    {
        var p = Load();
        // Plastic takes one fluid: both of a chemical plant's inputs show it.
        var plastic = p.FluidsOf("plastic-bar")!;
        Assert.AreEqual("petroleum-gas", plastic.FluidFor('i', 0));
        Assert.AreEqual("petroleum-gas", plastic.FluidFor('i', 1));
        Assert.IsNull(plastic.FluidFor('o', 0));
        // Sulfur: water on the first input, petroleum gas on the second.
        var sulfur = p.FluidsOf("sulfur")!;
        Assert.AreEqual("water", sulfur.FluidFor('i', 0));
        Assert.AreEqual("petroleum-gas", sulfur.FluidFor('i', 1));
        // Basic oil processing names its boxes: crude oil into the refinery's second input only.
        var basic = p.FluidsOf("basic-oil-processing")!;
        Assert.IsNull(basic.FluidFor('i', 0));
        Assert.AreEqual("crude-oil", basic.FluidFor('i', 1));
    }
}
