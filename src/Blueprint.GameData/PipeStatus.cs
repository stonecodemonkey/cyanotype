namespace Blueprint.GameData;

/// <summary>The status bar's words for the pipe networks under the cursor (docs/pipe-network.md §6.2).</summary>
public static class PipeStatus
{
    /// <param name="typeOf">A building's prototype type, by its place in the blueprint's list.</param>
    public static string? Of(IReadOnlyList<PipeNetwork> networks, Func<int, string?> typeOf)
    {
        if (networks.Count == 0) return null;
        if (networks.Count > 1)
        {
            var known = networks.Where(n => n.Fluids.Count > 0).Select(Fluids).Distinct(StringComparer.Ordinal).ToList();
            return "Pipelines: " + (known.Count > 0 ? string.Join(", ", known) : Unknown);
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
        return "Pipeline: " + (network.Fluids.Count > 0 ? Fluids(network) : Unknown) + Count(pipes, "pipe") + Count(tanks, "tank") + Count(machines, "machine");
    }

    private const string Unknown = "no known fluid";

    private static string Count(int n, string what) => n == 0 ? "" : FormattableString.Invariant($", {n:N0} {what}{(n == 1 ? "" : "s")}");

    private static string Fluids(PipeNetwork network)
    {
        var names = network.Fluids.Select(f => f.Replace('-', ' ')).ToList();
        return names.Count == 1 ? names[0] : $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]} meet";
    }
}
