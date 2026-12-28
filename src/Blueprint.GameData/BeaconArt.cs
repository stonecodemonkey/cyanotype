using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// The modules a beacon shows in its picture (<c>graphics_set.module_visualisations</c>), in place of alt mode's
/// icons: for each art style, each slot's layers, each with a picture for every tier of module.
/// </summary>
public sealed class BeaconArt
{
    /// <param name="Pictures">By tier; the first is the empty slot's where <paramref name="HasEmpty"/>.</param>
    /// <param name="TintName">The module's <c>beacon_tint</c> colour it takes ("primary", ...), or null for none.</param>
    private sealed record Part(IReadOnlyList<IReadOnlyList<SpriteLayer>> Pictures, bool HasEmpty, string? TintName, int DrawOrder);

    private sealed record Style(string Name, bool ForEmptySlots, int TierOffset, IReadOnlyList<IReadOnlyList<Part>> Slots);

    private readonly List<Style> _styles = [];

    /// <summary>The beacon's module pictures, or null when its prototype has none.</summary>
    public static BeaconArt? Read(JsonElement prototype)
    {
        if (!prototype.TryGetProperty("graphics_set", out var set) || set.ValueKind != JsonValueKind.Object
            || !set.TryGetProperty("module_visualisations", out var list) || list.ValueKind != JsonValueKind.Array) return null;
        var art = new BeaconArt();
        foreach (var style in list.EnumerateArray())
        {
            if (style.ValueKind != JsonValueKind.Object || !style.TryGetProperty("slots", out var slotList) || slotList.ValueKind != JsonValueKind.Array) continue;
            var slots = new List<IReadOnlyList<Part>>();
            foreach (var slot in slotList.EnumerateArray())
            {
                var parts = new List<Part>();
                if (slot.ValueKind == JsonValueKind.Array)
                    foreach (var part in slot.EnumerateArray())
                        if (ReadPart(part) is { } p) parts.Add(p);
                slots.Add(parts);
            }
            art._styles.Add(new Style(Text(style, "art_style") ?? "", Flag(style, "use_for_empty_slots"), Number(style, "tier_offset"), slots));
        }
        return art._styles.Count > 0 ? art : null;
    }

    /// <summary>
    /// The layers for the modules in the beacon's slots, by slot, null for an empty one. A module takes the pictures of
    /// its own art style, an empty slot those of the style that serves empty slots; a module of a style the beacon
    /// doesn't have shows nothing.
    /// </summary>
    public List<SpriteLayer> Layers(IEnumerable<ModuleInfo?> modules)
    {
        var layers = new List<SpriteLayer>();
        int slot = 0;
        foreach (var module in modules)
        {
            var style = module is null ? _styles.Find(s => s.ForEmptySlots) : _styles.Find(s => s.Name == module.ArtStyle);
            if (style is not null && slot < style.Slots.Count)
                foreach (var part in style.Slots[slot].OrderBy(p => p.DrawOrder))
                {
                    int picture = module is null
                        ? part.HasEmpty ? 0 : -1
                        : module.Tier + style.TierOffset - (part.HasEmpty ? 0 : 1);
                    if (picture < 0 || part.Pictures.Count == 0) continue;
                    var tint = part.TintName is { } name && module?.BeaconTints.TryGetValue(name, out var t) == true ? t : Tint.White;
                    // A tier past the last picture takes the last.
                    foreach (var layer in part.Pictures[Math.Min(picture, part.Pictures.Count - 1)])
                        layers.Add(tint.IsWhite ? layer : layer with { Tint = tint });
                }
            slot++;
        }
        return layers;
    }

    private static Part? ReadPart(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty("pictures", out var pictures)) return null;
        int layer = RenderLayers.Of(Text(e, "render_layer"));
        string? tint = Text(e, "apply_module_tint");
        return new Part(Variations(pictures, layer), Flag(e, "has_empty_slot"), tint is null or "none" ? null : tint, Number(e, "secondary_draw_order"));
    }

    /// <summary>The game's SpriteVariations: a list of sprites, a sheet, or one sprite with a <c>variation_count</c>. Lights give no layers.</summary>
    private static List<IReadOnlyList<SpriteLayer>> Variations(JsonElement e, int layer)
    {
        var result = new List<IReadOnlyList<SpriteLayer>>();
        if (e.ValueKind == JsonValueKind.Array)
        {
            foreach (var one in e.EnumerateArray()) result.Add(Frame(one, 0, layer));
            return result;
        }
        if (e.ValueKind != JsonValueKind.Object) return result;
        if (e.TryGetProperty("sheet", out var sheet) && sheet.ValueKind == JsonValueKind.Object) e = sheet;
        var counted = e.TryGetProperty("layers", out var within) && within.ValueKind == JsonValueKind.Array && within.GetArrayLength() > 0 ? within[0] : e;
        int count = Math.Max(1, Number(counted, "variation_count"));
        for (int i = 0; i < count; i++) result.Add(Frame(e, i, layer));
        return result;
    }

    private static List<SpriteLayer> Frame(JsonElement e, int frame, int layer)
    {
        var found = new List<SpriteLayer>();
        if (e.ValueKind != JsonValueKind.Object) return found;
        if (e.TryGetProperty("layers", out var layers) && layers.ValueKind == JsonValueKind.Array)
            foreach (var one in layers.EnumerateArray()) found.AddRange(Frame(one, frame, layer));
        else if (SpriteReader.ReadLayer(e, frame) is { } l) found.Add(l with { Layer = layer });
        return found;
    }

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool Flag(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    private static int Number(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
}
