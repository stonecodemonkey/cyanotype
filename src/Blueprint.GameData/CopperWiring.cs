namespace Blueprint.GameData;

/// <summary>
/// Copper wire by hand (m4-design-step6 §3). Poles and the power switch take it:
/// <list type="bullet">
/// <item>a pole on connector 5; a power switch on 5, its left side, or 6, its right;</item>
/// <item>two of them join when their centres are no farther apart than the smaller of their reaches, as the copper the
/// designer lays by itself (<see cref="PoleWiring"/>): a pole's <c>maximum_wire_distance</c> grown by its quality, a
/// switch's <c>wire_max_distance</c> (10 in the game);</item>
/// <item>a switch joins another switch, one side to the other (run 2); a pole joins a pole or a switch side.</item>
/// </list>
/// The prototypes set no limit on the number of copper wires (only <c>auto_connect_up_to_n_wires</c>, for placing), and
/// neither does the designer.
/// </summary>
public static class CopperWiring
{
    /// <summary>A pole's copper connector, and a power switch's left side.</summary>
    public const int Left = 5;

    /// <summary>A power switch's right side.</summary>
    public const int Right = 6;

    /// <summary>Whether it takes copper wire.</summary>
    public static bool Takes(EntityInfo info) => info.Pole is not null || info.Type == "power-switch" && info.SwitchReach > 0;

    /// <summary>How far its copper reaches; 0 when it takes none.</summary>
    /// <param name="poleBonus">What its quality adds, if it is a pole (<see cref="QualityInfo.PoleReachBonus"/>).</param>
    public static double Reach(EntityInfo info, double poleBonus = 0) =>
        info.Pole is { } pole ? pole.Reach + poleBonus : info.Type == "power-switch" ? info.SwitchReach : 0;

    /// <summary>Whether a copper wire reaches between the two, standing at these centres.</summary>
    public static bool InReach(EntityInfo a, double ax, double ay, EntityInfo b, double bx, double by, double aPoleBonus = 0, double bPoleBonus = 0)
    {
        if (!Takes(a) || !Takes(b)) return false;
        double reach = Math.Min(Reach(a, aPoleBonus), Reach(b, bPoleBonus));
        return Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by)) <= reach + 1e-6;
    }

    /// <summary>
    /// The connector a wire takes on it, for a cursor at (x, y) from its centre: a switch's side nearer the cursor, by
    /// its wire points when it has them; 5 for a pole.
    /// </summary>
    public static int Connector(EntityInfo info, double x, double y)
    {
        if (info.Type != "power-switch") return Left;
        if (info.WirePoints?[0] is { } points && points.TryGetValue(Left, out var l) && points.TryGetValue(Right, out var r))
            return (x - r.X) * (x - r.X) + (y - r.Y) * (y - r.Y) < (x - l.X) * (x - l.X) + (y - l.Y) * (y - l.Y) ? Right : Left;
        return x > 0 ? Right : Left;
    }
}
