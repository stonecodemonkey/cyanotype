namespace Blueprint.GameData.Tests;

/// <summary>A pipe's picture, against the game's screenshots of a pipe test layout (2.1, 2026-12-19).</summary>
[TestClass]
public sealed class PipeShapeTests
{
    private const int U = PipeShapes.Up, R = PipeShapes.Right, D = PipeShapes.Down, L = PipeShapes.Left;

    [TestMethod]
    [DataRow(0, "straight_vertical_single", DisplayName = "alone")]
    [DataRow(U, "ending_up")]
    [DataRow(R, "ending_right")]
    [DataRow(D, "ending_down")]
    [DataRow(L, "ending_left")]
    [DataRow(U | D, "straight_vertical")]
    [DataRow(L | R, "straight_horizontal")]
    [DataRow(U | R, "corner_up_right")]
    [DataRow(R | D, "corner_down_right")]
    [DataRow(D | L, "corner_down_left")]
    [DataRow(U | L, "corner_up_left")]
    [DataRow(U | L | R, "t_up")]
    [DataRow(U | R | D, "t_right")]
    [DataRow(L | D | R, "t_down")]
    [DataRow(U | D | L, "t_left")]
    [DataRow(U | R | D | L, "cross")]
    public void ThePictureFollowsTheJoins(int joins, string name)
    {
        Assert.AreEqual(name, PipeShapes.Name(joins, window: false));
        Assert.IsTrue(PipeShapes.Names.Contains(name));
    }

    [TestMethod]
    public void StraightPiecesHaveWindows()
    {
        Assert.AreEqual("straight_vertical_window", PipeShapes.Name(U | D, window: true));
        Assert.AreEqual("straight_horizontal_window", PipeShapes.Name(L | R, window: true));
        Assert.AreEqual("corner_up_right", PipeShapes.Name(U | R, window: true), "only straight pieces have one");
    }

    /// <summary>
    /// The game's rows and columns: a window where x + y is odd, and next to the line's ends. A row of
    /// seven on row 0 from column 20: end, window, plain, window, plain, window, end; on row 1 from
    /// column 0: windows on columns 1, 2, 4 and 5.
    /// </summary>
    [TestMethod]
    public void WindowsOnOddTilesAndBesideTheEnds()
    {
        static string Row(int x0, int y, int n) => string.Concat(Enumerable.Range(x0 + 1, n - 2)
            .Select(x => PipeShapes.Window(x, y, straightBefore: x - 1 > x0, straightAfter: x + 1 < x0 + n - 1) ? 'W' : '-'));
        Assert.AreEqual("W-W-W", Row(20, 0, 7));
        Assert.AreEqual("WW-WW", Row(0, 1, 7));
        Assert.AreEqual("WW", Row(9, 0, 4), "both inner pieces of four sit beside an end");
        Assert.AreEqual("W-WW", Row(28, 0, 6));
        Assert.AreEqual("W-W-W", Row(1, 3, 7));
    }
}
