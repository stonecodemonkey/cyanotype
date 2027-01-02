namespace Blueprint.GameData;

/// <summary>
/// The zooms the canvas goes through: whole screen pixels a tile, so that every copy of a building is drawn alike
/// (docs/zoom-steps.md). From 4 up, each doubling has four steps. Scales are in WPF units a tile; a step is that times
/// the display's scaling.
/// </summary>
public static class ZoomSteps
{
    /// <summary>The farthest step, in screen pixels a tile: the one that isn't whole, for a blueprint wider than the window at 1.</summary>
    public const double Farthest = 0.5;

    /// <summary>A step divided by the scaling and multiplied back is the same step.</summary>
    private const double Same = 1e-9;

    private static readonly double[] Steps = Make();

    private static double[] Make()
    {
        var steps = new List<double> { Farthest, 1, 2, 3 };
        for (double doubling = 4; doubling <= 4096; doubling *= 2)
            foreach (double part in new[] { 1, 1.25, 1.5, 1.75 }) steps.Add(doubling * part);
        return [.. steps];
    }

    /// <summary>The next step in (direction above 0) or out from a scale, which may lie between two; the scale itself at the end.</summary>
    public static double Next(double scale, int direction, double dpi, double max)
    {
        double pixels = scale * dpi;
        if (direction > 0)
        {
            foreach (double step in Steps)
                if (step > pixels * (1 + Same)) return step <= max * dpi * (1 + Same) ? step / dpi : scale;
            return scale;
        }
        for (int i = Steps.Length - 1; i >= 0; i--)
            if (Steps[i] < pixels * (1 - Same)) return Steps[i] / dpi;
        return scale;
    }

    /// <summary>The largest step no larger than a scale; the farthest when there is none.</summary>
    public static double Fitting(double scale, double dpi)
    {
        for (int i = Steps.Length - 1; i > 0; i--)
            if (Steps[i] <= scale * dpi * (1 + Same)) return Steps[i] / dpi;
        return Farthest / dpi;
    }
}

/// <summary>
/// Counts a wheel's movement into clicks: touchpads and fine wheels send less than a click at a time, which adds up.
/// Turning the other way starts again.
/// </summary>
public sealed class WheelClicks
{
    public const int Click = 120;
    private int _left;

    /// <summary>The whole clicks a movement completes, below 0 for out; the rest is kept.</summary>
    public int Turn(int delta)
    {
        if (Math.Sign(delta) == -Math.Sign(_left)) _left = 0;
        _left += delta;
        int clicks = _left / Click;
        _left -= clicks * Click;
        return clicks;
    }

    public void Reset() => _left = 0;
}
