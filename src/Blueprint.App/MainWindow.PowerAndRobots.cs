using System.Windows;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// What poles power and where roboports' robots go (docs/power-and-robots.md), as the game shows them. With nothing on
/// the cursor: over a pole, its area and a blue box round each building it powers; over an electric building, a blue box
/// round each pole that reaches it; over a roboport, its whole network's areas and a dashed line between each two joined.
/// In hand: an electric building shows the placed poles' areas, a logistic chest the placed roboports', and a roboport
/// those, its own, and lines to the ones it would join.
/// </summary>
public partial class MainWindow
{
    /// <summary>Nothing at all on the cursor: no wire, item or copied settings (with an empty hand).</summary>
    private bool BareCursor => _tool == Tool.None && _cursorItem is null && _copied is null;

    private Box? PowerAreaOf(BlueprintEntity entity) =>
        PoleOf(entity) is { } pole ? PowerReach.Area(entity.X, entity.Y, pole.Info) : null;

    private static Box CollisionOf(in SceneItem item) => new(item.X, item.Y, item.X + item.W, item.Y + item.H);

    private void AddPowerHover(int index, BlueprintEntity entity, Scene scene, List<(Rect, AreaLook)> coverage, List<(Rect, CursorBox, double)> boxes)
    {
        if (!BareCursor) return;
        if (PowerAreaOf(entity) is { } area)
        {
            coverage.Add((RectOf(area), AreaLook.Power));
            AddPoweredBoxes(area, scene, boxes);
        }
        if (_prototypes!.Find(entity.Name) is not { Electric: true } || !_prototypes.CursorBoxes.TryGetValue("electricity", out var blue)) return;
        var building = CollisionOf(scene.Items[index]);
        var entities = _history!.Blueprint.Entities;
        for (int i = 0; i < scene.Items.Length && i < entities.Count; i++)
            if (PowerAreaOf(entities[i]) is { } reach && BeaconAreas.Reaches(reach, building))
                boxes.Add((scene.Items[i].Select, blue, scene.Items[i].SelectAngle));
    }

    /// <summary>A blue box round each building a pole's area powers.</summary>
    private void AddPoweredBoxes(Box area, Scene scene, List<(Rect, CursorBox, double)> boxes)
    {
        if (!_prototypes!.CursorBoxes.TryGetValue("electricity", out var blue)) return;
        var entities = _history!.Blueprint.Entities;
        for (int i = 0; i < scene.Items.Length && i < entities.Count; i++)
        {
            ref readonly var it = ref scene.Items[i];
            if (BeaconAreas.Reaches(area, CollisionOf(it)) && _prototypes.Find(entities[i].Name) is { Electric: true })
                boxes.Add((it.Select, blue, it.SelectAngle));
        }
    }

    /// <summary>The blueprint's roboports, but those at the places in <paramref name="gone"/>; and which of them stands at <paramref name="index"/>.</summary>
    private (List<Roboport> Ports, int At) Roboports(IReadOnlySet<int>? gone, int index = -1)
    {
        var ports = new List<Roboport>();
        int at = -1;
        var entities = _history!.Blueprint.Entities;
        for (int i = 0; i < entities.Count; i++)
        {
            if (_prototypes!.Find(entities[i].Name)?.Robots is not { } info || gone?.Contains(i) == true) continue;
            if (i == index) at = ports.Count;
            ports.Add(new Roboport(entities[i].X, entities[i].Y, info));
        }
        return (ports, at);
    }

    private static void AddRoboportAreas(Roboport port, List<(Rect, AreaLook)> coverage)
    {
        static Rect Square(Roboport p, double reach) => new(p.X - reach, p.Y - reach, 2 * reach, 2 * reach);
        if (port.Info is { DrawConstruction: true, Construction: > 0 }) coverage.Add((Square(port, port.Info.Construction), AreaLook.Construction));
        if (port.Info is { DrawLogistic: true, Logistic: > 0 }) coverage.Add((Square(port, port.Info.Logistic), AreaLook.Logistic));
    }

    private void AddRoboportHover(int index, BlueprintEntity entity, List<(Rect, AreaLook)> coverage, List<(Point, Point)> lines)
    {
        if (!BareCursor || _prototypes!.Find(entity.Name)?.Robots is null) return;
        var (all, at) = Roboports(null, index);
        var (ports, links) = RoboportNetworks.From(all, at);
        foreach (int i in ports) AddRoboportAreas(all[i], coverage);
        foreach (var (a, b) in links) lines.Add((new Point(all[a].X, all[a].Y), new Point(all[b].X, all[b].Y)));
    }

    /// <summary>What a building in hand shows; <paramref name="gone"/>: the buildings it would replace or clear away.</summary>
    private void AddPowerAndRobotsHand(BlueprintEntity held, EntityInfo heldInfo, IReadOnlySet<int>? gone,
        List<(Rect, AreaLook)> coverage, List<(Point, Point)> lines)
    {
        var entities = _history!.Blueprint.Entities;
        if (heldInfo.Electric)
            for (int i = 0; i < entities.Count; i++)
                if (gone?.Contains(i) != true && PowerAreaOf(entities[i]) is { } area) coverage.Add((RectOf(area), AreaLook.Power));
        if (heldInfo.Robots is null && heldInfo.Type != "logistic-container") return;
        var (placed, _) = Roboports(gone);
        foreach (var port in placed) AddRoboportAreas(port, coverage);
        if (heldInfo.Robots is not { } robots) return;
        var own = new Roboport(held.X, held.Y, robots);
        AddRoboportAreas(own, coverage);
        foreach (var port in placed)
            if (RoboportNetworks.Joined(own, port)) lines.Add((new Point(own.X, own.Y), new Point(port.X, port.Y)));
    }
}
