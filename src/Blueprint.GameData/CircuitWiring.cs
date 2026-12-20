using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// How a building takes red and green wire, as the game's own <c>can_wire_reach</c> answers (2.1, 2026-12-20,
/// 16 pairs of buildings, along a line and diagonally):
/// <list type="bullet">
/// <item>two poles connect when their centres are no farther apart than the smaller of their reaches, as copper does;</item>
/// <item>any other two connect when the gap between their selection boxes is no more than the smaller reach
/// (an inserter's is 9: two inserters reach 9 tiles along a row and 7 diagonally);</item>
/// <item>a building's reach is its <c>circuit_wire_max_distance</c> (none or 0: it takes no red or green wire), a
/// pole's its <c>maximum_wire_distance</c> grown by its quality (only poles' reach changes with quality); the
/// power switch names neither and reaches 10. This agrees with the game's <c>get_max_circuit_wire_distance</c>
/// for all 1,039 entity prototypes of 2.1 with Space Age and the user's mods (105 take red and green wire).</item>
/// </list>
/// A combinator has an input side and an output side (<c>input_connection_bounding_box</c>, <c>output_...</c>):
/// a wire on the input takes connectors 1 and 2, on the output 3 and 4.
/// </summary>
/// <param name="Reach">How far its red and green wires reach.</param>
/// <param name="InputBox">A combinator's input side, facing north; null for one-sided buildings.</param>
/// <param name="OutputBox">A combinator's output side, facing north.</param>
public sealed record CircuitWiring(double Reach, Box? InputBox = null, Box? OutputBox = null)
{
    /// <summary>The power switch's reach: its prototype names none, and the game gives it 10.</summary>
    public const double PowerSwitchReach = 10;

    /// <summary>Whether it has two sides (a combinator's input and output).</summary>
    public bool TwoSided => InputBox is not null && OutputBox is not null;

    internal static CircuitWiring? Read(string type, JsonElement p, PoleInfo? pole)
    {
        double reach = pole?.Reach ?? (type == "power-switch" ? PowerSwitchReach
            : p.TryGetProperty("circuit_wire_max_distance", out var r) && r.ValueKind == JsonValueKind.Number ? r.GetDouble() : 0);
        if (reach <= 0) return null;
        Box? input = p.TryGetProperty("input_connection_bounding_box", out var ib) && Prototypes.TryReadBox(ib, out var i) ? i : null;
        Box? output = p.TryGetProperty("output_connection_bounding_box", out var ob) && Prototypes.TryReadBox(ob, out var o) ? o : null;
        return new CircuitWiring(reach, input, output);
    }

    /// <summary>A box facing north turned to a direction (0, 4, 8 or 12 of 16).</summary>
    public static Box Turn(Box b, int direction) => (direction / 4 % 4) switch
    {
        1 => new Box(-b.Bottom, b.Left, -b.Top, b.Right),
        2 => new Box(-b.Right, -b.Bottom, -b.Left, -b.Top),
        3 => new Box(b.Top, -b.Right, b.Bottom, -b.Left),
        _ => b,
    };

    /// <summary>
    /// Whether a red or green wire reaches between two buildings standing at these places and facing these
    /// ways, as the game measures it.
    /// </summary>
    /// <param name="aPoleBonus">What a's quality adds to its reach, if it is a pole (<see cref="QualityInfo.PoleReachBonus"/>).</param>
    public static bool InReach(EntityInfo a, double ax, double ay, int adir, EntityInfo b, double bx, double by, int bdir,
        double aPoleBonus = 0, double bPoleBonus = 0)
    {
        if (a.Circuit is not { } ca || b.Circuit is not { } cb) return false;
        double reach = Math.Min(ca.Reach + (a.Pole is null ? 0 : aPoleBonus), cb.Reach + (b.Pole is null ? 0 : bPoleBonus));
        if (a.Pole is not null && b.Pole is not null)
            return Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by)) <= reach + 1e-6;
        var sa = Turn(a.SelectionBox ?? a.CollisionBox, adir);
        var sb = Turn(b.SelectionBox ?? b.CollisionBox, bdir);
        double dx = Math.Max(0, Math.Max(bx + sb.Left - (ax + sa.Right), ax + sa.Left - (bx + sb.Right)));
        double dy = Math.Max(0, Math.Max(by + sb.Top - (ay + sa.Bottom), ay + sa.Top - (by + sb.Bottom)));
        return Math.Sqrt(dx * dx + dy * dy) <= reach + 1e-6;
    }

    /// <summary>
    /// Which side of a combinator a point over it is on: true for the output, false for the input (the half
    /// nearer the point when it's in neither box). Always false for a one-sided building.
    /// </summary>
    public bool IsOutputSide(double x, double y, int direction)
    {
        if (!TwoSided) return false;
        var i = Turn(InputBox!.Value, direction);
        var o = Turn(OutputBox!.Value, direction);
        static double Distance(Box b, double px, double py)
        {
            double cx = (b.Left + b.Right) / 2, cy = (b.Top + b.Bottom) / 2;
            return (px - cx) * (px - cx) + (py - cy) * (py - cy);
        }
        return Distance(o, x, y) < Distance(i, x, y);
    }
}
