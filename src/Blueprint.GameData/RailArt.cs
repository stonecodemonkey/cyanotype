using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// A rail piece's pictures (<c>RailPictureSet</c>, docs/m5-plan.md §4 A2): for each of its eight picture directions
/// (north … northwest, the even 16-way directions 0 … 14), the stone path, ties, backplates and metals, each on its own
/// render layer (<c>render_layers</c>), each in <c>variation_count</c> variations; and the rail endings
/// (<c>rail_endings</c>, a Sprite16Way of a background and a foreground sheet) drawn at an end with no rail beyond it.
/// </summary>
public sealed class RailArt
{
    private static readonly string[] Keys = ["north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest"];

    // part name in a RailPieceLayers, and the RailRenderLayers key that places it
    private static readonly (string Part, string LayerKey, string Default)[] Parts =
    [
        ("stone_path_background", "stone_path_lower", "rail-stone-path-lower"),
        ("stone_path", "stone_path", "rail-stone-path"),
        ("ties", "tie", "rail-tie"),
        ("backplates", "screw", "rail-screw"),
        ("metals", "metal", "rail-metal"),
    ];

    // by picture direction (0-7): its variations, each the layers of every part, bottom up
    private readonly IReadOnlyList<SpriteLayer>[]?[] _pieces;
    private readonly IReadOnlyList<SpriteLayer>[]? _endings; // by 16-way direction
    private readonly SpriteLayer?[] _segmentMiddles = new SpriteLayer?[8]; // by picture direction
    private SpriteLayer? _segmentEndings; // the sheet's first frame, pointing north

    private RailArt(IReadOnlyList<SpriteLayer>[]?[] pieces, IReadOnlyList<SpriteLayer>[]? endings)
    {
        _pieces = pieces;
        _endings = endings;
    }

    /// <summary>The white line a piece in <paramref name="direction"/> shows its block's colour with (<c>segment_visualisation_middle</c>), untinted.</summary>
    public SpriteLayer? SegmentMiddle(int direction) => _segmentMiddles[(direction / 2) % 8];

    /// <summary>
    /// A block's end mark (<c>segment_visualisation_endings</c>: frames across, 16 directions down), pointing out along
    /// <paramref name="direction"/>, untinted; <paramref name="frame"/> as <see cref="RailBlocks.Arrow"/> and so on.
    /// </summary>
    public SpriteLayer? SegmentEnding(int direction, int frame) =>
        _segmentEndings is { } s ? s with { X = s.X + frame * s.Width, Y = s.Y + ((direction % 16 + 16) % 16) * s.Height } : null;

    /// <summary>The picture of a piece in <paramref name="direction"/> (16-way, even), in the variation picked by its position.</summary>
    public IReadOnlyList<SpriteLayer>? Picture(int direction, double x, double y)
    {
        int key = (direction / 2) % 8;
        if (_pieces[key] is not { Length: > 0 } variations) return null;
        return variations[Variation(x, y, variations.Length)];
    }

    /// <summary>The rail ending at an end leading out in <paramref name="direction"/> (16-way), as an offset from the end; null when the prototype has none.</summary>
    public IReadOnlyList<SpriteLayer>? Ending(int direction) =>
        _endings is { } e && direction >= 0 && direction < e.Length ? e[direction] : null;

    /// <summary>
    /// Which variation a piece shows. The game picks by the piece's position; the M5 probe's screenshots (§3.1 item 4)
    /// are the check. Until they are read, a fixed pick by position, the same every time (as walls do).
    /// </summary>
    public static int Variation(double x, double y, int count)
    {
        if (count <= 1) return 0;
        long h = (long)Math.Floor(x / 2) * 73856093L ^ (long)Math.Floor(y / 2) * 19349663L;
        return (int)(((h % count) + count) % count);
    }

    public static RailArt? Read(JsonElement prototype)
    {
        if (!prototype.TryGetProperty("pictures", out var pictures) || pictures.ValueKind != JsonValueKind.Object) return null;
        var layerNames = pictures.TryGetProperty("render_layers", out var rl) && rl.ValueKind == JsonValueKind.Object ? rl : default;
        var pieces = new IReadOnlyList<SpriteLayer>[]?[Keys.Length];
        bool any = false;
        for (int k = 0; k < Keys.Length; k++)
        {
            if (!pictures.TryGetProperty(Keys[k], out var set) || set.ValueKind != JsonValueKind.Object) continue;
            int count = 1;
            foreach (var (part, _, _) in Parts)
                if (set.TryGetProperty(part, out var pic) && pic.ValueKind == JsonValueKind.Object
                    && pic.TryGetProperty("variation_count", out var vc) && vc.ValueKind == JsonValueKind.Number)
                    count = Math.Max(count, vc.GetInt32());
            var variations = new IReadOnlyList<SpriteLayer>[count];
            for (int v = 0; v < count; v++)
            {
                var layers = new List<SpriteLayer>();
                foreach (var (part, layerKey, fallback) in Parts)
                {
                    if (!set.TryGetProperty(part, out var pic)) continue;
                    string name = layerNames.ValueKind == JsonValueKind.Object && layerNames.TryGetProperty(layerKey, out var n)
                        && n.ValueKind == JsonValueKind.String ? n.GetString()! : fallback;
                    int layer = RenderLayers.Of(name);
                    var into = new List<SpriteLayer>();
                    SpriteReader.ReadVariation(pic, v, into);
                    foreach (var l in into) layers.Add(l with { Layer = layer });
                }
                variations[v] = layers;
            }
            if (variations[0].Count == 0) continue;
            pieces[k] = variations;
            any = true;
        }
        if (!any) return null;
        var art = new RailArt(pieces, ReadEndings(pictures, layerNames));
        for (int k = 0; k < Keys.Length; k++)
            if (pictures.TryGetProperty(Keys[k], out var set) && set.ValueKind == JsonValueKind.Object
                && set.TryGetProperty("segment_visualisation_middle", out var middle) && middle.ValueKind == JsonValueKind.Object)
                art._segmentMiddles[k] = SpriteReader.ReadLayer(middle, 0);
        if (pictures.TryGetProperty("segment_visualisation_endings", out var endings) && endings.ValueKind == JsonValueKind.Object)
            art._segmentEndings = SpriteReader.ReadLayer(endings, 0);
        return art;
    }

    private static IReadOnlyList<SpriteLayer>[]? ReadEndings(JsonElement pictures, JsonElement layerNames)
    {
        if (!pictures.TryGetProperty("rail_endings", out var endings) || endings.ValueKind != JsonValueKind.Object) return null;
        string name = layerNames.ValueKind == JsonValueKind.Object && layerNames.TryGetProperty("front_end", out var n)
            && n.ValueKind == JsonValueKind.String ? n.GetString()! : layerNames.ValueKind == JsonValueKind.Object
            && layerNames.TryGetProperty("screw", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString()! : "rail-screw";
        int layer = RenderLayers.Of(name);
        var sheets = new List<JsonElement>();
        if (endings.TryGetProperty("sheets", out var many) && many.ValueKind == JsonValueKind.Array) sheets.AddRange(many.EnumerateArray());
        else if (endings.TryGetProperty("sheet", out var one) && one.ValueKind == JsonValueKind.Object) sheets.Add(one);
        if (sheets.Count == 0) return null;
        var result = new IReadOnlyList<SpriteLayer>[16];
        for (int d = 0; d < 16; d++)
        {
            var layers = new List<SpriteLayer>();
            foreach (var sheet in sheets)
                if (SpriteReader.ReadLayer(sheet, d, sheetLayout: true) is { } l) layers.Add(l with { Layer = layer });
            result[d] = layers;
        }
        return result;
    }
}
