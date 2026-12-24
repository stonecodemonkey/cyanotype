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
    /// cheapest; when none does, the one ending nearest it. Ramps are left out (stage D).
    /// </summary>
    public static RailPlan Plan(RailEnd start, double x, double y, double maxLength, RailCosts? costs = null) =>
        Search(start, maxLength, costs ?? RailCosts.Default, e => Distance(e, x, y), e => Math.Max(0, Distance(e, x, y) - Reach));

    /// <summary>The cheapest plan from <paramref name="start"/> ending exactly at <paramref name="goal"/> (place and direction), or null.</summary>
    public static RailPlan? PlanTo(RailEnd start, RailEnd goal, double maxLength, RailCosts? costs = null)
    {
        var plan = Search(start, maxLength, costs ?? RailCosts.Default,
            e => e.SamePlace(goal) && e.Direction == goal.Direction ? 0 : double.PositiveInfinity,
            e => Distance(e, goal.X, goal.Y));
        return plan.Miss == 0 ? plan : null;
    }

    private static double Distance(RailEnd e, double x, double y) => Math.Sqrt((e.X - x) * (e.X - x) + (e.Y - y) * (e.Y - y));

    private sealed record Node(RailEnd End, RailPiece? Piece, Node? Parent, double Length, double Cost);

    /// <param name="miss">How far an end is from the goal: within <see cref="Reach"/> (or 0, for an exact goal) counts as reached.</param>
    /// <param name="heuristic">A lower bound on the length still to go.</param>
    private static RailPlan Search(RailEnd start, double maxLength, RailCosts costs, Func<RailEnd, double> miss, Func<RailEnd, double> heuristic)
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
            if (++expanded > 200_000) break;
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
