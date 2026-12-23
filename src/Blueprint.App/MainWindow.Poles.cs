using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Input;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// Electric poles wire themselves as in the game: a placed pole connects copper wire to the poles
/// in reach (<see cref="PoleWiring.Connect"/>), and a mined pole's neighbours are wired to each
/// other (<see cref="PoleWiring.Rewire"/>). Drawing wires by hand is M4.
/// </summary>
public partial class MainWindow
{
    /// <summary>A building as a pole, by its entity number; null for anything else.</summary>
    private Pole? PoleOf(BlueprintEntity entity) =>
        _prototypes?.Find(entity.Name)?.Pole is { } info
            ? new Pole(entity.EntityNumber, entity.X, entity.Y, _prototypes.Settings.PoleAt(info, entity.Quality))
            : null;

    /// <summary>Every pole in the blueprint, but those numbered in <paramref name="gone"/> (about to be removed).</summary>
    private List<Pole> Poles(IReadOnlySet<int>? gone = null) =>
        _history is null ? [] : _history.Blueprint.Entities.Select(PoleOf).OfType<Pole>().Where(p => gone?.Contains(p.Id) != true).ToList();

    /// <summary>The copper wires between poles, each once (but those to poles in <paramref name="gone"/>).</summary>
    private HashSet<(int A, int B)> CopperWires(IReadOnlySet<int>? gone = null) =>
        _history is null ? [] : _history.Blueprint.Wires
            .Where(w => w.Connector1 == PoleWiring.Copper && w.Connector2 == PoleWiring.Copper)
            .Where(w => gone is null || !gone.Contains(w.Entity1) && !gone.Contains(w.Entity2))
            .Select(w => PoleWiring.Pair(w.Entity1, w.Entity2)).ToHashSet();

    private static BlueprintWire CopperWire(int a, int b) => new(a, PoleWiring.Copper, b, PoleWiring.Copper);

    private int? _dragPreviousPole;   // along a drag: the pole placed last, whose red and green wires the next one carries on
    private bool _dragCarriesCircuit; // the drag started on a pole already there: red and green carry along it

    /// <summary>
    /// The wires a pole standing here takes, as the game wires it (number: its entity number):
    /// copper to the poles in reach (<see cref="PoleWiring.Connect"/>); and, in a drag started on a
    /// pole already there, red and green, each colour the pole before it carries, to that pole.
    /// </summary>
    private List<BlueprintWire> PoleWiresAt(BlueprintEntity at, int number, IReadOnlySet<int>? gone = null)
    {
        if (PoleOf(at) is not { } pole || _history is null) return [];
        var taken = PoleWiring.Connect(pole with { Id = number }, Poles(gone), CopperWires(gone));
        var wires = taken.Select(other => CopperWire(number, other)).ToList();
        // Only copper connects by itself. Red and green carry along a drag that started on a pole,
        // as in the game, and only while it goes on.
        if (_dragCarriesCircuit && Mouse.LeftButton == MouseButtonState.Pressed
            && _dragPreviousPole is { } before && taken.Contains(before))
            foreach (int connector in CircuitConnectorsOf(before)) wires.Add(new BlueprintWire(number, connector, before, connector));
        return wires;
    }

    /// <summary>The circuit colours a building has wires on: 1 red, 2 green.</summary>
    private SortedSet<int> CircuitConnectorsOf(int number)
    {
        var found = new SortedSet<int>();
        foreach (var w in _history!.Blueprint.Wires)
        {
            if (w.Entity1 == number && w.Connector1 is 1 or 2) found.Add(w.Connector1);
            if (w.Entity2 == number && w.Connector2 is 1 or 2) found.Add(w.Connector2);
        }
        return found;
    }

    /// <summary>The wires a pole about to be placed takes, as one edit; null when it is no pole or takes none.</summary>
    private AddWires? WiresForPlaced(BlueprintEntity placed, int number, IReadOnlySet<int>? gone = null) =>
        PoleWiresAt(placed, number, gone) is { Count: > 0 } wires ? new AddWires(wires) : null;

    /// <summary>The areas the poles already placed power, shown with a pole in hand.</summary>
    private List<Rect> PlacedSupply() =>
        _history is null ? [] : _history.Blueprint.Entities
            .Select(e => (e, Info: _prototypes?.Find(e.Name)?.Pole is { } p ? _prototypes.Settings.PoleAt(p, e.Quality) : null))
            .Where(x => x.Info is { SupplyArea: > 0 })
            .Select(x => new Rect(x.e.X - x.Info!.SupplyArea, x.e.Y - x.Info.SupplyArea, 2 * x.Info.SupplyArea, 2 * x.Info.SupplyArea))
            .ToList();

    /// <summary>The wires a pole in hand would take where it stands, from its wire points to each pole's; none out of reach.</summary>
    private List<(WirePoint From, WirePoint To, WireColor Color)>? GhostWires(BlueprintEntity inHand, IReadOnlyList<int>? clears = null)
    {
        var gone = _history is null || clears is null ? null
            : clears.Where(i => i < _history.Blueprint.Entities.Count).Select(i => _history.Blueprint.Entities[i].EntityNumber).ToHashSet();
        if (_history is null || PoleWiresAt(inHand, int.MinValue, gone) is not { Count: > 0 } wires) return null;
        var byNumber = _history.Blueprint.Entities.GroupBy(e => e.EntityNumber).ToDictionary(g => g.Key, g => g.First());
        return wires.Where(w => byNumber.ContainsKey(w.Entity2)).Select(w => (
            Scene.WireEndOf(inHand, w.Connector1, _prototypes, Canvas.Scene?.Conveyors),
            Scene.WireEndOf(byNumber[w.Entity2], w.Connector2, _prototypes, Canvas.Scene?.Conveyors, Canvas.Scene?.PoleFacings),
            w.Connector1 switch { 1 => WireColor.Red, 2 => WireColor.Green, _ => WireColor.Copper })).ToList();
    }

    // A pole drag follows the cursor anywhere, as in the game (belts keep to a line; poles don't).
    private Point _poleAnchor;                  // the last pole of the drag (placed, or the pole it started on)
    private double _poleAnchorReach;            // that pole's wire reach
    private readonly List<BlueprintEntity> _polePath = []; // spots the cursor crossed since, in reach of it, in order
    private Point _poleCursor;                  // where the cursor was at the last drag event
    private bool _poleStuck;                    // said there's no clear spot; not said again until one is found

    /// <summary>Starts following a pole drag from a pole (placed by the click, or already there).</summary>
    private void StartPoleDrag(Point world, Point anchor, double reach)
    {
        _poleAnchor = anchor;
        _poleAnchorReach = reach;
        _polePath.Clear();
        _poleCursor = world;
        _poleStuck = false;
    }

    /// <summary>
    /// A click with a pole in hand on a pole already there starts a drag from it, as in the game: it
    /// stays as it is, the drag's reach counts from it, and its red and green wires carry along.
    /// False when the click isn't on a pole.
    /// </summary>
    private bool StartDragOnPole(Point world, BlueprintEntity inHand)
    {
        if (_history is null || Canvas.Scene is not { } scene || PoleOf(inHand) is null) return false;
        int index = scene.ItemAt(world);
        if (index < 0 || index >= _history.Blueprint.Entities.Count) return false;
        var start = _history.Blueprint.Entities[index];
        if (PoleOf(start) is not { } startPole) return false;
        _dragPreviousPole = start.EntityNumber;
        _dragCarriesCircuit = true;
        StartPoleDrag(world, new Point(start.X, start.Y), startPole.Info.Reach);
        return true;
    }

    /// <summary>
    /// A drag with a pole in hand, as in the game: the cursor goes where it likes; once it is beyond
    /// the wire reach of the last pole, a pole goes on the last spot along its way that was still in
    /// reach, or where that is taken the first clear spot back along the way, and the drag goes on
    /// from that pole. The way is filled in half a tile at a time, so a fast mouse skips nothing.
    /// </summary>
    private void DragPole(Point world, EntityInfo info, PoleInfo pole)
    {
        var step = world - _poleCursor;
        int n = Math.Max(1, (int)Math.Ceiling(step.Length / 0.5));
        for (int k = 1; k <= n; k++)
        {
            if (HandAt(_poleCursor + step * ((double)k / n)) is not { } spot) continue;
            var last = _polePath.Count > 0 ? new Point(_polePath[^1].X, _polePath[^1].Y) : _poleAnchor;
            if (spot.X == last.X && spot.Y == last.Y) continue;
            PoleSpot(spot, info, pole);
        }
        _poleCursor = world;
    }

    private bool InReachOfAnchor(BlueprintEntity spot, PoleInfo pole) =>
        (new Point(spot.X, spot.Y) - _poleAnchor).Length <= Math.Min(pole.Reach, _poleAnchorReach) + 1e-6;

    /// <summary>The cursor reached a new spot: kept while in reach of the last pole; beyond it, a pole goes down.</summary>
    private void PoleSpot(BlueprintEntity spot, EntityInfo info, PoleInfo pole)
    {
        if (spot.X == _poleAnchor.X && spot.Y == _poleAnchor.Y) return;
        if (InReachOfAnchor(spot, pole))
        {
            _polePath.Add(spot);
            return;
        }
        for (int i = _polePath.Count - 1; i >= 0; i--)
        {
            var at = _polePath[i];
            var check = CheckPlacement(info, at);
            if (check.Verdict == Verdict.Refused || check.Missing is not null && !ForceBuild) continue;
            Build(at, check);
            _poleStuck = false;
            _poleAnchor = new Point(at.X, at.Y);
            _poleAnchorReach = pole.Reach;
            // The way on from the new pole, as far as it is in reach of it; then this spot again.
            var rest = _polePath.Skip(i + 1).Where(s => InReachOfAnchor(s, pole)).ToList();
            _polePath.Clear();
            _polePath.AddRange(rest);
            PoleSpot(spot, info, pole);
            return;
        }
        if (!_poleStuck) Message($"No clear spot for {info.Name} within its reach of the last one.");
        _poleStuck = true;
    }

    /// <summary>The wires the game adds among a pole's neighbours when it is mined; null when none (or no pole).</summary>
    private AddWires? RewireForRemoved(BlueprintEntity removed)
    {
        if (PoleOf(removed) is not { Info.Rewire: true } pole) return null;
        var wires = CopperWires();
        var near = wires.Where(w => w.A == pole.Id || w.B == pole.Id).Select(w => w.A == pole.Id ? w.B : w.A).ToHashSet();
        if (near.Count < 2) return null;
        var neighbours = Poles().Where(p => near.Contains(p.Id)).ToList();
        wires.RemoveWhere(w => w.A == pole.Id || w.B == pole.Id);
        var added = PoleWiring.Rewire(neighbours, wires);
        return added.Count == 0 ? null : new AddWires(added.Select(w => CopperWire(w.A, w.B)));
    }
}
