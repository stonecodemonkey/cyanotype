using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData;

/// <summary>
/// The blueprint tool's game rules (docs/blueprint-tool.md §4.2, §4.4): which filters the "Set up new blueprint" window
/// shows for what a box took, and what each building is to the filters.
/// </summary>
public static class BlueprintTool
{
    /// <summary>Rolling stock, a vehicle (car, tank, spidertron) or a building, by the prototype's type.</summary>
    public static TakenKind Kind(string name, Prototypes prototypes) => prototypes.Find(name)?.Type is { } type
        ? RollingStockArt.Types.Contains(type) ? TakenKind.RollingStock : VehicleArt.Types.Contains(type) ? TakenKind.Vehicle : TakenKind.Building
        : TakenKind.Building;

    public static bool IsModule(string item, Prototypes prototypes) => prototypes.Settings.Module(item) is not null;

    public static bool IsFuel(string item, Prototypes prototypes) => prototypes.Settings.Item(item)?.Fuel.Count > 0;

    /// <summary>
    /// The filters shown, in the window's order (§4.2 item 6, from the game's shots): Entities and Tiles always; Modules when
    /// a building has modules; Train stop names with a train stop; Trains with rolling stock; Vehicle fuel with a
    /// locomotive or vehicle that has fuel; Vehicles with a car, tank or spidertron.
    /// </summary>
    public static IReadOnlyList<BlueprintFilter> Shown(IEnumerable<BlueprintEntity> taken, Prototypes prototypes)
    {
        bool modules = false, stop = false, trains = false, fuel = false, vehicles = false;
        foreach (var e in taken)
        {
            var kind = Kind(e.Name, prototypes);
            trains |= kind == TakenKind.RollingStock;
            vehicles |= kind == TakenKind.Vehicle;
            stop |= prototypes.Find(e.Name)?.Type == "train-stop";
            foreach (string item in PlanItems(e.Json))
            {
                if (IsModule(item, prototypes)) modules = true;
                else if (kind != TakenKind.Building && IsFuel(item, prototypes)) fuel = true;
            }
        }
        var list = new List<BlueprintFilter>();
        if (modules) list.Add(BlueprintFilter.Modules);
        list.Add(BlueprintFilter.Entities);
        list.Add(BlueprintFilter.Tiles);
        if (stop) list.Add(BlueprintFilter.StationNames);
        if (trains) list.Add(BlueprintFilter.Trains);
        if (fuel) list.Add(BlueprintFilter.Fuel);
        if (vehicles) list.Add(BlueprintFilter.Vehicles);
        return list;
    }

    /// <summary>The items of a building's insert plans (<c>items[].id.name</c>).</summary>
    public static IEnumerable<string> PlanItems(JsonObject entity)
    {
        if (entity["items"] is not JsonArray plans) yield break;
        foreach (var plan in plans)
            if (plan?["id"]?["name"] is JsonValue v && v.TryGetValue(out string? name)) yield return name;
    }

    /// <summary>The filters applied with this game data (<see cref="BlueprintFilters.Apply"/>).</summary>
    public static Format.Blueprint Apply(Format.Blueprint from, IReadOnlyCollection<BlueprintEntity> entities, IReadOnlyCollection<BlueprintTile> tiles,
        BlueprintFilterSet filters, BlueprintLeaveOuts? left, Prototypes prototypes, IDictionary<JsonObject, JsonObject>? sources = null) =>
        BlueprintFilters.Apply(from, entities, tiles, filters, left, n => Kind(n, prototypes), i => IsModule(i, prototypes), i => IsFuel(i, prototypes), sources);
}
