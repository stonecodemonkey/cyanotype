namespace Blueprint.GameData;

/// <summary>Which window a building's click opens (docs/m4-design.md §5.12).</summary>
public enum WindowKind
{
    /// <summary>Frame, picture, module slots and one line: settings kept, not edited.</summary>
    Fallback,
    /// <summary>Frame and picture only: the type has nothing to set (§5.11).</summary>
    Nothing,
    Crafting, Furnace, Inserter, Belt, Splitter, Chest, Roboport, TrainStop, RailSignal,
    LandingPad, Hub, AsteroidCollector, Silo,
    PowerSwitch, Accumulator, Boiler, Reactor, HeatPipe, Pipe, Pump, OffshorePump, Drill, Lab, AgriculturalTower,
    Turret, ArtilleryTurret, LandMine, Radar, Lamp,
    /// <summary>§5.9 beside a gate, §5.11 otherwise: the window looks at the wall's neighbours.</summary>
    Wall,
    ConstantCombinator, ArithmeticCombinator, DeciderCombinator, SelectorCombinator, Speaker, DisplayPanel,
    /// <summary>m5-plan §5 B6: the locomotive (colour, schedule shown, fuel), the cargo wagon (slots, filters, limit), the artillery wagon.</summary>
    Locomotive, CargoWagon, ArtilleryWagon,
    /// <summary>The game opens no window for it (the fluid wagon, m5-plan §5 B6): a click says what it holds instead.</summary>
    NoWindow,
    /// <summary>docs/vehicles.md §8: cars, tanks and spidertrons, their parts chosen by the prototype (fuel, guns, trunk, logistics, grid).</summary>
    Vehicle,
}

/// <param name="Entry">The spec's entry, e.g. "§5.1".</param>
/// <param name="Kind">The window the designer opens.</param>
/// <param name="GameWindow">The API's <c>defines.relative_gui_type</c> name it matches, by name only; null where none does.</param>
public sealed record WindowRow(string Entry, WindowKind Kind, string? GameWindow);

/// <summary>
/// The coverage table of docs/m4-design.md §5.12 as code: a row for every type the palette can place, and every
/// other type a blueprint holds settings for. A mod's building takes its type's row, as the game data says it is
/// (mod-support §6.1); every other type takes the fallback window. Kept honest by WindowCoverageTests.
/// </summary>
public static class WindowCoverage
{
    /// <summary>Rows by type.</summary>
    public static readonly IReadOnlyDictionary<string, WindowRow> Types = Build();

    /// <summary>
    /// Types a blueprint can hold that take the fallback on purpose (§5.12, "The fallback"): the editor's own
    /// types, loaders and the 2.1 valve. Any type not in <see cref="Types"/> takes it too.
    /// </summary>
    public static readonly IReadOnlySet<string> FallbackTypes = new HashSet<string>(StringComparer.Ordinal)
    {
        "infinity-container", "infinity-pipe", "infinity-cargo-wagon", "linked-container", "linked-belt",
        "proxy-container", "heat-interface", "electric-energy-interface", "lane-splitter",
        "loader", "loader-1x1", "valve",
    };

    /// <summary>The windows that show module slots where the building has any.</summary>
    public static readonly IReadOnlySet<WindowKind> ShowModules = new HashSet<WindowKind>
    {
        WindowKind.Crafting, WindowKind.Furnace, WindowKind.Silo, WindowKind.Drill, WindowKind.Lab, WindowKind.Nothing, WindowKind.Fallback,
    };

    /// <summary>The row for a building: its type's, else the fallback. Its name doesn't count: a mod's building is its type.</summary>
    public static WindowRow For(string type, string name) =>
        Types.TryGetValue(type, out var byType) ? byType : new WindowRow("§5.12, the fallback", WindowKind.Fallback, null);

    private static Dictionary<string, WindowRow> Build()
    {
        var t = new Dictionary<string, WindowRow>(StringComparer.Ordinal);
        void Row(string entry, WindowKind kind, string? window, params string[] types)
        {
            foreach (var type in types) t.Add(type, new WindowRow(entry, kind, window));
        }

        Row("§5.1", WindowKind.Crafting, "assembling_machine_gui", "assembling-machine");
        Row("§5.2", WindowKind.Furnace, "furnace_gui", "furnace");
        Row("§5.3", WindowKind.Inserter, "inserter_gui", "inserter");
        Row("§5.4", WindowKind.Belt, "transport_belt_gui", "transport-belt");
        Row("§5.4", WindowKind.Splitter, "splitter_gui", "splitter");
        Row("§5.5", WindowKind.Chest, "container_gui", "container", "logistic-container");
        Row("§5.6", WindowKind.Roboport, "roboport_gui", "roboport");
        Row("§5.7", WindowKind.TrainStop, "train_stop_gui", "train-stop");
        Row("§5.7", WindowKind.RailSignal, "rail_signal_base_gui", "rail-signal", "rail-chain-signal");
        Row("§5.8", WindowKind.LandingPad, "cargo_landing_pad_gui", "cargo-landing-pad");
        Row("§5.8", WindowKind.Hub, "space_platform_hub_gui", "space-platform-hub");
        Row("§5.8", WindowKind.AsteroidCollector, "asteroid_collector_gui", "asteroid-collector");
        Row("§5.8", WindowKind.Silo, "rocket_silo_gui", "rocket-silo");
        Row("§5.9", WindowKind.PowerSwitch, "power_switch_gui", "power-switch");
        Row("§5.9", WindowKind.Accumulator, "accumulator_gui", "accumulator");
        Row("§5.9", WindowKind.Boiler, "boiler_gui", "boiler");
        Row("§5.9", WindowKind.Reactor, "reactor_gui", "reactor");
        Row("§5.9", WindowKind.HeatPipe, "heat_pipe_gui", "heat-pipe");
        Row("§5.9", WindowKind.Pipe, "pipe_gui", "pipe", "pipe-to-ground", "storage-tank");
        Row("§5.9", WindowKind.Pump, "pump_gui", "pump");
        Row("§5.9", WindowKind.OffshorePump, "pump_gui", "offshore-pump");
        Row("§5.9", WindowKind.Drill, "mining_drill_gui", "mining-drill");
        Row("§5.9", WindowKind.Lab, "lab_gui", "lab");
        Row("§5.9", WindowKind.AgriculturalTower, "agriculture_tower_gui", "agricultural-tower");
        Row("§5.9", WindowKind.Turret, "turret_gui", "ammo-turret", "electric-turret", "fluid-turret", "turret");
        Row("§5.9", WindowKind.ArtilleryTurret, "turret_gui", "artillery-turret");
        Row("§5.9", WindowKind.LandMine, "generic_on_off_entity_gui", "land-mine");
        Row("§5.9", WindowKind.Radar, "radar_gui", "radar");
        Row("§5.9", WindowKind.Lamp, "lamp_gui", "lamp");
        Row("§5.9, §5.11", WindowKind.Wall, "wall_gui", "wall");
        Row("§5.10", WindowKind.ConstantCombinator, "constant_combinator_gui", "constant-combinator");
        Row("§5.10", WindowKind.ArithmeticCombinator, "arithmetic_combinator_gui", "arithmetic-combinator");
        Row("§5.10", WindowKind.DeciderCombinator, "decider_combinator_gui", "decider-combinator");
        Row("§5.10", WindowKind.SelectorCombinator, "selector_combinator_gui", "selector-combinator");
        Row("§5.10", WindowKind.Speaker, "programmable_speaker_gui", "programmable-speaker");
        Row("§5.10", WindowKind.DisplayPanel, "display_panel_gui", "display-panel");
        Row("§5.11", WindowKind.Nothing, "beacon_gui", "beacon");
        Row("§5.11", WindowKind.Nothing, "electric_network_gui", "electric-pole");
        Row("§5.11", WindowKind.Nothing, "entity_with_energy_source_gui",
            "generator", "solar-panel", "fusion-generator", "fusion-reactor", "lightning-attractor");
        Row("§5.11", WindowKind.Nothing, null, "thruster", "cargo-bay", "gate", "plant", "underground-belt",
            "straight-rail", "half-diagonal-rail", "curved-rail-a", "curved-rail-b",
            "elevated-straight-rail", "elevated-half-diagonal-rail", "elevated-curved-rail-a", "elevated-curved-rail-b",
            "rail-ramp", "rail-support");
        Row("§5.12, the fallback", WindowKind.Fallback, null, "legacy-straight-rail", "legacy-curved-rail");
        // Rolling stock: m5-plan §5 B6. The fluid wagon's window didn't open in the game (the session, B7 item 5).
        Row("m5-plan §5 B6", WindowKind.Locomotive, "train_gui", "locomotive");
        Row("m5-plan §5 B6", WindowKind.CargoWagon, "container_gui", "cargo-wagon");
        Row("m5-plan §5 B6", WindowKind.ArtilleryWagon, "container_gui", "artillery-wagon");
        Row("m5-plan §5 B6", WindowKind.NoWindow, null, "fluid-wagon");
        Row("vehicles.md §8", WindowKind.Vehicle, "car_gui", "car");
        Row("vehicles.md §8", WindowKind.Vehicle, "spider_vehicle_gui", "spider-vehicle");
        // Robots: not offered; a blueprint the game makes never holds one (§7 B7).
        Row("§5.12, robots", WindowKind.Fallback, null, "construction-robot", "logistic-robot");
        return t;
    }
}
