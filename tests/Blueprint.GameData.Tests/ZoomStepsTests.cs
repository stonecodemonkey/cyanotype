namespace Blueprint.GameData.Tests;

/// <summary>The zoom's steps and the wheel's clicks (docs/zoom-steps.md).</summary>
[TestClass]
public sealed class ZoomStepsTests
{
    private const double Max = 256;

    [TestMethod]
    public void TheSpecsStepsOutAndIn()
    {
        double[] expected =
        [
            0.5, 1, 2, 3, 4, 5, 6, 7, 8, 10, 12, 14, 16, 20, 24, 28, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256,
        ];
        var steps = new List<double> { 0.5 };
        while (ZoomSteps.Next(steps[^1], 1, 1, Max) is var next && next != steps[^1]) steps.Add(next);
        CollectionAssert.AreEqual(expected, steps);
    }

    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(1.75)]
    [DataRow(2.0)]
    [DataRow(2.25)]
    public void UpAndBackDown(double dpi)
    {
        var up = new List<double> { ZoomSteps.Fitting(0, dpi) };
        Assert.AreEqual(0.5, up[0] * dpi, 1e-12);
        while (ZoomSteps.Next(up[^1], 1, dpi, Max) is var next && next != up[^1]) up.Add(next);
        Assert.IsTrue(up[^1] <= Max);
        Assert.IsTrue(up.Count >= 29);
        foreach (double scale in up.Skip(1)) Assert.AreEqual(Math.Round(scale * dpi), scale * dpi, 1e-9);
        for (int i = up.Count - 1; i > 0; i--)
        {
            Assert.AreEqual(up[i - 1], ZoomSteps.Next(up[i], -1, dpi, Max));
            Assert.AreEqual(up[i], ZoomSteps.Fitting(up[i], dpi), "a step fits itself");
        }
        Assert.AreEqual(up[0], ZoomSteps.Next(up[0], -1, dpi, Max));
    }

    [TestMethod]
    [DataRow(9.6, 10.0, 8.0)]
    [DataRow(28.7, 32.0, 28.0)]
    [DataRow(0.7, 1.0, 0.5)]
    public void FromBetweenSteps(double scale, double larger, double smaller)
    {
        Assert.AreEqual(larger, ZoomSteps.Next(scale, 1, 1, Max));
        Assert.AreEqual(smaller, ZoomSteps.Next(scale, -1, 1, Max));
        Assert.AreEqual(smaller, ZoomSteps.Fitting(scale, 1));
    }

    [TestMethod]
    public void AFitIsNeverLargerThanAsked()
    {
        foreach (double dpi in new[] { 1, 1.25, 1.5, 1.75, 2, 2.25 })
            for (double scale = 0.5; scale < 64; scale *= 1.013)
                Assert.IsTrue(ZoomSteps.Fitting(scale, dpi) <= scale * (1 + 1e-9), $"{scale} at {dpi}");
        Assert.AreEqual(0.5, ZoomSteps.Fitting(0.1, 1), "nothing fits: the farthest");
    }

    /// <summary>The last step drawn in detail, from 9.6 WPF units a tile, at each of Windows' scalings.</summary>
    [TestMethod]
    [DataRow(1.0, 10.0)]
    [DataRow(1.25, 12.0)]
    [DataRow(1.5, 16.0)]
    [DataRow(1.75, 20.0)]
    [DataRow(2.0, 20.0)]
    public void TheLastDetailedStep(double dpi, double pixels)
    {
        double scale = Max;
        while (ZoomSteps.Next(scale, -1, dpi, Max) is var next && next >= 9.6) scale = next;
        Assert.AreEqual(pixels, scale * dpi, 1e-9);
    }

    [TestMethod]
    public void TheWheel()
    {
        var wheel = new WheelClicks();
        Assert.AreEqual(1, wheel.Turn(120));
        Assert.AreEqual(-2, wheel.Turn(-240));
        Assert.AreEqual(0, wheel.Turn(40));
        Assert.AreEqual(0, wheel.Turn(40));
        Assert.AreEqual(1, wheel.Turn(40));
        Assert.AreEqual(1, wheel.Turn(200), "80 kept");
        Assert.AreEqual(1, wheel.Turn(40));
        wheel.Turn(100);
        Assert.AreEqual(0, wheel.Turn(-100), "the other way starts again");
        Assert.AreEqual(-1, wheel.Turn(-20));
        wheel.Turn(100);
        wheel.Reset();
        Assert.AreEqual(0, wheel.Turn(100));
    }
}
