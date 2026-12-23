namespace Blueprint.GameData;

/// <summary>
/// Which of its four pictures a pole shows (m4-design-step6 §4, poles' facing): the game turns a pole's crossbar
/// square to its copper wires, and a blueprint doesn't keep it. From the game's screenshots of single wires (run 1):
/// wires down the screen show picture 0, up-right 1, across 2, down-right 3. With wires several ways the designer
/// takes their mean direction (a line's, so a wire left counts as one right), to check in game.
/// </summary>
public static class PoleFacing
{
    /// <summary>The picture for a pole at (x, y) wired to poles at these places; 0 with no wires, or when they cancel out.</summary>
    public static int Of(double x, double y, IEnumerable<(double X, double Y)> others)
    {
        double c = 0, s = 0;
        foreach (var (ox, oy) in others)
        {
            double dx = ox - x, dy = oy - y;
            if (dx * dx + dy * dy < 1e-9) continue;
            double angle = 2 * Math.Atan2(dy, dx);   // doubled: a line's direction, either way along it
            c += Math.Cos(angle);
            s += Math.Sin(angle);
        }
        if (c * c + s * s < 1e-6) return 0;
        double mean = Math.Atan2(s, c) / 2;          // -90° to 90°, y down the screen
        int step = ((int)Math.Round(mean / (Math.PI / 4)) % 4 + 4) % 4;   // 0 across, 1 down-right, 2 down, 3 up-right
        return step switch { 0 => 2, 1 => 3, 2 => 0, _ => 1 };
    }
}
