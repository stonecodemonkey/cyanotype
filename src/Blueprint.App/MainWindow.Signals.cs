using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;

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

    /// <summary>The ground rail pieces within <paramref name="reach"/> tiles of a point.</summary>
    private List<RailPiece> GroundPiecesNear(double x, double y, double reach) => PiecesNear(x, y, reach, elevated: false);

    /// <summary>
    /// The rail pieces of one layer within <paramref name="reach"/> tiles of a point, ramps left out. Elevated pieces come
    /// as ground pieces of the same geometry, so that the signal rules (<see cref="SignalPlacement"/>, fitted on the ground)
    /// apply to them as they are: the spots are the same on both layers (D2).
    /// </summary>
    private List<RailPiece> PiecesNear(double x, double y, double reach, bool elevated)
    {
        var pieces = new List<RailPiece>();
        if (_history is null) return pieces;
        foreach (var e in _history.Blueprint.Entities)
            if (Math.Abs(e.X - x) <= reach && Math.Abs(e.Y - y) <= reach && RailPieceOf(e) is { } p && p.Elevated == elevated && p.Shape != RailShape.Ramp)
                pieces.Add(p with { Elevated = false });
        return pieces;
    }

    private static bool OnElevatedTrack(BlueprintEntity e) => e.Json["rail_layer"]?.ToString() == "elevated";

    /// <summary>The signals of one layer within <paramref name="reach"/> tiles of a point, but <paramref name="except"/>.</summary>
    private List<(double X, double Y, int Direction)> SignalsNear(double x, double y, double reach, BlueprintEntity? except = null, bool elevated = false)
    {
        var found = new List<(double, double, int)>();
        if (_history is null) return found;
        foreach (var e in _history.Blueprint.Entities)
            if (!ReferenceEquals(e, except) && Math.Abs(e.X - x) <= reach && Math.Abs(e.Y - y) <= reach
                && _prototypes?.Find(e.Name) is { } info && IsSignal(info) && OnElevatedTrack(e) == elevated)
                found.Add((e.X, e.Y, e.Direction));
        return found;
    }

    /// <summary>
    /// A signal in hand takes elevated track first (its <c>selection_priority</c>, D4): where the cursor is over an
    /// elevated spot as drawn, 3 tiles above where it stands, the signal goes there with <c>rail_layer: "elevated"</c>
    /// (D7 item 6); else it stays on the ground.
    /// </summary>
    private void ChooseSignalLayer(BlueprintEntity entity)
    {
        double y = entity.Y + Rails.ElevatedHeight;
        if (SignalPlacement.SpotsAt(PiecesNear(entity.X, y, 8, elevated: true), entity.X, y).Count > 0)
        {
            entity.Y = y;
            entity.Json["rail_layer"] = "elevated";
        }
        else entity.Json.Remove("rail_layer");
    }

    /// <summary>
    /// Turns a signal or stop in hand to the track where it stands: a signal to its spot there (the first the rules allow,
    /// else the first), a stop to the side its track is on. Nothing changes where there is none.
    /// </summary>
    private void FaceTrack(BlueprintEntity entity, EntityInfo info)
    {
        if (IsSignal(info))
        {
            bool elevated = OnElevatedTrack(entity);
            var pieces = PiecesNear(entity.X, entity.Y, 8, elevated);
            var (spot, _) = SignalPlacement.Place(pieces, SignalsNear(entity.X, entity.Y, 6, elevated: elevated), entity.X, entity.Y);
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
        bool elevated = OnElevatedTrack(entity);
        if (elevated && !IsSignal(info)) return null; // stops stand by ground track only
        if (IsSignal(info))
        {
            var pieces = PiecesNear(entity.X, entity.Y, 8, elevated);
            if (SignalPlacement.SpotOf(pieces, entity.X, entity.Y, entity.Direction) is not { } spot)
                return SignalPlacement.SpotsAt(pieces, entity.X, entity.Y).Count == 0 ? SignalPlacement.NotNextToRail : SignalPlacement.Invalid;
            if (!SignalPlacement.Valid(spot, pieces)) return SignalPlacement.Invalid;
            foreach (var (x, y, d) in SignalsNear(entity.X, entity.Y, 6, entity, elevated))
                if (!(x == entity.X && y == entity.Y) // one on this very spot is replaced, or left be (fast replace)
                    && (SignalPlacement.SpotOf(pieces, x, y, d) is { } other && SignalPlacement.Valid(other, pieces) && SignalPlacement.TooCloseTo(spot, other, pieces)))
                    return SignalPlacement.TooClose;
            return null;
        }
        if (info.Type == "train-stop")
        {
            if (StopFacing(entity.X, entity.Y, entity.Direction) != entity.Direction) return $"{Pretty(entity.Name)} must be built next to rails";
            // the piece it serves, beside a switch's other piece: the game's intersection
            var (rx, ry) = Rails.Heading((entity.Direction + 4) % 16);
            var near = GroundPiecesNear(entity.X, entity.Y, 8);
            if (near.FirstOrDefault(p => p.Shape == RailShape.Straight && Math.Abs(p.X - (entity.X - 2 * rx)) < 1e-6 && Math.Abs(p.Y - (entity.Y - 2 * ry)) < 1e-6
                    && p.Direction % 8 == entity.Direction % 8) is var served && near.Contains(served) && Rails.RunsAlongside(served, near))
                return "Cannot build train stop in intersection";
        }
        return null;
    }

    /// <summary>How far from the hand the game marks free spots: signal spots (block-colours-signal-in-hand.png) and stop spots (stop-in-hand.png), a square box.</summary>
    private const double SignalMarkReach = 17, StopMarkReach = 15;

    private (object? Scene, List<OverlaySprite> Sprites, RailBlocks? Blocks, Dictionary<RailPiece, int> Index)? _blockOverlay;

    /// <summary>
    /// What the game shows over the track with a signal or stop in hand (docs/m5-plan.md §6 C9, C8 items 9 and 13): with a
    /// signal, every block of the ground track in its colour (<see cref="RailBlocks"/>), and the signal spots near the hand,
    /// green where one may go and grey where the too-close rule closes it; with a stop, the stop spots near the hand and
    /// yellow arrows along the track it would serve. Null for anything else.
    /// </summary>
    private List<OverlaySprite>? TrackOverlay(EntityInfo info, BlueprintEntity entity)
    {
        if (_history is null || _prototypes is null) return null;
        if (IsSignal(info))
        {
            var sprites = new List<OverlaySprite>(BlockOverlay());
            // The spots of both layers, the elevated ones drawn where their signals are, 3 tiles up (D7 item 6).
            double y = OnElevatedTrack(entity) ? entity.Y : entity.Y + Rails.ElevatedHeight;
            SignalMarks(entity.X, y - Rails.ElevatedHeight, sprites, elevated: false);
            SignalMarks(entity.X, y, sprites, elevated: true);
            return sprites;
        }
        if (info.Type == "train-stop")
        {
            var sprites = new List<OverlaySprite>();
            StopMarks(info, entity.X, entity.Y, sprites);
            StopArrows(entity, sprites);
            return sprites;
        }
        return null;
    }

    /// <summary>The blocks' colours over the whole blueprint, worked out again only when the blueprint changes.</summary>
    private List<OverlaySprite> BlockOverlay()
    {
        if (_blockOverlay is { } cached && ReferenceEquals(cached.Scene, Canvas.Scene)) return cached.Sprites;
        RailBlocks? blocks = null;
        var sprites = new List<OverlaySprite>();
        var pieces = new List<RailPiece>();
        var arts = new List<RailArt?>();
        var signals = new List<(double X, double Y, int Direction)>();
        foreach (var e in _history!.Blueprint.Entities)
        {
            if (RailPieceOf(e) is { Elevated: false } p && p.Shape != RailShape.Ramp)
            {
                pieces.Add(p);
                arts.Add(_prototypes!.Find(e.Name)?.Rail);
            }
            else if (_prototypes!.Find(e.Name) is { } i && IsSignal(i) && e.Json["rail_layer"]?.ToString() != "elevated")
                signals.Add((e.X, e.Y, e.Direction));
        }
        var colours = _prototypes!.RailSegmentColors;
        if (pieces.Count > 0 && colours.Count > 0)
        {
            var spots = new List<SignalSpot>();
            foreach (var (x, y, d) in signals)
                if (SignalPlacement.SpotOf(GroundPiecesNear(x, y, 6), x, y, d) is { } s) spots.Add(s);
            blocks = RailBlocks.Find(pieces, spots, colours.Count);
            Tint ColourOf(int block) => colours[blocks.ColourOf[block] % colours.Count];
            for (int i = 0; i < pieces.Count; i++)
                if (arts[i]?.SegmentMiddle(pieces[i].Direction) is { } middle)
                    sprites.Add(new OverlaySprite(pieces[i].X, pieces[i].Y, middle with { Tint = ColourOf(blocks.BlockOf[i]) }));
            var art = arts.FirstOrDefault(a => a is not null);
            foreach (var end in blocks.Endings)
                if (art?.SegmentEnding(end.Direction, end.Frame) is { } mark)
                    sprites.Add(new OverlaySprite(end.X, end.Y, mark with { Tint = ColourOf(end.Block) }));
        }
        var index = new Dictionary<RailPiece, int>();
        for (int i = 0; i < pieces.Count; i++) index.TryAdd(pieces[i], i);
        _blockOverlay = (Canvas.Scene, sprites, blocks, index);
        return sprites;
    }

    /// <summary>A free spot's mark: its square, and a leg from it toward the track (<paramref name="toTrack"/>, a unit vector) centred <paramref name="legAt"/> tiles along.</summary>
    private static void SpotMark(List<OverlaySprite> into, double x, double y, (double X, double Y) toTrack, double legAt, SpriteLayer? leg, SpriteLayer? square)
    {
        if (leg is not null)
            into.Add(new OverlaySprite(x + toTrack.X * legAt, y + toTrack.Y * legAt, leg with { Angle = Math.Atan2(toTrack.X, -toTrack.Y) * 180 / Math.PI }));
        if (square is not null) into.Add(new OverlaySprite(x, y, square));
    }

    /// <summary>
    /// The signal spots in reach of the hand, as block-colours-signal-in-hand.png shows them: green where a signal may go;
    /// grey straight across the track from a signal at the same joint (one there makes the pair a two-way signal); none
    /// on a taken or invalid spot, nor where one facing the same way is too close, nor against the way the block's signals
    /// send trains (<see cref="RailBlocks.Agrees"/>). The game's marks are looser than its placing: spots the
    /// opposite-facing rules close (<see cref="SignalPlacement.TooCloseTo"/>) still show green.
    /// </summary>
    private void SignalMarks(double hx, double hy, List<OverlaySprite> into, bool elevated)
    {
        var pieces = PiecesNear(hx, hy, SignalMarkReach + 4, elevated);
        if (pieces.Count == 0) return;
        double up = elevated ? Rails.ElevatedHeight : 0;
        var standing = new List<SignalSpot>();
        var taken = new HashSet<(double, double)>();
        foreach (var (ox, oy, od) in SignalsNear(hx, hy, SignalMarkReach + 6, elevated: elevated))
        {
            taken.Add((ox, oy));
            if (SignalPlacement.SpotOf(pieces, ox, oy, od) is { } s && SignalPlacement.Valid(s, pieces)) standing.Add(s);
        }
        var marks = new Dictionary<(double, double), (bool Free, (double X, double Y) ToTrack)>();
        foreach (var piece in pieces)
        {
            var ends = Rails.Ends(piece);
            for (int e = 0; e < ends.Length; e++)
                foreach (var data in Rails.SignalSpots(piece, e))
                {
                    if (Math.Abs(data.X - hx) > SignalMarkReach || Math.Abs(data.Y - hy) > SignalMarkReach || taken.Contains((data.X, data.Y))) continue;
                    var spot = new SignalSpot(data.X, data.Y, data.Direction, ends[e].X, ends[e].Y, data.Kind, piece);
                    if (!SignalPlacement.Valid(spot, pieces)) continue;
                    bool hidden = false, free = true;
                    foreach (var o in standing)
                    {
                        int turn = ((o.Direction - spot.Direction) % 16 + 16) % 16;
                        double dx = spot.X - o.X, dy = spot.Y - o.Y;
                        if (turn == 0 && (spot.SameJoint(o) || dx * dx + dy * dy < 1.9 * 1.9)) hidden = true;
                        else if (turn is >= 7 and <= 9 && spot.SameJoint(o) && spot.IsIn != o.IsIn) free = false;
                    }
                    // a spot against the way its block's signals send trains shows no mark (but one across from a signal does)
                    // (the blocks are worked out on the ground; elevated track shows no block colours yet)
                    if (hidden || free && !elevated && _blockOverlay is { Blocks: { } blocks, Index: var index }
                        && index.TryGetValue(piece, out int at) && !blocks.Agrees(at, e, data.Direction)) continue;
                    // toward the track: from the spot to its joint, across the track
                    var (ax, ay) = Rails.Heading(ends[e].Direction);
                    double jx = ends[e].X - data.X, jy = ends[e].Y - data.Y, along = jx * ax + jy * ay;
                    double tx = jx - along * ax, ty = jy - along * ay, len = Math.Sqrt(tx * tx + ty * ty);
                    var toTrack = len > 1e-6 ? (tx / len, ty / len) : (0.0, 1.0);
                    if (!marks.TryGetValue((data.X, data.Y), out var had) || free && !had.Free) marks[(data.X, data.Y)] = (free, toTrack);
                }
        }
        foreach (var ((x, y), (free, toTrack)) in marks)
            SpotMark(into, x, y - up, toTrack, 0.5, free ? _prototypes!.SpotMarkLeg : _prototypes!.ClosedSpotMarkLeg,
                free ? _prototypes.SignalSpotMark : _prototypes.ClosedSignalSpotMark);
    }

    /// <summary>
    /// The stop spots in reach of the hand: every point on the 2-tile grid beside straight ground track where the stop could
    /// go, but those facing against the way the block's signals send trains (stop-in-hand.png: none on the eastbound side
    /// of the blocks trains only leave westward).
    /// </summary>
    private void StopMarks(EntityInfo info, double hx, double hy, List<OverlaySprite> into)
    {
        BlockOverlay(); // the blocks' ways of travel
        var seen = new HashSet<(double, double)>();
        foreach (var piece in GroundPiecesNear(hx, hy, StopMarkReach + 3))
        {
            if (piece.Shape != RailShape.Straight || piece.Direction % 4 != 0) continue;
            foreach (int d in new[] { piece.Direction % 8, piece.Direction % 8 + 8 })
            {
                var (rx, ry) = Rails.Heading((d + 4) % 16);
                double x = piece.X + 2 * rx, y = piece.Y + 2 * ry;
                if (Math.Abs(x - hx) > StopMarkReach || Math.Abs(y - hy) > StopMarkReach || !seen.Add((x, y))) continue;
                var stop = new BlueprintEntity(new System.Text.Json.Nodes.JsonObject
                {
                    ["entity_number"] = 1,
                    ["name"] = info.Name,
                    ["position"] = new System.Text.Json.Nodes.JsonObject { ["x"] = x, ["y"] = y },
                })
                { Direction = d };
                if (_blockOverlay is { Blocks: { } blocks, Index: var index } && index.TryGetValue(piece, out int at)
                    && !blocks.Agrees(at, 0, (d + 8) % 16)) continue; // trains pass the stop going its way
                if (CheckPlacement(info, stop, replace: true).Verdict == Verdict.Refused) continue;
                SpotMark(into, x, y, (-rx, -ry), 1.0, _prototypes!.SpotMarkLeg, _prototypes.StopSpotMark);
            }
        }
    }

    /// <summary>
    /// The stop in hand's way along its track: yellow arrows on the track beside it, pointing the way trains go, as the
    /// game shows them (stop-in-hand.png: six arrows over the four tiles up to the stop).
    /// </summary>
    private void StopArrows(BlueprintEntity stop, List<OverlaySprite> into)
    {
        if (_prototypes!.IndicationArrow is not { } arrow || StopFacing(stop.X, stop.Y, stop.Direction) != stop.Direction) return;
        var (rx, ry) = Rails.Heading((stop.Direction + 4) % 16);
        var (hx, hy) = Rails.Heading(stop.Direction);
        double tx = stop.X - 2 * rx, ty = stop.Y - 2 * ry;
        for (int k = 0; k < 6; k++)
        {
            double back = 4.0 * (5 - k) / 5;
            into.Add(new OverlaySprite(tx - hx * back, ty - hy * back, arrow with { Angle = stop.Direction * 22.5 }));
        }
    }
}
