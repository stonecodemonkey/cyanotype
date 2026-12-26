using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>The "Set up new blueprint" window's filters (docs/blueprint-tool.md §4.2), in the game's window order.</summary>
public enum BlueprintFilter { Modules, Entities, Tiles, StationNames, Trains, Fuel, Vehicles }

/// <summary>What a building is to the filters: Entities, Trains or Vehicles decides whether it goes in.</summary>
public enum TakenKind { Building, RollingStock, Vehicle }

/// <summary>
/// The filters' ticks. The game starts every box from these defaults and remembers no change (§6, §10): Modules,
/// Entities, Train stop names and Vehicle fuel ticked; Tiles, Trains and Vehicles not.
/// </summary>
public sealed record BlueprintFilterSet(bool Modules = true, bool Entities = true, bool Tiles = false, bool StationNames = true,
    bool Trains = false, bool Fuel = true, bool Vehicles = false)
{
    public static readonly BlueprintFilterSet Defaults = new();

    public bool this[BlueprintFilter filter] => filter switch
    {
        BlueprintFilter.Modules => Modules,
        BlueprintFilter.Entities => Entities,
        BlueprintFilter.Tiles => Tiles,
        BlueprintFilter.StationNames => StationNames,
        BlueprintFilter.Trains => Trains,
        BlueprintFilter.Fuel => Fuel,
        _ => Vehicles,
    };

    public BlueprintFilterSet With(BlueprintFilter filter, bool on) => filter switch
    {
        BlueprintFilter.Modules => this with { Modules = on },
        BlueprintFilter.Entities => this with { Entities = on },
        BlueprintFilter.Tiles => this with { Tiles = on },
        BlueprintFilter.StationNames => this with { StationNames = on },
        BlueprintFilter.Trains => this with { Trains = on },
        BlueprintFilter.Fuel => this with { Fuel = on },
        _ => this with { Vehicles = on },
    };
}

/// <summary>What the user left out by hand in the window (§4.3): buildings, tile types and module types.</summary>
public sealed class BlueprintLeaveOuts
{
    /// <summary>Buildings of the open blueprint, by their JSON object (compared by reference).</summary>
    public HashSet<JsonObject> Entities { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>Tile names.</summary>
    public HashSet<string> Tiles { get; } = new(StringComparer.Ordinal);

    /// <summary>Module item names: taken out of their machines, which stay.</summary>
    public HashSet<string> Modules { get; } = new(StringComparer.Ordinal);

    public bool IsEmpty => Entities.Count == 0 && Tiles.Count == 0 && Modules.Count == 0;
}

/// <summary>
/// The blueprint tool's filters (docs/blueprint-tool.md §4.4, from the game session's exports, §10). <see cref="Apply"/>
/// makes a filtered deep clone of the open blueprint; <see cref="HeldBlueprint.Copy"/> then copies the clone whole, so
/// the rows, schedules and stock connections it carries are only those of what went in. The open blueprint is never touched.
/// </summary>
public static class BlueprintFilters
{
    /// <param name="from">The open blueprint.</param>
    /// <param name="boxEntities">What the box took, in any order.</param>
    /// <param name="boxTiles">The tiles the box took.</param>
    /// <param name="kind">Building, rolling stock or vehicle, by entity name.</param>
    /// <param name="isModule">Whether an item is a module.</param>
    /// <param name="isFuel">Whether an item is fuel.</param>
    /// <param name="sources">Filled, when given, with each cloned entity's source in <paramref name="from"/> (by reference):
    /// how a click on the preview finds the open blueprint's building (blueprint-tool §4.1).</param>
    public static Blueprint Apply(Blueprint from, IReadOnlyCollection<BlueprintEntity> boxEntities, IReadOnlyCollection<BlueprintTile> boxTiles,
        BlueprintFilterSet filters, BlueprintLeaveOuts? left, Func<string, TakenKind> kind, Func<string, bool> isModule, Func<string, bool> isFuel,
        IDictionary<JsonObject, JsonObject>? sources = null)
    {
        left ??= new BlueprintLeaveOuts();
        var chosen = boxEntities.Select(e => e.Json).ToHashSet(ReferenceEqualityComparer.Instance);
        var entities = new JsonArray();
        foreach (var e in from.Entities)
        {
            if (!chosen.Contains(e.Json) || left.Entities.Contains(e.Json)) continue;
            var taken = kind(e.Name);
            bool include = taken switch
            {
                TakenKind.RollingStock => filters.Trains,
                TakenKind.Vehicle => filters.Vehicles,
                _ => filters.Entities,
            };
            if (!include) continue;
            var clone = (JsonObject)e.Json.DeepClone();
            if (clone["items"] is JsonArray plans)
            {
                for (int i = plans.Count - 1; i >= 0; i--)
                {
                    string? item = plans[i]?["id"]?["name"] is JsonValue v && v.TryGetValue(out string? n) ? n : null;
                    if (item is null) continue;
                    bool drop = isModule(item)
                        ? !filters.Modules || left.Modules.Contains(item)
                        : taken != TakenKind.Building && !filters.Fuel && isFuel(item);
                    if (drop) plans.RemoveAt(i);
                }
                if (plans.Count == 0) clone.Remove("items");
            }
            // The game keeps the stop with an empty name (§10), not without the key.
            if (!filters.StationNames && clone.ContainsKey("station")) clone["station"] = "";
            entities.Add(clone);
            sources?.Add(clone, e.Json);
        }

        // A box with no buildings always takes its tiles; one with buildings only with Tiles ticked (§4.4).
        bool takeTiles = filters.Tiles || boxEntities.Count == 0;
        var tiles = new JsonArray();
        if (takeTiles)
            foreach (var t in boxTiles)
                if (!left.Tiles.Contains(t.Name))
                    tiles.Add(new JsonObject { ["position"] = new JsonObject { ["x"] = t.X, ["y"] = t.Y }, ["name"] = t.Name });

        // Every other key cloned as it is (wires, schedules, stock connections, parameters): Copy picks what it needs.
        var json = new JsonObject();
        foreach (var (key, value) in from.Json)
            json[key] = key switch { "entities" => entities, "tiles" => tiles, _ => value?.DeepClone() };
        if (!json.ContainsKey("entities")) json["entities"] = entities;
        if (!json.ContainsKey("tiles")) json["tiles"] = tiles;
        return new Blueprint(json);
    }

    /// <summary>The new blueprint in hand from the clone <see cref="Apply"/> made: everything in it, wires and all.</summary>
    public static HeldBlueprint Take(Blueprint filtered) => HeldBlueprint.Copy(filtered, filtered.Entities, filtered.Tiles);
}
