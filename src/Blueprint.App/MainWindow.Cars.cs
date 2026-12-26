using System.Text.Json.Nodes;
using System.Windows;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// Cars, tanks and spidertrons by hand (docs/vehicles.md, stage V1): placed where the cursor is, to 1/256 of a tile,
/// as the game places one from its item; a car or tank faces the hand's direction (R turns it a quarter), a spidertron
/// always north. Placed, R and H/V leave them be, as in the game. Nothing in their way by their turned boxes.
/// </summary>
public partial class MainWindow
{
    /// <summary>The car, tank or spidertron in hand, or null.</summary>
    private VehicleArt? CarInHand => _hand is not null && _prototypes?.Find(_hand) is { Car: { } car } ? car : null;

    private static double ToFixed(double v) => VehicleArt.ToFixed(v);

    /// <summary>A car, tank or spidertron as placing writes it: the game's fields, in its order (docs/vehicles.md §2).</summary>
    private BlueprintEntity NewCar(EntityInfo info, VehicleArt car, double x, double y)
    {
        var entity = new BlueprintEntity(new JsonObject
        {
            ["entity_number"] = 1,
            ["name"] = info.Name,
            ["position"] = new JsonObject { ["x"] = 0, ["y"] = 0 },
        })
        { X = ToFixed(x), Y = ToFixed(y), Quality = _handQuality };
        PlacedDefaults.Apply(entity.Json, info.Type, car);
        if (!car.Spider) entity.Json["orientation"] = _handDirection / 16.0; // last, as the game writes a car's (not after its logistics, as a train's)
        return entity;
    }

    /// <summary>The vehicle in hand where it would stand, with whether it may.</summary>
    private (BlueprintEntity Entity, PlacementCheck Check)? CarAt(Point world)
    {
        if (_hand is null || _prototypes?.Find(_hand) is not { Car: { } car } info) return null;
        var entity = NewCar(info, car, world.X, world.Y);
        return (entity, CheckCar(info, car, entity));
    }

    /// <summary>Whether a car, tank or spidertron can stand where it is: nothing in its way by the masks, boxes turned.</summary>
    private PlacementCheck CheckCar(EntityInfo info, VehicleArt car, BlueprintEntity entity, int ignore = -1)
    {
        return CheckVehicle(info, car.Collision, entity, ignore, orientation: car.Spider ? 0 : entity.Orientation ?? 0);
    }

    private Ghost? CarGhost(Point world)
    {
        if (_history is null || _prototypes is null || CarAt(world) is not { } plan) return null;
        bool platform = _surface?.Platform ?? Scene.OnPlatform(_history.Blueprint, _prototypes);
        return Scene.GhostOf([plan.Entity], _prototypes, platform, plan.Check.Verdict == Verdict.Refused, _history.Blueprint, Canvas.Scene, PlacedTrack());
    }

    /// <summary>A click with a vehicle in hand: one per click, as in the game (a drag places nothing more).</summary>
    private void PlaceCar(Point world, bool first)
    {
        if (!first || _history is null || CarAt(world) is not { } plan) return;
        if (plan.Check.Verdict == Verdict.Refused)
        {
            if (plan.Check.Why is { } why) Message(why);
            return;
        }
        _history.Apply(new AddEntities(_history.Blueprint, new Fragment([plan.Entity.Json], [])));
    }
}
