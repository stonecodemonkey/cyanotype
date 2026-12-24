using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// The rail planner in hand (docs/m5-plan.md §4 A3), as the game's: a straight piece follows the cursor
/// and turns with R through its four directions; a click on open ground lays it. Over track, the piece
/// under the cursor shows an arrow on each end; a click on one starts planning from that end. While
/// planning, the ghost is the planner's path from that end to the cursor (<see cref="RailPlanner"/>), as
/// long as the game's hand reaches (22.5 tiles; Shift, the ghost planner, as far as the view is panned with
/// Shift+W, A, S, D); a click lays it as one step of undo and plans on from its end. Esc or Q stops planning
/// first, then empties the hand. Ground track only: ramps and elevated track are stage D.
/// </summary>
public partial class MainWindow
{
    /// <summary>How far one plan reaches by hand: the rail planner's <c>manual_length_limit</c>.</summary>
    private const double RailHandLength = 22.5;

    /// <summary>How far the ghost planner (Shift) reaches: as far as the view is panned, in the game (the user, 2026-12-24).</summary>
    private const double RailGhostLength = 5000;

    /// <summary>How near a piece's centre line the cursor must be to pick it: within its 2 tiles of stone, and never under 10 pixels zoomed out.</summary>
    private double RailPickReach => Math.Max(1.0, 10 / Canvas.Scale);

    /// <summary>Where planning starts: the end of track the path grows from, facing outward; null when not planning.</summary>
    private RailEnd? _railFrom;

    private static readonly string StraightRail = Rails.TypeOf(RailShape.Straight, false);

    private static readonly Color RailEndColor = Color.FromArgb(0x60, 0x40, 0xC0, 0x40);

    /// <summary>A ground rail in hand: the rail planner. Any ground piece (Q on a curve) is held as the planner's straight.</summary>
    private bool RailInHand =>
        _hand is not null && _prototypes?.Find(_hand) is { } info && Rails.ShapeOf(info.Type) is { Elevated: false, Shape: not RailShape.Ramp };

    private bool RailPlanning => _railFrom is not null && RailInHand;

    private void StopRailPlan()
    {
        _railFrom = null;
        UpdateGhost();
    }

    /// <summary>The planner's straight under the cursor, on the rail grid.</summary>
    private BlueprintEntity RailHandAt(Point world)
    {
        int direction = _handDirection % 8 / 2 * 2;
        var (x, y) = Rails.Snap(RailShape.Straight, direction, world.X, world.Y);
        return RailEntity(new RailPiece(RailShape.Straight, false, direction, x, y));
    }

    private static BlueprintEntity RailEntity(RailPiece piece) =>
        new(new JsonObject
        {
            ["entity_number"] = 1,
            ["name"] = piece.Type,
            ["position"] = new JsonObject { ["x"] = 0, ["y"] = 0 },
        })
        { X = piece.X, Y = piece.Y, Direction = piece.Direction };

    /// <summary>R with the planner in hand: the straight's four directions (two along the grid, two diagonal).</summary>
    private void TurnRailHand(bool back)
    {
        _hand = StraightRail;
        _handDirection = (_handDirection % 8 / 2 * 2 + (back ? 6 : 2)) % 8;
        UpdateGhost();
    }

    private RailPiece? RailPieceOf(BlueprintEntity e) =>
        _prototypes?.Find(e.Name) is { } info && Rails.ShapeOf(info.Type) is { } shape
            ? new RailPiece(shape.Shape, shape.Elevated, e.Direction, e.X, e.Y)
            : null;

    private static (string, long, long, int) PieceKey(RailPiece p) => (p.Type, (long)Math.Round(p.X * 2), (long)Math.Round(p.Y * 2), p.Direction);

    /// <summary>
    /// The piece of track under the cursor (the nearest centre line within reach) as its two ends, the one
    /// nearest the cursor first: the end a click continues from. Null off track.
    /// </summary>
    private (RailEnd Hot, RailEnd Other)? RailUnder(Point world)
    {
        if (_history is null) return null;
        RailPiece? best = null;
        // The piece whose selection box is under the cursor, as the yellow box and the right button pick it;
        // zoomed out, where that box is a few pixels, the nearest centre line within reach.
        if (Canvas.Scene is { } scene && scene.ItemAt(world) is var index and >= 0 && index < _history.Blueprint.Entities.Count)
            best = RailPieceOf(_history.Blueprint.Entities[index]);
        double nearest = RailPickReach;
        if (best is null)
            foreach (var e in _history.Blueprint.Entities)
            {
                if (Math.Abs(e.X - world.X) > 4 + nearest || Math.Abs(e.Y - world.Y) > 4 + nearest || RailPieceOf(e) is not { } piece) continue;
                double d = Rails.DistanceTo(piece, world.X, world.Y);
                if (d <= nearest)
                {
                    nearest = d;
                    best = piece;
                }
            }
        if (best is not { } found || Rails.Ends(found) is not { Length: 2 } ends) return null;
        double D(RailEnd end) => (end.X - world.X) * (end.X - world.X) + (end.Y - world.Y) * (end.Y - world.Y);
        return D(ends[0]) <= D(ends[1]) ? (ends[0], ends[1]) : (ends[1], ends[0]);
    }

    private static RailArrow ArrowAt(RailEnd end, bool hot)
    {
        var (hx, hy) = Rails.Heading(end.Direction);
        return new RailArrow(new Point(end.X, end.Y), Math.Atan2(hy, hx), hot);
    }

    /// <summary>
    /// The path to the cursor, without the pieces already there (the planner may run along track that exists).
    /// Over track, the path aims at the nearer end of the piece under the cursor and arrives lined up with it:
    /// it closes a gap to an open end, and joins a run in the middle as a switch. <paramref name="target"/>: that end, when reached.
    /// </summary>
    private (List<BlueprintEntity> New, RailPlan Plan) RailPlanAt(Point world, out RailEnd? target)
    {
        var start = _railFrom!.Value;
        double limit = ForceBuild ? RailGhostLength : RailHandLength;
        var costs = _prototypes?.RailCosts;
        RailPlan? plan = null;
        target = null;
        if (RailUnder(world) is { } under && !under.Hot.SamePlace(start)
            && RailPlanner.PlanTo(start, under.Hot.Reversed, limit, costs) is { } joined)
        {
            plan = joined;
            target = under.Hot;
        }
        plan ??= RailPlanner.Plan(start, world.X, world.Y, limit, costs);
        var have = new HashSet<(string, long, long, int)>();
        foreach (var e in _history!.Blueprint.Entities)
            if (RailPieceOf(e) is { } p) have.Add(PieceKey(p));
        var pieces = plan.Pieces.Where(p => !have.Contains(PieceKey(p))).Select(RailEntity).ToList();
        return (pieces, plan);
    }

    /// <summary>
    /// Whether a building other than track is in a piece's way: its ends, its middle and its centre are
    /// tried (rails cross rails; supports stand on track, a gate across straight track). A signal on the
    /// way is in it: the game refuses rail through a signal (m5-plan C8 item 16).
    /// </summary>
    private bool RailBlocked(BlueprintEntity rail) => RailBlockers(rail).Count > 0;

    /// <summary>The buildings in a piece's way, by index (see <see cref="RailBlocked"/>).</summary>
    private List<int> RailBlockers(BlueprintEntity rail)
    {
        var found = new List<int>();
        if (Canvas.Scene is not { } scene || _history is null || RailPieceOf(rail) is not { } piece) return found;
        var ends = Rails.Ends(piece);
        var points = new List<Point> { new(piece.X, piece.Y) };
        foreach (var end in ends)
        {
            var (hx, hy) = Rails.Heading(end.Direction);
            points.Add(new Point(end.X - hx * 0.5, end.Y - hy * 0.5)); // just inside the end, off the next piece
        }
        if (ends.Length == 2) points.Add(new Point((ends[0].X + ends[1].X) / 2, (ends[0].Y + ends[1].Y) / 2));
        foreach (var point in points)
        {
            int i = scene.ItemAt(point);
            if (i < 0 || i >= _history.Blueprint.Entities.Count) continue;
            var other = _history.Blueprint.Entities[i];
            var type = _prototypes?.Find(other.Name)?.Type;
            if (type is null || Rails.ShapeOf(type) is not null) continue;
            if (type == "rail-support") continue;
            // A gate stands across straight track along the grid, not along it, nor on a curve or a diagonal (the probe, m5-plan §3.3).
            if (type == "gate" && GateCrosses(other, rail)) continue;
            if (!found.Contains(i)) found.Add(i);
        }
        return found;
    }

    /// <summary>
    /// Lays pieces unless something is in their way: then, with Ctrl+Shift (the game's super-forced build), what is in the
    /// way goes with them where it can be removed (a signal; the game marks it for deconstruction); else the game's message.
    /// </summary>
    private bool LayClear(List<BlueprintEntity> pieces)
    {
        var blockers = pieces.SelectMany(RailBlockers).Distinct().ToList();
        if (blockers.Count == 0)
        {
            Lay(pieces);
            return true;
        }
        var blueprint = _history!.Blueprint;
        var first = blueprint.Entities[blockers[0]];
        if (!SuperForceBuild || blockers.Any(i => _prototypes!.Find(blueprint.Entities[i].Name) is not { MiningTime: not null }))
        {
            Message($"{Pretty(first.Name)} is in the way.");
            return false;
        }
        var removed = blockers.Select(i => blueprint.Entities[i]).ToList();
        var add = new AddEntities(blueprint, new Fragment(pieces.Select(p => p.Json).ToList(), []));
        _history.Apply(new CombinedEdit($"{add.Description}, removing {(removed.Count == 1 ? Pretty(removed[0].Name) : $"{removed.Count} buildings")} in the way",
            [new RemoveEntities(removed), add]));
        return true;
    }

    /// <summary>
    /// The ghost with the planner in hand: the path while planning; over track, an arrow on each end of the
    /// piece under the cursor (the nearer one lit: a click continues from it); else the straight a click lays.
    /// </summary>
    private Ghost? RailGhost(Point world)
    {
        if (_history is null || _prototypes is null) return null;
        Canvas.RailArrowSprite = _prototypes.IndicationArrow;
        bool platform = _surface?.Platform ?? Scene.OnPlatform(_history.Blueprint, _prototypes);
        if (RailPlanning)
        {
            var (pieces, plan) = RailPlanAt(world, out var target);
            var end = plan.End;
            var mark = new List<Rect> { new(end.X - 1, end.Y - 1, 2, 2) };
            // The end it joins, lit as the arrow a click would start from.
            IReadOnlyList<RailArrow>? arrows = target is { } joined ? [ArrowAt(joined, true)] : null;
            if (pieces.Count == 0) return new Ghost([], false, Tiles: mark, TileColor: RailEndColor, Arrows: arrows);
            bool blocked = pieces.Any(RailBlocked);
            return Scene.GhostOf(pieces, _prototypes, platform, blocked, _history.Blueprint, Canvas.Scene)
                with { Tiles = mark, TileColor = RailEndColor, Arrows = arrows };
        }
        if (RailUnder(world) is { } under)
            return new Ghost([], false, Arrows: [ArrowAt(under.Hot, true), ArrowAt(under.Other, false)]);
        var straight = RailHandAt(world);
        return Scene.GhostOf([straight], _prototypes, platform, RailBlocked(straight), _history.Blueprint, Canvas.Scene);
    }

    /// <summary>
    /// A click with the planner in hand. While planning, it lays the path and plans on from its end. Over track,
    /// it starts planning from the lit arrow's end. On open ground, it lays one straight piece. A drag lays
    /// nothing more: the path follows the cursor, and the view pans with W, A, S, D.
    /// </summary>
    private void PlaceRail(Point world, bool first)
    {
        if (!first || _history is null) return;
        if (RailPlanning)
        {
            var (pieces, plan) = RailPlanAt(world, out _);
            if (pieces.Count == 0)
            {
                if (plan.Pieces.Count > 0) _railFrom = plan.End; // along track that is there: plan on from its end
                UpdateGhost();
                return;
            }
            if (!LayClear(pieces)) return;
            _railFrom = plan.End;
            UpdateGhost();
            return;
        }
        if (RailUnder(world) is { } under)
        {
            _railFrom = under.Hot;
            Message("Planning rail: click where it should go (Shift reaches as far as you pan); Esc or Q stops.");
            UpdateGhost();
            return;
        }
        var straight = RailHandAt(world);
        if (RailPieceOf(straight) is not { } piece) return;
        if (!_history.Blueprint.Entities.Any(e => RailPieceOf(e) is { } p && PieceKey(p) == PieceKey(piece))) LayClear([straight]);
        UpdateGhost();
    }

    private void Lay(List<BlueprintEntity> pieces)
    {
        var add = new AddEntities(_history!.Blueprint, new Fragment(pieces.Select(p => p.Json).ToList(), []));
        _history.Apply(add);
    }
}
