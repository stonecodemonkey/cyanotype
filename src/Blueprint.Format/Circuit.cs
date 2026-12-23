using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>
/// A signal as a blueprint names it (<c>SignalID</c>): a type, a name and a quality. The game leaves out the
/// type of an item and the quality "normal" (checked in game with its own export, 2026-12-20).
/// </summary>
/// <param name="Type">"item", "fluid", "virtual", "entity", "recipe", "space-location", "asteroid-chunk" or "quality".</param>
public sealed record SignalId(string Type, string Name, string Quality = "normal")
{
    public static SignalId? Read(JsonNode? node)
    {
        if (node is not JsonObject o || o["name"] is not JsonValue n || !n.TryGetValue(out string? name)) return null;
        string type = o["type"] is JsonValue t && t.TryGetValue(out string? ts) ? ts : "item";
        string quality = o["quality"] is JsonValue q && q.TryGetValue(out string? qs) ? qs : "normal";
        return new SignalId(type, name, quality);
    }

    public JsonObject ToJson()
    {
        var o = new JsonObject();
        if (Type != "item") o["type"] = Type;
        o["name"] = Name;
        if (Quality != "normal") o["quality"] = Quality;
        return o;
    }
}

/// <summary>
/// A circuit or logistic condition (<c>CircuitCondition</c>): a first signal compared with a second signal or
/// a constant. As the game writes it: nothing at all without a first signal; the constant, 0 too, unless
/// there is a second signal (which drops the constant); the comparator always, ≥ ≤ ≠ as those characters.
/// </summary>
public sealed record Condition(SignalId? First, string Comparator = "<", SignalId? Second = null, int Constant = 0)
{
    /// <summary>The comparators in the order the game's list offers them.</summary>
    public static readonly string[] Comparators = [">", "<", "=", "≥", "≤", "≠"];

    public static readonly Condition Empty = new(First: null);

    /// <summary>The comparator as the game stores it (it takes the ASCII forms too, and writes them back as these).</summary>
    public static string Normalize(string comparator) => comparator switch
    {
        ">=" => "≥",
        "<=" => "≤",
        "!=" => "≠",
        _ => comparator,
    };

    public static Condition Read(JsonNode? node)
    {
        if (node is not JsonObject o) return Empty;
        string comparator = o["comparator"] is JsonValue c && c.TryGetValue(out string? cs) ? Normalize(cs) : "<";
        int constant = o["constant"] is JsonValue k && k.TryGetValue(out int ki) ? ki : 0;
        return new Condition(SignalId.Read(o["first_signal"]), comparator, SignalId.Read(o["second_signal"]), constant);
    }

    /// <summary>The condition as the game writes it; null when it holds nothing worth writing (no signal).</summary>
    public JsonObject? ToJson()
    {
        if (First is null && Second is null) return null;
        var o = new JsonObject();
        if (First is not null) o["first_signal"] = First.ToJson();
        if (Second is not null) o["second_signal"] = Second.ToJson();
        else o["constant"] = Constant;
        o["comparator"] = Comparator;
        return o;
    }
}

/// <summary>Which wires a building reads from or writes to (<c>CircuitNetworkSelection</c>): both by default.</summary>
public readonly record struct Networks(bool Red = true, bool Green = true)
{
    public static readonly Networks Both = new(true, true);

    public static Networks Read(JsonNode? node) => node is JsonObject o
        ? new Networks(o["red"] is not JsonValue r || !r.TryGetValue(out bool rb) || rb, o["green"] is not JsonValue g || !g.TryGetValue(out bool gb) || gb)
        : Both;

    public JsonObject ToJson() => new() { ["red"] = Red, ["green"] = Green };
}

/// <summary>
/// A building's circuit and logistic settings (its <c>control_behavior</c>), read and written as the game
/// writes them: a setting at its default is left out, and <c>control_behavior</c> goes with its last field.
/// Fields the designer doesn't know are kept as they are.
/// </summary>
public static class ControlBehavior
{
    /// <summary>The field that turns a building's "Enable if" on: logistic chests name it differently.</summary>
    public static string EnableKey(string entityType) => entityType == "logistic-container" ? "circuit_condition_enabled" : "circuit_enabled";

    public static JsonObject? Of(BlueprintEntity entity) => entity.Json["control_behavior"] as JsonObject;

    public static bool GetBool(BlueprintEntity entity, string key, bool fallback = false) =>
        Of(entity)?[key] is JsonValue v && v.TryGetValue(out bool b) ? b : fallback;

    /// <summary>Sets a switch; at its default it is left out, unless <paramref name="alwaysWritten"/> (the game writes some once wired).</summary>
    public static void SetBool(BlueprintEntity entity, string key, bool value, bool fallback = false, bool alwaysWritten = false)
    {
        if (value == fallback && !alwaysWritten) Remove(entity, key);
        else Set(entity, key, value);
    }

    public static Condition GetCondition(BlueprintEntity entity, string key = "circuit_condition") => Condition.Read(Of(entity)?[key]);

    public static void SetCondition(BlueprintEntity entity, Condition condition, string key = "circuit_condition")
    {
        if (condition.ToJson() is { } json) Set(entity, key, json);
        else Remove(entity, key);
    }

    /// <summary>A signal field (a control signal, an output signal); null when not set.</summary>
    public static SignalId? GetSignal(BlueprintEntity entity, string key) => SignalId.Read(Of(entity)?[key]);

    /// <summary>Sets a signal field, or takes it away (null).</summary>
    public static void SetSignal(BlueprintEntity entity, string key, SignalId? signal)
    {
        if (signal is null) Remove(entity, key);
        else Set(entity, key, signal.ToJson());
    }

    /// <summary>A number field (a read mode); <paramref name="fallback"/> when not set.</summary>
    public static int GetInt(BlueprintEntity entity, string key, int fallback = 0) =>
        Of(entity)?[key] is JsonValue v && v.TryGetValue(out int n) ? n : fallback;

    /// <summary>Sets a number field; at its default it is left out, unless <paramref name="alwaysWritten"/>.</summary>
    public static void SetInt(BlueprintEntity entity, string key, int value, int fallback = 0, bool alwaysWritten = false)
    {
        if (value == fallback && !alwaysWritten) Remove(entity, key);
        else Set(entity, key, value);
    }

    /// <summary>Sets any field as it is (a list: the lab's research conditions), or takes it away (null).</summary>
    public static void SetNode(BlueprintEntity entity, string key, JsonNode? value)
    {
        if (value is null) Remove(entity, key);
        else Set(entity, key, value);
    }

    /// <summary>Whether the field is written at all.</summary>
    public static bool Has(BlueprintEntity entity, string key) => Of(entity)?.ContainsKey(key) == true;

    /// <summary>"input_networks" or "output_networks".</summary>
    public static Networks GetNetworks(BlueprintEntity entity, string key) => Networks.Read(Of(entity)?[key]);

    /// <summary>Sets the wires read or written; both is the default and is left out. The game writes these first.</summary>
    public static void SetNetworks(BlueprintEntity entity, string key, Networks networks)
    {
        if (networks == Networks.Both) Remove(entity, key);
        else Set(entity, key, networks.ToJson(), first: true);
    }

    private static void Set(BlueprintEntity entity, string key, JsonNode value, bool first = false)
    {
        if (Of(entity) is not { } cb)
        {
            cb = [];
            entity.SetControlBehavior(cb);
        }
        if (cb.ContainsKey(key)) cb[key] = value;
        else if (first)
        {
            // input_networks before output_networks, both ahead of the rest, as the game writes them.
            int at = key == "output_networks" && cb.ContainsKey("input_networks") ? cb.IndexOf("input_networks") + 1 : 0;
            cb.Insert(at, key, value);
        }
        else cb[key] = value;
    }

    private static void Remove(BlueprintEntity entity, string key)
    {
        if (Of(entity) is not { } cb) return;
        cb.Remove(key);
        if (cb.Count == 0) entity.Json.Remove("control_behavior");
    }
}
