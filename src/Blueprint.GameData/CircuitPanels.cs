namespace Blueprint.GameData;

/// <summary>
/// What a building's circuit and logistic panels hold, by its type, as the game's windows show them
/// (docs/settings-checklist.md, from the screenshots of every palette building, plain and wired, 2026-12-19
/// and 20). Combinators, the speaker and the display panel have no side panel: their window is their
/// circuit settings.
/// </summary>
/// <param name="Input">The panel has an Input part (what the network controls), with its red and green checkboxes.</param>
/// <param name="Output">The panel has an Output part (what the building reads onto the network).</param>
/// <param name="EnableKey">The field of its "Enable if" (<c>circuit_enabled</c>; logistic chests' <c>circuit_condition_enabled</c>); null for none.</param>
/// <param name="Logistic">It has a logistic panel: Connect, and Enable if (<c>connect_to_logistic_network</c>, <c>logistic_condition</c>).</param>
public sealed record CircuitPanel(bool Input, bool Output, string? EnableKey, bool Logistic)
{
    /// <summary>The circuit panel of a building, or null for one with none (no circuit wire, or its own window).</summary>
    public static CircuitPanel? For(string type, string name) => type switch
    {
        "assembling-machine" or "furnace" or "mining-drill" or "agricultural-tower" or "asteroid-collector"
            or "transport-belt" or "inserter" or "ammo-turret" or "fluid-turret" or "artillery-turret" => new(true, true, "circuit_enabled", true),
        "electric-turret" => new(true, false, "circuit_enabled", true),          // laser and tesla turrets read nothing
        "boiler" => name == "heat-exchanger"
            ? new(true, false, "circuit_enabled", true)                         // fed by heat: enable if only (pass 7)
            : new(true, true, "circuit_enabled", true),                         // the boiler reads its fuel
        "pump" or "offshore-pump" or "power-switch" or "lamp" or "land-mine" => new(true, false, "circuit_enabled", true),
        "logistic-container" => new(true, true, "circuit_condition_enabled", false),
        "train-stop" => new(true, true, "circuit_enabled", true),                  // Connect to logistic network (m4-design §5.7)
        "splitter" => new(true, false, null, false),
        "lab" or "cargo-landing-pad" or "space-platform-hub" or "wall" or "rail-signal" or "rail-chain-signal" => new(true, true, null, false),
        "container" or "roboport" or "rocket-silo" or "accumulator" or "reactor" or "heat-pipe" or "pipe" or "pipe-to-ground"
            or "storage-tank" or "radar" => new(false, true, null, false),
        _ => null,
    };
}
