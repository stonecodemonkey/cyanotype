using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>
/// An arithmetic combinator's settings (<c>control_behavior.arithmetic_conditions</c>), as the game writes them
/// (tools/m4-probe-5, 2026-12-23): the first operand a signal, or a constant left out at 0; the second a signal,
/// or a constant always written; the operation always; the output signal; each operand's wires only when not both.
/// </summary>
public sealed record Arithmetic(SignalId? First, int FirstConstant, Networks FirstNetworks, string Operation,
    SignalId? Second, int SecondConstant, Networks SecondNetworks, SignalId? Output)
{
    /// <summary>The operations in the order the game's list offers them.</summary>
    public static readonly string[] Operations = ["+", "-", "*", "/", "%", "^", "<<", ">>", "AND", "OR", "XOR"];

    public static readonly Arithmetic Default = new(null, 0, Networks.Both, "*", null, 0, Networks.Both, null);

    public static Arithmetic Read(JsonNode? node)
    {
        if (node is not JsonObject o) return Default;
        return new Arithmetic(SignalId.Read(o["first_signal"]), Requests.Int(o["first_constant"]) ?? 0, Networks.Read(o["first_signal_networks"]),
            Requests.Str(o["operation"]) ?? "*", SignalId.Read(o["second_signal"]), Requests.Int(o["second_constant"]) ?? 0,
            Networks.Read(o["second_signal_networks"]), SignalId.Read(o["output_signal"]));
    }

    /// <summary>Writes into <paramref name="o"/> in the game's key order, keeping keys the designer doesn't know after them.</summary>
    public void WriteTo(JsonObject o)
    {
        var values = new List<(string, JsonNode)>();
        if (First is not null) values.Add(("first_signal", First.ToJson()));
        else if (FirstConstant != 0) values.Add(("first_constant", FirstConstant));
        if (Second is not null) values.Add(("second_signal", Second.ToJson()));
        else values.Add(("second_constant", SecondConstant));
        values.Add(("operation", Operation));
        if (Output is not null) values.Add(("output_signal", Output.ToJson()));
        if (FirstNetworks != Networks.Both) values.Add(("first_signal_networks", FirstNetworks.ToJson()));
        if (SecondNetworks != Networks.Both) values.Add(("second_signal_networks", SecondNetworks.ToJson()));
        Combinators.Rewrite(o, values, Known);
    }

    private static readonly string[] Known =
        ["first_signal", "first_constant", "second_signal", "second_constant", "operation", "output_signal", "first_signal_networks", "second_signal_networks"];
}

/// <summary>
/// One condition of a decider (<c>decider_conditions.conditions</c>). Left out at their defaults (the game's
/// export): the comparator "&lt;", the constant 0, both wires, and <c>compare_type</c> "or"; "and" joins the row to
/// the one before it.
/// </summary>
public sealed record DeciderCondition(SignalId? First, Networks FirstNetworks, string Comparator, SignalId? Second, int Constant,
    Networks SecondNetworks, bool And)
{
    public static readonly DeciderCondition Empty = new(null, Networks.Both, "<", null, 0, Networks.Both, false);

    public static DeciderCondition Read(JsonNode? node)
    {
        if (node is not JsonObject o) return Empty;
        return new DeciderCondition(SignalId.Read(o["first_signal"]), Networks.Read(o["first_signal_networks"]),
            Condition.Normalize(Requests.Str(o["comparator"]) ?? "<"), SignalId.Read(o["second_signal"]), Requests.Int(o["constant"]) ?? 0,
            Networks.Read(o["second_signal_networks"]), Requests.Str(o["compare_type"]) == "and");
    }

    public void WriteTo(JsonObject o)
    {
        var values = new List<(string, JsonNode)>();
        if (First is not null) values.Add(("first_signal", First.ToJson()));
        if (Second is not null) values.Add(("second_signal", Second.ToJson()));
        else if (Constant != 0) values.Add(("constant", Constant));
        if (Comparator != "<") values.Add(("comparator", Comparator));
        if (FirstNetworks != Networks.Both) values.Add(("first_signal_networks", FirstNetworks.ToJson()));
        if (SecondNetworks != Networks.Both) values.Add(("second_signal_networks", SecondNetworks.ToJson()));
        if (And) values.Add(("compare_type", "and"));
        Combinators.Rewrite(o, values, Known);
    }

    private static readonly string[] Known =
        ["first_signal", "second_signal", "constant", "comparator", "first_signal_networks", "second_signal_networks", "compare_type"];
}

/// <summary>
/// One output of a decider (<c>outputs</c>, <c>else_outputs</c>): its signal, and either the input count (the
/// default, left out) with its wires, or a constant (<c>copy_count_from_input: false</c>; the constant left out at 1).
/// </summary>
public sealed record DeciderOutput(SignalId? Signal, bool CopyCount, int Constant, Networks Networks)
{
    public static readonly DeciderOutput Empty = new(null, true, 1, Networks.Both);

    public static DeciderOutput Read(JsonNode? node)
    {
        if (node is not JsonObject o) return Empty;
        bool copy = o["copy_count_from_input"] is not JsonValue v || !v.TryGetValue(out bool b) || b;
        return new DeciderOutput(SignalId.Read(o["signal"]), copy, Requests.Int(o["constant"]) ?? 1, Networks.Read(o["networks"]));
    }

    public void WriteTo(JsonObject o)
    {
        var values = new List<(string, JsonNode)>();
        if (Signal is not null) values.Add(("signal", Signal.ToJson()));
        if (!CopyCount) values.Add(("copy_count_from_input", false));
        if (Constant != 1) values.Add(("constant", Constant));
        if (Networks != Networks.Both) values.Add(("networks", Networks.ToJson()));
        Combinators.Rewrite(o, values, Known);
    }

    private static readonly string[] Known = ["signal", "copy_count_from_input", "constant", "networks"];
}

/// <summary>Writing combinator settings: the designer's keys in the game's order, then any it doesn't know, as they came.</summary>
public static class Combinators
{
    /// <summary>
    /// Replaces the keys in <paramref name="known"/> with <paramref name="values"/>, in their order, keeping the
    /// others after them. Changes nothing when the result is the same, so an edit that changes nothing writes nothing.
    /// </summary>
    public static void Rewrite(JsonObject o, IReadOnlyList<(string Key, JsonNode Value)> values, IReadOnlyCollection<string> known)
    {
        var rest = o.Where(p => !known.Contains(p.Key)).Select(p => (p.Key, Value: p.Value?.DeepClone())).ToList();
        var next = new JsonObject();
        foreach (var (k, v) in values) next[k] = v;
        foreach (var (k, v) in rest) next[k] = v;
        if (JsonNode.DeepEquals(o, next) && o.Select(p => p.Key).SequenceEqual(next.Select(p => p.Key))) return;
        o.Clear();
        foreach (var (k, v) in next.ToList())
        {
            next.Remove(k);
            o[k] = v;
        }
    }

    /// <summary>The decider's three lists (<c>decider_conditions</c>), made where missing; the game writes all three.</summary>
    public static JsonObject Decider(JsonObject behavior)
    {
        if (behavior["decider_conditions"] is not JsonObject d)
            behavior["decider_conditions"] = d = new JsonObject { ["conditions"] = new JsonArray(), ["outputs"] = new JsonArray(), ["else_outputs"] = new JsonArray() };
        foreach (var key in new[] { "conditions", "outputs", "else_outputs" })
            if (d[key] is not JsonArray) d[key] = new JsonArray();
        return d;
    }
}
