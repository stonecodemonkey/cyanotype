using System.Windows;
using System.Windows.Input;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// The game's cursor boxes, from its own sprites (<c>utility-sprites.cursor_box</c>): yellow round
/// the building under the cursor with an empty hand ("regular"), red round one held to mine that
/// can't be ("not_allowed"), blue round each building a pole in hand would power ("electricity").
/// And an inserter's marks, as the game shows them: over an inserter with an empty hand, a yellow
/// bar where it picks up and a yellow triangle where it drops; with an inserter in hand, the same,
/// and a white box round each building it reaches; with any other building in hand, a white box
/// round each inserter that would reach it, with its marks. And beacons' areas (MainWindow.Beacons.cs),
/// turrets' ranges (MainWindow.TurretRange.cs), what poles power and roboports' networks (MainWindow.PowerAndRobots.cs)
/// and pipe networks (MainWindow.PipeNetwork.cs).
/// </summary>
public partial class MainWindow
{
    private void UpdateCursorBoxes()
    {
        var boxes = new List<(Rect, CursorBox, double)>();
        var marks = new List<(double, double, SpriteLayer)>();
        var areas = new List<(Rect, int)>();
        var ranges = new List<(TurretRange, double, double, int, RangeLook)>();
        var coverage = new List<(Rect, AreaLook)>();
        var links = new List<(Point, Point)>();
        int? networkAt = null;
        if (DraftOpen)
        {
            // "Set up new blueprint": the main canvas keeps only the box; the boxes are in the Preview pane (blueprint-tool §4.1).
            Canvas.CursorBoxes = boxes;
            Canvas.Marks = marks;
            Canvas.Areas = areas;
            Canvas.Coverage = coverage;
            Canvas.Links = links;
            ShowRanges(ranges);
            ShowNetwork(null);
            return;
        }
        if (_history is not null && _prototypes is not null && Canvas.Scene is { } scene && _mouseWorld is { } world)
        {
            var art = _prototypes.CursorBoxes;
            bool mining = _miningTimer?.IsEnabled == true;
            if (BoxTool && !mining)
            {
                // What the box would take, in the tool's cursor_box_type: copy and cut "copy", the deconstruction planner "not-allowed" (red).
                if (_selectBox is { } select && art.TryGetValue(_tool is Tool.Deconstruct or Tool.Upgrade ? "not_allowed" : "copy", out var take))
                {
                    if (_tool == Tool.Upgrade)
                    {
                        // What the upgrade planner in hand would change (both planners' cursor_box_type is "not-allowed").
                        var chosen = UpgradeChoice(select, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)).Select(c => c.Entity.Json).ToHashSet();
                        for (int i = 0; i < scene.Items.Length && i < _history.Blueprint.Entities.Count; i++)
                            if (chosen.Contains(_history.Blueprint.Entities[i].Json)) boxes.Add((scene.Items[i].Select, take, scene.Items[i].SelectAngle));
                    }
                    else if (_tool == Tool.Deconstruct)
                    {
                        // What the planner in hand would take, by its filters and tile selection mode.
                        var (entities, tiles) = DeconstructChoice(select);
                        var chosen = entities.Select(e => e.Json).ToHashSet();
                        for (int i = 0; i < scene.Items.Length && i < _history.Blueprint.Entities.Count; i++)
                            if (chosen.Contains(_history.Blueprint.Entities[i].Json)) boxes.Add((scene.Items[i].Select, take, scene.Items[i].SelectAngle));
                        foreach (var t in tiles) boxes.Add((new Rect(t.X, t.Y, 1, 1), take, 0.0));
                    }
                    else
                        for (int i = 0; i < scene.Items.Length && i < _history.Blueprint.Entities.Count; i++)
                            if (scene.Items[i].Select.IntersectsWith(select)) boxes.Add((scene.Items[i].Select, take, scene.Items[i].SelectAngle));
                }
            }
            else if (mining || !HandFull)
            {
                // Nothing is pointed at while the view scrolls: boxes, networks, areas and ranges flashed as buildings passed under the cursor.
                int index = Canvas.Panning && !mining ? -1 : scene.ItemAt(world);
                if (index >= 0 && index < _history.Blueprint.Entities.Count)
                {
                    var entity = _history.Blueprint.Entities[index];
                    // Held to mine but can't be: red, as the game marks what it won't do.
                    bool refused = mining && (_prototypes.Find(entity.Name) is { } info && _prototypes.MiningDuration(info) is null
                        || VehicleOnRail(index) != index); // a rail a vehicle stands on: red, as the game's hover shows it
                    if (art.TryGetValue(refused ? "not_allowed" : "regular", out var box)) boxes.Add((scene.Items[index].Select, box, scene.Items[index].SelectAngle));
                    if (!mining && _prototypes.Find(entity.Name)?.Inserter is { } inserter) AddInserterMarks(entity, inserter, scene, null, marks);
                    if (!mining) AddCombinatorArrow(entity, marks);
                    if (!mining) AddBeaconHover(entity, scene, areas, boxes);
                    if (!mining) AddRangeHover(entity, ranges);
                    if (!mining) AddPowerHover(index, entity, scene, coverage, boxes);
                    if (!mining) AddRoboportHover(index, entity, coverage, links);
                    if (!mining) networkAt = index;
                }
            }
            else if (Canvas.Ghost?.Supply is { } supply)
                AddPoweredBoxes(new Box(supply.Left, supply.Top, supply.Right, supply.Bottom), scene, boxes); // a pole in hand: what it would power
            if (_hand is not null && _tool == Tool.None && !mining && !HandHidden && HandAt(world) is { } held && _prototypes.Find(held.Name) is { } heldInfo)
            {
                AddReach(held, heldInfo, scene, boxes, marks);
                AddCombinatorArrow(held, marks);
                AddBeaconHand(held, heldInfo, scene, Canvas.Ghost?.Replaced, areas, boxes);
                AddRangeHand(held, heldInfo, Canvas.Ghost?.Replaced, ranges);
                AddPowerAndRobotsHand(held, heldInfo, Canvas.Ghost?.Replaced, coverage, links);
            }
        }
        if (_refused is { } flash && _prototypes?.CursorBoxes.TryGetValue("not_allowed", out var red) == true) boxes.Add((flash.Box, red, 0.0));
        Canvas.CursorBoxes = boxes;
        Canvas.Marks = marks;
        Canvas.Areas = areas;
        Canvas.Coverage = coverage;
        Canvas.Links = links;
        ShowRanges(ranges);
        ShowNetwork(networkAt);
    }

    /// <summary>The white boxes and marks for a building in hand: what an inserter in hand reaches, and the inserters that reach it.</summary>
    private void AddReach(BlueprintEntity held, EntityInfo heldInfo, Scene scene, List<(Rect, CursorBox, double)> boxes,
        List<(double, double, SpriteLayer)> marks)
    {
        var entities = _history!.Blueprint.Entities;
        // The game's white box (the grey cursor box: "train_visualization" and "multiplayer_selection" share it).
        _prototypes!.CursorBoxes.TryGetValue("train_visualization", out var white);
        var footprint = FootprintOf(heldInfo, held);
        if (heldInfo.Inserter is { } own)
        {
            foreach (var (vx, vy) in new[] { own.Pickup(held.Direction, held.Mirror), own.Drop(held.Direction, held.Mirror) })
            {
                int i = scene.BuildingAt(new Point(held.X + vx, held.Y + vy));
                if (white is not null && i >= 0 && i < entities.Count) boxes.Add((scene.Items[i].Select, white, scene.Items[i].SelectAngle));
            }
            AddInserterMarks(held, own, scene, null, marks);
        }
        for (int i = 0; i < scene.Items.Length && i < entities.Count; i++)
        {
            var e = entities[i];
            if (_prototypes.Find(e.Name)?.Inserter is not { } inserter) continue;
            var (px, py) = inserter.Pickup(e.Direction, e.Mirror);
            var (dx, dy) = inserter.Drop(e.Direction, e.Mirror);
            if (!footprint.Contains(e.X + px, e.Y + py) && !footprint.Contains(e.X + dx, e.Y + dy)) continue;
            if (white is not null) boxes.Add((scene.Items[i].Select, white, scene.Items[i].SelectAngle));
            AddInserterMarks(e, inserter, scene, (held, heldInfo, footprint), marks);
        }
    }

    /// <summary>
    /// An inserter's yellow bar where it picks up and yellow triangle where it drops, pointing the way
    /// items go. Over a belt the triangle stands on the lane the items go to: the far lane of a belt
    /// running across, the belt's right lane of one in line, as the game drops them.
    /// </summary>
    private void AddInserterMarks(BlueprintEntity e, InserterArt inserter, Scene scene,
        (BlueprintEntity Entity, EntityInfo Info, Rect Footprint)? held, List<(double, double, SpriteLayer)> marks)
    {
        var (px, py) = inserter.Pickup(e.Direction, e.Mirror);
        var (dx, dy) = inserter.Drop(e.Direction, e.Mirror);
        if (_prototypes!.IndicationLine is { } line)
            marks.Add((e.X + px, e.Y + py, line with { Angle = Math.Atan2(px, -py) * 180 / Math.PI }));
        if (_prototypes.IndicationArrow is not { } arrow) return;
        double qx = e.X + dx, qy = e.Y + dy;
        BlueprintEntity? target = null;
        if (held is { } h && h.Footprint.Contains(qx, qy)) target = h.Entity;
        else if (scene.BuildingAt(new Point(qx, qy)) is int i && i >= 0 && i < _history!.Blueprint.Entities.Count) target = _history.Blueprint.Entities[i];
        if (target is not null && _prototypes.Find(target.Name)?.Type is "transport-belt" or "underground-belt" or "splitter"
            or "lane-splitter" or "loader" or "loader-1x1" or "linked-belt")
            (qx, qy) = OnLane(qx, qy, dx, dy, target.Direction);
        marks.Add((qx, qy, arrow with { Angle = Math.Atan2(dx, -dy) * 180 / Math.PI }));
    }

    /// <summary>
    /// A combinator, in hand or under the cursor: the game's indication arrow across it, from its input side to
    /// its output side, so its terminals can be told apart.
    /// </summary>
    private void AddCombinatorArrow(BlueprintEntity e, List<(double, double, SpriteLayer)> marks)
    {
        if (_prototypes!.Find(e.Name)?.Circuit is not { TwoSided: true } || _prototypes.IndicationArrow is not { } arrow) return;
        marks.Add((e.X, e.Y, arrow with { Angle = SpriteReader.Direction4(e.Direction) * 90 }));
    }

    /// <summary>Where an item dropped at (x, y), moving along (ux, uy), lands on a belt facing <paramref name="direction16"/>.</summary>
    private static (double X, double Y) OnLane(double x, double y, double ux, double uy, int direction16)
    {
        double length = Math.Sqrt(ux * ux + uy * uy);
        if (length < 1e-9) return (x, y);
        (ux, uy) = (ux / length, uy / length);
        (double bx, double by) = SpriteReader.Direction4(direction16) switch { 0 => (0.0, -1.0), 1 => (1.0, 0.0), 2 => (0.0, 1.0), _ => (-1.0, 0.0) };
        double cx = Math.Floor(x) + 0.5, cy = Math.Floor(y) + 0.5;
        double along = (x - cx) * bx + (y - cy) * by;
        // Across the belt: the far lane. In line with it: the belt's right lane.
        (double ox, double oy) = Math.Abs(bx * ux + by * uy) < 0.5 ? (ux, uy) : (-by, bx);
        return (cx + 0.25 * ox + along * bx, cy + 0.25 * oy + along * by);
    }
}
