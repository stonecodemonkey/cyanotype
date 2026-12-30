using System.Text.Json;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>
/// The designer's pipe networks against the game's own pipelines (docs/pipe-network.md §3 and §7): every building facing each
/// way, mirrored, flipped with H and V, with each fluid recipe, a pipe at each connection; and the probe's other layouts.
/// Skipped unless <c>BPD_PIPE_CHECK</c> names the results of <c>tools/pipe-network-probe</c>, which stay outside the repo.
/// </summary>
[TestClass]
public sealed class PipeNetworkGameCheck
{
    private static JsonElement Results()
    {
        string? file = Environment.GetEnvironmentVariable("BPD_PIPE_CHECK");
        if (file is null) Assert.Inconclusive("BPD_PIPE_CHECK names no results.");
        return JsonDocument.Parse(File.ReadAllText(file)).RootElement;
    }

    private static string? Text(JsonElement e, string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static double Num(JsonElement e, string key) => e.GetProperty(key).GetDouble();

    private static void Report(List<string> wrong, int checkedCount)
    {
        Console.WriteLine($"{checkedCount} checked, {wrong.Count} differ");
        foreach (string w in wrong.Take(40)) Console.WriteLine(w);
        Assert.IsTrue(checkedCount > 0);
        Assert.AreEqual(0, wrong.Count, string.Join("\n", wrong.Take(12)));
    }

    /// <summary>For each connection the game shows open: whether a pipe there joins, what the network carries, and which others share it.</summary>
    [TestMethod]
    public void EveryBuildingEachWayAndFlippedMakesTheGamesNetworks()
    {
        var results = Results();
        var prototypes = PipeNetworkTests.Load();
        var wrong = new List<string>();
        int n = 0;
        foreach (var s in results.GetProperty("flips").EnumerateArray())
        {
            string name = Text(s, "name")!;
            if (name.StartsWith("bpd-", StringComparison.Ordinal) || s.GetProperty("ports") is not { ValueKind: JsonValueKind.Array } list) continue;
            var ports = list.EnumerateArray().Where(p => Text(p, "type") == "normal").ToList();
            if (ports.Count == 0) continue;
            double x = Num(s, "x"), y = Num(s, "y");
            var machine = PipeNetworkTests.At(name, x, y, s.GetProperty("direction").GetInt32(), Text(s, "recipe"), s.GetProperty("mirror").GetBoolean());
            string at = $"{name} / {Text(s, "recipe") ?? "no recipe"} facing {s.GetProperty("direction")}{(s.GetProperty("mirror").GetBoolean() ? " mirrored" : "")}";
            (double X, double Y, int Way) Outside(JsonElement p)
            {
                double dx = Num(p, "dx"), dy = Num(p, "dy");
                return (x + Num(p, "x") + dx, y + Num(p, "y") + dy, dy < 0 ? 0 : dx > 0 ? 1 : dy > 0 ? 2 : 3);
            }

            // One pipe at a time, of the infinity pipe, which takes plasma too: does it join, and what does it carry.
            foreach (var p in ports)
            {
                var (px, py, _) = Outside(p);
                var alone = PipeNetworks.Build([machine, PipeNetworkTests.At("infinity-pipe", px, py)], prototypes).At(1);
                bool joined = p.GetProperty("joined").GetBoolean();
                n++;
                if (alone.Count == 1 != joined) wrong.Add($"{at}: at {px},{py} joined {alone.Count == 1}, game {joined}");
                else if (joined && string.Join(",", alone[0].Fluids) != (Text(p, "fluid") ?? ""))
                    wrong.Add($"{at}: at {px},{py} carries {string.Join(",", alone[0].Fluids)}, game {Text(p, "fluid")}");
            }

            // A pipe to ground at each (they don't join each other): the ones on one pipeline share a network, no others do.
            var plain = ports.Where(p => Text(p, "fluid") != "fusion-plasma").ToList();
            var all = PipeNetworks.Build([machine, .. plain.Select(p => { var (px, py, way) = Outside(p); return PipeNetworkTests.At("pipe-to-ground", px, py, (way + 2) % 4 * 4); })], prototypes);
            for (int a = 0; a < plain.Count; a++)
                for (int b = a + 1; b < plain.Count; b++)
                {
                    // The game gives a box one pipeline, which a valve's output is not on: the pipe there has its own (see the layouts).
                    long? Segment(JsonElement p) => Text(p, "flow") == "input-output" && p.TryGetProperty("segment", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : null;
                    bool game = Segment(plain[a]) is { } sa && sa == Segment(plain[b]);
                    bool designer = all.At(a + 1).Count > 0 && all.At(b + 1).Count > 0 && ReferenceEquals(all.At(a + 1)[0], all.At(b + 1)[0]);
                    n++;
                    if (game != designer) wrong.Add($"{at}: connections {a} and {b} share a network {designer}, game {game}");
                }
        }
        Report(wrong, n);
    }

    /// <summary>The probe's layouts, building by building: what joins what, and which tiles share a pipeline.</summary>
    [TestMethod]
    public void EveryLayoutMakesTheGamesNetworks()
    {
        var results = Results();
        var prototypes = PipeNetworkTests.Load();
        var wrong = new List<string>();
        int n = 0;
        foreach (var cell in results.GetProperty("cells").EnumerateArray())
        {
            string name = Text(cell, "name")!;
            var entities = cell.GetProperty("entities").EnumerateArray().ToList();
            string Kind(JsonElement e) => Text(e, "ghost") ?? Text(e, "name")!;
            // The probe's made-up buildings are in no dump; and where two built pipelines meet, the game keeps them apart (§1).
            if (name == "meet built" || entities.Any(e => Kind(e).StartsWith("bpd-", StringComparison.Ordinal))) continue;
            var built = entities.Select(e => PipeNetworkTests.At(Kind(e), Num(e, "x"), Num(e, "y"), e.GetProperty("direction").GetInt32(), Text(e, "recipe"),
                e.TryGetProperty("mirror", out var m) && m.ValueKind == JsonValueKind.True)).ToList();
            bool gap = name is "underground over empty-space" or "underground over lava";
            var networks = PipeNetworks.Build(built, prototypes, gap ? (_, _) => false : null);

            var joins = new SortedSet<string>(StringComparer.Ordinal);
            var segments = new Dictionary<long, SortedSet<string>>();
            var linked = new HashSet<long>();
            foreach (var e in entities)
            {
                if (e.GetProperty("fluids") is not { ValueKind: JsonValueKind.Array } fluids) continue;
                foreach (var box in fluids.EnumerateArray())
                    foreach (var c in box.GetProperty("connections") is { ValueKind: JsonValueKind.Array } connections ? connections.EnumerateArray().ToArray() : [])
                    {
                        string tile = $"{Math.Floor(Num(c, "x"))},{Math.Floor(Num(c, "y"))}";
                        long? segment = box.TryGetProperty("segment", out var sv) && sv.ValueKind == JsonValueKind.Number ? sv.GetInt64() : null;
                        if (segment is { } id && Text(c, "flow") == "input-output")
                            (segments.TryGetValue(id, out var tiles) ? tiles : segments[id] = new(StringComparer.Ordinal)).Add(tile);
                        if (!c.TryGetProperty("to", out var to) || to.ValueKind != JsonValueKind.Array) continue;
                        if (segment is { } s) linked.Add(s);
                        joins.Add($"{Num(e, "x")},{Num(e, "y")} at {tile} - {to[1].GetDouble()},{to[2].GetDouble()}");
                    }
            }
            var mine = new SortedSet<string>(networks.Connections.Where(c => c.JoinedTo is not null)
                .Select(c => $"{built[c.Building].X},{built[c.Building].Y} at {c.X},{c.Y} - {built[c.JoinedTo!.Building].X},{built[c.JoinedTo.Building].Y}"), StringComparer.Ordinal);
            n++;
            if (!mine.SetEquals(joins)) wrong.Add($"{name}:\n   designer {string.Join("; ", mine)}\n   game     {string.Join("; ", joins)}");

            string Lines(IEnumerable<SortedSet<string>> sets) => string.Join(" | ", sets.Where(t => t.Count > 0).Select(t => string.Join(" ", t)).Order(StringComparer.Ordinal));
            if (entities.Any(e => Text(e, "ghost") is not null)) continue; // a ghost has no pipeline
            string a = Lines(networks.All.Select(w => new SortedSet<string>(w.Connections.Where(c => c.Flow == PipeFlow.Both).Select(c => $"{c.X},{c.Y}"), StringComparer.Ordinal)));
            string b = Lines(segments.Where(p => linked.Contains(p.Key)).Select(p => p.Value));
            n++;
            if (a != b) wrong.Add($"{name}: pipelines\n   designer {a}\n   game     {b}");
        }
        Report(wrong, n);
    }
}
