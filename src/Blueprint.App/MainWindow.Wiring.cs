using System.Windows;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// Red and green wire by hand, as the game's wire in hand: click a building, then another within reach of
/// both (<see cref="CircuitWiring.InReach"/>, the game's own rule); the wire goes on from the second, so
/// a chain is a click on each. A click on a pair already joined by that colour takes the wire away. On a
/// combinator the half clicked picks its input or its output. Esc, Q or the toolbar puts it away.
/// Copper wire works the same way between poles and power switches (<see cref="CopperWiring"/>, m4-design-step6 §3):
/// on a switch the side nearer the cursor; Shift+click on a pole takes all its copper wires away.
/// </summary>
public partial class MainWindow
{
    private (int Entity, int Connector)? _wireFrom;   // where the wire in hand starts, once a building is clicked

    private bool WireInHand => _tool is Tool.RedWire or Tool.GreenWire or Tool.CopperWire;

    private void RedWireButton_Click(object sender, RoutedEventArgs e) => ToggleWire(Tool.RedWire);

    private void GreenWireButton_Click(object sender, RoutedEventArgs e) => ToggleWire(Tool.GreenWire);

    private void CopperWireButton_Click(object sender, RoutedEventArgs e) => ToggleWire(Tool.CopperWire);

    private void ToggleWire(Tool wire)
    {
        if (_tool == wire)
        {
            SetTool(Tool.None);
            return;
        }
        if (_history is null)
        {
            Message("Open a blueprint first: wires join buildings in the one shown.");
            SetTool(Tool.None);
            return;
        }
        Take(null);
        SetTool(wire);
        Canvas.Focus();
        Message(wire == Tool.CopperWire
            ? "Copper wire: click a pole or a power switch's side, then another to join them; a click on two already joined " +
              "takes the wire away. Esc or Q puts it away."
            : $"{(wire == Tool.RedWire ? "Red" : "Green")} wire: click a building, then another to join them; " +
              "a click on two already joined takes the wire away. Esc or Q puts it away.");
    }

    /// <summary>A click with a wire in hand.</summary>
    private void WireClick(Point world)
    {
        if (_history is null || _prototypes is null || Canvas.Scene is not { } scene) return;
        int index = scene.ItemAt(world);
        if (index < 0 || index >= _history.Blueprint.Entities.Count)
        {
            _wireFrom = null;
            UpdateGhost();
            return;
        }
        var entity = _history.Blueprint.Entities[index];
        if (_tool == Tool.CopperWire)
        {
            CopperClick(world, entity);
            return;
        }
        if (_prototypes.Find(entity.Name) is not { Circuit: { } wiring })
        {
            Message($"{Pretty(entity.Name)} takes no red or green wire.");
            return;
        }
        int connector = (_tool == Tool.RedWire ? 1 : 2) + (wiring.IsOutputSide(world.X - entity.X, world.Y - entity.Y, entity.Direction) ? 2 : 0);
        string colour = _tool == Tool.RedWire ? "red" : "green";
        if (_wireFrom is not { } from || _history.Blueprint.Entities.FirstOrDefault(e => e.EntityNumber == from.Entity) is not { } start)
        {
            _wireFrom = (entity.EntityNumber, connector);
            Message($"{Pretty(entity.Name)}{SideName(wiring, connector)}: now click the building to join it to with {colour} wire.");
            UpdateGhost();
            return;
        }
        if (start.EntityNumber == entity.EntityNumber && from.Connector == connector) return; // the same point: nothing to join
        var startInfo = _prototypes.Find(start.Name)!;
        if (!CircuitWiring.InReach(startInfo, start.X, start.Y, start.Direction, _prototypes.Find(entity.Name)!, entity.X, entity.Y, entity.Direction,
                PoleBonus(start), PoleBonus(entity)))
        {
            Message($"Out of reach: {Pretty(start.Name)} and {Pretty(entity.Name)} are too far apart for a wire.");
            return;
        }
        var wire = new BlueprintWire(start.EntityNumber, from.Connector, entity.EntityNumber, connector);
        bool joined = _history.Blueprint.Wires.Any(w => w == wire
            || w == new BlueprintWire(wire.Entity2, wire.Connector2, wire.Entity1, wire.Connector1));
        string what = $"{colour} wire between {Pretty(start.Name)} and {Pretty(entity.Name)}";
        if (joined) _history.Apply(new CombinedEdit($"Removed the {what}", new RemoveWires([wire])));
        else
        {
            // A building's first red or green wire adds the circuit defaults the game writes then (m4-design principle 6),
            // in the same step of undo. Taking the last wire away keeps them, as the game does (§7 B2).
            var first = new[] { start, entity }.Distinct().Where(e => !HasCircuitWire(e)).ToList();
            var defaults = new ChangeEntities("Circuit defaults", first, e =>
            {
                if (_prototypes.Find(e.Name) is { } info) WiredDefaults.Apply(e.Json, info.Type, e.Name);
            });
            _history.Apply(defaults.IsEmpty
                ? new CombinedEdit($"Added a {what}", new AddWires([wire]))
                : new CombinedEdit($"Added a {what}", new AddWires([wire]), defaults));
        }
        _wireFrom = (entity.EntityNumber, connector);
        UpdateGhost();
    }

    /// <summary>A click with copper wire in hand, on a building.</summary>
    private void CopperClick(Point world, BlueprintEntity entity)
    {
        if (_history is null || _prototypes?.Find(entity.Name) is not { } info) return;
        if (!CopperWiring.Takes(info))
        {
            Message($"{Pretty(entity.Name)} takes no copper wire.");
            return;
        }
        int connector = CopperWiring.Connector(info, world.X - entity.X, world.Y - entity.Y);
        if (_wireFrom is not { } from || _history.Blueprint.Entities.FirstOrDefault(e => e.EntityNumber == from.Entity) is not { } start)
        {
            _wireFrom = (entity.EntityNumber, connector);
            Message($"{Pretty(entity.Name)}{CopperSide(info, connector)}: now click the pole or switch to join it to with copper wire.");
            UpdateGhost();
            return;
        }
        if (start.EntityNumber == entity.EntityNumber) return; // a pole or switch doesn't wire to itself
        var startInfo = _prototypes.Find(start.Name)!;
        if (!CopperWiring.InReach(startInfo, start.X, start.Y, info, entity.X, entity.Y, PoleBonus(start), PoleBonus(entity)))
        {
            Message($"Out of reach: {Pretty(start.Name)} and {Pretty(entity.Name)} are too far apart for a copper wire.");
            return;
        }
        var wire = new BlueprintWire(start.EntityNumber, from.Connector, entity.EntityNumber, connector);
        bool joined = _history.Blueprint.Wires.Any(w => w == wire
            || w == new BlueprintWire(wire.Entity2, wire.Connector2, wire.Entity1, wire.Connector1));
        string what = $"copper wire between {Pretty(start.Name)}{CopperSide(startInfo, from.Connector)} and {Pretty(entity.Name)}{CopperSide(info, connector)}";
        _history.Apply(joined
            ? new CombinedEdit($"Removed the {what}", new RemoveWires([wire]))
            : new CombinedEdit($"Added a {what}", new AddWires([wire])));
        _wireFrom = (entity.EntityNumber, connector);
        UpdateGhost();
    }

    private static string CopperSide(EntityInfo info, int connector) =>
        info.Type != "power-switch" ? "" : connector == CopperWiring.Right ? " (right side)" : " (left side)";

    /// <summary>Shift+left click on a pole with nothing copied: takes all its copper wires away, one step of undo, as the game does.</summary>
    private bool UnwirePoleAt(Point world)
    {
        if (SettingsOpen || HandFull || _tool != Tool.None || _history is null || _prototypes is null || Canvas.Scene is not { } scene) return false;
        int index = scene.ItemAt(world);
        if (index < 0 || index >= _history.Blueprint.Entities.Count) return false;
        var pole = _history.Blueprint.Entities[index];
        if (_prototypes.Find(pole.Name)?.Pole is null) return false;
        int n = pole.EntityNumber;
        var copper = _history.Blueprint.Wires.Where(w =>
            w.Entity1 == n && w.Connector1 == CopperWiring.Left || w.Entity2 == n && w.Connector2 == CopperWiring.Left).ToList();
        if (copper.Count == 0)
        {
            Message($"{Pretty(pole.Name)} has no copper wires to take away.");
            return true;
        }
        _history.Apply(new CombinedEdit($"Took {(copper.Count == 1 ? "the copper wire" : $"all {copper.Count} copper wires")} off {Pretty(pole.Name)}",
            new RemoveWires(copper)));
        return true;
    }

    /// <summary>Whether a red or green wire is attached to the building, on either side (connectors 1 to 4).</summary>
    private bool HasCircuitWire(BlueprintEntity entity) =>
        _history is not null && _history.Blueprint.Wires.Any(w =>
            w.Entity1 == entity.EntityNumber && w.Connector1 is >= 1 and <= 4
            || w.Entity2 == entity.EntityNumber && w.Connector2 is >= 1 and <= 4);

    private double PoleBonus(BlueprintEntity entity) => _prototypes?.Settings.Quality(entity.Quality)?.PoleReachBonus ?? 0;

    private static string SideName(CircuitWiring wiring, int connector) =>
        !wiring.TwoSided ? "" : connector > 2 ? " (output side)" : " (input side)";

    /// <summary>The wire in hand, from where it starts to the cursor.</summary>
    private Ghost? WireGhost()
    {
        if (_wireFrom is not { } from || _mouseWorld is not { } at || _history is null) return null;
        if (_history.Blueprint.Entities.FirstOrDefault(e => e.EntityNumber == from.Entity) is not { } start) return null;
        var p = Scene.WireEndOf(start, from.Connector, _prototypes, Canvas.Scene?.Conveyors, Canvas.Scene?.PoleFacings);
        // The cursor's end hangs at the start's height, so the wire in hand sags as it will once joined.
        double h = WireSag.Height(p);
        var end = new WirePoint(at.X, at.Y, at.X + WireSag.Slant(p) * h, at.Y + h);
        return new Ghost([], false, Wires: [(p, end, _tool switch { Tool.RedWire => WireColor.Red, Tool.GreenWire => WireColor.Green, _ => WireColor.Copper })], Places: false); // shown, not placed: clicks go on
    }
}
