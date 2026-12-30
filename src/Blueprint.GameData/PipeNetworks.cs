using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData;

/// <summary>
/// One open fluid connection of a building where it stands: to the next tile, or a pipe to ground's to its other end.
/// </summary>
/// <param name="Building">Its building's place in the blueprint's list.</param>
/// <param name="X">The tile inside the building it is on.</param>
/// <param name="Way">The way it points out (0 to 3: north, east, south, west).</param>
/// <param name="Flow">The way fluid goes through it.</param>
/// <param name="Fluid">The fluid it says it carries: its machine's recipe's, its box's filter, a pump's filter, an infinity pipe's; null for none.</param>
/// <param name="Shows">The game draws an arrow at it.</param>
/// <param name="Underground">A pipe to ground's connection to its other end.</param>
public sealed record PipeConnection(int Building, int X, int Y, int Way, PipeFlow Flow, string? Fluid, bool Shows, bool Underground)
{
    /// <summary>The connection it is joined to; null for none.</summary>
    public PipeConnection? JoinedTo { get; internal set; }

    /// <summary>Which of its building's stretches of fluid it is part of: fluid passes between those that share one.</summary>
    internal (char Kind, string? Fluid, int Box) Part { get; init; }

    internal IReadOnlyList<string> Categories { get; init; } = [];
    internal int Reach { get; init; }
    internal int Index { get; init; }

    public override string ToString() => $"{Building} at {X},{Y}:{"NESW"[Way]}{(Underground ? " underground" : "")} {Fluid}";
    public bool Equals(PipeConnection? other) => ReferenceEquals(this, other);
    public override int GetHashCode() => Index;
}

/// <summary>Every connection fluid can reach from any one of them (docs/pipe-network.md §2).</summary>
/// <param name="Connections">Its open connections, joined or not.</param>
/// <param name="Buildings">The buildings joined to it, by their place in the blueprint's list.</param>
/// <param name="Fluids">The fluids its joined connections say they carry, the most often said first: none when nothing says, two or more when mixed.</param>
/// <param name="Odd">In a mixed network, the connections that don't belong: on each stretch of pipe, those naming another fluid than most.</param>
public sealed record PipeNetwork(IReadOnlyList<PipeConnection> Connections, IReadOnlyList<int> Buildings, IReadOnlyList<string> Fluids,
    IReadOnlySet<PipeConnection> Odd)
{
    /// <summary>Two or more fluids meet in it.</summary>
    public bool Mixed => Fluids.Count > 1;

    /// <summary>
    /// The buildings the fluid is in, rather than only going to or coming from: a joined connection of theirs goes both ways
    /// (a tank, a boiler for its water, a valve on its plain side; not a chemical plant or a pump).
    /// </summary>
    public IReadOnlySet<int> Through { get; } =
        Connections.Where(c => c.JoinedTo is not null && c.Flow == PipeFlow.Both).Select(c => c.Building).ToHashSet();
}

/// <summary>
/// The pipe networks of a blueprint (docs/pipe-network.md §2, measured in the game 2026-12-29). Fluid spreads between
/// neighbours' open connections, under the ground, and through a building between connections of one fluid box that go both ways.
/// </summary>
public sealed class PipeNetworks
{
    public static readonly PipeNetworks None = new([], [], []);

    /// <summary>The colour of a network whose fluid isn't known.</summary>
    public static readonly Tint UnknownColor = new(127 / 255.0, 127 / 255.0, 127 / 255.0, 1);

    private readonly PipeNetwork?[] _networkOf; // by connection
    private readonly Dictionary<int, List<PipeConnection>> _byBuilding = [];

    private PipeNetworks(List<PipeConnection> connections, List<PipeNetwork> all, PipeNetwork?[] networkOf)
    {
        Connections = connections;
        All = all;
        _networkOf = networkOf;
        foreach (var c in connections) (_byBuilding.TryGetValue(c.Building, out var list) ? list : _byBuilding[c.Building] = []).Add(c);
    }

    /// <summary>Every open fluid connection.</summary>
    public IReadOnlyList<PipeConnection> Connections { get; }

    /// <summary>Every network with a join in it.</summary>
    public IReadOnlyList<PipeNetwork> All { get; }

    /// <summary>A building's open connections.</summary>
    public IReadOnlyList<PipeConnection> ConnectionsOf(int building) => _byBuilding.TryGetValue(building, out var list) ? list : [];

    /// <summary>A connection's network; null when nothing in it is joined.</summary>
    public PipeNetwork? Of(PipeConnection connection) => _networkOf[connection.Index];

    /// <summary>The networks a building's open connections are joined to, each once, in the order of its connections.</summary>
    public IReadOnlyList<PipeNetwork> At(int building)
    {
        var result = new List<PipeNetwork>();
        foreach (var c in ConnectionsOf(building))
            if (c.JoinedTo is not null && Of(c) is { } network && !result.Contains(network)) result.Add(network);
        return result;
    }

    /// <summary>
    /// Whether two connections facing each other on touching tiles join: they share a category, and aren't both inputs or
    /// both outputs.
    /// </summary>
    public static bool Join(PipeConnection a, PipeConnection b) =>
        (a.Flow != b.Flow || a.Flow == PipeFlow.Both) && Share(a.Categories, b.Categories);

    private static bool Share(IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        foreach (string c in a)
            foreach (string d in b)
                if (c == d) return true;
        return false;
    }

    /// <param name="foundation">Whether a tile has something to stand on: on a space platform, a gap breaks a pipe to
    /// ground's line. Null where nothing breaks it: on a planet, or in a blueprint holding no foundation.</param>
    public static PipeNetworks Build(IReadOnlyList<BlueprintEntity> entities, Prototypes prototypes, Func<int, int, bool>? foundation = null)
    {
        var all = new List<PipeConnection>();
        for (int i = 0; i < entities.Count; i++) Add(all, i, entities[i], prototypes);
        if (all.Count == 0) return None;

        var beside = new Dictionary<(int X, int Y, int Way), PipeConnection>();
        var under = new Dictionary<(int X, int Y), PipeConnection>();
        foreach (var c in all)
            if (c.Underground) under[(c.X, c.Y)] = c;
            else beside[(c.X, c.Y, c.Way)] = c;
        foreach (var c in all)
        {
            if (c.JoinedTo is not null) continue;
            var (sx, sy) = FluidPort.Step(c.Way);
            var other = c.Underground ? OtherEnd(c, under, foundation)
                : beside.TryGetValue((c.X + sx, c.Y + sy, (c.Way + 2) % 4), out var b) && b.JoinedTo is null && Join(c, b) ? b : null;
            if (other is null) continue;
            c.JoinedTo = other;
            other.JoinedTo = c;
        }

        // Networks: joins, and within a building the connections its fluid passes between.
        var networks = new Groups(all.Count);
        // Stretches: the same, but ending at every connection that says its fluid, so a building where two lines meet is on both.
        var stretches = new Groups(all.Count);
        for (int from = 0; from < all.Count;)
        {
            int to = from;
            while (to < all.Count && all[to].Building == all[from].Building) to++;
            for (int a = from; a < to; a++)
                for (int b = a + 1; b < to; b++)
                    if (all[a].Flow == PipeFlow.Both && all[b].Flow == PipeFlow.Both && all[a].Part == all[b].Part)
                    {
                        networks.Join(a, b);
                        if (all[a].Fluid is null && all[b].Fluid is null) stretches.Join(a, b);
                    }
            from = to;
        }
        foreach (var c in all)
            if (c.JoinedTo is { } other)
            {
                networks.Join(c.Index, other.Index);
                stretches.Join(c.Index, other.Index);
            }

        var members = new Dictionary<int, List<PipeConnection>>();
        foreach (var c in all)
        {
            int root = networks.Root(c.Index);
            (members.TryGetValue(root, out var list) ? list : members[root] = []).Add(c);
        }
        var result = new List<PipeNetwork>();
        var networkOf = new PipeNetwork?[all.Count];
        foreach (var list in members.Values)
        {
            var joined = list.Where(c => c.JoinedTo is not null).ToList();
            if (joined.Count == 0) continue;
            var fluids = joined.Where(c => c.Fluid is not null).GroupBy(c => c.Fluid!, StringComparer.Ordinal)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key).ToList();
            var network = new PipeNetwork(list, joined.Select(c => c.Building).Distinct().ToList(), fluids,
                fluids.Count > 1 ? OddOnes(joined, stretches, entities, prototypes) : new HashSet<PipeConnection>());
            result.Add(network);
            foreach (var c in list) networkOf[c.Index] = network;
        }
        return new PipeNetworks(all, result, networkOf);
    }

    /// <summary>A building's open connections, heat's left out.</summary>
    private static void Add(List<PipeConnection> all, int building, BlueprintEntity e, Prototypes prototypes)
    {
        if (prototypes.Find(e.Name) is not { Ports: not null } info) return;
        string? own = info.Type switch
        {
            "pump" => NameOf(e.Json["fluid_filter"]),
            "infinity-pipe" => NameOf(e.Json["infinity_settings"]),
            _ => null,
        };
        var recipe = prototypes.FluidsOf(e.Json["recipe"]?.ToString());
        int box = 0;
        foreach (var (x, y, way, port, open) in FluidPort.Placed(e, info, prototypes))
        {
            if (!open || port.JoinsBy.Contains(FluidPort.Heat)) continue;
            string? made = recipe?.FluidFor(port.Flow, port.Rank, port.Boxes);
            box = port.Box;
            all.Add(new PipeConnection(building, x, y, way, port.FlowDirection, own ?? made ?? port.Filter, !port.HidesInfo, Underground: false)
            {
                // A recipe's fluid shared among several boxes makes them one (the electromagnetic plant's two inputs).
                Part = made is null ? (' ', null, port.Box) : (port.Flow, made, 0),
                Categories = port.JoinsBy,
                Index = all.Count,
            });
        }
        if (info.Underpipe is { } under)
            all.Add(new PipeConnection(building, (int)Math.Floor(e.X), (int)Math.Floor(e.Y), under.Way(e.Direction), PipeFlow.Both, null, Shows: false, Underground: true)
            {
                Part = (' ', null, box),
                Categories = under.Categories,
                Reach = under.Reach,
                Index = all.Count,
            });
    }

    /// <summary>A name written alone or as <c>{"name": ...}</c>.</summary>
    private static string? NameOf(JsonNode? node) =>
        (node is JsonObject o ? o["name"] : node) is JsonValue v && v.TryGetValue(out string? name) && name.Length > 0 ? name : null;

    /// <summary>
    /// A pipe to ground's other end: the nearest one along its line within reach that shares a category, if it faces back.
    /// One facing the same way blocks the line; one lying across doesn't; nor does anything break it but a gap between them.
    /// </summary>
    private static PipeConnection? OtherEnd(PipeConnection c, Dictionary<(int X, int Y), PipeConnection> under, Func<int, int, bool>? foundation)
    {
        var (sx, sy) = FluidPort.Step(c.Way);
        for (int k = 1; k <= c.Reach; k++)
        {
            int x = c.X + sx * k, y = c.Y + sy * k;
            if (under.TryGetValue((x, y), out var other) && (other.Way - c.Way) % 2 == 0 && Share(c.Categories, other.Categories))
                return other.Way != c.Way && k <= other.Reach ? other : null;
            if (foundation is not null && !foundation(x, y)) return null;
        }
        return null;
    }

    /// <summary>
    /// A mixed network's odd connections, stretch by stretch: those naming another fluid than most of the stretch's do; all of
    /// them on a tie. An infinity pipe says its fluid once on each stretch it touches.
    /// </summary>
    private static HashSet<PipeConnection> OddOnes(List<PipeConnection> joined, Groups stretches, IReadOnlyList<BlueprintEntity> entities, Prototypes prototypes)
    {
        var odd = new HashSet<PipeConnection>();
        foreach (var stretch in joined.Where(c => c.Fluid is not null).GroupBy(c => stretches.Root(c.Index)))
        {
            var votes = stretch.GroupBy(c => c.Fluid!, StringComparer.Ordinal).Select(g => (Fluid: g.Key,
                Count: g.Select(c => prototypes.Find(entities[c.Building].Name)?.Type == "infinity-pipe" ? (c.Building, -1) : (c.Building, c.Index)).Distinct().Count())).ToList();
            if (votes.Count < 2) continue;
            int most = votes.Max(v => v.Count);
            string? right = votes.Count(v => v.Count == most) == 1 ? votes.First(v => v.Count == most).Fluid : null;
            foreach (var c in stretch)
                if (c.Fluid != right) odd.Add(c);
        }
        return odd;
    }

    /// <summary>A fluid's <c>base_color</c> as its network shows: saturation less 0.1 (not below 0), value 0.8.</summary>
    public static Tint ColorOf(Tint c)
    {
        double max = Math.Max(c.R, Math.Max(c.G, c.B)), min = Math.Min(c.R, Math.Min(c.G, c.B)), range = max - min;
        const double value = 0.8;
        if (max <= 0 || range <= 0) return new Tint(value, value, value, 1);
        double saturation = Math.Max(0, range / max - 0.1);
        // Each part's place between the least and the greatest is the hue; the greatest becomes the value.
        double Part(double p) => value * (1 - saturation * (max - p) / range);
        return new Tint(Part(c.R), Part(c.G), Part(c.B), 1);
    }

    /// <summary>Things joined into groups.</summary>
    private sealed class Groups(int count)
    {
        private readonly int[] _parent = [.. Enumerable.Range(0, count)];

        public int Root(int i)
        {
            while (_parent[i] != i) i = _parent[i] = _parent[_parent[i]];
            return i;
        }

        public void Join(int a, int b) => _parent[Root(a)] = Root(b);
    }
}
