using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// A car's, tank's or spidertron's prototype as the designer draws and places it (docs/vehicles.md): pictures at an
/// orientation, boxes, colour, and for a spidertron its torso and legs at rest. Cars and tanks stand at any
/// orientation; a blueprint never stores a spidertron's, which always faces north (the export run).
/// </summary>
public sealed record VehicleArt(bool Spider, Box Collision, Box Selection, Tint Color, RotatedPicture? Body, RotatedPicture? Turret,
    IReadOnlyList<SpriteLayer> SpiderBase, RotatedPicture? SpiderTorso, double Height, IReadOnlyList<SpiderLegArt> Legs)
{
    /// <summary>Its trash slots (<c>trash_inventory_size</c>): a tank's and a spidertron's 20, a car's none.</summary>
    public int Trash { get; init; }

    /// <summary>Its trunk (<c>inventory_size</c>), the same at every quality (vehicles.md §8.1).</summary>
    public int InventorySize { get; init; }

    /// <summary>Its fuel slots (a burner's <c>fuel_inventory_size</c>; none for a spidertron's void energy source) and what they burn.</summary>
    public int FuelSlots { get; init; }

    public IReadOnlyList<string> FuelCategories { get; init; } = [];

    /// <summary>Its guns, in order, each with the ammo categories it fires; each has one ammo slot.</summary>
    public IReadOnlyList<VehicleGun> Guns { get; init; } = [];

    /// <summary>Its equipment grid, or null for none (the car).</summary>
    public EquipmentGridSize? Grid { get; init; }

    /// <summary><c>allow_remote_driving</c>: a car-type vehicle with it shows "Drive remotely" (the user's tank shot; the car has none).</summary>
    public bool RemoteDriving { get; init; }

    /// <summary>The types that are cars (car, tank) and spider vehicles.</summary>
    public static readonly IReadOnlySet<string> Types = new HashSet<string>(StringComparer.Ordinal) { "car", "spider-vehicle" };

    /// <summary>
    /// The game's positions are whole 1/256ths of a tile; a vehicle placed at the cursor drops the rest toward zero
    /// (the export run: 20.37 gave 20.3671875, 5214/256; the check: -20.37 gave -20.3671875, -44.63 gave -44.6289063).
    /// </summary>
    public static double ToFixed(double v) => Math.Truncate(v * 256) / 256;

    /// <summary>A car's mask without a colour of its own: white, as the game's shots of cars placed by script show.</summary>
    public static readonly Tint CarDefault = Tint.White;

    /// <summary>A spidertron's mask without a colour (<c>default_color</c>, orange by the docs).</summary>
    public static readonly Tint SpiderDefault = new(1, 0.5, 0, 1);

    /// <summary>
    /// Where a knee stands, as a share of the way from the torso to the foot on the ground (fitted to the game's shot
    /// of a spidertron at rest, 2026-12-25; the prototype's <c>knee_distance_factor</c> is 0.4, and 1 − 0.4/2 fits).
    /// </summary>
    public static double KneeShare(double factor) => 1 - factor / 2;

    public static VehicleArt? Read(string type, JsonElement p, JsonElement raw)
    {
        if (!Types.Contains(type)) return null;
        Box collision = p.TryGetProperty("collision_box", out var cb) && Prototypes.TryReadBox(cb, out var c) ? c : new Box(-0.7, -1, 0.7, 1);
        Box selection = p.TryGetProperty("selection_box", out var sb) && Prototypes.TryReadBox(sb, out var s) ? s : collision;
        int trash = Int(p, "trash_inventory_size", 0);
        if (type == "car")
            return Window(new VehicleArt(false, collision, selection, CarDefault,
                p.TryGetProperty("animation", out var a) ? ReadAnimation(a) : null,
                p.TryGetProperty("turret_animation", out var t) ? ReadAnimation(t) : null, [], null, 0, []) { Trash = trash }, p, raw);

        var graphics = p.TryGetProperty("graphics_set", out var g) && g.ValueKind == JsonValueKind.Object ? g : default;
        var spiderBase = new List<SpriteLayer>();
        RotatedPicture? torso = null;
        if (graphics.ValueKind == JsonValueKind.Object)
        {
            int baseLayer = RenderLayers.Of(Str(graphics, "base_render_layer", "higher-object-above"));
            int torsoLayer = RenderLayers.Of(Str(graphics, "render_layer", "higher-object-above"));
            foreach (var key in new[] { "shadow_base_animation", "base_animation" })
                if (graphics.TryGetProperty(key, out var b) && ReadAnimation(b) is { } picture)
                    foreach (var l in picture.Layers) spiderBase.Add(l.Frames[0] with { Layer = l.Frames[0].Shadow ? l.Frames[0].Layer : baseLayer });
            var layers = new List<RotatedLayer>();
            foreach (var key in new[] { "shadow_animation", "animation" })
                if (graphics.TryGetProperty(key, out var b) && ReadAnimation(b) is { } picture)
                    layers.AddRange(picture.Layers.Select(l => l with { Frames = l.Frames.Select(f => f.Shadow ? f : f with { Layer = torsoLayer }).ToArray() }));
            torso = layers.Count > 0 ? new RotatedPicture(layers) : null;
        }
        double height = p.TryGetProperty("height", out var h) && h.ValueKind == JsonValueKind.Number ? h.GetDouble() : 1;
        var legs = new List<SpiderLegArt>();
        if (p.TryGetProperty("spider_engine", out var engine) && engine.TryGetProperty("legs", out var list))
        {
            var legSpecs = list.ValueKind == JsonValueKind.Array ? list.EnumerateArray().ToList() : [list];
            foreach (var spec in legSpecs)
                if (SpiderLegArt.Read(spec, raw) is { } leg) legs.Add(leg);
        }
        return Window(new VehicleArt(true, collision, selection, SpiderDefault, null, null, spiderBase, torso, height, legs) { Trash = trash }, p, raw);
    }

    /// <summary>What its window shows (vehicles.md §8.1), from the prototype: trunk, fuel, guns and grid.</summary>
    private static VehicleArt Window(VehicleArt art, JsonElement p, JsonElement raw)
    {
        int fuel = 0;
        var categories = new List<string>();
        if (p.TryGetProperty("energy_source", out var es) && es.ValueKind == JsonValueKind.Object && Str(es, "type", "") == "burner")
        {
            fuel = Int(es, "fuel_inventory_size", 0);
            if (es.TryGetProperty("fuel_categories", out var fc) && fc.ValueKind == JsonValueKind.Array)
                categories.AddRange(fc.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.String).Select(c => c.GetString()!));
            else if (es.TryGetProperty("fuel_category", out var f1) && f1.ValueKind == JsonValueKind.String) categories.Add(f1.GetString()!);
            else categories.Add("chemical");
        }
        var guns = new List<VehicleGun>();
        if (p.TryGetProperty("guns", out var g) && g.ValueKind == JsonValueKind.Array)
            foreach (var gun in g.EnumerateArray())
                if (gun.ValueKind == JsonValueKind.String)
                    guns.Add(new VehicleGun(gun.GetString()!, AmmoCategories(raw, gun.GetString()!)));
        EquipmentGridSize? grid = null;
        if (p.TryGetProperty("equipment_grid", out var eg) && eg.ValueKind == JsonValueKind.String
            && raw.TryGetProperty("equipment-grid", out var grids) && grids.TryGetProperty(eg.GetString()!, out var gp))
            grid = new EquipmentGridSize(eg.GetString()!, Int(gp, "width", 0), Int(gp, "height", 0))
            {
                Categories = gp.TryGetProperty("equipment_categories", out var gc) && gc.ValueKind == JsonValueKind.Array
                    ? gc.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.String).Select(c => c.GetString()!).ToList() : [],
                Locked = gp.TryGetProperty("locked", out var lk) && lk.ValueKind == JsonValueKind.True,
            };
        return art with
        {
            InventorySize = Int(p, "inventory_size", 0), FuelSlots = fuel, FuelCategories = categories, Guns = guns, Grid = grid,
            RemoteDriving = p.TryGetProperty("allow_remote_driving", out var rd) && rd.ValueKind == JsonValueKind.True,
        };
    }

    /// <summary>A gun's ammo categories: its <c>attack_parameters</c>' <c>ammo_category</c>, or the list <c>ammo_categories</c>.</summary>
    private static IReadOnlyList<string> AmmoCategories(JsonElement raw, string gun)
    {
        if (!raw.TryGetProperty("gun", out var guns) || !guns.TryGetProperty(gun, out var g)
            || !g.TryGetProperty("attack_parameters", out var ap) || ap.ValueKind != JsonValueKind.Object) return [];
        if (ap.TryGetProperty("ammo_categories", out var list) && list.ValueKind == JsonValueKind.Array)
            return list.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.String).Select(c => c.GetString()!).ToList();
        return ap.TryGetProperty("ammo_category", out var one) && one.ValueKind == JsonValueKind.String ? [one.GetString()!] : [];
    }

    private static string Str(JsonElement e, string name, string fallback) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : fallback;

    /// <summary>
    /// A RotatedAnimation's (or RotatedSprite's) first frame in each direction, with its layers: directions follow one
    /// another, each <c>frame_count</c> frames long; in <c>stripes</c>, each stripe holds <c>height_in_frames</c>
    /// directions, one per row.
    /// </summary>
    public static RotatedPicture? ReadAnimation(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return null;
        var parts = e.TryGetProperty("layers", out var l) && l.ValueKind == JsonValueKind.Array ? l.EnumerateArray().ToList() : [e];
        var layers = new List<RotatedLayer>();
        foreach (var part in parts)
        {
            int n = Int(part, "direction_count", 1), frames = Int(part, "frame_count", 1);
            if (n < 1) continue;
            var result = new SpriteLayer[n];
            bool ok = true;
            if (part.TryGetProperty("stripes", out var stripes) && stripes.ValueKind == JsonValueKind.Array && stripes.GetArrayLength() > 0)
            {
                if (SpriteReader.ReadLayer(part, 0) is not { } first) continue;
                // Stripes side by side make up a band of directions with frame_count columns; a band's first stripe
                // holds frame 0 (a mask that does not move repeats its stripe for the second frame).
                int d = 0, column = 0;
                foreach (var stripe in stripes.EnumerateArray())
                {
                    int rows = Int(stripe, "height_in_frames", 1), columns = Math.Max(1, Int(stripe, "width_in_frames", 1));
                    if (column == 0)
                    {
                        string file = Str(stripe, "filename", first.File);
                        for (int r = 0; r < rows && d + r < n; r++)
                            result[d + r] = first with { File = file, X = Int(stripe, "x", 0), Y = Int(stripe, "y", 0) + r * first.Height };
                    }
                    column += columns;
                    if (column >= frames) { column = 0; d += rows; }
                }
                ok = d >= n;
            }
            else
                for (int d = 0; d < n && ok; d++)
                    if (SpriteReader.ReadLayer(part, d * frames) is { } frame) result[d] = frame;
                    else ok = false;
            if (ok) layers.Add(new RotatedLayer(n, part.TryGetProperty("back_equals_front", out var bef) && bef.ValueKind == JsonValueKind.True, result));
        }
        return layers.Count > 0 ? new RotatedPicture(layers) : null;
    }

    private static int Int(JsonElement e, string name, int fallback) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : fallback;

    /// <summary>
    /// The vehicle's picture: a car's body and turret at <paramref name="orientation"/> (the turret along the body),
    /// coloured by <paramref name="color"/> or the default where a layer takes the runtime tint; a spidertron at rest,
    /// facing north, its torso raised by its height, each leg from its hip to its knee and down to its foot.
    /// </summary>
    public List<SpriteLayer> Layers(double orientation, Tint? color)
    {
        var tint = color ?? Color;
        SpriteLayer Tinted(SpriteLayer f) => f.RuntimeTint ? f with { Tint = tint, RuntimeTint = false, Overlay = true } : f;
        var layers = new List<SpriteLayer>();
        if (!Spider)
        {
            double p = RollingStockArt.Project(orientation);
            foreach (var picture in new[] { Body, Turret })
                if (picture is not null)
                    foreach (var l in picture.Layers) layers.Add(Tinted(l.Frame(p)));
            return layers;
        }
        foreach (var leg in Legs) layers.AddRange(leg.Layers(Height, tint));
        foreach (var f in SpiderBase) layers.Add(Tinted(f.Shadow ? f : f with { ShiftY = f.ShiftY - Height }));
        if (SpiderTorso is not null)
            foreach (var l in SpiderTorso.Layers)
            {
                var f = l.Frame(0);
                layers.Add(Tinted(f.Shadow ? f : f with { ShiftY = f.ShiftY - Height }));
            }
        return layers;
    }
}

/// <summary>One part of a spidertron's leg (upper or lower): its two ends and the stretchable middle between them.</summary>
public sealed record SpiderLegPart(IReadOnlyList<SpriteLayer> Top, IReadOnlyList<SpriteLayer> Middle, IReadOnlyList<SpriteLayer> Bottom,
    double MiddleFromTop, double MiddleFromBottom)
{
    public static SpiderLegPart? Read(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return null;
        IReadOnlyList<SpriteLayer> Sprite(string key) =>
            e.TryGetProperty(key, out var s) && VehicleArt.ReadAnimation(s) is { } p ? p.Layers.Select(l => l.Frames[0]).ToList() : [];
        double Num(string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
        return new SpiderLegPart(Sprite("top_end"), Sprite("middle"), Sprite("bottom_end"), Num("middle_offset_from_top"), Num("middle_offset_from_bottom"));
    }

    /// <summary>
    /// The part drawn from <paramref name="a"/> down to <paramref name="b"/> (screen tiles from the vehicle's position):
    /// each sprite hangs downward in its file, so it is turned to lie along a to b; the middle is stretched to fill
    /// the gap between its offsets; each end keeps its own shift, turned with it.
    /// </summary>
    public IEnumerable<SpriteLayer> Between((double X, double Y) a, (double X, double Y) b, int layer, Tint tint)
    {
        SpriteLayer Tinted(SpriteLayer f) => f.RuntimeTint ? f with { Tint = tint, RuntimeTint = false, Overlay = true } : f;
        double dx = b.X - a.X, dy = b.Y - a.Y, length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 1e-6) yield break;
        double ux = dx / length, uy = dy / length;
        double angle = Math.Atan2(-dx, dy) * 180 / Math.PI;
        // A sprite's own shift is along the leg (y) and across it (x): turned, the across axis is (uy, -ux) rotated…
        SpriteLayer Place(SpriteLayer s, double x, double y) =>
            s with { ShiftX = x + s.ShiftX * uy + s.ShiftY * ux, ShiftY = y - s.ShiftX * ux + s.ShiftY * uy, Angle = angle, Layer = layer };
        foreach (var m in Middle)
        {
            double from = MiddleFromTop, to = Math.Max(MiddleFromTop, length - MiddleFromBottom);
            double span = to - from, native = m.Height * m.Scale / SpriteLayer.PixelsPerTile;
            if (span > 0 && native > 0)
            {
                double cx = a.X + ux * (from + to) / 2, cy = a.Y + uy * (from + to) / 2;
                yield return Tinted(Place(m with { Stretch = span / native }, cx, cy));
            }
        }
        foreach (var t in Top) yield return Tinted(Place(t, a.X, a.Y));
        foreach (var bt in Bottom) yield return Tinted(Place(bt, b.X, b.Y));
    }
}

/// <summary>A spidertron's leg at rest: where it hangs from the torso, where its foot stands, and its parts.</summary>
public sealed record SpiderLegArt(double MountX, double MountY, double GroundX, double GroundY, double KneeHeight, double KneeFactor,
    SpiderLegPart? Upper, SpiderLegPart? Lower, IReadOnlyList<SpriteLayer> Joint, int Layer)
{
    public static SpiderLegArt? Read(JsonElement spec, JsonElement raw)
    {
        static (double, double) Vec(JsonElement e, string key)
        {
            if (!e.TryGetProperty(key, out var v)) return (0, 0);
            if (v.ValueKind == JsonValueKind.Array && v.GetArrayLength() >= 2) return (v[0].GetDouble(), v[1].GetDouble());
            if (v.ValueKind == JsonValueKind.Object) return (v.GetProperty("x").GetDouble(), v.GetProperty("y").GetDouble());
            return (0, 0);
        }
        if (!spec.TryGetProperty("leg", out var name) || name.ValueKind != JsonValueKind.String) return null;
        if (!raw.TryGetProperty("spider-leg", out var legs) || !legs.TryGetProperty(name.GetString()!, out var leg)) return null;
        var (mx, my) = Vec(spec, "mount_position");
        var (gx, gy) = Vec(spec, "ground_position");
        double Num(string key, double fallback) => leg.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : fallback;
        var g = leg.TryGetProperty("graphics_set", out var gs) ? gs : default;
        SpiderLegPart? Part(string key) => g.ValueKind == JsonValueKind.Object && g.TryGetProperty(key, out var part) ? SpiderLegPart.Read(part) : null;
        IReadOnlyList<SpriteLayer> joint = g.ValueKind == JsonValueKind.Object && g.TryGetProperty("joint", out var j) && VehicleArt.ReadAnimation(j) is { } jp
            ? jp.Layers.Select(l => l.Frames[0]).ToList() : [];
        int layer = RenderLayers.Of("higher-object-above");
        return new SpiderLegArt(mx, my, gx, gy, Num("knee_height", 1), Num("knee_distance_factor", 0.5), Part("upper_part"), Part("lower_part"), joint, layer);
    }

    /// <summary>The leg drawn at rest for a torso raised by <paramref name="height"/>: hip, knee, foot in screen tiles.</summary>
    public IEnumerable<SpriteLayer> Layers(double height, Tint tint)
    {
        var hip = (MountX, MountY - height);
        double share = VehicleArt.KneeShare(KneeFactor);
        var knee = (GroundX * share, GroundY * share - KneeHeight);
        var foot = (GroundX, GroundY);
        var result = new List<SpriteLayer>();
        if (Upper is not null) result.AddRange(Upper.Between(hip, knee, Layer, tint));
        if (Lower is not null) result.AddRange(Lower.Between(knee, foot, Layer, tint));
        foreach (var j in Joint)
            result.Add((j.RuntimeTint ? j with { Tint = tint, RuntimeTint = false, Overlay = true } : j)
                with { ShiftX = j.ShiftX + knee.Item1, ShiftY = j.ShiftY + knee.Item2, Layer = Layer });
        return result;
    }
}

/// <summary>A vehicle's gun (<c>guns</c>) and the ammo categories it fires, from its <c>attack_parameters</c>.</summary>
public sealed record VehicleGun(string Name, IReadOnlyList<string> AmmoCategories);

/// <summary>A vehicle's equipment grid prototype: its name and size in cells.</summary>
public sealed record EquipmentGridSize(string Name, int Width, int Height)
{
    /// <summary>The equipment categories it takes (<c>equipment_categories</c>).</summary>
    public IReadOnlyList<string> Categories { get; init; } = [];

    /// <summary><c>locked</c>: the user can't put equipment in or take it out.</summary>
    public bool Locked { get; init; }

    /// <summary>Its size at a quality: each way grown by the quality's bonus (vehicles.md §9.1; the run: a legendary tank's is 11×13).</summary>
    public (int Width, int Height) At(QualityInfo? quality) =>
        (Width + (quality?.GridWidthBonus ?? 0), Height + (quality?.GridHeightBonus ?? 0));

    /// <summary>
    /// Whether <paramref name="art"/> fits with its top-left at (x, y) in a grid of <paramref name="size"/> (§9.1): the grid
    /// isn't locked and takes one of its categories, and every cell it covers is inside and not in <paramref name="taken"/>.
    /// </summary>
    public bool Fits(EquipmentArt art, int x, int y, (int Width, int Height) size, IReadOnlySet<(int X, int Y)> taken)
    {
        if (Locked || !art.Categories.Any(Categories.Contains)) return false;
        foreach (var (cx, cy) in art.Cells())
        {
            int gx = x + cx, gy = y + cy;
            if (gx < 0 || gy < 0 || gx >= size.Width || gy >= size.Height || taken.Contains((gx, gy))) return false;
        }
        return true;
    }
}

/// <summary>A piece of equipment as a grid draws it: its shape's size in cells and its <c>sprite</c>.</summary>
public sealed record EquipmentArt(int Width, int Height, SpriteLayer? Sprite)
{
    /// <summary>Its categories (<c>categories</c>): it fits a grid that takes one of them.</summary>
    public IReadOnlyList<string> Categories { get; init; } = [];

    /// <summary>A <c>manual</c> shape's cells; null for a <c>full</c> one, which covers its width × height.</summary>
    public IReadOnlyList<(int X, int Y)>? Points { get; init; }

    /// <summary>The item it stands for in <c>items</c> (<c>take_result</c>, else its own name).</summary>
    public string Item { get; init; } = "";

    /// <summary>The cells it covers, from its top-left corner.</summary>
    public IEnumerable<(int X, int Y)> Cells()
    {
        if (Points is { } points)
        {
            foreach (var p in points) yield return p;
            yield break;
        }
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++) yield return (x, y);
    }
}
