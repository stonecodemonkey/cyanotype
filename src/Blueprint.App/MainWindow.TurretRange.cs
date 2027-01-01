using System.Windows;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// Turrets' ranges (docs/turret-range.md): over a placed turret with nothing on the cursor, its own; with a turret in
/// hand, its own and every placed turret's. Artillery's is at the research of the save in use in Your world, and shows
/// only for the one under the cursor or in hand.
/// </summary>
public partial class MainWindow
{
    /// <summary>The save's artillery research while an artillery range shows: looked up once, since <see cref="CurrentWorld"/> lists a folder.</summary>
    private (double Modifier, string? Save)? _artilleryResearch;

    /// <summary>The range shown for artillery, for the status bar; null for none.</summary>
    private TurretRange? _artilleryShown;

    private void AddRange(BlueprintEntity entity, RangeLook look, List<(TurretRange, double, double, int, RangeLook)> ranges)
    {
        if (_prototypes?.Find(entity.Name)?.Range is not { } range) return;
        double research = 0;
        if (range.Artillery)
        {
            _artilleryResearch ??= CurrentWorld() is { ArtilleryRange: { } modifier } world ? (modifier, world.Title) : (0, null);
            (research, look) = (_artilleryResearch.Value.Modifier, RangeLook.Artillery);
        }
        range = _prototypes.Settings.RangeAt(range, entity.Quality, research);
        if (range.Artillery) _artilleryShown = range;
        ranges.Add((range, entity.X, entity.Y, entity.Direction, look));
    }

    /// <summary>The cursor over a placed turret.</summary>
    private void AddRangeHover(BlueprintEntity entity, List<(TurretRange, double, double, int, RangeLook)> ranges)
    {
        // Nothing at all on the cursor: no wire, item or copied settings (as a beacon's area).
        if (_tool == Tool.None && _cursorItem is null && _copied is null) AddRange(entity, RangeLook.Own, ranges);
    }

    /// <summary>A turret in hand; <paramref name="gone"/>: the buildings it would replace or clear away.</summary>
    private void AddRangeHand(BlueprintEntity held, EntityInfo heldInfo, IReadOnlySet<int>? gone, List<(TurretRange, double, double, int, RangeLook)> ranges)
    {
        if (heldInfo.Range is not { } own) return;
        var entities = _history!.Blueprint.Entities;
        if (!own.Artillery)
            for (int i = 0; i < entities.Count; i++)
                if (gone?.Contains(i) != true && _prototypes!.Find(entities[i].Name)?.Range is { Artillery: false }) AddRange(entities[i], RangeLook.Placed, ranges);
        AddRange(held, RangeLook.Own, ranges);
    }

    /// <summary>Shows the ranges found for this place of the cursor, and the status bar's line for artillery's.</summary>
    private void ShowRanges(List<(TurretRange, double, double, int, RangeLook)> ranges)
    {
        Canvas.Ranges = ranges;
        if (_artilleryShown is { } shown) RangeText.Text = TurretRanges.Status(shown, _artilleryResearch?.Save);
        else _artilleryResearch = null;
        RangeItem.Visibility = RangeSeparator.Visibility = _artilleryShown is null ? Visibility.Collapsed : Visibility.Visible;
        _artilleryShown = null;
    }
}
