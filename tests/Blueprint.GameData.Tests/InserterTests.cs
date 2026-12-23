namespace Blueprint.GameData.Tests;

/// <summary>
/// Inserters at rest, against the game (2.1, 2026-12-19): where each new inserter's hand rests
/// (<c>held_stack_position</c>) and where its arm's elbow and hand fell in the game's screenshots.
/// </summary>
[TestClass]
public sealed class InserterTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    private static InserterArt Art(string name) => Load().Find(name)!.Inserter!;

    /// <summary>The game's export with every inserter at its slider's end (the user, 2026-12-23).</summary>
    [TestMethod]
    [DataRow("inserter", 4)]
    [DataRow("long-handed-inserter", 4)]
    [DataRow("fast-inserter", 4)]
    [DataRow("bulk-inserter", 12)]
    [DataRow("stack-inserter", 16)]
    public void TheHandSizeSliderEndsWhereTheGamesDoes(string name, int max) => Assert.AreEqual(max, Art(name).MaxHandSize);

    [TestMethod]
    [DataRow("inserter", 0, 0.0, -0.7)]
    [DataRow("inserter", 4, 0.7, 0.0)]
    [DataRow("burner-inserter", 8, 0.0, 0.7)]
    [DataRow("fast-inserter", 12, -0.7, 0.0)]
    [DataRow("long-handed-inserter", 0, 0.0, -1.7)]
    [DataRow("long-handed-inserter", 8, 0.0, 1.7)]
    [DataRow("bulk-inserter", 4, 0.85, 0.0)]
    [DataRow("stack-inserter", 12, -0.85, 0.0)]
    public void ANewInsertersHandRestsTowardsItsPickup(string name, int direction, double x, double y)
    {
        var (hx, hy) = Art(name).Hand(direction, mirror: false);
        Assert.AreEqual(x, hx, 0.002);
        Assert.AreEqual(y, hy, 0.002);
        // A mirrored inserter looks the same: the base game's vectors have no sideways part.
        Assert.AreEqual((hx, hy), Art(name).Hand(direction, mirror: true));
    }

    [TestMethod]
    [DataRow("inserter", 0, 0.0, -1.0, 0.0, 1.2)]
    [DataRow("inserter", 4, 1.0, 0.0, -1.2, 0.0)]
    [DataRow("long-handed-inserter", 0, 0.0, -2.0, 0.0, 2.2)]
    [DataRow("bulk-inserter", 8, 0.0, 1.0, 0.0, -1.2)]
    public void PickupAndDropTurnAsTheGamesDo(string name, int direction, double px, double py, double dx, double dy)
    {
        // The game's own pickup_position and drop_position, less the inserter's position.
        var pick = Art(name).Pickup(direction, false);
        var drop = Art(name).Drop(direction, false);
        Assert.AreEqual(px, pick.X, 0.002);
        Assert.AreEqual(py, pick.Y, 0.002);
        Assert.AreEqual(dx, drop.X, 0.002);
        Assert.AreEqual(dy, drop.Y, 0.002);
    }

    [TestMethod]
    [DataRow(0, 2)]
    [DataRow(4, 3)]
    [DataRow(8, 0)]
    [DataRow(12, 1)]
    public void ThePlatformFacesTheDropSide(int direction, int frame)
    {
        var platform = Art("inserter").Layers(direction, false)[0];
        Assert.AreEqual(frame * platform.Width, platform.X);
    }

    /// <summary>A point of a turned, stretched layer, at a fraction of its height from the bottom.</summary>
    private static (double X, double Y) At(SpriteLayer layer, double fraction)
    {
        double a = layer.Angle * Math.PI / 180, along = (fraction - 0.5) * layer.TilesHigh;
        return (layer.ShiftX + Math.Sin(a) * along, layer.ShiftY - Math.Cos(a) * along);
    }

    [TestMethod]
    [DataRow("inserter", 0.349, -0.327, 0.699)]
    [DataRow("bulk-inserter", 0.424, -0.304, 0.848)]
    [DataRow("long-handed-inserter", 0.850, -0.615, 1.699)]
    public void TheElbowRisesOverTheMiddleAsInTheGame(string name, double elbowX, double elbowY, double handX)
    {
        var layers = Art(name).Layers(4, false);
        Assert.AreEqual(3, layers.Count);
        var (arm, hand) = (layers[1], layers[2]);
        var elbow = At(arm, 0.92);
        Assert.AreEqual(elbowX, elbow.X, 0.01);
        Assert.AreEqual(elbowY, elbow.Y, 0.01);
        var start = At(arm, 0.07);
        Assert.AreEqual(0, start.X, 0.01);
        Assert.AreEqual(0, start.Y, 0.01);
        var end = At(hand, 1);
        Assert.AreEqual(handX, end.X, 0.01);
        Assert.AreEqual(0, end.Y, 0.01);
        Assert.IsTrue(arm.Layer > layers[0].Layer, "the arm draws above the buildings around it");
    }

    [TestMethod]
    public void FacingSouthTheArmHidesBehindTheHand()
    {
        // The game's screenshot: the elbow just below the centre (0.021), the long hand reaching down to the pickup.
        var layers = Art("inserter").Layers(8, false);
        var elbow = At(layers[1], 0.92);
        Assert.AreEqual(0.021, elbow.Y, 0.01);
        Assert.AreEqual(0.7, At(layers[2], 1).Y, 0.01);
    }
}
