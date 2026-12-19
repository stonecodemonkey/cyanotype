namespace Blueprint.GameData;

/// <summary>An electric pole's wiring, from its prototype.</summary>
/// <param name="Reach">Its <c>maximum_wire_distance</c>: two poles connect when no farther apart than the smaller of their reaches.</param>
/// <param name="AutoConnect">Its <c>auto_connect_up_to_n_wires</c> (5): how many wires it takes when placed, and with that many it takes no more.</param>
/// <param name="Rewire">Its <c>rewire_neighbours_when_destroying</c>: when it is mined, the poles it joined are wired to each other.</param>
/// <param name="SupplyArea">Its <c>supply_area_distance</c>: it powers buildings within this many tiles of its centre, each way.</param>
public sealed record PoleInfo(double Reach, int AutoConnect, bool Rewire, double SupplyArea = 0);

/// <summary>A pole where it stands, for working out wires: any number that names it, its centre, and its wiring.</summary>
public readonly record struct Pole(int Id, double X, double Y, PoleInfo Info);

/// <summary>
/// How the game wires poles by itself, checked in game (2.1, a scenario placing poles with the
/// player's own build and mining them):
/// <list type="bullet">
/// <item>A placed pole connects to the poles in reach (the smaller reach of the two, the limit
/// included), closest first; at the same distance the lower one (smaller y), then the one on the
/// left. It takes at most <see cref="PoleInfo.AutoConnect"/> wires, passes over a pole that
/// already has that many, and skips a pole wired to one it has taken (no triangles; a loop of
/// four is fine).</item>
/// <item>A mined pole's neighbours are wired to each other: the closest pairs first, each within
/// reach, skipping a pair that shares a neighbour (no triangles) or a pole that is full.</item>
/// </list>
/// </summary>
public static class PoleWiring
{
    /// <summary>The copper connector, at both ends of a pole-to-pole wire (defines.wire_connector_id.pole_copper).</summary>
    public const int Copper = 5;

    /// <summary>A wire as a pair, the smaller number first, so each wire has one key.</summary>
    public static (int A, int B) Pair(int a, int b) => a < b ? (a, b) : (b, a);

    private static double Distance(Pole a, Pole b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>Within reach, the limit included (positions are halves, so a small margin for rounding).</summary>
    private static bool InReach(Pole a, Pole b) => Distance(a, b) <= Math.Min(a.Info.Reach, b.Info.Reach) + 1e-6;

    private static int Count(int id, IEnumerable<(int A, int B)> wires) => wires.Count(w => w.A == id || w.B == id);

    /// <summary>The poles <paramref name="placed"/> connects to as the game places it, in the order it takes them.</summary>
    /// <param name="wires">The copper wires among the poles already there.</param>
    public static List<int> Connect(Pole placed, IEnumerable<Pole> others, IReadOnlySet<(int A, int B)> wires)
    {
        var candidates = others
            .Where(o => o.Id != placed.Id && InReach(placed, o) && Count(o.Id, wires) < o.Info.AutoConnect)
            .OrderBy(o => Distance(placed, o)).ThenBy(o => o.Y).ThenBy(o => o.X)
            .ToList();
        var taken = new List<int>();
        foreach (var c in candidates)
        {
            if (taken.Count >= placed.Info.AutoConnect) break;
            if (taken.Any(t => wires.Contains(Pair(t, c.Id)))) continue; // it would close a triangle
            taken.Add(c.Id);
        }
        return taken;
    }

    /// <summary>The wires the game adds among a mined pole's neighbours.</summary>
    /// <param name="neighbours">The poles the mined one was wired to.</param>
    /// <param name="wires">The copper wires left once it is gone.</param>
    public static List<(int A, int B)> Rewire(IReadOnlyList<Pole> neighbours, IReadOnlySet<(int A, int B)> wires)
    {
        var pairs = new List<(Pole P, Pole Q, double D)>();
        for (int i = 0; i < neighbours.Count; i++)
            for (int j = i + 1; j < neighbours.Count; j++)
                if (InReach(neighbours[i], neighbours[j]) && !wires.Contains(Pair(neighbours[i].Id, neighbours[j].Id)))
                    pairs.Add((neighbours[i], neighbours[j], Distance(neighbours[i], neighbours[j])));
        var now = new HashSet<(int A, int B)>(wires);
        var added = new List<(int A, int B)>();
        foreach (var (p, q, _) in pairs.OrderBy(x => x.D).ThenBy(x => Math.Min(x.P.Y, x.Q.Y)).ThenBy(x => Math.Min(x.P.X, x.Q.X)))
        {
            if (Count(p.Id, now) >= p.Info.AutoConnect || Count(q.Id, now) >= q.Info.AutoConnect) continue;
            var nearP = now.Where(w => w.A == p.Id || w.B == p.Id).Select(w => w.A == p.Id ? w.B : w.A).ToHashSet();
            if (now.Any(w => (w.A == q.Id && nearP.Contains(w.B)) || (w.B == q.Id && nearP.Contains(w.A)))) continue; // a triangle
            var wire = Pair(p.Id, q.Id);
            now.Add(wire);
            added.Add(wire);
        }
        return added;
    }
}
