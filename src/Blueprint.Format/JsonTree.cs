using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>Strict comparison of JSON trees, for round-trip checks.</summary>
public static class JsonTree
{
    /// <summary>
    /// Returns null when the trees are the same: the same keys in the same order, and every value
    /// written the same way (so 110.5 and 110.50 differ). Otherwise returns the path of the first difference.
    /// </summary>
    public static string? FirstDifference(JsonNode? a, JsonNode? b, string path = "$")
    {
        switch (a, b)
        {
            case (null, null):
                return null;
            case (JsonObject oa, JsonObject ob):
                if (oa.Count != ob.Count)
                    return $"{path}: {oa.Count} keys vs {ob.Count}";
                for (int i = 0; i < oa.Count; i++)
                {
                    var (ka, va) = oa.GetAt(i);
                    var (kb, vb) = ob.GetAt(i);
                    if (ka != kb) return $"{path}: key '{ka}' vs '{kb}' at position {i}";
                    if (FirstDifference(va, vb, $"{path}.{ka}") is { } d) return d;
                }
                return null;
            case (JsonArray xa, JsonArray xb):
                if (xa.Count != xb.Count)
                    return $"{path}: {xa.Count} items vs {xb.Count}";
                for (int i = 0; i < xa.Count; i++)
                    if (FirstDifference(xa[i], xb[i], $"{path}[{i}]") is { } d) return d;
                return null;
            case (JsonValue va, JsonValue vb):
                string ta = va.ToJsonString(), tb = vb.ToJsonString();
                return ta == tb ? null : $"{path}: {ta} vs {tb}";
            default:
                return $"{path}: {a?.GetValueKind().ToString() ?? "null"} vs {b?.GetValueKind().ToString() ?? "null"}";
        }
    }
}
