using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// A rail support's picture (<c>RailSupportGraphicsSet</c>, docs/m5-plan.md §7 D2): <c>structure</c>, a RotatedAnimation
/// of 8 directions over half a turn (<c>back_equals_front</c>), so a support in 16-way direction d shows frame d mod 8.
/// On <c>render_layer</c>, default <c>object</c>. The underwater structure and the reflection are drawn only over water,
/// which M5 leaves out.
/// </summary>
public sealed class RailSupportArt
{
    private readonly IReadOnlyList<SpriteLayer>[] _frames; // by direction mod 8

    private RailSupportArt(IReadOnlyList<SpriteLayer>[] frames) => _frames = frames;

    /// <summary>The picture of a support in <paramref name="direction"/> (16-way).</summary>
    public IReadOnlyList<SpriteLayer> Picture(int direction) => _frames[((direction % 8) + 8) % 8];

    public static RailSupportArt? Read(JsonElement prototype)
    {
        if (!prototype.TryGetProperty("graphics_set", out var set) || set.ValueKind != JsonValueKind.Object
            || !set.TryGetProperty("structure", out var structure) || structure.ValueKind != JsonValueKind.Object) return null;
        int layer = set.TryGetProperty("render_layer", out var rl) && rl.ValueKind == JsonValueKind.String
            ? RenderLayers.Of(rl.GetString()) : RenderLayers.Object;
        var parts = structure.TryGetProperty("layers", out var many) && many.ValueKind == JsonValueKind.Array
            ? many.EnumerateArray().ToList() : [structure];
        var frames = new IReadOnlyList<SpriteLayer>[8];
        for (int d = 0; d < 8; d++)
        {
            var layers = new List<SpriteLayer>();
            foreach (var part in parts)
            {
                // directions run clockwise from north; an animation keeps each direction's frames together
                int directions = part.TryGetProperty("direction_count", out var dc) && dc.ValueKind == JsonValueKind.Number ? dc.GetInt32() : 1;
                int frameCount = part.TryGetProperty("frame_count", out var fc) && fc.ValueKind == JsonValueKind.Number ? fc.GetInt32() : 1;
                int direction = directions >= 8 ? d * directions / 8 : directions > 1 ? d * directions / 8 % directions : 0;
                if (SpriteReader.ReadLayer(part, direction * Math.Max(1, frameCount)) is { } l) layers.Add(l with { Layer = layer });
            }
            if (layers.Count == 0) return null;
            frames[d] = layers;
        }
        return new RailSupportArt(frames);
    }
}
