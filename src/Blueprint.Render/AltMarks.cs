using System.Text.Json.Nodes;
using System.Windows;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.Render;

/// <summary>
/// One thing alt mode draws over a building, in world tiles: an icon (with the dark halo the game puts
/// behind it when <paramref name="Shadow"/>) or a sprite (an arrow), centred on X, Y.
/// </summary>
/// <param name="Size">The icon's side, or the sprite's width (its height keeps the picture's shape).</param>
/// <param name="Angle">The sprite's turn, clockwise in degrees.</param>
/// <param name="Text">A filter's comparator, drawn upright in white with a dark edge, <paramref name="Size"/> tall
/// (docs/quality-filters.md section 5).</param>
/// <param name="Port">The fluid connection it is for, by its tile and the way it points: a pipe network under the cursor
/// draws its own arrow there (docs/pipe-network.md section 4).</param>
public readonly record struct AltMark(double X, double Y, double Size, IconLayer? Icon, SpriteLayer? Sprite, double Angle = 0, bool Shadow = false,
    string? Text = null, (int X, int Y, int Way)? Port = null)
{
    /// <summary>The halo reaches this share of an icon's side past each edge (30 of a 64 px icon's pixels, rounded up).</summary>
    public const double HaloReach = 0.5;

    /// <summary>What it covers, halo included, in world tiles.</summary>
    public Rect Bounds
    {
        get
        {
            double w = Size, h = Sprite is { Width: > 0 } s ? Size * s.Height / s.Width : Size;
            if (Angle % 180 != 0) (w, h) = (h, w);
            var rect = new Rect(X - w / 2, Y - h / 2, w, h);
            if (Shadow) rect.Inflate(Size * HaloReach, Size * HaloReach);
            return rect;
        }
    }
}

/// <summary>
/// What alt mode shows on a building, as the game's alt mode does (checked against its screenshots,
/// 2026-12-19): a machine's recipe and its quality, the fluid each connection takes, the modules, an
/// inserter's filters, a splitter's priorities and filter, a drill's output.
/// </summary>
internal static class AltMarks
{
    public static AltMark[]? Of(BlueprintEntity e, EntityInfo info, Prototypes prototypes)
    {
        if (info.Alt is not { } alt) return null;
        var marks = new List<AltMark>();
        var json = e.Json;

        string? recipe = Text(json["recipe"]);
        if (recipe is not null && prototypes.SignalIcon("recipe", recipe) is { } recipeIcon)
        {
            double size = AltIcons.RecipeIcon * alt.Scale;
            double x = e.X + alt.ShiftX, y = e.Y + alt.ShiftY;
            marks.Add(new AltMark(x, y, size, recipeIcon, null, Shadow: true));
            AddQuality(marks, prototypes.QualityIcon(Text(json["recipe_quality"]) ?? "normal"), x, y, size);
        }
        if (recipe is not null && info.Ports is { } ports) AddFluids(marks, e, info, ports, prototypes, recipe);
        if (json["items"] is JsonArray items && alt.Slots > 0) AddModules(marks, e, info, alt, items, prototypes);
        if (info.Type == "inserter" && json["use_filters"] is JsonValue use && use.TryGetValue(out bool on) && on
            && json["filters"] is JsonArray filters)
            AddFilters(marks, e, alt, filters, prototypes);
        if (info.Type == "splitter") AddSplitter(marks, e, alt, prototypes);
        if (alt.ResultArrow(e.Direction) is var (ax, ay, way) && prototypes.IndicationArrow is { } arrow)
            marks.Add(new AltMark(e.X + ax, e.Y + ay, arrow.TilesWide, null, arrow, way * 90));
        return marks.Count > 0 ? [.. marks] : null;
    }

    private static string? Text(JsonNode? node) => node is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    /// <summary>A quality's mark: half the icon's side, on its lower left quarter.</summary>
    private static void AddQuality(List<AltMark> marks, IconLayer? quality, double x, double y, double size)
    {
        if (quality is not null) marks.Add(new AltMark(x - size / 4, y + size / 4, size / 2, quality, null));
    }

    /// <summary>
    /// A filter's marks by the mark rule (docs/quality-filters.md section 5, <see cref="ItemFilters.Marks"/>): the quality's
    /// mark on the item's lower left quarter (normal's grey dot only beside a comparator), the any-quality mark for Any
    /// quality, and the comparator just left of the mark at its height. A quality-only filter draws its mark at icon size
    /// in the item's place, the comparator to its left.
    /// </summary>
    private static void AddFilterMarks(List<AltMark> marks, ItemFilter filter, Prototypes prototypes, double x, double y, double size)
    {
        var shown = ItemFilters.Marks(filter.Name is not null, filter.Quality, filter.Comparator);
        var mark = shown.AnyQuality ? prototypes.AnyQuality : shown.Quality is { } q ? prototypes.QualityMark(q) : null;
        if (filter.Name is null)
        {
            if (mark is not null) marks.Add(new AltMark(x, y, size, mark, null, Shadow: true));
            if (shown.Comparator is { } c) marks.Add(new AltMark(x - size * 0.72, y, size * 0.45, null, null, Text: c));
            return;
        }
        AddQuality(marks, mark, x, y, size);
        if (shown.Comparator is { } comparator) marks.Add(new AltMark(x - size * 0.62, y + size / 4, size * 0.32, null, null, Text: comparator));
    }

    /// <summary>At each open connection, an arrow on the building's edge (in for an input, out for an output) and the fluid's icon on its tile.</summary>
    private static void AddFluids(List<AltMark> marks, BlueprintEntity e, EntityInfo info, IReadOnlyList<FluidPort> ports, Prototypes prototypes, string recipe)
    {
        var fluids = prototypes.FluidsOf(recipe);
        if (fluids is null) return;
        foreach (var port in ports)
        {
            if (port.Flow is not ('i' or 'o') || !port.Opens(info.PortsNeedFluidRecipe, fluids)) continue;
            if (fluids.FluidFor(port.Flow, port.Rank, port.Boxes) is not { } fluid) continue;
            var (px, py, way) = port.Place(e.Direction, e.Mirror);
            var (dx, dy) = way switch { 0 => (0, -1), 1 => (1, 0), 2 => (0, 1), _ => (-1, 0) };
            var at = ((int)Math.Floor(e.X + px), (int)Math.Floor(e.Y + py), way);
            if (prototypes.FluidArrow is { } arrow)
                marks.Add(new AltMark(e.X + px + dx * 0.5, e.Y + py + dy * 0.5, AltIcons.FluidArrow, null, arrow, way * 90 + (port.Flow == 'i' ? 180 : 0), Port: at));
            if (prototypes.SignalIcon("fluid", fluid) is { } icon)
                marks.Add(new AltMark(e.X + px, e.Y + py, AltIcons.FluidIcon, icon, null, Shadow: true, Port: at));
        }
    }

    /// <summary>Each module in its slot's place in its row.</summary>
    private static void AddModules(List<AltMark> marks, BlueprintEntity e, EntityInfo info, AltIcons alt, JsonArray items, Prototypes prototypes)
    {
        int moduleInventory = AltIcons.ModuleInventory(info.Type);
        foreach (var row in alt.Rows)
        {
            if (row.Inventory != moduleInventory) continue;
            foreach (var item in items)
            {
                var id = item?["id"];
                if (Text(id?["name"]) is not { } name || prototypes.SignalIcon("item", name) is not { } icon) continue;
                var quality = prototypes.QualityIcon(Text(id?["quality"]) ?? "normal");
                if (item?["items"]?["in_inventory"] is not JsonArray places) continue;
                foreach (var place in places)
                {
                    if (place?["inventory"] is not JsonValue inv || !inv.TryGetValue(out int inventory) || inventory != row.Inventory) continue;
                    if (place["stack"] is not JsonValue st || !st.TryGetValue(out int stack) || stack < 0 || stack >= alt.Slots) continue;
                    var (x, y) = row.Place(stack, alt.Slots);
                    marks.Add(new AltMark(e.X + x, e.Y + y, row.Scale, icon, null, Shadow: true));
                    AddQuality(marks, quality, e.X + x, e.Y + y, row.Scale);
                }
            }
        }
    }

    /// <summary>Up to four filters: one in the middle, two side by side, three or four in a square, in the order of their slots.</summary>
    private static void AddFilters(List<AltMark> marks, BlueprintEntity e, AltIcons alt, JsonArray filters, Prototypes prototypes)
    {
        var shown = new List<(int Index, ItemFilter Filter, IconLayer? Icon)>();
        foreach (var node in filters)
        {
            if (ItemFilters.Read(node) is not { } filter) continue;
            IconLayer? icon = null;
            if (filter.Name is { } name && (icon = prototypes.SignalIcon(Text(node?["type"]) ?? "item", name)) is null) continue;
            int index = node?["index"] is JsonValue iv && iv.TryGetValue(out int n) ? n : shown.Count + 1;
            shown.Add((index, filter, icon));
        }
        shown.Sort((a, b) => a.Index.CompareTo(b.Index));
        int count = Math.Min(4, shown.Count);
        double size = AltIcons.RecipeIcon * alt.Scale, step = alt.Scale;
        for (int i = 0; i < count; i++)
        {
            double x = count == 1 ? 0 : (i % 2 - 0.5) * step;
            double y = count <= 2 ? 0 : (i / 2 - 0.5) * step;
            x += e.X + alt.ShiftX;
            y += e.Y + alt.ShiftY;
            if (shown[i].Icon is { } icon) marks.Add(new AltMark(x, y, size, icon, null, Shadow: true));
            AddFilterMarks(marks, shown[i].Filter, prototypes, x, y, size);
        }
    }

    /// <summary>
    /// A splitter's input priority as an arrow on that lane's side of its back half, its output priority likewise
    /// on its front half, or its filter's icon there instead; each arrow points the way the belt runs.
    /// </summary>
    private static void AddSplitter(List<AltMark> marks, BlueprintEntity e, AltIcons alt, Prototypes prototypes)
    {
        var json = e.Json;
        int way = (e.Direction / 4) & 3;
        (double X, double Y) Turned(double x, double y)
        {
            for (int i = 0; i < way; i++) (x, y) = (-y, x);
            return (e.X + x, e.Y + y);
        }
        static double Side(string? priority) => priority switch { "left" => -0.5, "right" => 0.5, _ => 0 };
        var arrow = prototypes.IndicationArrow;
        double input = Side(Text(json["input_priority"]));
        if (input != 0 && arrow is not null)
        {
            var (x, y) = Turned(input, 0.25);
            marks.Add(new AltMark(x, y, AltIcons.SplitterArrow, null, arrow, way * 90));
        }
        double output = Side(Text(json["output_priority"]));
        var node = json["filter"];
        IconLayer? icon = null;
        if (ItemFilters.Read(node) is { } filter
            && (filter.Name is null || (icon = prototypes.SignalIcon(Text(node?["type"]) ?? "item", filter.Name)) is not null))
        {
            double size = AltIcons.RecipeIcon * alt.Scale;
            var (x, y) = Turned(output != 0 ? output : -0.5, -0.1);
            if (icon is not null) marks.Add(new AltMark(x, y, size, icon, null, Shadow: true));
            AddFilterMarks(marks, filter, prototypes, x, y, size);
        }
        else if (output != 0 && arrow is not null)
        {
            var (x, y) = Turned(output, -0.25);
            marks.Add(new AltMark(x, y, AltIcons.SplitterArrow, null, arrow, way * 90));
        }
    }
}
