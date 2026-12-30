using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// A collision mask: the collision layers an entity or tile is on, one bit each, numbered by
/// <see cref="CollisionLayers"/>. Two things collide when they share a layer.
/// </summary>
public readonly record struct CollisionMask(ulong Layers, bool NotCollidingWithItself = false)
{
    public bool Collides(CollisionMask other) =>
        (Layers & other.Layers) != 0 && !(NotCollidingWithItself && other.NotCollidingWithItself && Layers == other.Layers);
}

/// <summary>The game's collision layers (the dump's collision-layer prototypes), each given a bit.</summary>
public sealed class CollisionLayers
{
    private readonly Dictionary<string, int> _bits = new(StringComparer.Ordinal);

    public ulong Bit(string name)
    {
        if (!_bits.TryGetValue(name, out int bit))
        {
            if (_bits.Count >= 64) return 0; // more layers than bits: a mod's extra layers are ignored past 64
            bit = _bits.Count;
            _bits[name] = bit;
        }
        return 1UL << bit;
    }

    /// <summary>The layer names in a mask, for messages.</summary>
    public IEnumerable<string> Names(ulong layers) => _bits.Where(kv => (layers & (1UL << kv.Value)) != 0).Select(kv => kv.Key);

    /// <summary>A CollisionMaskConnector (<c>{"layers": {...}, "not_colliding_with_itself": ...}</c>).</summary>
    public CollisionMask Read(JsonElement mask)
    {
        ulong layers = 0;
        if (mask.TryGetProperty("layers", out var l) && l.ValueKind == JsonValueKind.Object)
            foreach (var layer in l.EnumerateObject())
                if (layer.Value.ValueKind == JsonValueKind.True) layers |= Bit(layer.Name);
        return new CollisionMask(layers,
            mask.TryGetProperty("not_colliding_with_itself", out var n) && n.ValueKind == JsonValueKind.True);
    }
}

/// <summary>A building's surface condition: a surface property it needs between Min and Max (inclusive).</summary>
public sealed record SurfaceCondition(string Property, double Min, double Max);

/// <summary>
/// One of a building's tile buildability rules: every tile touching Area (in tiles, for the
/// building facing north) must be on one of the Required layers (when any are given) and on
/// none of the Colliding layers.
/// </summary>
public sealed record TileRule(Box Area, ulong Required, ulong Colliding);

/// <summary>What the game checks before a building goes on a surface.</summary>
public sealed record PlacementRules(CollisionMask Mask, IReadOnlyList<SurfaceCondition> Conditions, IReadOnlyList<TileRule> TileRules);

/// <summary>A surface a blueprint can be for: a planet, or a space platform; its properties with the defaults filled in.</summary>
public sealed record Surface(string Name, string Title, bool Platform, IReadOnlyDictionary<string, double> Properties, IReadOnlyList<IconLayer> Icon);

public enum Verdict
{
    /// <summary>It can go there.</summary>
    Allowed,
    /// <summary>The game takes it, but won't build it until the tiles are right (a platform building off its foundation).</summary>
    NotBuildableYet,
    /// <summary>The game won't place it there.</summary>
    Refused,
}

/// <summary>
/// The answer for one building: the verdict, and why when it isn't <see cref="Verdict.Allowed"/>.
/// <paramref name="Missing"/>: the cells that want foundation, which force build lays (the game's
/// Shift+click); <paramref name="Marks"/>: what the game marks red, in world tiles (the cells
/// missing foundation, or a thruster's flame path that something is in); <paramref name="Replaces"/>: the
/// index of the building it replaces (a gate placed on a wall), else -1; <paramref name="Clears"/>: the indices
/// of the buildings in the way that super-forced build (Ctrl+Shift+click) removes, else null.
/// </summary>
public readonly record struct PlacementCheck(Verdict Verdict, string? Why = null,
    IReadOnlyList<(int X, int Y)>? Missing = null, IReadOnlyList<Box>? Marks = null, int Replaces = -1,
    IReadOnlyList<int>? Clears = null)
{
    public static readonly PlacementCheck Allowed = new(Verdict.Allowed);
}

/// <summary>
/// What a tile item lays and where (its <c>place_as_tile</c>): the tile under it must not be on
/// a <paramref name="Condition"/> layer, or with <paramref name="Invert"/> must be (platform
/// foundation goes only on empty space); with <paramref name="OnlyOn"/>, it must be one of those
/// tiles (landfill on water).
/// </summary>
public sealed record TilePlacement(string Item, string Tile, ulong Condition, bool Invert, IReadOnlySet<string>? OnlyOn)
{
    public static TilePlacement? Read(string item, JsonElement prototype, CollisionLayers layers)
    {
        if (!prototype.TryGetProperty("place_as_tile", out var p) || p.ValueKind != JsonValueKind.Object) return null;
        if (!p.TryGetProperty("result", out var r) || r.ValueKind != JsonValueKind.String) return null;
        ulong condition = p.TryGetProperty("condition", out var c) && c.ValueKind == JsonValueKind.Object ? layers.Read(c).Layers : 0;
        bool invert = p.TryGetProperty("invert", out var i) && i.ValueKind == JsonValueKind.True;
        HashSet<string>? only = null;
        if (p.TryGetProperty("tile_condition", out var tc) && tc.ValueKind == JsonValueKind.Array)
            only = tc.EnumerateArray().Where(t => t.ValueKind == JsonValueKind.String).Select(t => t.GetString()!).ToHashSet(StringComparer.Ordinal);
        return new TilePlacement(item, r.GetString()!, condition, invert, only);
    }

    /// <summary>
    /// Whether it can be laid on a cell whose tile is <paramref name="under"/> (its name and mask;
    /// null for a planet's unknown ground beyond the blueprint's tiles). Laying the same tile again
    /// changes nothing and isn't asked here.
    /// </summary>
    public bool CanGoOn((string Name, CollisionMask Mask)? under, Func<string, bool> canBeCovered)
    {
        if (under is not { } tile)
            return !Invert; // unknown ground: assumed fit, except for a tile that needs a particular layer under it (empty space)
        if (!canBeCovered(tile.Name)) return false;
        if (OnlyOn is not null && !OnlyOn.Contains(tile.Name)) return false;
        bool hits = (tile.Mask.Layers & Condition) != 0;
        return Invert ? hits : !hits;
    }
}

/// <summary>
/// The game's placement rules for one building on a surface: its surface conditions, the tiles
/// under it against its collision mask, and its tile buildability rules. Overlap with other
/// buildings is checked by the scene, which knows where they are.
/// </summary>
public static class Placement
{
    /// <summary>
    /// Checks a building at (x, y) facing <paramref name="direction16"/> on <paramref name="surface"/>.
    /// <paramref name="tileAt"/> gives the collision mask of the tile at a cell, or null where the
    /// tile isn't known (a planet's ground beyond the blueprint's own tiles). <paramref name="fix"/>:
    /// the tile force build lays where one is missing (platform foundation), or null where it lays none.
    /// </summary>
    /// <remarks>
    /// As the game does (checked by the user, 2026-12-19): cells that want foundation are marked
    /// and wait for it (force build lays it); a cell a rule wants kept clear (the thruster's flame
    /// path, the asteroid collector's reach) that isn't refuses the building, force build or not.
    /// </remarks>
    public static PlacementCheck Check(EntityInfo info, double x, double y, int direction16, Surface surface,
        Func<int, int, CollisionMask?> tileAt, CollisionLayers layers, CollisionMask? fix = null)
    {
        if (info.Rules is not { } rules) return PlacementCheck.Allowed;
        foreach (var c in rules.Conditions)
        {
            double value = surface.Properties.GetValueOrDefault(c.Property);
            if (value < c.Min || value > c.Max)
                return new(Verdict.Refused, $"{info.Name} can't go on {surface.Title}: it needs {c.Property} {Range(c)}, and {surface.Title} has {Number(value)}.");
        }

        int way = SpriteReader.Direction4(direction16);
        var missing = new List<(int X, int Y)>();
        var unfixable = new List<(int X, int Y)>();
        string? why = null;

        var box = Turn(info.CollisionBox, way);
        foreach (var (tx, ty) in TilesTouching(x + box.Left, y + box.Top, x + box.Right, y + box.Bottom))
            if (tileAt(tx, ty) is { } tile && rules.Mask.Collides(tile))
            {
                if (fix is { } f && !rules.Mask.Collides(f)) missing.Add((tx, ty));
                else unfixable.Add((tx, ty));
            }
        if (missing.Count + unfixable.Count > 0)
            why = surface.Platform
                ? $"{info.Name} is off the foundation: Shift+click lays the foundation with it, as the game's force build does."
                : $"{info.Name} can't stand on the tiles under it.";

        foreach (var rule in rules.TileRules)
        {
            var area = Turn(rule.Area, way);
            var world = new Box(x + area.Left, y + area.Top, x + area.Right, y + area.Bottom);
            foreach (var (tx, ty) in TilesTouching(world.Left, world.Top, world.Right, world.Bottom))
            {
                if (tileAt(tx, ty) is not { } tile || Meets(rule, tile)) continue;
                if (fix is { } f && Meets(rule, f))
                {
                    if (!missing.Contains((tx, ty))) missing.Add((tx, ty));
                    why ??= $"{info.Name} needs {Words(rule.Required, layers, surface)} {Where(rule.Area, info.CollisionBox)}: Shift+click lays it, as the game's force build does.";
                    continue;
                }
                // A cell that has to stay clear isn't: the game refuses it outright, showing the footprint and the whole area.
                return new(Verdict.Refused, $"{info.Name} needs {Words(rule.Required, layers, surface)} {Where(rule.Area, info.CollisionBox)}.",
                    Marks: [new Box(x + box.Left, y + box.Top, x + box.Right, y + box.Bottom), world]);
            }
        }
        if (why is null) return PlacementCheck.Allowed;
        var marks = missing.Concat(unfixable).Select(c => new Box(c.X, c.Y, c.X + 1, c.Y + 1)).ToList();
        return new(Verdict.NotBuildableYet, why, unfixable.Count == 0 ? missing : null, marks);
    }

    private static bool Meets(TileRule rule, CollisionMask tile) =>
        (rule.Required == 0 || (tile.Layers & rule.Required) != 0) && (tile.Layers & rule.Colliding) == 0;

    /// <summary>A collision box's size in whole tiles: the game makes boxes a little smaller than their tiles.</summary>
    public static double Tiles(double size) => Math.Max(1, Math.Ceiling(size - 0.01));

    /// <summary>
    /// Where a building in hand stands with the cursor at (x, y): its position in the middle of a tile where it is an
    /// odd number of tiles across and on a tile's edge where it is even, as the game places it
    /// (<c>tile_width</c> and <c>tile_height</c>, else its collision box rounded up), on its build grid. Its box may
    /// stand off its position (an offshore pump reaches out over the water): that doesn't move it.
    /// </summary>
    public static (double X, double Y) Snap(EntityInfo info, double x, double y, int direction16)
    {
        var (w, h) = info.HandFootprint ?? (Tiles(info.CollisionBox.Width), Tiles(info.CollisionBox.Height));
        if (direction16 is 4 or 12) (w, h) = (h, w);
        int grid = Math.Max(1, info.BuildGrid);
        return (Math.Round((x - w / 2) / grid) * grid + w / 2, Math.Round((y - h / 2) / grid) * grid + h / 2);
    }

    /// <summary>A building's box turned to its direction in sixteenths; a diagonal one keeps its box as it is.</summary>
    public static Box Facing(Box b, int direction16) => direction16 % 4 == 0 ? Turn(b, direction16 / 4) : b;

    /// <summary>A box for a building facing north, turned to face <paramref name="way"/> (0 north, 1 east, 2 south, 3 west), clockwise.</summary>
    public static Box Turn(Box b, int way) => way switch
    {
        1 => new Box(-b.Bottom, b.Left, -b.Top, b.Right),
        2 => new Box(-b.Right, -b.Bottom, -b.Left, -b.Top),
        3 => new Box(b.Top, -b.Right, b.Bottom, -b.Left),
        _ => b,
    };

    /// <summary>The cells a box overlaps (touching an edge doesn't count).</summary>
    public static IEnumerable<(int X, int Y)> TilesTouching(double left, double top, double right, double bottom)
    {
        const double edge = 1e-6;
        for (int x = (int)Math.Floor(left + edge); x <= (int)Math.Floor(right - edge); x++)
            for (int y = (int)Math.Floor(top + edge); y <= (int)Math.Floor(bottom - edge); y++)
                yield return (x, y);
    }

    private static string Range(SurfaceCondition c) =>
        c.Min == c.Max ? $"of {Number(c.Min)}"
        : double.IsInfinity(c.Max) ? $"of at least {Number(c.Min)}"
        : double.IsInfinity(c.Min) ? $"of at most {Number(c.Max)}"
        : $"between {Number(c.Min)} and {Number(c.Max)}";

    private static string Number(double v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The tiles a rule asks for, in words.</summary>
    private static string Words(ulong required, CollisionLayers layers, Surface surface)
    {
        var names = layers.Names(required).Select(n => n switch
        {
            "ground_tile" => surface.Platform ? "foundation" : "ground",
            "empty_space" => "empty space",
            "water_tile" => "water",
            _ => n.Replace('_', ' '),
        }).ToList();
        return names.Count == 0 ? "clear tiles" : string.Join(" or ", names);
    }

    /// <summary>Where a rule's area lies, for a building facing north: ahead of it (north), behind it, or under it.</summary>
    private static string Where(Box area, Box body)
    {
        double cy = (area.Top + area.Bottom) / 2;
        return cy < body.Top ? "in front of it" : cy > body.Bottom ? "behind it" : "under it";
    }
}

/// <summary>
/// The game's rule that a space platform has no holes (from the user, 2026-12-19): foundation
/// may not be laid where it would shut a patch of empty space off from the space around the
/// platform. Holes already there may be filled. Empty cells join side to side.
/// </summary>
public static class PlatformHoles
{
    /// <summary>
    /// Which of <paramref name="add"/> can be laid, in order, on a platform whose foundation is
    /// <paramref name="floor"/>; the rest would close a hole and go into <paramref name="closing"/>.
    /// </summary>
    public static List<(int X, int Y)> Lay(IReadOnlySet<(int X, int Y)> floor, IEnumerable<(int X, int Y)> add,
        out List<(int X, int Y)> closing)
    {
        var cells = add.Where(c => !floor.Contains(c)).Distinct().ToList();
        var adding = cells.ToHashSet();
        closing = [];
        var laid = new List<(int X, int Y)>();
        if (cells.Count == 0) return laid;
        var all = new HashSet<(int X, int Y)>(floor);
        // Outside is anything on or past the edge of the box around all the foundation there could be.
        int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
        foreach (var (x, y) in floor.Concat(cells))
        {
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
            minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
        }
        bool Outside((int X, int Y) c) => c.X <= minX || c.X >= maxX || c.Y <= minY || c.Y >= maxY;

        bool ReachesOutside((int X, int Y) from)
        {
            if (all.Contains(from)) return false;
            var seen = new HashSet<(int X, int Y)> { from };
            var queue = new Queue<(int X, int Y)>();
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if (Outside(c)) return true;
                foreach (var n in Neighbours(c))
                    if (!all.Contains(n) && seen.Add(n)) queue.Enqueue(n);
            }
            return false;
        }

        // The whole lot at once first: a brush may enclose cells it fills itself.
        var edge = cells.SelectMany(Neighbours).Where(n => !all.Contains(n) && !adding.Contains(n)).Distinct().Where(ReachesOutside).ToList();
        foreach (var cell in cells) all.Add(cell);
        if (edge.All(ReachesOutside)) return cells;
        foreach (var cell in cells) all.Remove(cell);

        foreach (var cell in cells)
        {
            // Empty neighbours open to space now must stay open once the cell is laid.
            var open = Neighbours(cell).Where(n => !all.Contains(n) && ReachesOutside(n)).ToList();
            all.Add(cell);
            if (open.All(ReachesOutside)) laid.Add(cell);
            else
            {
                all.Remove(cell);
                closing.Add(cell);
            }
        }
        return laid;
    }

    private static (int X, int Y)[] Neighbours((int X, int Y) c) => [(c.X + 1, c.Y), (c.X - 1, c.Y), (c.X, c.Y + 1), (c.X, c.Y - 1)];
}
