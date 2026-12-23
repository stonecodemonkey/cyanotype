using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Blueprint.Format;

/// <summary>
/// Edits by path to a building's JSON, as the Fields view makes them (docs/mod-support.md §6.3): values only. A path is its keys
/// (strings) and list indexes (ints) from the building's root, such as <c>["tags", "ratio_source"]</c>. An edit
/// touches only the field it names: every other value stays the very node it was, so it is written back byte for byte.
/// </summary>
public static partial class FieldEdits
{
    /// <summary>Whether a path is one Fields may edit: a field under <c>tags</c>, at any depth (§6.2).</summary>
    public static bool Editable(IReadOnlyList<object> path) => path.Count >= 2 && path[0] is "tags";

    /// <summary>The node at a path; null when there is none (or it is JSON null).</summary>
    public static JsonNode? At(JsonObject root, IReadOnlyList<object> path)
    {
        JsonNode? node = root;
        foreach (var step in path)
            node = (node, step) switch
            {
                (JsonObject o, string key) => o[key],
                (JsonArray a, int i) when i >= 0 && i < a.Count => a[i],
                _ => null,
            };
        return node;
    }

    /// <summary>Sets the value at a path, in its place among its siblings; false when its parent isn't there.</summary>
    public static bool Set(JsonObject root, IReadOnlyList<object> path, JsonNode? value)
    {
        if (path.Count == 0) return false;
        switch (At(root, path.Take(path.Count - 1).ToList()), path[^1])
        {
            case (JsonObject o, string key):
                o[key] = value;
                return true;
            case (JsonArray a, int i) when i >= 0 && i < a.Count:
                a[i] = value;
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Sets a value under <c>tags</c>, making <c>tags</c> and the objects on the way when the building lacks them: an
    /// editor for a learned field this building doesn't have yet (mod-support §6.3, draft 9). False outside <c>tags</c>,
    /// or when something on the way is there but isn't an object (a list index must exist).
    /// </summary>
    public static bool SetCreating(JsonObject root, IReadOnlyList<object> path, JsonNode? value)
    {
        if (!Editable(path)) return false;
        JsonNode node = root;
        for (int i = 0; i < path.Count - 1; i++)
        {
            switch (node, path[i])
            {
                case (JsonObject o, string key) when o[key] is JsonNode next:
                    node = next;
                    break;
                case (JsonObject o, string key) when !o.ContainsKey(key):
                    var made = new JsonObject();
                    o[key] = made;
                    node = made;
                    break;
                case (JsonArray a, int index) when index >= 0 && index < a.Count && a[index] is JsonNode item:
                    node = item;
                    break;
                default:
                    return false;
            }
        }
        return Set(root, path, value);
    }

    /// <summary>
    /// A number as typed, written as the game writes one: a whole number without a decimal point, otherwise as a
    /// double. False for anything that isn't a finite number, or a decimal where only whole numbers are taken.
    /// </summary>
    public static bool TryNumber(string text, bool wholeOnly, out JsonNode? value)
    {
        value = null;
        text = text.Trim();
        if (WholeNumber().IsMatch(text) && long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long whole))
        {
            value = JsonValue.Create(whole);
            return true;
        }
        if (wholeOnly || !double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) || !double.IsFinite(d)) return false;
        value = d == Math.Floor(d) && Math.Abs(d) < 1e15 ? JsonValue.Create((long)d) : JsonValue.Create(d);
        return true;
    }

    /// <summary>Text as Fields writes it: line ends as LF only.</summary>
    public static string Lf(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

    /// <summary>A path as it reads in a tooltip: <c>tags.a.list[2]</c>.</summary>
    public static string Text(IReadOnlyList<object> path)
    {
        var text = new System.Text.StringBuilder();
        foreach (var step in path)
        {
            if (step is int i) text.Append('[').Append(i).Append(']');
            else
            {
                if (text.Length > 0) text.Append('.');
                text.Append(step);
            }
        }
        return text.ToString();
    }

    [GeneratedRegex(@"^[+-]?\d+$")]
    private static partial Regex WholeNumber();
}
