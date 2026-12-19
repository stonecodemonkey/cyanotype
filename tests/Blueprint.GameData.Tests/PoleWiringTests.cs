using System.Globalization;

namespace Blueprint.GameData.Tests;

/// <summary>
/// Poles wiring themselves, against what the game did (2.1, a scenario that placed and mined
/// poles with the player's own build and mining, 2026-12-19): each case's steps, and the wires
/// the game had after each. Reaches as in the game: small 7.5, medium 9, big 32.
/// </summary>
[TestClass]
public sealed class PoleWiringTests
{
    private static readonly Dictionary<string, PoleInfo> Kinds = new()
    {
        ["small"] = new(7.5, 5, true),
        ["medium"] = new(9, 5, true),
        ["big"] = new(32, 5, true),
    };

    /// <summary>Plays the steps ("place A small 0.5 0.5", "mine B", "cut B", "wire A B") and checks the wires after each.</summary>
    private static void Play(params (string Step, string Wires)[] steps)
    {
        var poles = new Dictionary<string, Pole>();
        var names = new Dictionary<int, string>();
        var wires = new HashSet<(int A, int B)>();
        foreach (var (step, expected) in steps)
        {
            var w = step.Split(' ');
            switch (w[0])
            {
                case "place":
                    var pole = new Pole(poles.Count + 1, double.Parse(w[3], CultureInfo.InvariantCulture), double.Parse(w[4], CultureInfo.InvariantCulture), Kinds[w[2]]);
                    foreach (int other in PoleWiring.Connect(pole, poles.Values, wires)) wires.Add(PoleWiring.Pair(pole.Id, other));
                    poles[w[1]] = pole;
                    names[pole.Id] = w[1];
                    break;
                case "mine":
                    var gone = poles[w[1]];
                    var near = wires.Where(x => x.A == gone.Id || x.B == gone.Id).Select(x => x.A == gone.Id ? x.B : x.A).ToHashSet();
                    wires.RemoveWhere(x => x.A == gone.Id || x.B == gone.Id);
                    poles.Remove(w[1]);
                    foreach (var x in PoleWiring.Rewire(poles.Values.Where(p => near.Contains(p.Id)).ToList(), wires)) wires.Add(x);
                    break;
                case "cut":
                    int id = poles[w[1]].Id;
                    wires.RemoveWhere(x => x.A == id || x.B == id);
                    break;
                case "wire":
                    wires.Add(PoleWiring.Pair(poles[w[1]].Id, poles[w[2]].Id));
                    break;
            }
            var actual = wires.Select(x => string.CompareOrdinal(names[x.A], names[x.B]) < 0 ? $"{names[x.A]}-{names[x.B]}" : $"{names[x.B]}-{names[x.A]}")
                .OrderBy(s => s, StringComparer.Ordinal);
            Assert.AreEqual(expected, string.Join(" ", actual), step);
        }
    }

    [TestMethod]
    public void ALineConnectsEachToTheLast() => Play(
        ("place A small 0.5 0.5", ""), ("place B small 6.5 0.5", "A-B"),
        ("place C small 12.5 0.5", "A-B B-C"), ("place D small 18.5 0.5", "A-B B-C C-D"));

    [TestMethod]
    public void NoTrianglesButLoopsOfFour()
    {
        Play(("place A small 0.5 0.5", ""), ("place B small 5.5 0.5", "A-B"), ("place C small 2.5 4.5", "A-B A-C"));
        Play(("place A small 0.5 0.5", ""), ("place B small 6.5 0.5", "A-B"), ("place C small 6.5 6.5", "A-B B-C"),
            ("place D small 0.5 6.5", "A-B A-D B-C C-D"));
        Play(("place A small 0.5 0.5", ""), ("place B small 6.5 0.5", "A-B"), ("cut B", ""), ("place C small 3.5 0.5", "A-C B-C"));
    }

    [TestMethod]
    public void ReachIsTheSmallerOfTheTwoLimitIncluded()
    {
        Play(("place A medium 0.5 0.5", ""), ("place B medium 9.5 0.5", "A-B"), ("place C medium 19.5 0.5", "A-B"));
        Play(("place S small 0.5 0.5", ""), ("place M medium 8.5 0.5", ""), ("place B big 8 8", "B-M"), ("place S2 small 15.5 8.5", "B-M"));
        Play(("place A big 0 0", ""), ("place B big 32 0", "A-B"), ("place C big 65 0", "A-B"));
    }

    [TestMethod]
    public void AtMostFiveClosestFirstAndFullPolesArePassedOver()
    {
        Play(("place R1 medium 6.5 0.5", ""), ("place R2 medium 4.5 4.5", "R1-R2"), ("place R3 medium 0.5 6.5", "R1-R2 R2-R3"),
            ("place R4 medium -3.5 4.5", "R1-R2 R2-R3 R3-R4"), ("place R5 medium -5.5 0.5", "R1-R2 R2-R3 R3-R4 R4-R5"),
            ("place R6 medium -3.5 -3.5", "R1-R2 R2-R3 R3-R4 R4-R5 R5-R6"),
            ("place R7 medium 0.5 -7.5", "R1-R2 R2-R3 R3-R4 R4-R5 R5-R6 R6-R7"),
            ("place R8 medium 5.5 -4.5", "R1-R2 R1-R8 R2-R3 R3-R4 R4-R5 R5-R6 R6-R7 R7-R8"),
            ("cut R1", "R2-R3 R3-R4 R4-R5 R5-R6 R6-R7 R7-R8"), ("cut R2", "R3-R4 R4-R5 R5-R6 R6-R7 R7-R8"),
            ("cut R3", "R4-R5 R5-R6 R6-R7 R7-R8"), ("cut R4", "R5-R6 R6-R7 R7-R8"), ("cut R5", "R6-R7 R7-R8"),
            ("cut R6", "R7-R8"), ("cut R7", ""), ("cut R8", ""),
            ("place X medium 0.5 0.5", "R1-X R2-X R4-X R5-X R6-X"),
            ("mine X", "R1-R2 R2-R4 R4-R5 R5-R6"));
        Play(("place H medium 0.5 0.5", ""), ("place P1 medium 0.5 -8.5", "H-P1"), ("cut P1", ""),
            ("place P2 medium 8.5 0.5", "H-P2"), ("cut P2", ""), ("place P3 medium 0.5 9.5", "H-P3"), ("cut P3", ""),
            ("place P4 medium -7.5 0.5", "H-P4"), ("cut P4", ""), ("place P5 medium 6.5 -5.5", "H-P5 P1-P5 P2-P5"), ("cut P5", ""),
            ("wire H P1", "H-P1"), ("wire H P2", "H-P1 H-P2"), ("wire H P3", "H-P1 H-P2 H-P3"), ("wire H P4", "H-P1 H-P2 H-P3 H-P4"),
            ("wire H P5", "H-P1 H-P2 H-P3 H-P4 H-P5"),
            ("place Y medium 2.5 2.5", "H-P1 H-P2 H-P3 H-P4 H-P5 P2-Y P3-Y P5-Y"));
    }

    [TestMethod]
    public void AMinedPolesNeighboursAreWiredToEachOther()
    {
        Play(("place A small 0.5 0.5", ""), ("place B small 3.5 0.5", "A-B"), ("place C small 6.5 0.5", "A-B B-C"), ("mine B", "A-C"));
        Play(("place A small 0.5 0.5", ""), ("place B small 5.5 0.5", "A-B"), ("place C small 10.5 0.5", "A-B B-C"), ("mine B", ""));
        Play(("place X medium 0.5 0.5", ""), ("place N medium 0.5 -5.5", "N-X"), ("cut N", ""),
            ("place E medium 6.5 0.5", "E-N E-X"), ("cut E", ""), ("place S medium 0.5 6.5", "E-S S-X"), ("cut S", ""),
            ("place W medium -4.5 0.5", "N-W S-W W-X"), ("cut W", ""),
            ("wire X N", "N-X"), ("wire X E", "E-X N-X"), ("wire X S", "E-X N-X S-X"), ("wire X W", "E-X N-X S-X W-X"),
            ("mine X", "E-N E-S N-W S-W"));
    }

    [TestMethod]
    public void PolesComeFromTheDump()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        var p = Prototypes.Load(dump);
        Assert.AreEqual(new PoleInfo(7.5, 5, true, 2.5), p.Find("small-electric-pole")!.Pole);
        Assert.AreEqual(9, p.Find("medium-electric-pole")!.Pole!.Reach);
        Assert.AreEqual(32, p.Find("big-electric-pole")!.Pole!.Reach);
        Assert.IsNull(p.Find("assembling-machine-1")!.Pole);
    }

    [TestMethod]
    public void SelectionBoxesPowerAndCursorBoxesComeFromTheDump()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        var p = Prototypes.Load(dump);
        var small = p.Find("small-electric-pole")!;
        Assert.AreEqual(0.8, small.SelectionBox!.Value.Width, 1e-9); // its collision box is 0.3
        Assert.IsTrue(p.Find("assembling-machine-2")!.Electric);
        Assert.IsTrue(p.Find("inserter")!.Electric);
        Assert.IsFalse(p.Find("burner-inserter")!.Electric);
        Assert.IsFalse(p.Find("transport-belt")!.Electric);
        foreach (var kind in new[] { "regular", "not_allowed", "electricity", "pair" })
        {
            var box = p.CursorBoxes[kind];
            Assert.IsNotNull(box.Whole, kind);
            Assert.HasCount(5, box.Corners, kind);
        }
    }
}
