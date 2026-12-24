using System.Text.Json.Nodes;

namespace Blueprint.GameData;

/// <summary>
/// What the game writes for a building as soon as it is placed, before any wire or setting (its own exports of
/// each building plain, tools/m4-probe-5, 2026-12-23): the combinators' empty settings and the speaker's
/// parameters. A building placed in the designer gets them too, so its blueprint is the game's.
/// </summary>
public static class PlacedDefaults
{
    /// <summary>Adds the fields to a new building's JSON, leaving any already there.</summary>
    public static void Apply(JsonObject entity, string type)
    {
        switch (type)
        {
            case "constant-combinator":
                Behavior(entity, "sections", () => new JsonObject { ["sections"] = new JsonArray(new JsonObject { ["index"] = 1 }) });
                break;
            case "arithmetic-combinator":
                Behavior(entity, "arithmetic_conditions", () => new JsonObject { ["second_constant"] = 0, ["operation"] = "*" });
                break;
            case "decider-combinator":
                Behavior(entity, "decider_conditions", () => new JsonObject
                {
                    ["conditions"] = new JsonArray(new JsonObject()), ["outputs"] = new JsonArray(new JsonObject()), ["else_outputs"] = new JsonArray(),
                });
                break;
            case "selector-combinator":
                if (entity["control_behavior"] is null)
                    entity["control_behavior"] = new JsonObject { ["operation"] = "select", ["select_max"] = true, ["index_constant"] = 0 };
                break;
            case "programmable-speaker":
                if (entity["parameters"] is null) entity["parameters"] = SpeakerParameters();
                if (entity["alert_parameters"] is null) entity["alert_parameters"] = SpeakerAlert();
                break;
            case "locomotive" or "cargo-wagon" or "fluid-wagon" or "artillery-wagon" or "infinity-cargo-wagon":
                Vehicle(entity, type);
                break;
        }
    }

    /// <summary>
    /// A locomotive or wagon as the game writes one placed (m5-plan §5 B1): <c>enable_logistics_while_moving</c> false
    /// before its <c>orientation</c>, a cargo wagon's <c>inventory</c> null, an artillery wagon's auto targeting on.
    /// </summary>
    private static void Vehicle(JsonObject entity, string type)
    {
        if (!entity.ContainsKey("enable_logistics_while_moving"))
        {
            int at = entity.ContainsKey("orientation") ? entity.IndexOf("orientation") : entity.Count;
            entity.Insert(at, "enable_logistics_while_moving", false);
        }
        if (type is "cargo-wagon" or "infinity-cargo-wagon" && !entity.ContainsKey("inventory")) entity["inventory"] = null;
        if (type == "artillery-wagon" && !entity.ContainsKey("artillery_auto_targeting")) entity["artillery_auto_targeting"] = true;
    }

    /// <summary>The speaker's sound settings as the game writes them for a new one.</summary>
    public static JsonObject SpeakerParameters() => new()
    {
        ["playback_volume"] = 1, ["playback_mode"] = "local", ["allow_polyphony"] = false, ["volume_controlled_by_signal"] = false,
    };

    /// <summary>The speaker's alert as the game writes it for a new one.</summary>
    public static JsonObject SpeakerAlert() => new() { ["show_alert"] = false, ["show_on_map"] = true, ["alert_message"] = "" };

    /// <summary>The speaker's circuit settings as the game writes them on its first wire.</summary>
    public static JsonObject SpeakerCircuit() => new()
    {
        ["signal_value_is_pitch"] = false, ["stop_playing_sounds"] = false, ["instrument_id"] = 0, ["note_id"] = 0,
    };

    private static void Behavior(JsonObject entity, string key, Func<JsonObject> make)
    {
        if (entity["control_behavior"] is not JsonObject cb) entity["control_behavior"] = cb = new JsonObject();
        if (cb[key] is null) cb[key] = make();
    }
}
