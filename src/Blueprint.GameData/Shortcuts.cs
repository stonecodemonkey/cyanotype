using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// A button of the game's shortcut bar (the dump's <c>shortcut</c> prototypes; docs/toolbar-design.md §1).
/// </summary>
/// <param name="Name">The prototype's name: <c>undo</c>, <c>give-copper-wire</c>, ...</param>
/// <param name="Order">Its <c>order</c>; ties go by name.</param>
/// <param name="Icon">Its 56 px icon (<c>icon</c>, <c>icon_size</c>), mipmaps beside it.</param>
/// <param name="Style">Its <c>style</c>: null for the grey button, or "blue", "red", "green".</param>
/// <param name="LocaleKey">Its <c>localised_name</c>, "section.key", e.g. "shortcut.make-copper-wire".</param>
/// <param name="Item">What it gives (<c>item_to_spawn</c>), for a spawn-item button.</param>
public sealed record Shortcut(string Name, string Order, IconLayer? Icon, string? Style, string? LocaleKey, string? Item)
{
    internal static List<Shortcut> Read(JsonElement raw)
    {
        var result = new List<Shortcut>();
        if (!raw.TryGetProperty("shortcut", out var table) || table.ValueKind != JsonValueKind.Object) return result;
        foreach (var p in table.EnumerateObject())
        {
            var s = p.Value;
            string? Str(string key) => s.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            IconLayer? icon = Str("icon") is { } path
                ? new IconLayer(path, s.TryGetProperty("icon_size", out var size) && size.ValueKind == JsonValueKind.Number ? size.GetInt32() : 64)
                : null;
            string? locale = s.TryGetProperty("localised_name", out var ln) && ln.ValueKind == JsonValueKind.Array
                && ln.GetArrayLength() > 0 && ln[0].ValueKind == JsonValueKind.String ? ln[0].GetString() : null;
            string? item = s.TryGetProperty("item_to_spawn", out var spawn) ? spawn.ValueKind switch
            {
                JsonValueKind.String => spawn.GetString(),
                JsonValueKind.Object when spawn.TryGetProperty("name", out var n) => n.GetString(),
                _ => null,
            } : null;
            result.Add(new Shortcut(p.Name, Str("order") ?? "", icon, Str("style"), locale, item));
        }
        result.Sort((a, b) => string.CompareOrdinal(a.Order, b.Order) is var c and not 0 ? c : string.CompareOrdinal(a.Name, b.Name));
        return result;
    }
}
