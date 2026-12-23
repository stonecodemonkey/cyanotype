namespace Blueprint.GameData;

/// <summary>
/// How the game's wires hang (m4-design-step6 §4, measured on the game's screenshots of runs 1 and 2). A wire point
/// stands above the ground by its height h, its <c>shadow</c> y less its <c>wire</c> y; its shadow falls a slant × h
/// to the right of where the wire meets the ground. A wire hangs below the straight line between its ends by
/// <c>4 × S × t × (1 − t)</c>, t from 0 to 1 along it; lowered by d, a point's shadow comes back by slant × d.
/// </summary>
public static class WireSag
{
    /// <summary>
    /// The sag S at mid-span, in tiles: <c>min(0.215 × span, 0.66, 0.82 × h)</c>, h the lower end's height (for the
    /// wire's own colour). 0 when an end has no height, as a wire to a building's centre.
    /// </summary>
    public static double Sag(double span, double heightA, double heightB) =>
        Math.Max(0, Math.Min(Math.Min(0.215 * span, 0.66), 0.82 * Math.Min(heightA, heightB)));

    /// <summary>The sag between two wire points, by their heights and the span between them.</summary>
    public static double Sag(WirePoint a, WirePoint b) =>
        Sag(Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)), Height(a), Height(b));

    /// <summary>How far the point stands above the ground, in tiles.</summary>
    public static double Height(WirePoint p) => p.ShadowY - p.Y;

    /// <summary>How far right its shadow falls for each tile of height; 0 for a point with no height.</summary>
    public static double Slant(WirePoint p) => Height(p) > 1e-6 ? (p.ShadowX - p.X) / Height(p) : 0;

    /// <summary>How far the wire hangs below the straight line at t.</summary>
    public static double Drop(double sag, double t) => 4 * sag * t * (1 - t);

    /// <summary>
    /// The shadow's point at t: along the straight line between the shadow points, brought back (left) by the drop
    /// there times the slant there, the slant interpolated from one end's to the other's.
    /// </summary>
    public static (double X, double Y) ShadowAt(WirePoint a, WirePoint b, double sag, double t)
    {
        double slant = Slant(a) + (Slant(b) - Slant(a)) * t;
        return (a.ShadowX + (b.ShadowX - a.ShadowX) * t - Drop(sag, t) * slant, a.ShadowY + (b.ShadowY - a.ShadowY) * t);
    }
}
