using System.Windows.Media;

namespace Blueprint.Render;

/// <summary>Frozen brushes and pens, one style per family of entity types.</summary>
public static class Styles
{
    private static readonly List<Brush> _fills = [];
    private static readonly List<Pen> _outlines = [];
    private static readonly Dictionary<string, int> _byType = new(StringComparer.Ordinal);

    public static readonly int UnknownStyle;

    static Styles()
    {
        UnknownStyle = Add(Color.FromRgb(0x70, 0x70, 0x70));
        Family(Color.FromRgb(0xB8, 0x9A, 0x3A), "transport-belt", "underground-belt", "splitter", "lane-splitter", "loader", "loader-1x1", "linked-belt");
        Family(Color.FromRgb(0x4F, 0x7F, 0xB8), "inserter");
        Family(Color.FromRgb(0x3E, 0x8E, 0x8A), "pipe", "pipe-to-ground", "pump", "storage-tank", "valve", "infinity-pipe", "offshore-pump");
        Family(Color.FromRgb(0x9A, 0x55, 0x45), "electric-pole", "power-switch", "substation");
        Family(Color.FromRgb(0x5E, 0x6B, 0x80), "assembling-machine", "furnace", "rocket-silo", "lab");
        Family(Color.FromRgb(0x6E, 0x5A, 0x48), "straight-rail", "curved-rail-a", "curved-rail-b", "half-diagonal-rail", "rail-ramp",
            "elevated-straight-rail", "elevated-curved-rail-a", "elevated-curved-rail-b", "elevated-half-diagonal-rail",
            "rail-support", "rail-signal", "rail-chain-signal", "train-stop", "legacy-straight-rail", "legacy-curved-rail");
        Family(Color.FromRgb(0x4E, 0x8A, 0x4E), "arithmetic-combinator", "decider-combinator", "constant-combinator",
            "selector-combinator", "programmable-speaker", "display-panel", "lamp");
        Family(Color.FromRgb(0x8A, 0x74, 0x52), "container", "logistic-container", "infinity-container", "linked-container", "proxy-container", "cargo-bay");
        Family(Color.FromRgb(0x7A, 0x5E, 0x8E), "beacon", "roboport");
        Family(Color.FromRgb(0x8E, 0x6A, 0x3A), "mining-drill");
        Family(Color.FromRgb(0xA0, 0x5A, 0x3A), "boiler", "generator", "reactor", "heat-pipe", "burner-generator", "fusion-reactor", "fusion-generator");
        Family(Color.FromRgb(0x6A, 0x80, 0x5A), "solar-panel", "accumulator", "lightning-attractor");
        Family(Color.FromRgb(0x8E, 0x4A, 0x4A), "wall", "gate", "ammo-turret", "electric-turret", "fluid-turret", "artillery-turret", "land-mine");
    }

    public static int Count => _fills.Count;

    public static Brush Fill(int style) => _fills[style];
    public static Pen Outline(int style) => _outlines[style];

    /// <summary>The style for a prototype type; types outside the families get a colour from their name.</summary>
    public static int For(string type)
    {
        lock (_byType)
        {
            if (_byType.TryGetValue(type, out int style)) return style;
            uint h = 2166136261;
            foreach (char c in type) h = (h ^ c) * 16777619;
            double hue = h % 360;
            style = Add(FromHsv(hue, 0.35, 0.55));
            _byType[type] = style;
            return style;
        }
    }

    private static void Family(Color color, params string[] types)
    {
        int style = Add(color);
        foreach (string t in types) _byType[t] = style;
    }

    private static int Add(Color fill)
    {
        var brush = new SolidColorBrush(fill);
        brush.Freeze();
        var edge = new SolidColorBrush(Color.FromRgb((byte)(fill.R * 0.55), (byte)(fill.G * 0.55), (byte)(fill.B * 0.55)));
        edge.Freeze();
        var pen = new Pen(edge, 1);
        pen.Freeze();
        _fills.Add(brush);
        _outlines.Add(pen);
        return _fills.Count - 1;
    }

    private static Color FromHsv(double h, double s, double v)
    {
        double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c;
        (double r, double g, double b) = (h / 60) switch
        {
            < 1 => (c, x, 0d),
            < 2 => (x, c, 0d),
            < 3 => (0d, c, x),
            < 4 => (0d, x, c),
            < 5 => (x, 0d, c),
            _ => (c, 0d, x),
        };
        return Color.FromRgb((byte)((r + m) * 255), (byte)((g + m) * 255), (byte)((b + m) * 255));
    }
}
