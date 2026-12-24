using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// The rail planner's costs, per shape, from the prototypes (<c>extra_planner_penalty</c>, added to a piece's length;
/// <c>extra_planner_goal_penalty</c>, added when the path ends on that piece). The defaults are the game's own values
/// (2.1): curves and the ramp 0.5; ending on a straight or half-diagonal −4.
/// </summary>
public sealed record RailCosts(IReadOnlyDictionary<RailShape, double> Penalty, IReadOnlyDictionary<RailShape, double> GoalPenalty)
{
    public static RailCosts Default { get; } = new(
        new Dictionary<RailShape, double> { [RailShape.Straight] = 0, [RailShape.HalfDiagonal] = 0, [RailShape.CurvedA] = 0.5, [RailShape.CurvedB] = 0.5, [RailShape.Ramp] = 0.5 },
        new Dictionary<RailShape, double> { [RailShape.Straight] = -4, [RailShape.HalfDiagonal] = -4, [RailShape.CurvedA] = 0, [RailShape.CurvedB] = 0, [RailShape.Ramp] = 0 });

    /// <summary>Reads the ground prototypes' values (the elevated ones have the same); a value not given is the prototype default, 0.</summary>
    internal static RailCosts Read(JsonElement raw)
    {
        var penalty = new Dictionary<RailShape, double>(Default.Penalty);
        var goal = new Dictionary<RailShape, double>(Default.GoalPenalty);
        foreach (var shape in Enum.GetValues<RailShape>())
        {
            string type = Rails.TypeOf(shape, false);
            if (!raw.TryGetProperty(type, out var group) || !group.TryGetProperty(type, out var p)) continue;
            penalty[shape] = p.TryGetProperty("extra_planner_penalty", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
            goal[shape] = p.TryGetProperty("extra_planner_goal_penalty", out var g) && g.ValueKind == JsonValueKind.Number ? g.GetDouble() : 0;
        }
        return new RailCosts(penalty, goal);
    }
}

/// <summary>A path the planner found: its pieces from the start, where it ends, and its cost.</summary>
public sealed record RailPlan(IReadOnlyList<RailPiece> Pieces, RailEnd End, double Length, double Cost, double Miss)
{
    public static RailPlan Empty(RailEnd start) => new([], start, 0, 0, double.PositiveInfinity);
}

/// <summary>
/// The designer's rail planner (docs/m5-plan.md §4 A4): the cheapest chain of pieces from a rail end to the cursor,
/// searched over the game's own extension table (<see cref="Rails.Extensions"/>). A chain costs its pieces' lengths plus
/// their planner penalties, plus the last piece's goal penalty. The game's own choice is engine code; this rule is the
/// first guess the spec gives (the end nearest the cursor, then the cheapest), checked by the user's drags.
/// No obstacle avoidance: what is in the way is the caller's to mark.
/// </summary>
public static class RailPlanner
{
    /// <summary>How near the cursor a path's end must come to count as reaching it (half the longest step between ends).</summary>
    public const double Reach = 1.5;

    /// <summary>
    /// How much dearer than the cheapest a path reaching the cursor may be and still win by ending nearer it.
    /// One straight piece: the ends one step either side of the cursor both count.
    /// </summary>
    public const double NearerSlack = 2.5;

    /// <summary>
    /// The plan from <paramref name="start"/> to the cursor at (<paramref name="x"/>, <paramref name="y"/>), at most
    /// <paramref name="maxLength"/> long: of the paths whose end comes within <see cref="Reach"/> of the cursor, the
    /// cheapest; when none does, the one ending nearest it. Ramps are left out: a plan changes layer by <see cref="PlanAcross"/>.
    /// </summary>
    public static RailPlan Plan(RailEnd start, double x, double y, double maxLength, RailCosts? costs = null, CancellationToken cancel = default) =>
        Search(start, maxLength, costs ?? RailCosts.Default, e => Distance(e, x, y), e => Math.Max(0, Distance(e, x, y) - Reach), cancel: cancel);

    /// <summary>The cheapest plan from <paramref name="start"/> ending exactly at <paramref name="goal"/> (place and direction), or null.</summary>
    /// <param name="ceiling">Gives up on paths costing more than this.</param>
    /// <param name="maxExpanded">Gives up after looking at this many ends: a goal that can't be reached would otherwise be searched for to the limit.</param>
    public static RailPlan? PlanTo(RailEnd start, RailEnd goal, double maxLength, RailCosts? costs = null,
        double ceiling = double.PositiveInfinity, int maxExpanded = 200_000, CancellationToken cancel = default)
    {
        var plan = Search(start, maxLength, costs ?? RailCosts.Default,
            e => e.SamePlace(goal) && e.Direction == goal.Direction ? 0 : double.PositiveInfinity,
            e => Distance(e, goal.X, goal.Y), ceiling, maxExpanded, cancel);
        return plan.Miss == 0 ? plan : null;
    }

    /// <summary>
    /// The plan from <paramref name="start"/> to the cursor ending on <paramref name="heading"/> (the 16-way direction leading
    /// out of its last piece), as R and Shift+R turn a plan's end (m5-plan §4 A3): the cheapest whose end comes within
    /// <see cref="Reach"/> of the cursor on that heading; null where none does.
    /// </summary>
    public static RailPlan? PlanHeading(RailEnd start, double x, double y, int heading, double maxLength, RailCosts? costs = null, CancellationToken cancel = default)
    {
        // A heading the cursor can't be reached on would search all the way out to the limit; Shift's is the whole view.
        maxLength = Math.Min(maxLength, Bound(start, x, y));
        var plan = Search(start, maxLength, costs ?? RailCosts.Default,
            e => e.Direction == heading ? Distance(e, x, y) : double.PositiveInfinity,
            e => Math.Max(0, Distance(e, x, y) - Reach), maxExpanded: SearchCap, cancel: cancel);
        return plan.Miss <= Reach ? plan : null;
    }

    /// <summary>
    /// A plan that changes layer (m5-plan D5, from plan-down): the ramp is its last piece, with its far end, on the other
    /// layer, at the cursor; the path before it runs on the start's layer to the ramp's near end. Of the four ramp
    /// directions (only the one ending on <paramref name="heading"/>, when given), the cheapest; null where none fits in
    /// <paramref name="maxLength"/>, the ramp's own length counted.
    /// </summary>
    public static RailPlan? PlanAcross(RailEnd start, double x, double y, double maxLength, RailCosts? costs = null, int? heading = null, CancellationToken cancel = default)
    {
        costs ??= RailCosts.Default;
        // Each of the four ramps that would end at the cursor, cheapest first by the straight line to its near end:
        // a search that can't beat the best found stops early, and none looks at more than SearchCap ends, so a ramp
        // facing back the way the plan comes (reached only by a long loop) costs little (with Shift's reach too).
        var ramps = new List<(RailPiece Ramp, RailEnd Far, RailEnd Near, double Bound)>();
        foreach (int direction in Rails.Directions(RailShape.Ramp))
        {
            var data = Rails.Data(RailShape.Ramp, direction)!;
            // The ramp's end on the goal layer: its elevated end (facing its direction) going up, its foot going down.
            int far = Array.FindIndex(data.Ends, e => (e.Direction == direction) != start.Elevated);
            if (far < 0) continue;
            var (rx, ry) = Rails.Snap(RailShape.Ramp, direction, x - data.Ends[far].X, y - data.Ends[far].Y);
            var ramp = new RailPiece(RailShape.Ramp, false, direction, rx, ry);
            var ends = Rails.Ends(ramp);
            if (heading is { } h && ends[far].Direction != h) continue;
            if (Distance(ends[far], x, y) > Reach) continue;
            // Only a ramp facing onward, away from the start (its far end leading on past the cursor), unless the end is turned.
            var (hx, hy) = Rails.Heading(ends[far].Direction);
            if (heading is null && (x - start.X) * hx + (y - start.Y) * hy <= 0) continue;
            ramps.Add((ramp, ends[far], ends[1 - far], Distance(start, ends[1 - far].X, ends[1 - far].Y)));
        }
        RailPlan? best = null;
        double lowestGoal = Math.Min(0, costs.GoalPenalty.Values.Min());
        foreach (var (ramp, farEnd, nearEnd, bound) in ramps.OrderBy(r => r.Bound))
        {
            double rampLength = Rails.Length(RailShape.Ramp, ramp.Direction);
            double rampCost = rampLength + costs.Penalty[RailShape.Ramp] + costs.GoalPenalty[RailShape.Ramp];
            if (rampLength > maxLength + 1e-9) continue;
            if (best is not null && bound + rampCost + lowestGoal >= best.Cost) continue;
            var goal = nearEnd.Reversed; // the path's last end, leading into the ramp
            double ceiling = best is null ? double.PositiveInfinity : best.Cost - rampCost - lowestGoal;
            RailPlan? path = start.SamePlace(goal) && start.Direction == goal.Direction
                ? RailPlan.Empty(start) with { Miss = 0 }
                : PlanTo(start, goal, Math.Min(maxLength - rampLength, Bound(start, goal.X, goal.Y)), costs, ceiling, SearchCap, cancel);
            if (path is null) continue;
            double cost = path.Cost - (path.Pieces.Count > 0 ? costs.GoalPenalty[path.Pieces[^1].Shape] : 0) + rampCost;
            if (best is not null && cost >= best.Cost) continue;
            best = new RailPlan([.. path.Pieces, ramp], farEnd, path.Length + rampLength, cost, Distance(farEnd, x, y));
        }
        return best;
    }

    /// <summary>
    /// How long a path to a point is worth searching for: twice the straight line and a U-turn's worth more. Past that the
    /// search would only be looking for a way round that a player wouldn't plan, and with Shift's reach it would run long.
    /// </summary>
    private static double Bound(RailEnd start, double x, double y) => 2 * Distance(start, x, y) + 60;

    /// <summary>How many ends a search toward a set end or heading looks at before it gives up: far more than any plan a player makes needs.</summary>
    private const int SearchCap = 2_500;

    private static double Distance(RailEnd e, double x, double y) => Math.Sqrt((e.X - x) * (e.X - x) + (e.Y - y) * (e.Y - y));

    private sealed record Node(RailEnd End, RailPiece? Piece, Node? Parent, double Length, double Cost);

    /// <param name="miss">How far an end is from the goal: within <see cref="Reach"/> (or 0, for an exact goal) counts as reached.</param>
    /// <param name="heuristic">A lower bound on the length still to go.</param>
    private static RailPlan Search(RailEnd start, double maxLength, RailCosts costs, Func<RailEnd, double> miss, Func<RailEnd, double> heuristic,
        double ceiling = double.PositiveInfinity, int maxExpanded = 200_000, CancellationToken cancel = default)
    {
        var open = new PriorityQueue<Node, double>();
        var best = new Dictionary<(long, long, int, bool), double>();
        var root = new Node(start, null, null, 0, 0);
        open.Enqueue(root, heuristic(start));
        Node? found = null;
        double foundScore = double.PositiveInfinity;
        Node? nearest = null;
        double nearestMiss = double.PositiveInfinity, nearestScore = double.PositiveInfinity;
        double lowestGoal = costs.GoalPenalty.Values.Min();
        int expanded = 0;
        var candidates = new List<(Node Node, double Miss, double Score)>();
        while (open.TryDequeue(out var node, out double f))
        {
            if (f + Math.Min(0, lowestGoal) > foundScore + NearerSlack) break;
            if (f + Math.Min(0, lowestGoal) > ceiling) break;
            if (++expanded > maxExpanded) break;
            if ((expanded & 255) == 0) cancel.ThrowIfCancellationRequested(); // a newer search (the cursor moved on) wants the thread
            if (node.Piece is { } last)
            {
                double m = miss(node.End);
                double score = node.Cost + costs.GoalPenalty[last.Shape];
                if (m <= Reach)
                {
                    candidates.Add((node, m, score));
                    if (score < foundScore) foundScore = score;
                }
                if (m < nearestMiss - 1e-9 || (Math.Abs(m - nearestMiss) < 1e-9 && score < nearestScore))
                {
                    nearest = node; nearestMiss = m; nearestScore = score;
                }
            }
            foreach (var x in Rails.Extensions(node.End, ramps: false))
            {
                double length = node.Length + Rails.Length(x.Piece.Shape, x.Piece.Direction);
                if (length > maxLength + 1e-9) continue;
                double cost = node.Cost + Rails.Length(x.Piece.Shape, x.Piece.Direction) + costs.Penalty[x.Piece.Shape];
                var key = ((long)Math.Round(x.Goal.X * 2), (long)Math.Round(x.Goal.Y * 2), x.Goal.Direction, x.Goal.Elevated);
                if (best.TryGetValue(key, out double seen) && seen <= cost + 1e-9) continue;
                best[key] = cost;
                open.Enqueue(new Node(x.Goal, x.Piece, node, length, cost), cost + heuristic(x.Goal));
            }
        }
        // Of the paths that reach, the one ending nearest the cursor, among those costing little more than the cheapest:
        // in the game, the end follows the cursor about inside a marker (the drag session, 2026-12-24).
        double pickScore = foundScore;
        foreach (var (node, m, score) in candidates
            .Where(c => c.Score <= foundScore + NearerSlack + 1e-9)
            .OrderBy(c => Math.Round(c.Miss, 2)).ThenBy(c => c.Score).Take(1))
        {
            found = node;
            pickScore = score;
        }
        foundScore = pickScore;
        var pick = found ?? nearest;
        if (pick is null) return RailPlan.Empty(start);
        var pieces = new List<RailPiece>();
        for (var n = pick; n?.Piece is { } p; n = n.Parent) pieces.Add(p);
        pieces.Reverse();
        return new RailPlan(pieces, pick.End, pick.Length, pick == found ? foundScore : nearestScore, miss(pick.End));
    }
}
