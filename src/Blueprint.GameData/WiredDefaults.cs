using System.Text.Json.Nodes;

namespace Blueprint.GameData;

/// <summary>
/// What the game writes into a building's <c>control_behavior</c> when its first red or green wire is attached
/// (docs/m4-design.md principle 6): its circuit defaults, which it leaves out until then. Read from the game's
/// own exports, each building built, wired and blueprinted (2026-12-19, every palette building). Types are
/// added as their circuit panels are built (§9); the rest add nothing yet.
/// </summary>
public static class WiredDefaults
{
    /// <summary>The fields to add, by name; empty for a type that adds none (or isn't built yet).</summary>
    public static IReadOnlyList<(string Key, JsonNode Value)> For(string type, string name) => type switch
    {
        "inserter" => [("stack_control_input_signal", Virtual("signal-S"))],
        "transport-belt" => [("circuit_read_hand_contents", false), ("circuit_contents_read_mode", 0)],
        "lamp" =>
        [
            ("red_signal", Virtual("signal-red")), ("green_signal", Virtual("signal-green")),
            ("blue_signal", Virtual("signal-blue")), ("rgb_signal", Virtual("signal-white")),
        ],
        "container" => [("empty_slots_signal", Virtual("signal-E"))],
        "logistic-container" => [("empty_slots_signal", Virtual("signal-E")), ("circuit_condition_enabled", false)],
        // Step 4a's types, from the game's own exports (tools/m4-probe-4a, 2026-12-23: each built, exported, wired,
        // exported again). Types not listed add nothing: furnaces, splitters, the power switch, boilers, reactors,
        // pumps, the artillery turret, the land mine, the roboport (the checklist's five signals weren't written).
        // Step 4b's: the same run found nothing written by the radar, agricultural tower, turrets, asteroid collector or silo.
        "mining-drill" => [("circuit_read_resources", true), ("circuit_resource_read_mode", 0)],
        "train-stop" => [("train_stopped_signal", Virtual("signal-T"))],
        "rail-signal" =>
        [
            ("circuit_close_signal", false), ("circuit_read_signal", true), ("red_output_signal", Virtual("signal-red")),
            ("orange_output_signal", Virtual("signal-yellow")), ("green_output_signal", Virtual("signal-green")),
        ],
        "rail-chain-signal" =>
        [
            ("circuit_close_signal", false), ("circuit_read_signal", true), ("red_output_signal", Virtual("signal-red")),
            ("orange_output_signal", Virtual("signal-yellow")), ("green_output_signal", Virtual("signal-green")),
            ("blue_output_signal", Virtual("signal-blue")),
        ],
        "accumulator" => [("output_signal", Virtual("signal-A"))],
        "heat-pipe" or "pipe" or "pipe-to-ground" or "storage-tank" => [("temperature_signal", Virtual("signal-T"))],
        "wall" => [("circuit_open_gate", true), ("circuit_read_sensor", false)],
        "lab" => [("technology_level_signal", Virtual("signal-L"))],
        // Step 5's (tools/m4-probe-5): the speaker's circuit settings; the display panel's one empty message.
        // The combinators write nothing more on a wire than on placing (PlacedDefaults).
        "programmable-speaker" => [("circuit_parameters", PlacedDefaults.SpeakerCircuit())],
        "display-panel" => [("parameters", new JsonArray(new JsonObject()))],
        _ => [],
    };

    /// <summary>
    /// Adds the fields to a building that had no red or green wire, leaving any already set; true when it changed.
    /// </summary>
    public static bool Apply(JsonObject entity, string type, string name)
    {
        var fields = For(type, name);
        if (fields.Count == 0) return false;
        bool made = entity["control_behavior"] is not JsonObject;
        var behavior = entity["control_behavior"] as JsonObject ?? new JsonObject();
        bool changed = false;
        foreach (var (key, value) in fields)
        {
            if (behavior.ContainsKey(key)) continue;
            behavior[key] = value.DeepClone();
            changed = true;
        }
        if (changed && made) entity["control_behavior"] = behavior;
        return changed;
    }

    private static JsonObject Virtual(string name) => new() { ["type"] = "virtual", ["name"] = name };
}
