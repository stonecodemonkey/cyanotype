namespace Blueprint.GameData.Tests;

/// <summary>
/// H and V on one building, against what the game did (2.1, a scenario that flipped every placeable
/// building where it stood and as a one-building blueprint, 2026-12-19). Each case: the building,
/// its direction and mirror before, whether it has a fluid recipe, H or V, and the game's result.
/// </summary>
[TestClass]
public sealed class FlippingTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    [TestMethod]
    [DataRow("inserter", 4, false, false, true, 12, true, DisplayName = "an inserter facing east, H: west, mirrored")]
    [DataRow("inserter", 4, true, false, false, 4, false, DisplayName = "a mirrored inserter facing east, V: east, not mirrored")]
    [DataRow("chemical-plant", 0, false, false, true, 0, true, DisplayName = "a chemical plant, H: mirrored, with or without a recipe")]
    [DataRow("chemical-plant", 0, false, false, false, 8, true, DisplayName = "a chemical plant, V: south, mirrored")]
    [DataRow("oil-refinery", 12, true, true, true, 4, false, DisplayName = "a mirrored refinery facing west, H: east, not mirrored")]
    [DataRow("foundry", 0, false, false, false, 0, false, DisplayName = "a foundry without a recipe doesn't change")]
    [DataRow("foundry", 0, false, true, false, 8, true, DisplayName = "a foundry with a fluid recipe, V: south, mirrored")]
    [DataRow("assembling-machine-2", 0, false, false, false, 0, false, DisplayName = "an assembling machine 2 without a recipe doesn't change")]
    [DataRow("assembling-machine-2", 0, true, true, false, 8, false, DisplayName = "an assembling machine 2 with a recipe, V: south; it doesn't mirror")]
    [DataRow("electric-mining-drill", 4, false, false, true, 12, true, DisplayName = "a drill facing east, H: west, mirrored")]
    [DataRow("pumpjack", 0, false, false, false, 8, true, DisplayName = "a pumpjack, V: south, mirrored")]
    [DataRow("recycler", 8, false, false, true, 8, true, DisplayName = "a recycler facing south, H: mirrored")]
    [DataRow("storage-tank", 0, false, false, true, 4, false, DisplayName = "a storage tank, H: a quarter turn")]
    [DataRow("storage-tank", 4, false, false, false, 0, false, DisplayName = "a storage tank, V: a quarter turn")]
    [DataRow("gate", 0, false, false, false, 0, false, DisplayName = "a gate keeps its axis")]
    [DataRow("steam-engine", 0, false, false, false, 0, false, DisplayName = "a steam engine keeps its axis")]
    [DataRow("pump", 0, false, false, false, 8, false, DisplayName = "a pump, V: south")]
    [DataRow("pump", 0, false, false, true, 0, false, DisplayName = "a pump, H: north")]
    [DataRow("transport-belt", 4, false, false, true, 12, false, DisplayName = "a belt facing east, H: west")]
    [DataRow("pipe-to-ground", 12, false, false, true, 4, false, DisplayName = "a pipe to ground facing west, H: east")]
    [DataRow("straight-rail", 0, false, false, false, 0, false, DisplayName = "a straight rail keeps its axis")]
    [DataRow("rail-ramp", 0, false, false, false, 8, false, DisplayName = "a rail ramp, V: south")]
    [DataRow("iron-chest", 0, false, false, false, 0, false, DisplayName = "a chest doesn't change")]
    [DataRow("stone-furnace", 0, true, false, true, 0, true, DisplayName = "a furnace doesn't change, stray mirror and all")]
    public void FlipsAsTheGameDoes(string name, int direction, bool mirror, bool recipe, bool horizontal, int toDirection, bool toMirror)
    {
        var info = Load().Find(name)!;
        Assert.AreEqual((toDirection, toMirror), Flipping.Flip(info, direction, mirror, recipe, horizontal));
    }

    [TestMethod]
    public void MirroringAndFlippingComeFromTheDump()
    {
        var p = Load();
        foreach (string name in new[] { "inserter", "burner-inserter", "chemical-plant", "oil-refinery", "electric-mining-drill", "pumpjack", "recycler", "foundry" })
            Assert.IsTrue(p.Find(name)!.Mirrors, name + " mirrors");
        foreach (string name in new[] { "assembling-machine-2", "stone-furnace", "pump", "storage-tank", "transport-belt" })
            Assert.IsFalse(p.Find(name)!.Mirrors, name + " doesn't mirror");
        foreach (string name in new[] { "train-stop", "rail-signal", "rail-chain-signal" })
            Assert.IsFalse(p.Find(name)!.Flips, "a blueprint with a " + name + " can't be flipped");
        Assert.IsTrue(p.Find("inserter")!.Flips);
        Assert.IsNotNull(p.Find("recycler")!.FlippedSprites, "the recycler has its own mirrored pictures");
        Assert.IsNotNull(p.Find("pumpjack")!.FlippedSprites);
        Assert.IsNull(p.Find("chemical-plant")!.FlippedSprites, "a chemical plant looks the same mirrored");
    }
}
