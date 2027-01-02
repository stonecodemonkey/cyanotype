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
/// first, then empties the hand. G switches the rail layer (D4), shown in the status bar while rail is in hand; a
/// lone click lays ground track whatever the layer. Elevated track is picked and aimed at where it is drawn, 3 tiles up,
/// and by hand an elevated piece goes only where a support or ramp holds it (<see cref="RailReach"/>; Shift lays it anyway,
/// as the game's ghosts ignore reach).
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

    private static readonly Color RailUnreachableColor = Color.FromArgb(0x80, 0xD0, 0x30, 0x30);

    /// <summary>A rail in hand: the rail planner. Any piece (Q on a curve, or on elevated track) is held as the planner's straight.</summary>
    private bool RailInHand =>
        _hand is not null && _prototypes?.Find(_hand) is { } info && Rails.ShapeOf(info.Type) is { Shape: not RailShape.Ramp };

    /// <summary>The rail layer G sets: where a plan ends (D4). Kept while the hand changes, as the game keeps it.</summary>
    private bool _railElevated;

    /// <summary>G with rail in hand: the other layer, with the game's own message.</summary>
    private void SwitchRailLayer()
    {
        _railElevated = !_railElevated;
        Message("Rail layer switched.");
        UpdateGhost();
    }

    /// <summary>The rail layer in the status bar, the whole time rail is in hand (the game shows it nowhere, D4).</summary>
    private void UpdateRailLayerText()
    {
        bool shown = RailInHand;
        RailLayerItem.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        RailLayerSeparator.Visibility = RailLayerItem.Visibility;
        if (shown) RailLayerText.Text = (_railElevated ? "Rail layer: elevated" : "Rail layer: ground")
            + (RailPlanning && _railHeading is { } heading ? $" · end turned to {Compass[heading]}" : "");
    }

    /// <summary>How far up a piece or an end is drawn: elevated track 3 tiles (D2).</summary>
    private static double Up(bool elevated) => elevated ? Rails.ElevatedHeight : 0;

    /// <summary>The support's <c>snap_to_spots_distance</c>: how near a joint a support in hand lands on it (D4).</summary>
    private const double SupportSnap = 3;

    /// <summary>A support in hand lands on the nearest joint of elevated track near the cursor, facing as the joint (D4).</summary>
    private void SnapSupport(BlueprintEntity entity, Point world)
    {
        if (_history is null) return;
        if (RailReach.SupportSpot(TrackIn(new Rect(world.X - 8, world.Y - 8, 16, 16)), world.X, world.Y, SupportSnap) is { } spot)
        {
            entity.X = spot.X;
            entity.Y = spot.Y;
            entity.Direction = spot.Direction;
        }
    }

    /// <summary>
    /// A ramp in hand: on its 2-tile grid, turned to 0, 4, 8 or 12; where the cursor is within a tile and a half of a
    /// ramp that would meet an open end of track (its ground side on ground track, or its top on elevated track,
    /// lined up), it snaps onto it (D4; the user, 2026-12-24: turned until its ground side meets the track, it snaps).
    /// </summary>
    private void SnapRamp(BlueprintEntity entity, Point world)
    {
        int direction = entity.Direction / 4 * 4;
        entity.Direction = direction;
        if (Rails.Data(RailShape.Ramp, direction) is null) return;
        (entity.X, entity.Y) = Rails.Snap(RailShape.Ramp, direction, world.X, world.Y);
        if (_history is null) return;
        var track = TrackIn(new Rect(world.X - 24, world.Y - 24, 48, 48));
        double nearest = 1.5;
        foreach (var piece in track)
            foreach (var end in Rails.Ends(piece))
            {
                if (Math.Abs(end.X - world.X) > 10 || Math.Abs(end.Y - world.Y) > 10 || !OpenEnds(track, end)) continue;
                foreach (var x in Rails.Extensions(end))
                {
                    if (x.Piece.Shape != RailShape.Ramp || x.Piece.Direction != direction) continue;
                    double d = Math.Sqrt((x.Piece.X - world.X) * (x.Piece.X - world.X) + (x.Piece.Y - world.Y) * (x.Piece.Y - world.Y));
                    if (d > nearest) continue;
                    nearest = d;
                    entity.X = x.Piece.X;
                    entity.Y = x.Piece.Y;
                }
            }
    }

    private static (long, long, bool) EndKey(RailEnd end) => ((long)Math.Round(end.X * 2), (long)Math.Round(end.Y * 2), end.Elevated);

    /// <summary>Whether no other piece of <paramref name="track"/> meets at <paramref name="end"/>.</summary>
    private static bool OpenEnds(List<RailPiece> track, RailEnd end) =>
        track.Count(p => Rails.Ends(p).Any(e => e.SamePlace(end))) <= 1;

    /// <summary>
    /// The blueprint's track, its pieces' keys and its supports, worked out again only when the blueprint changes (a new
    /// scene): the hand asks for them on every mouse move, and a big blueprint has thousands of pieces.
    /// </summary>
    private (object? Scene, List<RailPiece> Track, HashSet<(string, long, long, int)> Keys, List<(double X, double Y)> Supports)? _trackCache;

    private (object? Scene, List<RailPiece> Track, HashSet<(string, long, long, int)> Keys, List<(double X, double Y)> Supports) TrackCache()
    {
        if (_trackCache is { } cached && cached.Scene is not null && ReferenceEquals(cached.Scene, Canvas.Scene)) return cached;
        var track = new List<RailPiece>();
        var keys = new HashSet<(string, long, long, int)>();
        var supports = new List<(double, double)>();
        foreach (var e in _history?.Blueprint.Entities ?? [])
        {
            if (RailPieceOf(e) is { } p)
            {
                track.Add(p);
                keys.Add(PieceKey(p));
            }
            else if (_prototypes?.Find(e.Name) is { Type: "rail-support" }) supports.Add((e.X, e.Y));
        }
        var fresh = (Canvas.Scene as object, track, keys, supports);
        _trackCache = fresh;
        return fresh;
    }

    /// <summary>Every piece of track in the blueprint, ramps included.</summary>
    private List<RailPiece> TrackPieces() => TrackCache().Track;

    /// <summary>The supports standing in the blueprint, by position.</summary>
    private List<(double X, double Y)> Supports() => TrackCache().Supports;

    /// <summary>How far around new track the reach rules look: a holder's reach, and a curve's size, to spare.</summary>
    private const double ReachArea = 24;

    /// <summary>The box around <paramref name="pieces"/>, <see cref="ReachArea"/> wider on every side.</summary>
    private static Rect AreaAround(IEnumerable<RailPiece> pieces)
    {
        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        foreach (var p in pieces)
        {
            left = Math.Min(left, p.X); top = Math.Min(top, p.Y);
            right = Math.Max(right, p.X); bottom = Math.Max(bottom, p.Y);
        }
        return left > right ? Rect.Empty : new Rect(left - ReachArea, top - ReachArea, right - left + 2 * ReachArea, bottom - top + 2 * ReachArea);
    }

    private List<RailPiece> TrackIn(Rect area) => TrackPieces().Where(p => area.Contains(p.X, p.Y)).ToList();

    private List<(double X, double Y)> SupportsIn(Rect area) => Supports().Where(s => area.Contains(s.X, s.Y)).ToList();

    /// <summary>The support's and the ramp's reach along the track (their <c>support_range</c>: 11 and 9 in the game).</summary>
    private (double Support, double Ramp) SupportRanges() =>
        (_prototypes?.Find("rail-support")?.SupportRange is > 0 and var support ? support : 11,
         _prototypes?.Find("rail-ramp")?.SupportRange is > 0 and var ramp ? ramp : 9);

    /// <summary>
    /// Whether every elevated piece of <paramref name="pieces"/> is held up by a support or ramp, as the game requires by
    /// hand ("Too far from ramp or rail support", D3); Shift, the game's ghosts, ignores reach.
    /// </summary>
    private bool Held(List<BlueprintEntity> pieces)
    {
        if (ForceBuild) return true;
        var added = pieces.Select(RailPieceOf).OfType<RailPiece>().ToList();
        if (!added.Any(p => p.Elevated)) return true;
        var area = AreaAround(added);
        var track = TrackIn(area);
        var (support, ramp) = SupportRanges();
        var laid = pieces.Where(p => _prototypes?.Find(p.Name) is { Type: "rail-support" }).Select(p => (p.X, p.Y));
        var holders = RailReach.Holders([.. track, .. added], [.. SupportsIn(area), .. laid], support, ramp);
        return RailReach.Unheld(track, holders, added).Count == 0;
    }

    private const string TooFar = "Too far from ramp or rail support.";

    private bool RailPlanning => _railFrom is not null && RailInHand;

    private void StopRailPlan()
    {
        _railFrom = null;
        _railHeading = null;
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
    /// <summary>
    /// How far the cursor is from a piece's centre line where the piece is drawn: elevated track raised, a ramp rising
    /// from its ground end to its elevated end. (Measured on the ground, an east-west ramp's top end, drawn three tiles
    /// up, was out of reach: a click there laid a straight on open ground. The user, 2026-12-25.)
    /// </summary>
    private static double DrawnDistance(RailPiece piece, Point world)
    {
        if (piece.Shape != RailShape.Ramp || Rails.Ends(piece) is not { Length: 2 } ends)
            return Rails.DistanceTo(piece, world.X, world.Y + Up(piece.Elevated));
        double best = double.PositiveInfinity;
        const int Steps = 16;
        for (int n = 0; n <= Steps; n++)
        {
            double t = (double)n / Steps;
            double x = ends[0].X + (ends[1].X - ends[0].X) * t;
            double y = ends[0].Y + (ends[1].Y - ends[0].Y) * t - (Up(ends[0].Elevated) * (1 - t) + Up(ends[1].Elevated) * t);
            best = Math.Min(best, (x - world.X) * (x - world.X) + (y - world.Y) * (y - world.Y));
        }
        return Math.Sqrt(best);
    }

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
                double d = DrawnDistance(piece, world); // track where it is drawn: elevated raised, a ramp rising
                if (d <= nearest)
                {
                    nearest = d;
                    best = piece;
                }
            }
        if (best is not { } found || Rails.Ends(found) is not { Length: 2 } ends) return null;
        double D(RailEnd end) => (end.X - world.X) * (end.X - world.X) + (end.Y - Up(end.Elevated) - world.Y) * (end.Y - Up(end.Elevated) - world.Y);
        return D(ends[0]) <= D(ends[1]) ? (ends[0], ends[1]) : (ends[1], ends[0]);
    }

    private static RailArrow ArrowAt(RailEnd end, bool hot)
    {
        var (hx, hy) = Rails.Heading(end.Direction);
        return new RailArrow(new Point(end.X, end.Y - Up(end.Elevated)), Math.Atan2(hy, hx), hot);
    }

    /// <summary>
    /// The path to the cursor, without the pieces already there (the planner may run along track that exists).
    /// Over track, the path aims at the nearer end of the piece under the cursor and arrives lined up with it:
    /// it closes a gap to an open end, and joins a run in the middle as a switch. <paramref name="target"/>: that end, when reached.
    /// </summary>
    private (List<BlueprintEntity> New, RailPlan Plan) RailPlanAt(Point world, out RailEnd? target) => RailPlanAt(world, out target, out _);

    /// <param name="unreachable">True where the end is turned (R, Shift+R) and no plan reaches the cursor on that heading.</param>
    /// <param name="wait">False for the ghost: a plan not worked out yet is searched for on a background thread, and the last one
    /// shows meanwhile. A click waits, so it lays the plan for the tile it is on.</param>
    private (List<BlueprintEntity> New, RailPlan Plan) RailPlanAt(Point world, out RailEnd? target, out bool unreachable, bool wait = true)
    {
        // A plan depends only on the tile under the cursor (planned from its centre: ends sit 2 tiles apart, and the planner
        // takes one within 1.5 of the cursor), the start, the layer, the turn, Shift and the blueprint. The same again is the
        // last plan: moving inside a tile, or Shift's key repeat (about 30 a second), works nothing out.
        var tile = new Point(Math.Floor(world.X) + 0.5, Math.Floor(world.Y) + 0.5);
        var key = (_railFrom!.Value, tile.X, tile.Y, _railElevated, _railHeading, ForceBuild);
        var scene = Canvas.Scene;
        if (_railPlanMemo is { } memo && memo.Key.Equals(key) && ReferenceEquals(memo.Scene, scene))
            return Recall(memo, out target, out unreachable);
        if (!wait)
        {
            SearchRailInBackground(key, scene, RailQueryAt(tile));
            // The last plan from the same start stays up until the new one is ready.
            if (_railPlanMemo is { } last && last.Key.Item1 == key.Item1 && ReferenceEquals(last.Scene, scene))
                return Recall(last, out target, out unreachable);
        }
        _railSearch?.Cancel();
        _railSearch = null;
        var found = SearchRail(RailQueryAt(tile), CancellationToken.None);
        var finished = FinishRailPlan(key, scene, found);
        return Recall(finished, out target, out unreachable);
    }

    private static (List<BlueprintEntity> New, RailPlan Plan) Recall(RailPlanMemo memo, out RailEnd? target, out bool unreachable)
    {
        target = memo.Target;
        unreachable = memo.Unreachable;
        return (memo.New, memo.Plan);
    }

    private sealed record RailPlanMemo((RailEnd, double, double, bool, int?, bool) Key, object? Scene, List<BlueprintEntity> New, RailPlan Plan, RailEnd? Target, bool Unreachable);

    private RailPlanMemo? _railPlanMemo;

    /// <summary>The background search running, and the plan it is for; cancelled when the cursor moves on to another tile.</summary>
    private CancellationTokenSource? _railSearch;
    private (RailEnd, double, double, bool, int?, bool)? _railSearchKey;

    /// <summary>What a plan is worked out from, gathered on the UI thread (the track under the cursor is read from the canvas).</summary>
    private sealed record RailQuery(RailEnd Start, Point Aim, Point SameAim, bool Across, int? Heading, double Limit, RailCosts? Costs, RailEnd? Join);

    private RailQuery RailQueryAt(Point tile)
    {
        var start = _railFrom!.Value;
        // The layer G set decides where the plan ends; one ending on the other layer goes by a ramp, its last piece (D5).
        bool across = _railElevated != start.Elevated;
        // A plan ending on elevated track aims 3 tiles below the cursor, so the path is drawn under it (D5, from plan-end).
        var aim = new Point(tile.X, tile.Y + Up(across ? _railElevated : start.Elevated));
        var sameAim = new Point(tile.X, tile.Y + Up(start.Elevated));
        // Over track, the path joins the end under the cursor.
        RailEnd? join = RailUnder(tile) is { } under && !under.Hot.SamePlace(start) ? under.Hot : null;
        return new RailQuery(start, aim, sameAim, across, _railHeading, ForceBuild ? RailGhostLength : RailHandLength, _prototypes?.RailCosts, join);
    }

    /// <summary>The planner's search, which touches nothing of the window's, so it runs on any thread.</summary>
    private static (RailPlan Plan, RailEnd? Target, bool Unreachable) SearchRail(RailQuery q, CancellationToken cancel)
    {
        RailPlan? plan = null;
        if (q.Across) plan = RailPlanner.PlanAcross(q.Start, q.Aim.X, q.Aim.Y, q.Limit, q.Costs, q.Heading, cancel);
        if (plan is null && q.Heading is { } heading)
        {
            if (!q.Across) plan = RailPlanner.PlanHeading(q.Start, q.Aim.X, q.Aim.Y, heading, q.Limit, q.Costs, cancel);
            return plan is null ? (RailPlan.Empty(q.Start), null, true) : (plan, null, false);
        }
        if (plan is not null) return (plan, null, false);
        // On the start's layer (also where no ramp fits).
        if (q.Join is { } join && RailPlanner.PlanTo(q.Start, join.Reversed, q.Limit, q.Costs, cancel: cancel) is { } joined)
            return (joined, join, false);
        return (RailPlanner.Plan(q.Start, q.SameAim.X, q.SameAim.Y, q.Limit, q.Costs, cancel), null, false);
    }

    /// <summary>Starts the search for a tile on a background thread, cancelling the one for the last tile; when it is done, the ghost shows it.</summary>
    private void SearchRailInBackground((RailEnd, double, double, bool, int?, bool) key, object? scene, RailQuery query)
    {
        if (_railSearch is not null && _railSearchKey.Equals(key)) return; // already looking for this one
        _railSearch?.Cancel();
        var cancel = new CancellationTokenSource();
        _railSearch = cancel;
        _railSearchKey = key;
        Task.Run(() => SearchRail(query, cancel.Token), cancel.Token).ContinueWith(task =>
        {
            if (!task.IsCompletedSuccessfully || cancel.IsCancellationRequested) return;
            Dispatcher.BeginInvoke(() =>
            {
                if (cancel.IsCancellationRequested || _railFrom is null || !ReferenceEquals(Canvas.Scene, scene)) return;
                if (ReferenceEquals(_railSearch, cancel)) _railSearch = null;
                FinishRailPlan(key, scene, task.Result);
                UpdateGhost();
            });
        }, TaskScheduler.Default);
    }

    /// <summary>The plan's new pieces and the supports that go with them, worked out on the UI thread (where a support can stand is read from the canvas); kept as the last plan.</summary>
    private RailPlanMemo FinishRailPlan((RailEnd, double, double, bool, int?, bool) key, object? scene, (RailPlan Plan, RailEnd? Target, bool Unreachable) found)
    {
        var have = TrackCache().Keys;
        var pieces = found.Plan.Pieces.Where(p => !have.Contains(PieceKey(p))).Select(RailEntity).ToList();
        pieces.AddRange(PlanSupportsFor(found.Plan, key.Item1, have));
        var memo = new RailPlanMemo(key, scene, pieces, found.Plan, found.Target, found.Unreachable);
        _railPlanMemo = memo;
        return memo;
    }

    /// <summary>
    /// The supports a click lays with its plan (D5): per click, the next on the farthest joint this click lays that keeps every
    /// piece in reach of one holder, where a support can stand. Laid with the plan as one step of undo; Shift too, as the
    /// game's ghost plan lays support ghosts.
    /// </summary>
    private List<BlueprintEntity> PlanSupportsFor(RailPlan plan, RailEnd start, HashSet<(string, long, long, int)> have)
    {
        if (!plan.Pieces.Any(p => p.Elevated) || _prototypes?.Find("rail-support") is not { Placeable: true } info) return [];
        var (support, ramp) = SupportRanges();
        BlueprintEntity Support(double x, double y, int direction) => new(new JsonObject
        {
            ["entity_number"] = 1,
            ["name"] = info.Name,
            ["position"] = new JsonObject { ["x"] = 0, ["y"] = 0 },
        })
        { X = x, Y = y, Direction = direction };
        var area = AreaAround(plan.Pieces);
        var spots = RailReach.PlanSupports(TrackIn(area), SupportsIn(area), start, plan.Pieces, p => !have.Contains(PieceKey(p)), support, ramp,
            (x, y, d) => CheckPlacement(info, Support(x, y, d)).Verdict != Verdict.Refused);
        return spots.Select(s => Support(s.X, s.Y, s.Direction)).ToList();
    }

    /// <summary>The heading R and Shift+R turned the plan's end to, until the click or Esc (m5-plan §4 A3); null: the planner's own.</summary>
    private int? _railHeading;

    private static readonly string[] Compass = ["N", "NNE", "NE", "ENE", "E", "ESE", "SE", "SSE", "S", "SSW", "SW", "WSW", "W", "WNW", "NW", "NNW"];

    /// <summary>R (clockwise) or Shift+R (anticlockwise) while planning: the plan's end one 22.5° step round (A3, approved for the designer).</summary>
    private void TurnRailEnd(bool back)
    {
        if (_mouseWorld is not { } world) return;
        int from = _railHeading ?? RailPlanAt(world, out _).Plan.End.Direction;
        _railHeading = (from + (back ? 15 : 1)) % 16;
        Message($"Plan's end turned to {Compass[_railHeading.Value]}: R turns it clockwise, Shift+R back; Esc or a click ends the turn.");
        UpdateGhost();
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
            // By the collision masks where the layers part: elevated track passes over ground buildings and supports, and
            // ground track can't run through a support (D3). A signal blocks track of its own layer only.
            if (type is "rail-signal" or "rail-chain-signal")
            {
                if (OnElevatedTrack(other) != piece.Elevated) continue;
            }
            else if ((piece.Elevated || type == "rail-support")
                && _prototypes!.Find(rail.Name)?.Rules?.Mask is { } own && _prototypes.Find(other.Name)?.Rules?.Mask is { } theirs && !own.Collides(theirs))
                continue;
            // A gate stands across straight track along the grid, not along it, nor on a curve or a diagonal (the probe, m5-plan §3.3).
            if (type == "gate" && GateCrosses(other, rail)) continue;
            if (!found.Contains(i)) found.Add(i);
        }
        // Track crosses track, but not a ramp: wider than track and solid (its mask holds rail, object and elevated_rail),
        // it takes neither ground nor elevated track across it, nor a ramp other track. Pieces joined at a ramp's ends meet
        // without overlapping. By the ramp's collision box: its selection box is a small square in its middle, which the
        // points above miss. (The M5 done check, 2026-12-25: a straight laid across a ramp's top end, which the game drops.)
        if (_prototypes!.Find(rail.Name) is { } mine)
        {
            var entities = _history.Blueprint.Entities;
            for (int i = 0; i < entities.Count; i++)
            {
                var other = entities[i];
                if (Math.Abs(other.X - piece.X) > 12 || Math.Abs(other.Y - piece.Y) > 12) continue;
                if (RailPieceOf(other) is not { } theirs || theirs == piece || _prototypes.Find(other.Name) is not { } info) continue;
                bool hit = piece.Shape == RailShape.Ramp ? RampHits(piece, mine.CollisionBox, theirs, info.CollisionBox)
                    : theirs.Shape == RailShape.Ramp && RampHits(theirs, info.CollisionBox, piece, mine.CollisionBox);
                if (hit && !found.Contains(i)) found.Add(i);
            }
        }
        return found;
    }

    /// <summary>
    /// Whether a piece of track runs across a ramp: its body (<see cref="Rails.CollisionHits"/>) meets the ramp's
    /// collision box, turned with the ramp (quarter turns only) and shortened at each end by the track's half width, so
    /// a piece joined at the ramp's end does not count.
    /// </summary>
    private static bool RampHits(RailPiece ramp, Box rampBox, RailPiece track, Box trackBox)
    {
        double across = rampBox.Width / 2, along = rampBox.Height / 2 - trackBox.Width / 2;
        bool northSouth = ramp.Direction % 8 == 0;
        double hx = northSouth ? across : along, hy = northSouth ? along : across;
        return Rails.CollisionHits(track, trackBox, ramp.X - hx, ramp.Y - hy, ramp.X + hx, ramp.Y + hy);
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
            var (pieces, plan) = RailPlanAt(world, out var target, out bool unreachable, wait: false);
            if (unreachable) // no plan ends on the turned heading here: the end shows red, and a click does nothing
                return new Ghost([], false, Tiles: [new Rect(world.X - 1, world.Y - 1, 2, 2)], TileColor: RailUnreachableColor);
            var end = plan.End;
            var mark = new List<Rect> { new(end.X - 1, end.Y - Up(end.Elevated) - 1, 2, 2) };
            // The end it joins, lit as the arrow a click would start from.
            IReadOnlyList<RailArrow>? arrows = target is { } joined ? [ArrowAt(joined, true)] : null;
            if (pieces.Count == 0) return new Ghost([], false, Tiles: mark, TileColor: RailEndColor, Arrows: arrows);
            bool blocked = pieces.Any(RailBlocked) || !Held(pieces);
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
    /// it starts planning from the lit arrow's end. On open ground, it lays one straight piece, and a drag from
    /// there lays the same piece at every spot the cursor passes, as a building drag does (m5-plan A3, "A drag on
    /// open ground"). A drag while planning lays nothing more: the path follows the cursor.
    /// </summary>
    private void PlaceRail(Point world, bool first)
    {
        if (_history is null) return;
        if (!first)
        {
            if (_railDragFrom is { } from) DragRail(from, world);
            return;
        }
        _railDragFrom = null;
        if (RailPlanning)
        {
            var (pieces, plan) = RailPlanAt(world, out _, out bool unreachable);
            if (unreachable)
            {
                Message($"No plan reaches here ending {Compass[_railHeading ?? 0]}: R or Shift+R turns the end, Esc ends the turn.");
                return;
            }
            if (pieces.Count == 0)
            {
                if (plan.Pieces.Count > 0) _railFrom = plan.End; // along track that is there: plan on from its end
                UpdateGhost();
                return;
            }
            if (!Held(pieces))
            {
                Message(TooFar);
                return;
            }
            if (!LayClear(pieces)) return;
            _railFrom = plan.End;
            _railHeading = null; // the turn lasts until the click
            UpdateGhost();
            return;
        }
        if (RailUnder(world) is { } under)
        {
            _railFrom = under.Hot;
            // Planning starts on the end's layer: off elevated track the plan stays up until G (plan-ramp needed no G,
            // plan-down needed one to come down; a working rule, D4).
            _railElevated = under.Hot.Elevated;
            Message("Planning rail: click where it should go (Shift reaches as far as you pan); Esc or Q stops.");
            UpdateGhost();
            return;
        }
        var straight = RailHandAt(world);
        if (RailPieceOf(straight) is not { } piece) return;
        if (!_history.Blueprint.Entities.Any(e => RailPieceOf(e) is { } p && PieceKey(p) == PieceKey(piece))) LayClear([straight]);
        _railDragFrom = world; // a drag from here lays the piece along it
        UpdateGhost();
    }

    private Point? _railDragFrom; // where the cursor last was in a drag that started on open ground

    /// <summary>
    /// A drag on open ground: the piece in hand laid again on every spot the cursor's piece lands on, walking from
    /// the last point to this one in steps of at most a tile so a fast mouse leaves no gap. A spot that holds the
    /// piece already, or where it can't go, is skipped quietly.
    /// </summary>
    private void DragRail(Point from, Point to)
    {
        double dx = to.X - from.X, dy = to.Y - from.Y;
        int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy))));
        var have = _history!.Blueprint.Entities.Select(RailPieceOf).OfType<RailPiece>().Select(PieceKey).ToHashSet();
        bool laid = false;
        // Along the grid, pieces don't get in each other's way: laid in one edit, so the blueprint is laid out once.
        var together = new List<BlueprintEntity>();
        bool alone = SuperForceBuild || _handDirection % 4 != 0;
        for (int i = 1; i <= steps; i++)
        {
            var straight = RailHandAt(new Point(from.X + dx * i / steps, from.Y + dy * i / steps));
            if (RailPieceOf(straight) is not { } piece || !have.Add(PieceKey(piece))) continue;
            if (RailBlockers(straight).Any())
            {
                if (SuperForceBuild && LayClearQuiet(straight)) laid = true;
                continue;
            }
            if (alone) Lay([straight]);
            else together.Add(straight);
            laid = true;
        }
        if (together.Count > 0) Lay(together);
        _railDragFrom = to;
        if (laid) UpdateGhost();
    }

    /// <summary>Super-forced, a drag removes what is in the way when it can be mined, as a click does; else it skips.</summary>
    private bool LayClearQuiet(BlueprintEntity piece)
    {
        var blueprint = _history!.Blueprint;
        if (RailBlockers(piece).Any(i => _prototypes!.Find(blueprint.Entities[i].Name) is not { MiningTime: not null })) return false;
        return LayClear([piece]);
    }

    private void Lay(List<BlueprintEntity> pieces)
    {
        var add = new AddEntities(_history!.Blueprint, new Fragment(pieces.Select(p => p.Json).ToList(), []));
        _history.Apply(add);
    }
}
