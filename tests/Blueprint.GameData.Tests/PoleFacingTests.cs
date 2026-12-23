namespace Blueprint.GameData.Tests;

/// <summary>A pole's picture by its copper wires, against the game's screenshots of run 1 (m4-design-step6 §4).</summary>
[TestClass]
public sealed class PoleFacingTests
{
    [DataTestMethod]
    [DataRow(0, 7, 0)]     // shot 4: down the screen
    [DataRow(0, -7, 0)]
    [DataRow(7, 0, 2)]     // shot 3: across
    [DataRow(-7, 0, 2)]
    [DataRow(5, 5, 3)]     // shot 5: down-right
    [DataRow(-5, -5, 3)]
    [DataRow(6, -6, 1)]    // shot 8: up-right
    [DataRow(-6, 6, 1)]
    public void OneWire(double dx, double dy, int picture) =>
        Assert.AreEqual(picture, PoleFacing.Of(0, 0, [(dx, dy)]));

    [TestMethod]
    public void ARowOfPolesFacesAlongIt() => Assert.AreEqual(2, PoleFacing.Of(0, 0, [(-7, 0), (7, 0)]));

    [TestMethod]
    public void NoWiresOrACrossKeepsPictureZero()
    {
        Assert.AreEqual(0, PoleFacing.Of(0, 0, []));
        Assert.AreEqual(0, PoleFacing.Of(0, 0, [(7, 0), (0, 7)]));   // across and down cancel: to check in game
    }
}
