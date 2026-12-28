using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>A colour multiplier, each part 0 to 1.</summary>
public readonly record struct Tint(double R, double G, double B, double A)
{
    public static readonly Tint White = new(1, 1, 1, 1);
    public bool IsWhite => R == 1 && G == 1 && B == 1 && A == 1;
}

/// <summary>
/// One layer of an entity's picture: a rectangle of a game PNG, placed relative to the entity's
/// position. A layer of Width×Height pixels at Scale covers Width×Scale/32 tiles, centred on
/// the entity's position plus Shift (in tiles). A layer may be stretched along its height
/// (Stretch) and turned about its centre (Angle, in degrees clockwise): an inserter's arm.
/// </summary>
public sealed record SpriteLayer(
    string File, int X, int Y, int Width, int Height,
    double ShiftX, double ShiftY, double Scale,
    bool Shadow, Tint Tint, bool RuntimeTint, int Layer = RenderLayers.Object, double Angle = 0, double Stretch = 1, bool Overlay = false,
    double SortY = 0)
{
    public const double PixelsPerTile = 32;
    public double TilesWide => Width * Scale / PixelsPerTile;
    public double TilesHigh => Height * Scale * Stretch / PixelsPerTile;
}

/// <summary>
/// The game's render layers that entity pictures use, in drawing order (from the RenderLayer
/// list in the prototype docs). Within a layer, entities are drawn from the top down.
/// </summary>
public static class RenderLayers
{
    private static readonly string[] Order =
    [
        // below the floor: rails' ground layers, in the game's order (M5)
        "rail-stone-path-lower", "rail-stone-path", "rail-tie", "decorative", "ground-patch", "ground-patch-higher", "ground-patch-higher2",
        "rail-chain-signal-metal", "rail-screw", "rail-metal", "remnants",
        "floor", "transport-belt", "transport-belt-reader", "transport-belt-endings", "floor-mechanics-under-corpse", "corpse", "floor-mechanics", "item",
        "lower-object", "lower-object-above-shadow", "lower-object-overlay", "object-under", "object",
        "cargo-hatch", "higher-object-under", "higher-object-above", "train-stop-top", "above-inserters",
        // above everything on the ground: elevated rails (M5 stage D)
        "under-elevated", "elevated-rail-stone-path-lower", "elevated-rail-stone-path", "elevated-rail-tie", "elevated-rail-screw",
        "elevated-rail-metal", "elevated-rail-above-metal", "elevated-lower-object", "elevated-object", "elevated-higher-object",
    ];

    /// <summary>"object", the layer entities draw in unless they say otherwise (its index in the list above).</summary>
    public const int Object = 23;

    /// <summary>The layer's place in the drawing order; unknown names draw with "object".</summary>
    public static int Of(string? name)
    {
        int i = name is null ? -1 : Array.IndexOf(Order, name);
        return i < 0 ? Object : i;
    }
}

/// <summary>
/// Reads the game's picture formats (Sprite, Animation, RotatedSprite, Sprite4Way, Animation4Way,
/// sheets, layers, stripes, lists of pictures) into flat layers for frame 0 of one direction.
/// </summary>
public static class SpriteReader
{
    public static readonly string[] DirectionNames = ["north", "east", "south", "west"];

    /// <summary>The direction index 0-3 (north, east, south, west) for a blueprint's 16-way direction.</summary>
    public static int Direction4(int direction16) => ((direction16 + 2) / 4) % 4;

    /// <summary>Appends the layers of <paramref name="e"/> for direction <paramref name="dir4"/> to <paramref name="into"/>.</summary>
    public static void Read(JsonElement e, int dir4, List<SpriteLayer> into) => Read(e, dir4, into, RenderLayers.Object);

    /// <summary>As <see cref="Read(JsonElement, int, List{SpriteLayer})"/>; a picture's render_layer applies to the layers inside it.</summary>
    public static void Read(JsonElement e, int dir4, List<SpriteLayer> into, int layer)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.Array:
                foreach (var item in e.EnumerateArray()) Read(item, dir4, into, layer);
                return;
            case JsonValueKind.Object:
                break;
            default:
                return;
        }
        if (Str(e, "render_layer") is { } named) layer = RenderLayers.Of(named);

        // One picture per direction (Sprite4Way, Animation4Way, and the like).
        if (HasAnyDirection(e))
        {
            if (PickDirection(e, dir4) is { } chosen) Read(chosen, dir4, into, layer);
            return;
        }
        if (e.TryGetProperty("sheets", out var sheets) && sheets.ValueKind == JsonValueKind.Array)
        {
            foreach (var sheet in sheets.EnumerateArray()) ReadSheet(sheet, dir4, into, layer);
            return;
        }
        if (e.TryGetProperty("sheet", out var single) && single.ValueKind == JsonValueKind.Object)
        {
            ReadSheet(single, dir4, into, layer);
            return;
        }
        if (e.TryGetProperty("layers", out var layers) && layers.ValueKind == JsonValueKind.Array)
        {
            foreach (var part in layers.EnumerateArray()) Read(part, dir4, into, layer);
            return;
        }
        if (ReadLayer(e, RotatedFrame(e, dir4)) is { } l) into.Add(l with { Layer = layer });
    }

    /// <summary>
    /// Variation <paramref name="k"/> (from 0) of a SpriteVariations picture: a "sheet" (or "sheets")
    /// of variation_count frames, line_length to a row, each of its layers alike; or a list of pictures, one each.
    /// </summary>
    public static void ReadVariation(JsonElement e, int k, List<SpriteLayer> into)
    {
        if (e.ValueKind == JsonValueKind.Array)
        {
            if (k < e.GetArrayLength()) Read(e[k], 0, into);
            return;
        }
        if (e.ValueKind != JsonValueKind.Object) return;
        if (e.TryGetProperty("sheets", out var sheets) && sheets.ValueKind == JsonValueKind.Array)
        {
            foreach (var sheet in sheets.EnumerateArray()) ReadVariation(sheet, k, into);
            return;
        }
        if (e.TryGetProperty("sheet", out var one) && one.ValueKind == JsonValueKind.Object)
        {
            ReadVariation(one, k, into);
            return;
        }
        if (e.TryGetProperty("layers", out var layers) && layers.ValueKind == JsonValueKind.Array)
        {
            foreach (var part in layers.EnumerateArray()) ReadVariation(part, k, into);
            return;
        }
        // A layer shared by every variation (a wall's shadow) repeats its frame repeat_count times.
        if (ReadLayer(e, k / Math.Max(1, Int(e, "repeat_count") ?? 1)) is { } l) into.Add(l);
    }

    /// <summary>
    /// For a RotatedSprite or RotatedAnimation (direction_count over 1), frame 0 of the direction
    /// facing <paramref name="dir4"/>: directions run clockwise from north, and an animation keeps
    /// each direction's frame_count frames together. 0 for any other picture.
    /// </summary>
    internal static int RotatedFrame(JsonElement e, int dir4)
    {
        int directions = Int(e, "direction_count") ?? 1;
        if (directions <= 1) return 0;
        int direction = (int)Math.Round(dir4 * directions / 4.0) % directions;
        return direction * Math.Max(1, Int(e, "frame_count") ?? 1);
    }

    private static bool HasAnyDirection(JsonElement e)
    {
        foreach (string name in DirectionNames)
            if (e.TryGetProperty(name, out var v) && v.ValueKind is JsonValueKind.Object or JsonValueKind.Array) return true;
        return false;
    }

    /// <summary>The picture for a direction; a missing south uses north and a missing west uses east, as the game does.</summary>
    private static JsonElement? PickDirection(JsonElement e, int dir4)
    {
        int[] order = dir4 switch
        {
            0 => [0, 2, 1, 3],
            1 => [1, 3, 0, 2],
            2 => [2, 0, 3, 1],
            _ => [3, 1, 2, 0],
        };
        foreach (int d in order)
            if (e.TryGetProperty(DirectionNames[d], out var v) && v.ValueKind is JsonValueKind.Object or JsonValueKind.Array) return v;
        return null;
    }

    /// <summary>A sheet holds one frame per direction, side by side: 4 frames N E S W, 2 frames N/S then E/W, 8 frames with diagonals.</summary>
    private static void ReadSheet(JsonElement sheet, int dir4, List<SpriteLayer> into, int layer)
    {
        int frames = Int(sheet, "frames") ?? 4;
        int index = frames switch
        {
            4 => dir4,
            2 => dir4 % 2,
            8 => dir4 * 2,
            _ => 0,
        };
        if (ReadLayer(sheet, index, sheetLayout: true) is { } l) into.Add(l with { Layer = layer });
    }

    /// <summary>
    /// One sprite's frame <paramref name="frame"/>, or null if it is a light, a glow, or unreadable.
    /// With <paramref name="keepGlow"/>, a glow is kept (a wall's red light by a gate, which the game's
    /// screenshots show by day as drawn).
    /// </summary>
    internal static SpriteLayer? ReadLayer(JsonElement e, int frame, bool sheetLayout = false, bool keepGlow = false)
    {
        if (Bool(e, "draw_as_light") || Bool(e, "draw_as_glow") && !keepGlow) return null;
        if (e.TryGetProperty("blend_mode", out var blend) && blend.ValueKind == JsonValueKind.String
            && blend.GetString()!.StartsWith("additive", StringComparison.Ordinal)) return null;

        string? file = Str(e, "filename");
        int x = Int(e, "x") ?? 0, y = Int(e, "y") ?? 0;
        if (e.TryGetProperty("position", out var pos) && pos.ValueKind == JsonValueKind.Array && pos.GetArrayLength() >= 2)
        {
            x = pos[0].GetInt32();
            y = pos[1].GetInt32();
        }
        if (file is null && e.TryGetProperty("filenames", out var files) && files.ValueKind == JsonValueKind.Array && files.GetArrayLength() > 0)
        {
            // Frames spread over several files, lines_per_file rows of line_length each.
            int perFile = (Int(e, "line_length") ?? 0) * (Int(e, "lines_per_file") ?? 0);
            int fileIndex = perFile > 0 ? Math.Min(frame / perFile, files.GetArrayLength() - 1) : 0;
            if (perFile > 0) frame -= fileIndex * perFile;
            file = files[fileIndex].GetString();
        }
        if (file is null && e.TryGetProperty("stripes", out var stripes) && stripes.ValueKind == JsonValueKind.Array && stripes.GetArrayLength() > 0)
        {
            var first = stripes[0];
            file = Str(first, "filename");
            x = Int(first, "x") ?? 0;
            y = Int(first, "y") ?? 0;
        }
        if (file is null || !file.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return null;

        int? w = Int(e, "width"), h = Int(e, "height");
        if (e.TryGetProperty("size", out var size))
        {
            if (size.ValueKind == JsonValueKind.Number) w = h = size.GetInt32();
            else if (size.ValueKind == JsonValueKind.Array && size.GetArrayLength() >= 2)
            {
                w = size[0].GetInt32();
                h = size[1].GetInt32();
            }
        }
        if (w is not > 0 || h is not > 0) return null;

        if (frame > 0)
        {
            if (sheetLayout)
                x += frame * w.Value;
            else
            {
                int lineLength = Int(e, "line_length") ?? 0;
                int column = lineLength > 0 ? frame % lineLength : frame;
                int row = lineLength > 0 ? frame / lineLength : 0;
                x += column * w.Value;
                y += row * h.Value;
            }
        }

        (double sx, double sy) = Vector(e, "shift");
        return new SpriteLayer(file, x, y, w.Value, h.Value, sx, sy,
            Num(e, "scale") ?? 1, Bool(e, "draw_as_shadow"), ReadTint(e), Bool(e, "apply_runtime_tint"));
    }

    private static Tint ReadTint(JsonElement e) => e.TryGetProperty("tint", out var t) ? ReadColor(t) : Tint.White;

    /// <summary>The game's Color, as a list or by name, 0 to 1 or 0 to 255; white for anything else.</summary>
    internal static Tint ReadColor(JsonElement t)
    {
        double r, g, b, a = 1;
        if (t.ValueKind == JsonValueKind.Array && t.GetArrayLength() >= 3)
        {
            r = t[0].GetDouble();
            g = t[1].GetDouble();
            b = t[2].GetDouble();
            if (t.GetArrayLength() >= 4) a = t[3].GetDouble();
        }
        else if (t.ValueKind == JsonValueKind.Object)
        {
            r = Num(t, "r") ?? 0;
            g = Num(t, "g") ?? 0;
            b = Num(t, "b") ?? 0;
            a = Num(t, "a") ?? 1;
        }
        else return Tint.White;
        // The game takes 0-255 when any part is over 1.
        if (r > 1 || g > 1 || b > 1 || a > 1)
        {
            r /= 255;
            g /= 255;
            b /= 255;
            a = a > 1 ? a / 255 : a;
        }
        return new Tint(r, g, b, a);
    }

    private static (double, double) Vector(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v)) return (0, 0);
        if (v.ValueKind == JsonValueKind.Array && v.GetArrayLength() >= 2) return (v[0].GetDouble(), v[1].GetDouble());
        if (v.ValueKind == JsonValueKind.Object) return (Num(v, "x") ?? 0, Num(v, "y") ?? 0);
        return (0, 0);
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int? Int(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? (int)Math.Round(v.GetDouble()) : null;

    private static double? Num(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

    private static bool Bool(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
}
