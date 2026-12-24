using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// Signals and train stops in hand (docs/m5-plan.md §6 C3, C5, with the session's answers in C8). The cursor's tile (a
/// signal) or its point on the 2-tile grid (a stop) is where it goes: the game reaches for no other spot. A signal there
/// takes the spot's facing, and the rules fitted to the session (<see cref="SignalPlacement"/>) say whether it may go; a
/// stop faces the way that puts straight ground track 2 tiles to its left. R does nothing with either in hand; a drag
/// places one on every free spot it passes. A paste checks none of this, as the game accepts their ghosts anywhere.
/// </summary>
public partial class MainWindow
{
    private static bool IsSignal(EntityInfo info) => info.Type is "rail-signal" or "rail-chain-signal";

    private static bool TakesTrackFacing(EntityInfo info) => IsSignal(info) || info.Type == "train-stop";

    /// <summary>The ground rail pieces within <paramref name="reach"/> tiles of a point (elevated track is stage D).</summary>
    private List<RailPiece> GroundPiecesNear(double x, double y, double reach)
    {
        var pieces = new List<RailPiece>();
        if (_history is null) return pieces;
        foreach (var e in _history.Blueprint.Entities)
            if (Math.Abs(e.X - x) <= reach && Math.Abs(e.Y - y) <= reach && RailPieceOf(e) is { Elevated: false } p && p.Shape != RailShape.Ramp)
                pieces.Add(p);
        return pieces;
    }

    /// <summary>The ground signals within <paramref name="reach"/> tiles of a point, but <paramref name="except"/>.</summary>
    private List<(double X, double Y, int Direction)> SignalsNear(double x, double y, double reach, BlueprintEntity? except = null)
    {
        var found = new List<(double, double, int)>();
        if (_history is null) return found;
        foreach (var e in _history.Blueprint.Entities)
            if (!ReferenceEquals(e, except) && Math.Abs(e.X - x) <= reach && Math.Abs(e.Y - y) <= reach
                && _prototypes?.Find(e.Name) is { } info && IsSignal(info) && e.Json["rail_layer"]?.ToString() != "elevated")
                found.Add((e.X, e.Y, e.Direction));
        return found;
    }

    /// <summary>
    /// Turns a signal or stop in hand to the track where it stands: a signal to its spot there (the first the rules allow,
    /// else the first), a stop to the side its track is on. Nothing changes where there is none.
    /// </summary>
    private void FaceTrack(BlueprintEntity entity, EntityInfo info)
    {
        if (IsSignal(info))
        {
            var pieces = GroundPiecesNear(entity.X, entity.Y, 8);
            var (spot, _) = SignalPlacement.Place(pieces, SignalsNear(entity.X, entity.Y, 6), entity.X, entity.Y);
            if (spot is { } s) entity.Direction = s.Direction;
            else if (SignalPlacement.SpotsAt(pieces, entity.X, entity.Y) is { Count: > 0 } any) entity.Direction = any[0].Direction;
        }
        else if (info.Type == "train-stop" && StopFacing(entity.X, entity.Y, entity.Direction) is int facing)
            entity.Direction = facing;
    }

    /// <summary>
    /// Which way a stop at (<paramref name="x"/>, <paramref name="y"/>) faces: the way that has a straight ground piece
    /// running the same way 2 tiles to its left, as the game's stop serves trains on its left (C1); the one nearest
    /// <paramref name="preferred"/> when there is track on both sides; null with none.
    /// </summary>
    private int? StopFacing(double x, double y, int preferred)
    {
        var pieces = GroundPiecesNear(x, y, 4);
        foreach (int d in new[] { preferred, (preferred + 8) % 16, (preferred + 4) % 16, (preferred + 12) % 16 })
        {
            if (d % 4 != 0) continue;
            var (rx, ry) = Rails.Heading((d + 4) % 16); // to the right of the way it faces
            double tx = x - 2 * rx, ty = y - 2 * ry;
            if (pieces.Any(p => p.Shape == RailShape.Straight && p.Direction % 8 == d % 8 && Math.Abs(p.X - tx) < 1e-6 && Math.Abs(p.Y - ty) < 1e-6))
                return d;
        }
        return null;
    }

    /// <summary>Why a signal or stop can't go where it stands by hand; null when it can (or it is neither).</summary>
    private string? TrackRefusal(EntityInfo info, BlueprintEntity entity)
    {
        if (entity.Json["rail_layer"]?.ToString() == "elevated") return null;
        if (IsSignal(info))
        {
            var pieces = GroundPiecesNear(entity.X, entity.Y, 8);
            if (SignalPlacement.SpotOf(pieces, entity.X, entity.Y, entity.Direction) is not { } spot)
                return SignalPlacement.SpotsAt(pieces, entity.X, entity.Y).Count == 0 ? SignalPlacement.NotNextToRail : SignalPlacement.Invalid;
            if (!SignalPlacement.Valid(spot, pieces)) return SignalPlacement.Invalid;
            foreach (var (x, y, d) in SignalsNear(entity.X, entity.Y, 6, entity))
                if (!(x == entity.X && y == entity.Y) // one on this very spot is replaced, or left be (fast replace)
                    && (SignalPlacement.SpotOf(pieces, x, y, d) is { } other && SignalPlacement.Valid(other, pieces) && SignalPlacement.TooCloseTo(spot, other, pieces)))
                    return SignalPlacement.TooClose;
            return null;
        }
        if (info.Type == "train-stop" && StopFacing(entity.X, entity.Y, entity.Direction) != entity.Direction)
            return $"{Pretty(entity.Name)} must be built next to rails";
        return null;
    }
}
