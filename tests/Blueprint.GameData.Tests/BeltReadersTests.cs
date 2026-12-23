using Blueprint.GameData;

namespace Blueprint.GameData.Tests;

/// <summary>
/// Which belts a reader in Hold (all belts) reads, as the game reads them (tools/belt-probe, 2026-12-22), and the
/// frame variation of a wired belt by its shape.
/// </summary>
[TestClass]
public sealed class BeltReadersTests
{
    private const int N = 0, E = 1, S = 2, W = 3;

    private sealed class Layout
    {
        private readonly Dictionary<(int X, int Y), Conveyor> _at = [];
        private int _next;

        public Layout Belt(int x, int y, int way) => Add(x, y, ConveyorKind.Belt, way);
        public Layout In(int x, int y, int way) => Add(x, y, ConveyorKind.UndergroundIn, way);
        public Layout Out(int x, int y, int way) => Add(x, y, ConveyorKind.UndergroundOut, way);

        /// <summary>A splitter going <paramref name="way"/> over (x, y) and the tile beside it (to the south for east/west).</summary>
        public Layout Splitter(int x, int y, int way)
        {
            var c = new Conveyor(_next++, ConveyorKind.Splitter, way);
            _at[(x, y)] = c;
            _at[way is E or W ? (x, y + 1) : (x + 1, y)] = c;
            return this;
        }

        private Layout Add(int x, int y, ConveyorKind kind, int way)
        {
            _at[(x, y)] = new Conveyor(_next++, kind, way);
            return this;
        }

        public Func<int, int, Conveyor?> At => (x, y) => _at.TryGetValue((x, y), out var c) ? c : null;
    }

    private static void AreLine(HashSet<(int X, int Y)> line, params (int X, int Y)[] tiles) =>
        CollectionAssert.AreEquivalent(tiles, line.ToArray());

    [TestMethod]
    public void AStraightLineIsReadWhole()
    {
        var l = new Layout().Belt(0, 0, E).Belt(1, 0, E).Belt(2, 0, E).Belt(3, 0, E);
        AreLine(BeltReaders.Line(l.At, 1, 0), (0, 0), (1, 0), (2, 0), (3, 0));
    }

    [TestMethod]
    public void TurnsAndALoop()
    {
        var turns = new Layout().Belt(0, 0, E).Belt(1, 0, S).Belt(1, 1, S).Belt(1, 2, W).Belt(0, 2, W);
        AreLine(BeltReaders.Line(turns.At, 0, 0), (0, 0), (1, 0), (1, 1), (1, 2), (0, 2));
        var loop = new Layout().Belt(0, 0, E).Belt(1, 0, S).Belt(1, 1, W).Belt(0, 1, N);
        AreLine(BeltReaders.Line(loop.At, 0, 0), (0, 0), (1, 0), (1, 1), (0, 1));
    }

    [TestMethod]
    public void UndergroundsCarryTheLineInEveryDirection()
    {
        var east = new Layout().Belt(0, 0, E).In(1, 0, E).Out(4, 0, E).Belt(5, 0, E);
        AreLine(BeltReaders.Line(east.At, 0, 0), (0, 0), (1, 0), (4, 0), (5, 0));
        AreLine(BeltReaders.Line(east.At, 5, 0), (0, 0), (1, 0), (4, 0), (5, 0));
        var north = new Layout().Belt(0, 0, N).Belt(0, -1, N).In(0, -2, N).Out(0, -5, N).Belt(0, -6, N);
        AreLine(BeltReaders.Line(north.At, 0, 0), (0, 0), (0, -1), (0, -2), (0, -5), (0, -6));
    }

    [TestMethod]
    public void ASplitterEndsTheLineComingIn()
    {
        var l = new Layout().Belt(0, 0, E).Belt(1, 0, E).Splitter(2, 0, E).Belt(3, 0, E).Belt(4, 0, E).Belt(3, 1, E);
        AreLine(BeltReaders.Line(l.At, 0, 0), (0, 0), (1, 0), (2, 0), (2, 1));
        AreLine(BeltReaders.Line(l.At, 4, 0), (3, 0), (4, 0));
    }

    [TestMethod]
    public void SideLoadsAreLinesOfTheirOwn()
    {
        var l = new Layout().Belt(0, 0, E).Belt(1, 0, E).Belt(2, 0, E).Belt(3, 0, E).Belt(2, -2, S).Belt(2, -1, S);
        AreLine(BeltReaders.Line(l.At, 0, 0), (0, 0), (1, 0), (2, 0), (3, 0));
        AreLine(BeltReaders.Line(l.At, 2, -2), (2, -2), (2, -1));
    }

    [TestMethod]
    public void FrameVariationsByShape()
    {
        var l = new Layout().Belt(0, 0, E).Belt(1, 0, S).Belt(1, 1, S).Belt(5, 5, N);
        Assert.AreEqual(1, BeltReaders.FrameVariation(l.At, 0, 0, E));
        Assert.AreEqual(2, BeltReaders.FrameVariation(l.At, 5, 5, N));
        Assert.AreEqual(4, BeltReaders.FrameVariation(l.At, 1, 0, S), "fed from the west going south: south and west");
    }
}
