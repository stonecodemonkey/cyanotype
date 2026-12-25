using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>One layer of a rotated picture: a frame per direction, read once.</summary>
public sealed record RotatedLayer(int Count, bool BackEqualsFront, SpriteLayer[] Frames)
{
    /// <summary>
    /// The frame for a projected heading <paramref name="p"/> (turns): round(p × N) mod N; a layer that looks the same
    /// from either end covers half a turn with its N frames (m5-plan §5 B3).
    /// </summary>
    public SpriteLayer Frame(double p)
    {
        int n = Count;
        int i = BackEqualsFront ? (int)Math.Round((p % 0.5 + 0.5) % 0.5 * 2 * n) % n : (int)Math.Round((p % 1 + 1) % 1 * n) % n;
        return Frames[i];
    }
}

/// <summary>A RotatedSprite's layers.</summary>
public sealed record RotatedPicture(IReadOnlyList<RotatedLayer> Layers)
{
    public static RotatedPicture? Read(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return null;
        var layers = new List<RotatedLayer>();
        var parts = e.TryGetProperty("layers", out var l) && l.ValueKind == JsonValueKind.Array ? l.EnumerateArray().ToList() : [e];
        foreach (var part in parts)
        {
            int n = part.TryGetProperty("direction_count", out var dc) && dc.ValueKind == JsonValueKind.Number ? dc.GetInt32() : 1;
            if (n < 1) continue;
            bool backEqualsFront = part.TryGetProperty("back_equals_front", out var bef) && bef.ValueKind == JsonValueKind.True;
            var frames = new SpriteLayer[n];
            bool ok = true;
            for (int i = 0; i < n && ok; i++)
            {
                if (SpriteReader.ReadLayer(part, i) is { } frame) frames[i] = frame;
                else ok = false;
            }
            if (ok) layers.Add(new RotatedLayer(n, backEqualsFront, frames));
        }
        return layers.Count > 0 ? new RotatedPicture(layers) : null;
    }
}

/// <summary>
/// A locomotive's or wagon's prototype as the designer uses it (m5-plan §5): how it stands on track, how it is drawn,
/// its boxes, and what its window shows.
/// </summary>
/// <summary>
/// How a vehicle stands off the ground (D6): its height and rise (height per tile, climbing the way it faces) at its
/// centre and at each joint; <see cref="OnRamp"/> picks the sloped pictures, <see cref="Raised"/> the elevated layers.
/// </summary>
public readonly record struct Lift(double Height, double Rise, double FrontHeight, double FrontRise, double BackHeight, double BackRise,
    bool OnRamp, bool Raised);

public sealed record RollingStockArt(
    double JointDistance, double ConnectionDistance, Box Collision, Tint Color, bool CopyColorDefault,
    RotatedPicture? Body, RotatedPicture? Wheels, RotatedPicture? CannonBase, RotatedPicture? CannonBarrel,
    SpriteLayer? Minimap, double FluidCapacity, bool QualityAffectsCapacity, bool QualityAffectsInventory, int FuelSlots,
    double CannonShiftVertical = 0, double CannonShiftHorizontal = 0, double CannonHeight = 0)
{
    /// <summary>The fuel categories a locomotive burns (<c>energy_source.fuel_categories</c>, default chemical).</summary>
    public IReadOnlyList<string> FuelCategories { get; init; } = [];

    /// <summary>A cargo wagon's slots (<c>inventory_size</c>); an artillery wagon's ammo slots.</summary>
    public int InventorySize { get; init; }

    /// <summary>
    /// The pictures on a ramp (<c>sloped</c>): per straight heading (north, east, south, west; north and east only where
    /// the back looks like the front), 40 frames, the 20th level, fewer climbing the way it faces, more going down.
    /// </summary>
    public RotatedPicture? BodySloped { get; init; }
    public RotatedPicture? WheelsSloped { get; init; }
    public RotatedPicture? CannonBaseSloped { get; init; }
    public RotatedPicture? CannonBarrelSloped { get; init; }

    /// <summary>Degrees of apparent slope between sloped frames (<c>slope_angle_between_frames</c>).</summary>
    public double SlopeStep { get; init; } = 1.333;

    /// <summary>
    /// The sloped frame for a heading and a rise (height per tile, climbing the way it faces): the apparent angle,
    /// atan(rise × <see cref="ProjectionY"/>), in steps of <see cref="SlopeStep"/> from the heading's level frame
    /// (fitted to the game's shots of a locomotive at every 2 tiles along a ramp, up and down, D8 step 5).
    /// </summary>
    public SpriteLayer SlopedFrame(RotatedLayer layer, double orientation, double rise)
    {
        int headings = Math.Max(1, layer.Count / 40);
        int h = (int)Math.Round(((orientation % 1) + 1) % 1 * 4) % 4;
        if (h >= headings) { h -= 2; rise = -rise; }
        h = Math.Clamp(h, 0, headings - 1);
        int k = (int)Math.Round(Math.Atan(Math.Abs(rise) * ProjectionY) * 180 / Math.PI / SlopeStep);
        int i = rise >= 0 ? 20 - Math.Min(k, 20) : 20 + Math.Min(k, 19);
        return layer.Frames[Math.Clamp(h * 40 + i, 0, layer.Count - 1)];
    }

    /// <summary>The types that are rolling stock.</summary>
    public static readonly IReadOnlySet<string> Types = new HashSet<string>(StringComparer.Ordinal)
    {
        "locomotive", "cargo-wagon", "fluid-wagon", "artillery-wagon", "infinity-cargo-wagon",
    };

    /// <summary>How far apart joined vehicles' centres stand along the track: <c>joint_distance</c> + <c>connection_distance</c> (7).</summary>
    public double Spacing => JointDistance + ConnectionDistance;

    /// <summary>
    /// The game's view, for the frame of a picture with <c>apply_projection</c>: a heading's y is stretched by this
    /// before it is turned back into a turn (fitted to the game's screenshots of trains on diagonals and curves).
    /// </summary>
    public static double ProjectionY { get; set; } = Math.Sqrt(2);

    /// <summary>How much of <c>cannon_base_height</c> lifts the cannon on the screen (fitted to the game's screenshots).</summary>
    public static double CannonRise { get; set; } = 0.5;

    /// <summary>A heading (turns, 0 north, clockwise) as the picture's frame sees it.</summary>
    public static double Project(double orientation)
    {
        double a = orientation * 2 * Math.PI;
        double p = Math.Atan2(Math.Sin(a), Math.Cos(a) * ProjectionY) / (2 * Math.PI);
        return p < 0 ? p + 1 : p;
    }

    public static RollingStockArt? Read(string type, JsonElement p)
    {
        if (!Types.Contains(type)) return null;
        double Num(string name, double fallback) => p.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : fallback;
        bool Flag(string name) => p.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
        RotatedPicture? Rotated(string name) =>
            p.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Object && v.TryGetProperty("rotated", out var r) ? RotatedPicture.Read(r) : null;
        RotatedPicture? Sloped(string name) =>
            p.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Object && v.TryGetProperty("sloped", out var r) ? RotatedPicture.Read(r) : null;
        double SlopeStep(string name) =>
            p.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Object && v.TryGetProperty("slope_angle_between_frames", out var s)
            && s.ValueKind == JsonValueKind.Number ? s.GetDouble() : 1.333;

        Box collision = p.TryGetProperty("collision_box", out var cb) && Prototypes.TryReadBox(cb, out var b) ? b : new Box(-0.6, -2.4, 0.6, 2.4);
        var color = new Tint(0.92, 0.07, 0, 1);
        if (p.TryGetProperty("color", out var c) && Prototypes.TryReadColor(c, out var rgb))
            color = new Tint(rgb.R / 255.0, rgb.G / 255.0, rgb.B / 255.0, c.ValueKind == JsonValueKind.Object && c.TryGetProperty("a", out var a) ? a.GetDouble() : 1);
        SpriteLayer? minimap = p.TryGetProperty("minimap_representation", out var mm) ? SpriteReader.ReadLayer(mm, 0) : null;
        int fuel = p.TryGetProperty("energy_source", out var es) && es.ValueKind == JsonValueKind.Object
            && es.TryGetProperty("fuel_inventory_size", out var fs) && fs.ValueKind == JsonValueKind.Number ? fs.GetInt32() : 0;
        return new RollingStockArt(Num("joint_distance", 4), Num("connection_distance", 3), collision, color,
            p.TryGetProperty("default_copy_color_from_train_stop", out var cc) ? cc.ValueKind == JsonValueKind.True : type == "locomotive",
            Rotated("pictures"), Rotated("wheels"), Rotated("cannon_base_pictures"), Rotated("cannon_barrel_pictures"),
            minimap, Num("capacity", 0), Flag("quality_affects_capacity"), Flag("quality_affects_inventory_size"), fuel,
            Num("cannon_base_shift_when_vertical", 0), Num("cannon_base_shift_when_horizontal", 0), Num("cannon_base_height", 0))
        {
            FuelCategories = fuel == 0 ? [] : FuelCategoriesOf(es),
            InventorySize = (int)Num("inventory_size", 0),
            BodySloped = Sloped("pictures"), WheelsSloped = Sloped("wheels"),
            CannonBaseSloped = Sloped("cannon_base_pictures"), CannonBarrelSloped = Sloped("cannon_barrel_pictures"),
            SlopeStep = SlopeStep("pictures"),
        };
    }

    private static List<string> FuelCategoriesOf(JsonElement energy)
    {
        if (energy.TryGetProperty("fuel_categories", out var fc) && fc.ValueKind == JsonValueKind.Array)
            return fc.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.String).Select(c => c.GetString()!).ToList();
        if (energy.TryGetProperty("fuel_category", out var f1) && f1.ValueKind == JsonValueKind.String) return [f1.GetString()!];
        return ["chemical"];
    }

    /// <summary>
    /// The vehicle's picture at <paramref name="orientation"/>: the body, coloured by <paramref name="color"/> (the
    /// vehicle's, else the prototype's) where a layer takes the runtime tint; the wheels at the joints, each turned to
    /// <paramref name="wheelHeadings"/> where track runs under it; an artillery wagon's cannon, parked along it.
    /// Shifts are relative to the vehicle's position.
    /// </summary>
    public List<SpriteLayer> Layers(double orientation, Tint? color, double? frontWheel = null, double? backWheel = null, Lift? lift = null)
    {
        var layers = new List<SpriteLayer>();
        double p = Project(orientation);
        double a = orientation * 2 * Math.PI, hx = Math.Sin(a), hy = -Math.Cos(a), half = JointDistance / 2;
        var l0 = lift ?? default;
        bool sloped = lift is { OnRamp: true };
        // Raised: drawn up by the height, in the elevated layers; the shadow stays on the ground, moved east by
        // train_on_elevated_rail_shadow_shift_multiplier's x times the height (D6).
        // The wheels keep their own layer, under the deck, each at its joint's height but sorted with the body, so the
        // ramp's front hides them as in the game.
        SpriteLayer Raise(SpriteLayer f, double height, bool keepLayer = false) => height <= 0 && l0.Height <= 0 ? f
            : f.Shadow ? f with { ShiftX = f.ShiftX + ShadowShift * height }
            : f with { ShiftY = f.ShiftY - height, Layer = l0.Raised && !keepLayer ? ElevatedLayer : f.Layer,
                SortY = !l0.OnRamp || (l0.Raised && !keepLayer) ? f.SortY : f.SortY - l0.Height + RampSort - (keepLayer ? WheelSort : 0) };
        if (((sloped ? WheelsSloped : null) ?? Wheels) is { } wheels)
            foreach (var (sx, wheel, height, rise) in new[] { (half, frontWheel, l0.FrontHeight, l0.FrontRise), (-half, backWheel, l0.BackHeight, l0.BackRise) })
                foreach (var l in wheels.Layers)
                {
                    var f = sloped && WheelsSloped is not null ? SlopedFrame(l, orientation, rise) : l.Frame(Project(wheel ?? orientation));
                    layers.Add(Raise(f with { ShiftX = f.ShiftX + hx * sx, ShiftY = f.ShiftY + hy * sx }, height, keepLayer: true));
                }
        if (((sloped ? BodySloped : null) ?? Body) is { } body)
            foreach (var l in body.Layers)
            {
                var f = sloped && BodySloped is not null ? SlopedFrame(l, orientation, l0.Rise) : l.Frame(p);
                layers.Add(Raise(f.RuntimeTint ? f with { Tint = color ?? Color, RuntimeTint = false, Overlay = true } : f, l0.Height));
            }
        // The cannon parks along the wagon: moved along its heading by the shift for a wagon running up and down or
        // across the screen, blended by the heading in between.
        double along = CannonShiftHorizontal * hx * hx + CannonShiftVertical * hy * hy;
        double up = CannonHeight * CannonRise;
        foreach (var (part, slopedPart) in new[] { (CannonBarrel, CannonBarrelSloped), (CannonBase, CannonBaseSloped) }) // the base covers the barrel's inner end
            if (((sloped ? slopedPart : null) ?? part) is { } picture)
                foreach (var l in picture.Layers)
                {
                    var f = sloped && slopedPart is not null ? SlopedFrame(l, orientation, l0.Rise) : l.Frame(p);
                    layers.Add(Raise(f with { ShiftX = f.ShiftX + hx * along, ShiftY = f.ShiftY + hy * along - (f.Shadow ? 0 : up) }, l0.Height));
                }
        return layers;
    }

    /// <summary>How far east a raised vehicle's shadow moves per tile of height (<c>train_on_elevated_rail_shadow_shift_multiplier</c> x).</summary>
    public static double ShadowShift { get; set; } = Math.Sqrt(2);

    /// <summary>
    /// On a ramp a vehicle stays in its own layer, sorted by where it is drawn (its position less its height, plus
    /// this), among the ramp's strips (<c>slice_origin</c>), so the ramp's front draws over it as in the game's shots.
    /// </summary>
    public static double RampSort { get; set; }

    /// <summary>How much earlier a vehicle's wheels sort on a ramp than its body: behind the ramp's rails, as the game hides them.</summary>
    public static double WheelSort { get; set; } = 1;

    /// <summary>The render layer of a vehicle on elevated track (a ramp's keeps its own).</summary>
    public static readonly int ElevatedLayer = RenderLayers.Of("elevated-object");

    /// <summary>
    /// The selection box's centre offset from the vehicle's position, in screen terms, as the game's
    /// <c>LuaEntity.selection_box</c> gave it (the session, m5-plan §5 B3): read at 0, 0.125, 0.25 and 0.5; other
    /// headings take the nearest reading, its x negated from 0.5 to 1. The box is 2 by 6 turned to the orientation.
    /// </summary>
    public static (double X, double Y) SelectionOffset(string type, double orientation)
    {
        bool locomotive = type == "locomotive";
        double o = Trains(orientation);
        bool mirrored = o > 0.5;
        if (mirrored) o = 1 - o;
        (double X, double Y) r = o switch
        {
            < 0.0625 => locomotive ? (0, 0) : (0, 0.297),
            < 0.1875 => locomotive ? (-0.25, -0.25) : (-0.398, -0.102),
            < 0.375 => (0, -0.5),
            _ => locomotive ? (0, 0) : (0, 0.297),
        };
        return mirrored ? (-r.X, r.Y) : r;
    }

    private static double Trains(double o) => (o % 1 + 1) % 1;

    /// <summary>The corners of a box turned to an orientation about (x, y).</summary>
    public static (double X, double Y)[] Corners(Box box, double x, double y, double orientation)
    {
        double a = orientation * 2 * Math.PI, cos = Math.Cos(a), sin = Math.Sin(a);
        var corners = new (double, double)[4];
        var local = new[] { (box.Left, box.Top), (box.Right, box.Top), (box.Right, box.Bottom), (box.Left, box.Bottom) };
        for (int i = 0; i < 4; i++)
        {
            var (lx, ly) = local[i];
            corners[i] = (x + lx * cos - ly * sin, y + lx * sin + ly * cos);
        }
        return corners;
    }

    /// <summary>Whether two convex quadrilaterals overlap (separating axes), touching edges not counted.</summary>
    public static bool Overlap((double X, double Y)[] a, (double X, double Y)[] b)
    {
        foreach (var shape in new[] { a, b })
            for (int i = 0; i < shape.Length; i++)
            {
                var (p, q) = (shape[i], shape[(i + 1) % shape.Length]);
                double nx = q.Y - p.Y, ny = p.X - q.X;
                double minA = double.MaxValue, maxA = double.MinValue, minB = double.MaxValue, maxB = double.MinValue;
                foreach (var (x, y) in a) { double d = x * nx + y * ny; minA = Math.Min(minA, d); maxA = Math.Max(maxA, d); }
                foreach (var (x, y) in b) { double d = x * nx + y * ny; minB = Math.Min(minB, d); maxB = Math.Max(maxB, d); }
                double len = Math.Sqrt(nx * nx + ny * ny);
                if (maxA <= minB + 1e-6 * len || maxB <= minA + 1e-6 * len) return false;
            }
        return true;
    }
}
