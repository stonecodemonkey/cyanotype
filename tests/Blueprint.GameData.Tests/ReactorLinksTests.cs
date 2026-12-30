namespace Blueprint.GameData.Tests;

/// <summary>
/// A fusion reactor's ends and a fusion generator's arms, as the game's screenshots show them (2026-12-29): which of a
/// piece's five pictures shows by what is beside it.
/// </summary>
[TestClass]
public sealed class ReactorLinksTests
{
    /// <summary>
    /// Each end's state for the first of these reactors, in the prototype's order (north left and right, east, south right and
    /// left, west): c and p a coolant or plasma end, C and P one linked to its like, x plasma against coolant.
    /// </summary>
    private static string Ends(params (double X, double Y, int Direction)[] reactors)
    {
        var links = PipeNetworkTests.Load().Find("fusion-reactor")!.Links!;
        var at = new Dictionary<(long, long, int), ReactorLinks.Link>();
        foreach (var r in reactors)
            foreach (var (key, link) in links.Placed(r.X, r.Y, r.Direction)) at[key] = link;
        var (x, y, direction) = reactors[0];
        // The state is the picture's frame: its place along the sheet.
        return string.Concat(links.Layers(x, y, direction, at.GetValueOrDefault).Where(l => !l.Shadow).Select(l => "cpCPx"[l.X / l.Width]));
    }

    [TestMethod]
    public void AReactorAloneHasPlasmaEndsTheWayItFacesAndCoolantEndsAcross()
    {
        Assert.AreEqual("ppccppcc", Ends((0, 0, 0)));
        Assert.AreEqual("ppccppcc", Ends((0, 0, 4)), "turned, its ends turn with it");
    }

    [TestMethod]
    public void ReactorsLinkWhereTheirConnectionsMeet()
    {
        Assert.AreEqual("ppCCppcc", Ends((0, 0, 0), (6, 0, 0)), "side by side: coolant");
        Assert.AreEqual("ppccPPcc", Ends((0, 0, 0), (0, 6, 0)), "one over the other: plasma");
        Assert.AreEqual("ppcCppcc", Ends((0, 0, 0), (6, 3, 0)), "three tiles along: one of the two");
        Assert.AreEqual("ppxxppcc", Ends((0, 0, 0), (6, 0, 4)), "a turned one beside it: plasma against coolant");
        Assert.AreEqual("ppccppcc", Ends((0, 0, 0), (7, 0, 0)), "a tile apart: nothing");
    }

    [TestMethod]
    public void EachWayUsesThePiecesOnThatSide()
    {
        var links = PipeNetworkTests.Load().Find("fusion-reactor")!.Links!;
        foreach (int direction in new[] { 0, 4 })
        {
            var pieces = links.Layers(0, 0, direction, _ => null).Where(l => !l.Shadow).ToList();
            var ends = links.Placed(0, 0, direction).Select(p => p.Key).ToList();
            Assert.AreEqual(ends.Count, pieces.Count);
            for (int i = 0; i < ends.Count; i++)
                Assert.IsTrue(Math.Abs(pieces[i].ShiftX - ends[i].X / 2.0) < 1.5 && Math.Abs(pieces[i].ShiftY - ends[i].Y / 2.0) < 1.5, $"facing {direction}, end {i}");
        }
    }

    [TestMethod]
    public void AGeneratorHasAnArmAtEachPlasmaInputEachWay()
    {
        var generator = PipeNetworkTests.Load().Find("fusion-generator")!;
        for (int d = 0; d < 4; d++)
        {
            var arms = generator.InputArms![d];
            var inputs = generator.Ports!.Where(p => p.Flow == 'i').Select(p => p.Place(d * 4, false)).ToList();
            Assert.AreEqual(inputs.Count, arms.Length);
            for (int i = 0; i < arms.Length; i++)
            {
                // The plasma box's two inputs have arms; the five connections it passes plasma on by don't.
                Assert.AreEqual(generator.Ports!.Where(p => p.Flow == 'i').ElementAt(i).FlowDirection == PipeFlow.In, arms[i].Count > 0, $"facing {d}, connection {i}");
                if (arms[i].FirstOrDefault(l => !l.Shadow) is not { } arm) continue;
                Assert.IsTrue(Math.Abs(arm.ShiftX - inputs[i].X) < 0.8 && Math.Abs(arm.ShiftY - inputs[i].Y) < 0.8, $"facing {d}, input {i}: {arm.ShiftX},{arm.ShiftY}");
            }
        }
    }
}
