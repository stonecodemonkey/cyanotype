namespace Blueprint.GameData;

/// <summary>The status bar's words for the pipe networks under the cursor (docs/pipe-network.md §6.2, docs/pipeline-extent.md §4).</summary>
public static class PipeStatus
{
    /// <param name="typeOf">A building's prototype type, by its place in the blueprint's list.</param>
    public static string? Of(IReadOnlyList<PipeNetwork> networks, Func<int, string?> typeOf)
    {
        if (networks.Count == 0) return null;
        if (networks.Count > 1)
        {
            // Each fluid once; those nothing says are left out, unless there is nothing else. An overextended one always shows, by itself.
            var parts = new List<string>();
            foreach (var n in networks)
                if (n.Overextended) parts.Add($"{(n.Fluids.Count > 0 ? Fluids(n) : Unknown)} (overextended, {Extent(n)})");
                else if (n.Fluids.Count > 0 && !parts.Contains(Fluids(n))) parts.Add(Fluids(n));
            return "Pipelines: " + (parts.Count > 0 ? string.Join(", ", parts) : Unknown);
        }
        var network = networks[0];
        int pipes = 0, tanks = 0, machines = 0;
        foreach (int b in network.Buildings)
            switch (typeOf(b))
            {
                case "pipe" or "pipe-to-ground" or "infinity-pipe": pipes++; break;
                case "storage-tank": tanks++; break;
                default: machines++; break;
            }
        return (network.Overextended ? "Pipeline overextended: " : "Pipeline: ") + (network.Fluids.Count > 0 ? Fluids(network) : Unknown)
            + Count(pipes, "pipe") + Count(tanks, "tank") + Count(machines, "machine") + (network.Extent is null ? "" : ", extent " + Extent(network));
    }

    /// <summary>The notice while any pipeline is overextended; null for none.</summary>
    public static string? Notice(int overextended) =>
        overextended == 0 ? null : FormattableString.Invariant($"{overextended:N0} pipeline{(overextended == 1 ? "" : "s")} overextended");

    /// <summary>As the game's tooltip: "17/320", the extent rounded up.</summary>
    private static string Extent(PipeNetwork n) =>
        FormattableString.Invariant($"{Math.Ceiling(n.Extent!.Value - PipeNetworks.Hair):0}/{n.Limit:0.##}");

    private const string Unknown = "no known fluid";

    private static string Count(int n, string what) => n == 0 ? "" : FormattableString.Invariant($", {n:N0} {what}{(n == 1 ? "" : "s")}");

    private static string Fluids(PipeNetwork network)
    {
        var names = network.Fluids.Select(f => f.Replace('-', ' ')).ToList();
        return names.Count == 1 ? names[0] : $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]} meet";
    }
}
