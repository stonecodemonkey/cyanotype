using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>The squares a pole powers (docs/power-and-robots.md §2), as the game's own answers for 321 placements (tools/power-robots-look).</summary>
public static class PowerReach
{
    /// <summary>The furthest the engine lets a pole power.</summary>
    public const double MaxReach = 64;

    /// <summary>The square a pole at (x, y) powers, at its quality (<see cref="MachineSettings.PoleAt"/>); null for one that powers nothing.</summary>
    public static Box? Area(double x, double y, PoleInfo pole) => pole.SupplyArea > 0
        ? new Box(x - pole.SupplyArea, y - pole.SupplyArea, x + pole.SupplyArea, y + pole.SupplyArea)
        : null;
}

/// <summary>How far a roboport's robots go, in tiles each way from its position; quality leaves them as they are.</summary>
/// <param name="Logistic">Its <c>logistics_radius</c>.</param>
/// <param name="Construction">Its <c>construction_radius</c>.</param>
/// <param name="Connection">Its <c>logistics_connection_distance</c>, by default its logistic radius.</param>
/// <param name="DrawLogistic">Whether its logistic area is drawn (<c>draw_logistic_radius_visualization</c>).</param>
/// <param name="DrawConstruction">Whether its construction area is drawn (<c>draw_construction_radius_visualization</c>).</param>
public sealed record RoboportInfo(double Logistic, double Construction, double Connection, bool DrawLogistic = true, bool DrawConstruction = true)
{
    internal static RoboportInfo? Read(string type, JsonElement p)
    {
        if (type != "roboport") return null;
        double? Number(string key) => p.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
        bool Drawn(string key) => !(p.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.False);
        double logistic = Number("logistics_radius") ?? 0;
        return new RoboportInfo(logistic, Number("construction_radius") ?? 0, Number("logistics_connection_distance") ?? logistic,
            Drawn("draw_logistic_radius_visualization"), Drawn("draw_construction_radius_visualization"));
    }
}

/// <summary>A roboport where it stands.</summary>
public readonly record struct Roboport(double X, double Y, RoboportInfo Info);

/// <summary>Which roboports make one network (docs/power-and-robots.md §3): in the game's answers, joined up to 50 tiles apart each way, not at 51.</summary>
public static class RoboportNetworks
{
    /// <summary>Whether two roboports are joined: their connection squares meet, edges that only touch included.</summary>
    public static bool Joined(Roboport a, Roboport b) =>
        Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) <= a.Info.Connection + b.Info.Connection + 1e-9;

    /// <summary>The roboports joined to one, straight or through others, itself first; and each two that are joined, once.</summary>
    public static (IReadOnlyList<int> Ports, IReadOnlyList<(int A, int B)> Links) From(IReadOnlyList<Roboport> all, int start)
    {
        var ports = new List<int> { start };
        var links = new List<(int, int)>();
        var found = new bool[all.Count];
        var done = new bool[all.Count];
        found[start] = true;
        for (int k = 0; k < ports.Count; k++)
        {
            int at = ports[k];
            done[at] = true;
            for (int i = 0; i < all.Count; i++)
            {
                if (done[i] || !Joined(all[at], all[i])) continue;
                links.Add((at, i));
                if (!found[i]) ports.Add(i);
                found[i] = true;
            }
        }
        return (ports, links);
    }
}
