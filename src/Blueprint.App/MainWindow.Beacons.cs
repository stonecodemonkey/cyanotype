using System.Windows;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// The areas beacons reach (docs/beacon-area.md), as the game shows them: with a beacon in hand, its own, every placed
/// one's, and a white box round each building it would affect; with a building that takes beacon effects in hand, the
/// placed beacons' areas; over a placed beacon with nothing on the cursor, its area and boxes.
/// </summary>
public partial class MainWindow
{
    /// <summary>The area a beacon standing here reaches, at its quality; null for anything else.</summary>
    private Box? BeaconAreaOf(BlueprintEntity entity) =>
        _prototypes?.Find(entity.Name) is { Reach: { } reach } info
            ? BeaconAreas.Area(entity.X, entity.Y, info.CollisionBox, _prototypes.Settings.BeaconReachAt(reach, entity.Quality))
            : null;

    private static Rect RectOf(Box box) => new(box.Left, box.Top, box.Width, box.Height);

    /// <summary>What a building in hand shows; <paramref name="gone"/>: the buildings it would replace or clear away.</summary>
    private void AddBeaconHand(BlueprintEntity held, EntityInfo heldInfo, Scene scene, IReadOnlySet<int>? gone,
        List<(Rect, int)> areas, List<(Rect, CursorBox, double)> boxes)
    {
        if (heldInfo.Reach is null && !heldInfo.TakesBeacons) return;
        var entities = _history!.Blueprint.Entities;
        for (int i = 0; i < entities.Count; i++)
            if (gone?.Contains(i) != true && BeaconAreaOf(entities[i]) is { } placed) areas.Add((RectOf(placed), 1));
        if (BeaconAreaOf(held) is not { } own) return;
        areas.Add((RectOf(own), 2)); // the game draws the hand's own twice over
        AddBeaconBoxes(own, scene, gone, boxes);
    }

    /// <summary>The cursor over a placed beacon: its area, and what it affects.</summary>
    private void AddBeaconHover(BlueprintEntity entity, Scene scene, List<(Rect, int)> areas, List<(Rect, CursorBox, double)> boxes)
    {
        // Nothing at all on the cursor: no wire, item or copied settings.
        if (_tool != Tool.None || _cursorItem is not null || _copied is not null || BeaconAreaOf(entity) is not { } area) return;
        areas.Add((RectOf(area), 1));
        AddBeaconBoxes(area, scene, null, boxes);
    }

    private void AddBeaconBoxes(Box area, Scene scene, IReadOnlySet<int>? gone, List<(Rect, CursorBox, double)> boxes)
    {
        // The game's white box (see AddReach).
        if (!_prototypes!.CursorBoxes.TryGetValue("train_visualization", out var white)) return;
        var entities = _history!.Blueprint.Entities;
        for (int i = 0; i < scene.Items.Length && i < entities.Count; i++)
        {
            ref readonly var it = ref scene.Items[i];
            if (BeaconAreas.Reaches(area, new Box(it.X, it.Y, it.X + it.W, it.Y + it.H)) && gone?.Contains(i) != true
                && _prototypes.Find(entities[i].Name) is { TakesBeacons: true })
                boxes.Add((it.Select, white, it.SelectAngle));
        }
    }
}
