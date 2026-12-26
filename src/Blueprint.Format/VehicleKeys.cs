using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>
/// Where a car's, tank's or spidertron's keys go (docs/vehicles.md §2, §8.6): the game writes them in one order, and the
/// shared writers put a new key elsewhere (<see cref="BlueprintEntity.SetSlot"/> after the position, <see cref="Requests"/>
/// at the end). A key just added is moved to its place; keys already there, and keys outside the list, stay where they are.
/// </summary>
public static class VehicleKeys
{
    /// <summary>The game's order (the export run of 2026-12-25).</summary>
    public static readonly IReadOnlyList<string> Order =
    [
        "name", "position", "quality", "enable_logistics_while_moving", "grid", "trunk_inventory", "ammo_inventory",
        "driver_is_main_gunner", "automatic_targeting_parameters", "selected_gun_index", "request_filters", "orientation",
        "color", "label", "items",
    ];

    /// <summary>
    /// Moves <paramref name="key"/> to just after the nearest key before it in <see cref="Order"/> that the vehicle holds;
    /// with none, to the front. Nothing for a key the vehicle doesn't hold or one outside the list.
    /// </summary>
    public static void Place(JsonObject vehicle, string key)
    {
        int rank = IndexOf(key);
        if (rank < 0 || !vehicle.ContainsKey(key)) return;
        var node = vehicle[key];
        vehicle.Remove(key);
        int at = 0;
        for (int i = rank - 1; i >= 0; i--)
            if (vehicle.IndexOf(Order[i]) is var found and >= 0)
            {
                at = found + 1;
                break;
            }
        vehicle.Insert(at, key, node);
    }

    /// <summary>Places every key of the list the vehicle holds now and didn't hold in <paramref name="before"/>.</summary>
    public static void PlaceNew(JsonObject vehicle, IReadOnlySet<string> before)
    {
        foreach (var key in Order)
            if (!before.Contains(key) && vehicle.ContainsKey(key)) Place(vehicle, key);
    }

    private static int IndexOf(string key)
    {
        for (int i = 0; i < Order.Count; i++)
            if (Order[i] == key) return i;
        return -1;
    }
}
