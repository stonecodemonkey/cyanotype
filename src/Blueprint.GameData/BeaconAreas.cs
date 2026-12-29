using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>How far a beacon reaches (docs/beacon-area.md §2).</summary>
/// <param name="Distance">Its <c>supply_area_distance</c>, in tiles from the edge of its collision box (a pole's is from its centre).</param>
/// <param name="GrowsWithQuality">Whether quality adds to it (<c>quality_affects_supply_area_distance</c>; not the game's own beacon).</param>
public sealed record BeaconReach(double Distance, bool GrowsWithQuality);

/// <summary>
/// The area a beacon reaches and the buildings it affects, as the game's own <c>get_beacon_effect_receivers</c>
/// answered for about 11,900 placements (tools/beacon-area-probe).
/// </summary>
public static class BeaconAreas
{
    /// <summary>The furthest the engine lets a beacon reach.</summary>
    public const double MaxReach = 64;

    /// <summary>The area of a beacon at (x, y): its collision box grown by its reach. The game draws this same box.</summary>
    public static Box Area(double x, double y, Box collision, double reach) =>
        new(x + collision.Left - reach, y + collision.Top - reach, x + collision.Right + reach, y + collision.Bottom + reach);

    /// <summary>Whether an area reaches a building, by the building's collision box in world tiles. Edges that only touch don't count.</summary>
    public static bool Reaches(Box area, Box building) =>
        building.Left < area.Right && building.Right > area.Left && building.Top < area.Bottom && building.Bottom > area.Top;

    internal static BeaconReach? ReadReach(string type, JsonElement p) => type != "beacon" ? null : new BeaconReach(
        p.TryGetProperty("supply_area_distance", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetDouble() : 0,
        p.TryGetProperty("quality_affects_supply_area_distance", out var q) && q.ValueKind == JsonValueKind.True);

    /// <summary>
    /// Whether beacons affect a building: a crafting machine, drill, lab or agricultural tower that uses beacon effects
    /// and allows any effect at all. Which effects, its module slots and the beacon's modules make no difference.
    /// </summary>
    internal static bool ReadTakes(string type, JsonElement p)
    {
        if (type is not ("assembling-machine" or "furnace" or "rocket-silo" or "mining-drill" or "lab" or "agricultural-tower")) return false;
        if (p.TryGetProperty("effect_receiver", out var receiver) && receiver.ValueKind == JsonValueKind.Object
            && receiver.TryGetProperty("uses_beacon_effects", out var uses) && uses.ValueKind == JsonValueKind.False) return false;
        // Missing, it means every effect for a drill, all but quality for a lab, none for the rest (the API's defaults).
        return p.TryGetProperty("allowed_effects", out var allowed) ? MachineRules.Strings(allowed).Count > 0 : type is "mining-drill" or "lab";
    }
}
