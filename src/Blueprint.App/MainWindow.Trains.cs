using System.Text.Json.Nodes;
using System.Windows;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// Locomotives and wagons in hand (docs/m5-plan.md §5 B4, B5). The vehicle snaps onto the ground track under the
/// cursor, its joints along the centre line through curves (<see cref="TrainTrack"/>), facing the way along the track
/// nearest the hand's facing (R turns it end for end). Near the spot 7 tiles along the track from a vehicle's end it
/// snaps there and joins that train: a click writes its record and its neighbours' ends in <c>stock_connections</c>,
/// and the train's schedule, as one step of undo. Refused off track, over another vehicle or a gate (by the
/// collision masks), and by the surface's conditions. Over a placed vehicle of its own type, it fast-replaces it.
/// </summary>
public partial class MainWindow
{
    /// <summary>The way the hand faces, in turns: along east–west track east, along north–south track north.</summary>
    private double _handFacing = 0.2;

    /// <summary>How near the cursor track must be for a vehicle to stand on it.</summary>
    private const double TrainTrackReach = 2;

    /// <summary>How near (along the track) the spot where it joins a vehicle the hand snaps to it (the game's is under 1, B5).</summary>
    private const double TrainJoinSnap = 0.5;

    /// <summary>How near a joint must be to the track to stand on it, and to another vehicle's joint spot to join it.</summary>
    private const double JointReach = 0.3;

    private (Scene? Scene, Format.Blueprint? Blueprint, TrainTrack Track, ISet<BlueprintEntity> Below)? _trainTrack;

    /// <summary>A locomotive or wagon in hand: its art; else null.</summary>
    private RollingStockArt? VehicleInHand => _hand is not null && _prototypes?.Find(_hand) is { Train: { } train } ? train : null;

    /// <summary>The track of the open blueprint, both layers and ramps, as vehicles see it; made again when the scene is.</summary>
    private TrainTrack PlacedTrack()
    {
        var scene = Canvas.Scene;
        var blueprint = _history?.Blueprint;
        if (_trainTrack is { } c && scene is not null && ReferenceEquals(c.Scene, scene) && ReferenceEquals(c.Blueprint, blueprint)) return c.Track;
        var track = new TrainTrack(blueprint?.Entities.Select(RailPieceOf).OfType<RailPiece>() ?? []);
        _trainTrack = (scene, blueprint, track, Scene.VehiclesBelow(blueprint?.Entities ?? []));
        return track;
    }

    /// <summary>Which track a placed vehicle stands on (D6, as the scene draws it); null off track.</summary>
    private TrackLevel? LevelOf(BlueprintEntity e)
    {
        var track = PlacedTrack();
        return e.Orientation is { } o && Scene.StandOf(track, e.X, e.Y, o, _trainTrack!.Value.Below.Contains(e)) is { } stand ? stand.Level : null;
    }

    /// <summary>
    /// The track under the cursor for a vehicle in hand: elevated track and ramps where they are drawn (raised by their
    /// height), winning by half a tile over ground track (their <c>selection_priority</c>, D6); null with none in reach.
    /// </summary>
    private static TrackPoint? SnapTrack(TrainTrack track, Point world)
    {
        TrackPoint? best = null;
        double bestD = double.MaxValue;
        void Take(TrackPoint? p, double height, double bias)
        {
            if (p is not { } q) return;
            double d = Distance(q.X, q.Y - height, world.X, world.Y) - bias;
            if (d < bestD) (best, bestD) = (q, d);
        }
        Take(track.Nearest(world.X, world.Y, TrainTrackReach, TrackLevel.Ground), 0, 0);
        Take(track.Nearest(world.X, world.Y + Rails.ElevatedHeight, TrainTrackReach, TrackLevel.Elevated), Rails.ElevatedHeight, 0.5);
        for (double dy = 0; dy <= Rails.ElevatedHeight + 1e-9; dy += 0.25)
            if (track.Nearest(world.X, world.Y + dy, 0.75, TrackLevel.Ramp) is { } r && Math.Abs(track.HeightAt(r) - dy) < 0.3)
                Take(r, track.HeightAt(r), 0.5);
        return bestD <= TrainTrackReach ? best : null;
    }

    /// <summary>What a click with a vehicle in hand would do.</summary>
    private sealed record VehiclePlan(BlueprintEntity Entity, PlacementCheck Check, IReadOnlyList<VehicleJoin> Joins, int Replaces = -1);

    /// <summary>A neighbour the new vehicle joins: at the neighbour's front or back end, and at the new one's front or back.</summary>
    private readonly record struct VehicleJoin(int Neighbour, bool NeighbourFront, bool OurFront);

    /// <summary>A vehicle as placing writes it: its number, name, position, quality, and the game's placed fields (B1).</summary>
    private BlueprintEntity NewVehicle(EntityInfo info, double x, double y, double orientation)
    {
        var entity = new BlueprintEntity(new JsonObject
        {
            ["entity_number"] = 1,
            ["name"] = info.Name,
            ["position"] = new JsonObject { ["x"] = 0, ["y"] = 0 },
        })
        { X = Math.Round(x * 256) / 256, Y = Math.Round(y * 256) / 256, Quality = _handQuality }; // the game's positions are in 1/256 tiles
        entity.Json["enable_logistics_while_moving"] = false;
        entity.Orientation = Trains.Normalize(orientation);
        PlacedDefaults.Apply(entity.Json, info.Type);
        return entity;
    }

    /// <summary>The placed vehicles with their art and heading.</summary>
    private IEnumerable<(int Index, BlueprintEntity Entity, RollingStockArt Art, double Orientation)> PlacedVehicles()
    {
        if (_history is null || _prototypes is null) yield break;
        var entities = _history.Blueprint.Entities;
        for (int i = 0; i < entities.Count; i++)
            if (entities[i].Orientation is { } o && _prototypes.Find(entities[i].Name)?.Train is { } art)
                yield return (i, entities[i], art, o);
    }

    /// <summary>Where a vehicle's front (or back) joint is: <c>joint_distance</c>/2 from its position along its heading.</summary>
    private static (double X, double Y) JointAt(BlueprintEntity e, RollingStockArt art, double orientation, bool front)
    {
        double a = orientation * 2 * Math.PI, half = art.JointDistance / 2 * (front ? 1 : -1);
        return (e.X + Math.Sin(a) * half, e.Y - Math.Cos(a) * half);
    }

    /// <summary>A vehicle's joint on the track, and the way out of the vehicle from it; null where no track runs under it.</summary>
    private static (TrackPoint Point, int Way)? JointOnTrack(TrainTrack track, BlueprintEntity e, RollingStockArt art, double orientation, bool front,
        TrackLevel? level)
    {
        var (x, y) = JointAt(e, art, orientation, front);
        if (track.NearestOn(x, y, JointReach, level) is not { } p) return null;
        int way = TrainTrack.WayFor(p, orientation);
        return (p, front ? way : -way);
    }

    private static double Distance(double x1, double y1, double x2, double y2) => Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));

    /// <summary>The vehicle in hand as a click would place it, or null with none in hand.</summary>
    private VehiclePlan? VehicleAt(Point world)
    {
        if (_history is null || _prototypes is null || _hand is null || _prototypes.Find(_hand) is not { Train: { } train } info) return null;
        var blueprint = _history.Blueprint;
        // Over a placed vehicle of its own type: fast replace, in its place (between types the game refuses it, B5).
        if (Canvas.Scene?.ItemAt(world) is int under and >= 0 && under < blueprint.Entities.Count
            && blueprint.Entities[under] is { Orientation: { } heading } old && _prototypes.Find(old.Name) is { Train: not null } oldInfo
            && oldInfo.Type == info.Type)
        {
            var replacing = NewVehicle(info, old.X, old.Y, heading);
            if (old.Name == info.Name && old.Quality == _handQuality) return new VehiclePlan(replacing, new PlacementCheck(Verdict.Refused), []);
            return new VehiclePlan(replacing, CheckVehicleSurface(info, replacing), [], under);
        }
        var track = PlacedTrack();
        string offTrack = $"{Pretty(info.Name)} must be built on rails.";
        if (SnapTrack(track, world) is not { } at)
            return new VehiclePlan(NewVehicle(info, world.X, world.Y, _handFacing), new PlacementCheck(Verdict.Refused, offTrack), []);
        var level = track.LevelOf(at);
        // Near the spot where it joins a vehicle's end, it snaps there: 7 tiles along the track from the vehicle.
        double best = TrainJoinSnap;
        foreach (var (_, other, art, o) in PlacedVehicles())
        {
            if (Distance(other.X, other.Y, at.X, at.Y) > art.Spacing + TrainJoinSnap + 1) continue;
            var otherLevel = LevelOf(other);
            foreach (bool front in new[] { true, false })
            {
                if (JointOnTrack(track, other, art, o, front, otherLevel) is not { } joint) continue;
                double along = (art.ConnectionDistance + train.ConnectionDistance) / 2 + train.JointDistance / 2;
                if (track.WalkOn(joint.Point, along, joint.Way) is not { } spot || !TrainTrack.Meet(track.LevelOf(spot.Point), level)) continue;
                double d = Distance(spot.Point.X, spot.Point.Y, at.X, at.Y);
                if (d < best) (best, at) = (d, spot.Point);
            }
        }
        double facing = _handFacing;
        // With no join near, a locomotive snaps to a stop it faces the way of: its centre 2 tiles to the stop's right and
        // 3 back, within 3 tiles of there (max_snap_to_train_stop_distance, exclusive; m5-plan C7, C8 item 11). The join wins.
        if (best >= TrainJoinSnap && info.Type == "locomotive" && StopSnap(track, at, facing, level) is { } stopSpot)
            (at, facing) = stopSpot;
        if (track.Stand(at, TrainTrack.WayFor(at, facing), train.JointDistance) is not { } stand)
            return new VehiclePlan(NewVehicle(info, at.X, at.Y, _handFacing), new PlacementCheck(Verdict.Refused, offTrack), []);
        var entity = NewVehicle(info, stand.X, stand.Y, stand.Orientation);
        var standLevel = Scene.StandOf(track, entity.X, entity.Y, entity.Orientation ?? 0, false)?.Level ?? level;
        return new VehiclePlan(entity, CheckVehicle(info, train.Collision, entity, level: standLevel), JoinsOf(track, entity, train, standLevel));
    }

    /// <summary>How near a stop's locomotive spot a locomotive in hand snaps to it (the API's default; the dump sets none).</summary>
    private const double StopSnapReach = 3;

    /// <summary>The spot of the nearest stop a locomotive at <paramref name="at"/> facing <paramref name="facing"/> snaps to, with its facing; null for none.</summary>
    private (TrackPoint Point, double Facing)? StopSnap(TrainTrack track, TrackPoint at, double facing, TrackLevel level)
    {
        (TrackPoint, double)? found = null;
        double best = StopSnapReach;
        foreach (var stop in _history!.Blueprint.Entities)
        {
            if (Math.Abs(stop.X - at.X) > 8 || Math.Abs(stop.Y - at.Y) > 8 || _prototypes!.Find(stop.Name)?.Type != "train-stop") continue;
            // a stop serves track of its own layer
            if ((stop.Json["rail_layer"]?.GetValue<string>() == "elevated") != (level == TrackLevel.Elevated)) continue;
            int d = stop.Direction;
            var (hx, hy) = Rails.Heading(d);
            var (rx, ry) = Rails.Heading((d + 4) % 16);
            double sx = stop.X - 2 * rx - 3 * hx, sy = stop.Y - 2 * ry - 3 * hy;
            double gap = Distance(sx, sy, at.X, at.Y);
            if (gap >= best) continue;
            // facing against the stop it doesn't snap (11f)
            double turn = Math.Abs(((facing - d / 16.0) % 1 + 1.5) % 1 - 0.5);
            if (turn >= 0.25) continue;
            if (track.NearestOn(sx, sy, 0.5, level) is not { } point) continue;
            (best, found) = (gap, (point, d / 16.0));
        }
        return found;
    }

    /// <summary>The placed vehicles a vehicle standing at its place would join: one whose joint stands just past either end.</summary>
    private List<VehicleJoin> JoinsOf(TrainTrack track, BlueprintEntity entity, RollingStockArt train, TrackLevel? level)
    {
        var joins = new List<VehicleJoin>();
        if (entity.Orientation is not { } o) return joins;
        foreach (bool ourFront in new[] { true, false })
        {
            if (JointOnTrack(track, entity, train, o, ourFront, level) is not { } joint) continue;
            foreach (var (_, other, art, oo) in PlacedVehicles())
            {
                if (ReferenceEquals(other.Json, entity.Json) || joins.Any(j => j.Neighbour == other.EntityNumber)) continue;
                if (level is { } ours && LevelOf(other) is { } otherLevel && !TrainTrack.Meet(ours, otherLevel)) continue;
                double gap = (art.ConnectionDistance + train.ConnectionDistance) / 2;
                if (track.WalkOn(joint.Point, gap, joint.Way) is not { } spot) continue;
                foreach (bool front in new[] { true, false })
                {
                    var (x, y) = JointAt(other, art, oo, front);
                    if (Distance(x, y, spot.Point.X, spot.Point.Y) < JointReach) joins.Add(new VehicleJoin(other.EntityNumber, front, ourFront));
                }
            }
        }
        return joins;
    }

    /// <summary>
    /// Whether a vehicle can stand where it is: nothing in its way by the collision masks (another vehicle, a gate; not
    /// the track nor what stands beside it), its boxes turned with it; then the surface's conditions (gravity on a platform).
    /// </summary>
    private PlacementCheck CheckVehicle(EntityInfo info, Box collision, BlueprintEntity entity, int ignore = -1, TrackLevel? level = null,
        double? orientation = null)
    {
        if (_history is null || _prototypes is null || (orientation ?? entity.Orientation) is not { } o) return PlacementCheck.Allowed;
        var corners = RollingStockArt.Corners(collision, entity.X, entity.Y, o);
        double left = corners.Min(c => c.X), top = corners.Min(c => c.Y);
        var bounds = new Rect(left, top, corners.Max(c => c.X) - left, corners.Max(c => c.Y) - top);
        var entities = _history.Blueprint.Entities;
        var mask = info.Rules?.Mask;
        foreach (int i in Canvas.Scene?.OverlapsAll(bounds) ?? [])
        {
            if (i == ignore || i >= entities.Count) continue;
            var other = entities[i];
            if (_prototypes.Find(other.Name) is not { } otherInfo) continue;
            // Layers (D6): a vehicle on elevated track passes over ground vehicles and buildings, one on a ramp meets both.
            if (level == TrackLevel.Elevated && otherInfo.Train is null) continue;
            if (level is { } ours && otherInfo.Train is not null && LevelOf(other) is { } otherLevel && !TrainTrack.Meet(ours, otherLevel)) continue;
            bool collides = mask is { } own && otherInfo.Rules?.Mask is { } theirs ? own.Collides(theirs) : otherInfo.Train is not null || otherInfo.Car is not null;
            if (!collides) continue;
            (double X, double Y)[] them;
            if (otherInfo.Train is { } art && other.Orientation is { } oo) them = RollingStockArt.Corners(art.Collision, other.X, other.Y, oo);
            else if (otherInfo.Car is { } car) them = RollingStockArt.Corners(car.Collision, other.X, other.Y, car.Spider ? 0 : other.Orientation ?? 0);
            else
            {
                var r = FootprintOf(otherInfo, other);
                them = [(r.Left, r.Top), (r.Right, r.Top), (r.Right, r.Bottom), (r.Left, r.Bottom)];
            }
            if (RollingStockArt.Overlap(corners, them)) return new PlacementCheck(Verdict.Refused, $"{Pretty(other.Name)} is in the way.");
        }
        return CheckVehicleSurface(info, entity);
    }

    /// <summary>The surface's rules for a vehicle, its box turned to the nearest of the four directions.</summary>
    private PlacementCheck CheckVehicleSurface(EntityInfo info, BlueprintEntity entity)
    {
        if (_surface is null || _prototypes is null) return PlacementCheck.Allowed;
        int direction = (int)Math.Round((entity.Orientation ?? 0) * 4) % 4 * 4;
        return Placement.Check(info, entity.X, entity.Y, direction, _surface, TileMaskAt, _prototypes.Layers,
            FoundationTile is { } f ? _prototypes.TileMask(f) : null) is { Verdict: Verdict.Refused } refused ? refused : PlacementCheck.Allowed;
    }

    /// <summary>The ghost of the vehicle in hand: red where a click is refused; over one it fast-replaces, that one goes from under it.</summary>
    private Ghost? VehicleGhost(Point world)
    {
        if (_history is null || _prototypes is null || VehicleAt(world) is not { } plan) return null;
        bool platform = _surface?.Platform ?? Scene.OnPlatform(_history.Blueprint, _prototypes);
        var ghost = Scene.GhostOf([plan.Entity], _prototypes, platform, plan.Check.Verdict == Verdict.Refused, _history.Blueprint, Canvas.Scene, PlacedTrack());
        return plan.Replaces >= 0 ? ghost with { Replaced = new HashSet<int>([.. ghost.Replaced ?? new HashSet<int>(), plan.Replaces]) } : ghost;
    }

    /// <summary>A click with a vehicle in hand: one vehicle per click, as in the game (a drag places nothing more).</summary>
    private void PlaceVehicle(Point world, bool first)
    {
        if (!first || _history is null || _prototypes is null || VehicleAt(world) is not { } plan) return;
        if (plan.Check.Verdict == Verdict.Refused)
        {
            if (plan.Check.Why is { } why) Message(why);
            return;
        }
        var blueprint = _history.Blueprint;
        if (plan.Replaces >= 0)
        {
            // Within one type, it keeps the old one's place, heading, connections, schedule and settings (B5).
            var old = blueprint.Entities[plan.Replaces];
            string name = plan.Entity.Name, quality = plan.Entity.Quality;
            _history.Apply(new ChangeEntities($"Replaced {old.Name} with {name}", [old], e =>
            {
                e.Name = name;
                e.Quality = quality;
            }));
            return;
        }
        var add = new AddEntities(blueprint, new Fragment([plan.Entity.Json], []));
        var added = new BlueprintEntity(add.Added[0]);
        int number = added.EntityNumber;
        string type = _prototypes.Find(added.Name)!.Type;
        var link = new StockLink(number, plan.Joins.FirstOrDefault(j => j.OurFront) is { Neighbour: > 0 } f ? f.Neighbour : null,
            plan.Joins.FirstOrDefault(j => !j.OurFront) is { Neighbour: > 0 } b ? b.Neighbour : null);
        var frontEnd = plan.Joins.ToDictionary(j => j.Neighbour, j => j.NeighbourFront);
        var types = blueprint.Entities.GroupBy(e => e.EntityNumber).ToDictionary(g => g.Key, g => _prototypes.Find(g.First().Name)?.Type);
        var (stock, schedules) = Trains.Join(blueprint.Json, link, frontEnd,
            n => (n == number ? type : types.GetValueOrDefault(n)) == "locomotive");
        string description = plan.Joins.Count > 0 ? $"{add.Description}, joined to its train" : add.Description;
        _history.Apply(new CombinedEdit(description, add, new SetTrains(description, stock, schedules)));
    }

    /// <summary>R with a vehicle in hand: end for end.</summary>
    private void TurnVehicleHand()
    {
        _handFacing = Trains.Normalize(_handFacing + 0.5);
        UpdateGhost();
    }

    /// <summary>H or V with a vehicle in hand: its facing mirrored, as a flipped blueprint's vehicles are (B1).</summary>
    private void FlipVehicleHand(bool horizontal)
    {
        _handFacing = Trains.Normalize(horizontal ? 1 - _handFacing : 0.5 - _handFacing);
        UpdateGhost();
    }

    /// <summary>
    /// R over a placed vehicle, as the game does (B7, item 3): a lone one turns end for end; one joined to others is
    /// refused with the game's words.
    /// </summary>
    private void TurnPlacedVehicle(BlueprintEntity entity, double orientation)
    {
        var link = Trains.Links(_history!.Blueprint.Json).FirstOrDefault(l => l.Stock == entity.EntityNumber);
        if (link.Front is not null || link.Back is not null)
        {
            Message("This cannot be rotated.");
            return;
        }
        _history.Apply(new ChangeEntities($"Turned {entity.Name}", [entity], e => e.Orientation = Trains.Normalize(orientation + 0.5)));
    }

    /// <summary>
    /// What the right button takes at a building: over a rail with a vehicle standing on it (anywhere along its body), the
    /// vehicle, as the game takes it first (B7, item 8); else the building itself.
    /// </summary>
    private int VehicleOnRail(int index)
    {
        if (_history is null || index < 0 || index >= _history.Blueprint.Entities.Count) return index;
        if (RailPieceOf(_history.Blueprint.Entities[index]) is not { } piece) return index;
        foreach (var (i, e, art, o) in PlacedVehicles())
        {
            if (Math.Abs(e.X - piece.X) > 12 || Math.Abs(e.Y - piece.Y) > 12) continue;
            // Anywhere along its body, not only at its joints: a vehicle stands over three pieces, the middle one between its joints.
            double a = o * 2 * Math.PI, hx = Math.Sin(a), hy = -Math.Cos(a);
            double reach = Math.Max(Math.Abs(art.Collision.Top), Math.Abs(art.Collision.Bottom));
            for (double along = -reach; along <= reach + 1e-9; along += 0.25)
                if (Rails.DistanceTo(piece, e.X + hx * along, e.Y + hy * along) < JointReach) return i;
        }
        return index;
    }

    /// <summary>
    /// For a blueprint in hand: whether a vehicle in it can go where it stands, on track already there or pasted with it
    /// (both joints on it), clear of the placed vehicles and gates; refused with the game's words for ghosts (B4).
    /// </summary>
    private PlacementCheck CheckPastedVehicle(EntityInfo info, RollingStockArt train, BlueprintEntity e, ref TrainTrack? track)
    {
        if (e.Orientation is not { } o) return PlacementCheck.Allowed;
        track ??= new TrainTrack(_history!.Blueprint.Entities.Concat(_print!.Entities).Select(RailPieceOf).OfType<RailPiece>());
        foreach (bool front in new[] { true, false })
        {
            var (x, y) = JointAt(e, train, o, front);
            if (track.Nearest(x, y, JointReach) is null) return new PlacementCheck(Verdict.Refused, "Train ghosts must be built on rails.");
        }
        return CheckVehicle(info, train.Collision, e, level: Scene.StandOf(track, e.X, e.Y, o, false)?.Level);
    }
}
