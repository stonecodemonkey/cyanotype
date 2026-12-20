using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// A row of icons alt mode draws for what an inventory holds (a machine's modules), as the game's
/// <c>icons_positioning</c> places them. Each slot keeps its place: one module in an assembling machine 3
/// sits at the left of a row of four.
/// </summary>
/// <param name="Inventory">The inventory, as a blueprint's <c>in_inventory</c> numbers it (4: a crafting machine's modules).</param>
/// <param name="ShiftX">The row's centre from the building's, in tiles (the game's default: 0, 0.7).</param>
/// <param name="Scale">An icon's side, in tiles (default 0.5).</param>
/// <param name="Separation">The step from one icon to the next, as a share of <paramref name="Scale"/> (default 1.1).</param>
/// <param name="PerRow">Icons in a row (default: every slot).</param>
/// <param name="MultiRowLift">How far a row moves up for each row after the first, in tiles (<c>multi_row_initial_height_modifier</c>, default −0.1).</param>
public sealed record IconRow(int Inventory, double ShiftX, double ShiftY, double Scale, double Separation, int PerRow, double MultiRowLift)
{
    /// <summary>Where slot <paramref name="slot"/> of <paramref name="slots"/> draws: its centre from the building's, in tiles.</summary>
    public (double X, double Y) Place(int slot, int slots)
    {
        int perRow = PerRow > 0 ? PerRow : Math.Max(1, slots);
        int rows = (slots + perRow - 1) / perRow;
        int row = slot / perRow, column = slot % perRow;
        int inRow = Math.Min(perRow, slots - row * perRow);
        double step = Scale * Separation;
        return (ShiftX + (column - (inRow - 1) / 2.0) * step, ShiftY + MultiRowLift * (rows - 1) + row * step);
    }
}

/// <summary>
/// What alt mode needs of a building (checked against the game's screenshots, 2026-12-19): where its
/// recipe's and filters' icons go (<c>icon_draw_specification</c>), its module slots and the rows that
/// show them, and for a mining drill where it drops what it mines.
/// </summary>
/// <param name="Scale">The icons' scale: a recipe's icon is 0.9 of a tile at scale 1.</param>
/// <param name="ShiftX">Where the recipe's icon goes from the building's centre, in tiles. It doesn't turn with the building.</param>
/// <param name="Slots">Its module slots.</param>
/// <param name="Rows">The rows of icons for its inventories; none when the game hides them (a beacon shows its modules in its picture).</param>
/// <param name="ResultX">A mining drill's <c>vector_to_place_result</c>, facing north; null for anything else.</param>
public sealed record AltIcons(double Scale, double ShiftX, double ShiftY, int Slots, IReadOnlyList<IconRow> Rows, double? ResultX = null, double? ResultY = null)
{
    /// <summary>A recipe's icon at scale 1, in tiles.</summary>
    public const double RecipeIcon = 0.9;

    /// <summary>The icon of the fluid a connection takes, in tiles, whatever the building's scale.</summary>
    public const double FluidIcon = 0.45;

    /// <summary>A fluid connection's arrow, in tiles (<c>fluid_indication_arrow</c>: 48 px at scale 0.5).</summary>
    public const double FluidArrow = 0.75;

    /// <summary>A splitter's priority arrow, in tiles.</summary>
    public const double SplitterArrow = 0.655;

    /// <summary>How far a drill's arrow sits back from where it drops, towards the drill, in tiles.</summary>
    public const double ResultArrowBack = 0.3;

    private static readonly AltIcons Plain = new(1, 0, 0, 0, []);

    /// <summary>The inventory a type's modules are in, as blueprints number inventories (the game's <c>defines.inventory</c>).</summary>
    public static int ModuleInventory(string type) => type switch
    {
        "mining-drill" => 2,
        "lab" => 3,
        "beacon" => 1,
        _ => 4,
    };

    public static AltIcons Read(string type, JsonElement p)
    {
        double scale = 1, shiftX = 0, shiftY = 0;
        if (p.TryGetProperty("icon_draw_specification", out var spec) && spec.ValueKind == JsonValueKind.Object)
        {
            if (spec.TryGetProperty("scale", out var s) && s.ValueKind == JsonValueKind.Number) scale = s.GetDouble();
            if (spec.TryGetProperty("shift", out var sh) && InserterArt.TryVector(sh, out double x, out double y)) (shiftX, shiftY) = (x, y);
        }
        int slots = p.TryGetProperty("module_slots", out var ms) && ms.ValueKind == JsonValueKind.Number ? Math.Max(0, ms.GetInt32()) : 0;
        bool suppressed = p.TryGetProperty("graphics_set", out var gs) && gs.ValueKind == JsonValueKind.Object
            && gs.TryGetProperty("module_icons_suppressed", out var mis) && mis.ValueKind == JsonValueKind.True;
        var rows = new List<IconRow>();
        if (!suppressed)
        {
            if (p.TryGetProperty("icons_positioning", out var list) && list.ValueKind == JsonValueKind.Array)
            {
                foreach (var r in list.EnumerateArray())
                    if (r.ValueKind == JsonValueKind.Object && r.TryGetProperty("inventory_index", out var inv) && inv.ValueKind == JsonValueKind.Number)
                        rows.Add(ReadRow(inv.GetInt32(), r));
            }
            else if (slots > 0) rows.Add(new IconRow(ModuleInventory(type), 0, 0.7, 0.5, 1.1, 0, -0.1));
        }
        double? resultX = null, resultY = null;
        if (type == "mining-drill" && p.TryGetProperty("vector_to_place_result", out var v) && InserterArt.TryVector(v, out double vx, out double vy))
            (resultX, resultY) = (vx, vy);
        if (scale == 1 && shiftX == 0 && shiftY == 0 && slots == 0 && rows.Count == 0 && resultX is null) return Plain;
        return new AltIcons(scale, shiftX, shiftY, slots, rows, resultX, resultY);
    }

    private static IconRow ReadRow(int inventory, JsonElement r)
    {
        double Number(string name, double fallback) =>
            r.TryGetProperty(name, out var n) && n.ValueKind == JsonValueKind.Number ? n.GetDouble() : fallback;
        double x = 0, y = 0.7;
        if (r.TryGetProperty("shift", out var sh) && InserterArt.TryVector(sh, out double sx, out double sy)) (x, y) = (sx, sy);
        return new IconRow(inventory, x, y, Number("scale", 0.5), 1.1 * Number("separation_multiplier", 1),
            (int)Number("max_icons_per_row", 0), Number("multi_row_initial_height_modifier", -0.1));
    }

    /// <summary>Where a drill's arrow goes for its direction (16-way), from its centre, and the way it points (0 to 3); null for no drill.</summary>
    public (double X, double Y, int Way)? ResultArrow(int direction16)
    {
        if (ResultX is not { } x || ResultY is not { } y) return null;
        double length = Math.Sqrt(x * x + y * y);
        if (length > 0) (x, y) = (x - x / length * ResultArrowBack, y - y / length * ResultArrowBack);
        int way = (direction16 / 4) & 3;
        for (int i = 0; i < way; i++) (x, y) = (-y, x);
        return (x, y, way);
    }
}
