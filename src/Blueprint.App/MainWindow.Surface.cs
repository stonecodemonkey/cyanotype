using System.Windows;
using System.Windows.Controls;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// The surface a blueprint is for, and the game's placement rules on it. A blueprint doesn't say
/// which surface it is for: one with platform foundation or a hub is for a space platform, any
/// other for Nauvis, unless the user picks another on the toolbar (kept per file in the app's
/// settings, never written into the blueprint).
/// </summary>
public partial class MainWindow
{
    private Surface? _surface;
    private Dictionary<(int X, int Y), CollisionMask> _tileMasks = [];
    private bool _fillingSurfaces;

    /// <summary>Fills the surface picker once the game data is read.</summary>
    private void FillSurfaceBox()
    {
        _fillingSurfaces = true;
        SurfaceBox.Items.Clear();
        foreach (var s in _prototypes?.Surfaces ?? [])
            SurfaceBox.Items.Add(new ComboBoxItem { Content = s.Platform ? "Space platform" : s.Title, Tag = s });
        SurfaceBox.IsEnabled = SurfaceBox.Items.Count > 0;
        _fillingSurfaces = false;
    }

    /// <summary>The surface for a blueprint: the user's pick for its file, else worked out from what is in it.</summary>
    private Surface? SurfaceFor(Format.Blueprint blueprint, string? path)
    {
        if (_prototypes is null) return null;
        if (path is not null && _settings.Surfaces.TryGetValue(path, out var picked) && _prototypes.FindSurface(picked) is { } chosen)
            return chosen;
        return Scene.OnPlatform(blueprint, _prototypes)
            ? _prototypes.FindSurface("space-platform") ?? _prototypes.Surfaces.FirstOrDefault()
            : _prototypes.Surfaces.FirstOrDefault(s => !s.Platform);
    }

    /// <summary>Sets the surface for the blueprint about to be shown, and shows it in the picker.</summary>
    private void UseSurface(Format.Blueprint blueprint, string? path)
    {
        _surface = SurfaceFor(blueprint, path);
        _fillingSurfaces = true;
        SurfaceBox.SelectedItem = SurfaceBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => ReferenceEquals(i.Tag, _surface));
        _fillingSurfaces = false;
    }

    private void SurfaceBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_fillingSurfaces || SurfaceBox.SelectedItem is not ComboBoxItem { Tag: Surface surface } || surface == _surface) return;
        _surface = surface;
        if (_shownPath is not null)
        {
            _settings.Surfaces[_shownPath] = surface.Name;
            _settings.Save();
        }
        if (_blueprint is not null)
        {
            var scene = Scene.Build(_history?.Blueprint ?? _blueprint, _prototypes, platform: surface.Platform);
            Canvas.Scene = scene;
            ShowCounts(_history?.Blueprint ?? _blueprint, scene);
            UpdateGhost();
        }
        Message($"Checked as built on {surface.Title}");
    }

    /// <summary>The collision mask of the tile at a cell: the blueprint's own tiles; elsewhere empty space on a platform, unknown on a planet.</summary>
    private CollisionMask? TileMaskAt(int x, int y) =>
        _tileMasks.TryGetValue((x, y), out var m) ? m
        : _surface?.Platform == true && _prototypes is not null ? _prototypes.EmptySpace
        : null;

    private void ReadTileMasks(Format.Blueprint blueprint)
    {
        ReadTileNames(blueprint);
        _tileMasks = [];
        if (_prototypes is null) return;
        foreach (var t in blueprint.Tiles)
            if (_prototypes.TileMask(t.Name) is { } mask) _tileMasks[(t.X, t.Y)] = mask;
    }

    /// <summary>Whether a building can go where it stands: other buildings in the way, then the surface's rules.</summary>
    private PlacementCheck CheckPlacement(EntityInfo info, BlueprintEntity entity)
    {
        var mask = info.Rules?.Mask;
        var blueprint = _history?.Blueprint;
        bool InTheWay(int i)
        {
            if (mask is not { } own || blueprint is null || i >= blueprint.Entities.Count) return true;
            return _prototypes!.Find(blueprint.Entities[i].Name)?.Rules?.Mask is not { } other || own.Collides(other);
        }
        if (Canvas.Scene?.Overlaps(FootprintOf(info, entity), InTheWay) == true) return new(Verdict.Refused, "Something is in the way.");
        return CheckSurface(info, entity);
    }

    private PlacementCheck CheckSurface(EntityInfo info, BlueprintEntity entity) =>
        _surface is null || _prototypes is null
            ? PlacementCheck.Allowed
            : Placement.Check(info, entity.X, entity.Y, entity.Direction, _surface, TileMaskAt, _prototypes.Layers,
                FoundationTile is { } f ? _prototypes.TileMask(f) : null);

    /// <summary>The tile force build lays where foundation is missing: platform foundation on a platform; none on a planet.</summary>
    private string? FoundationTile => _surface?.Platform == true && _prototypes?.TileMask("space-platform-foundation") is not null
        ? "space-platform-foundation" : null;

    /// <summary>Why each placed building the game wouldn't build as it stands, by its index: shown when the mouse is over it.</summary>
    private Dictionary<int, string> _problemWhy = [];
    private int _hoverProblem = -1;

    /// <summary>With an empty hand, says why the building under the mouse is tinted, as the game says next to the cursor.</summary>
    private void ShowProblemUnder(Point world)
    {
        int index = !HandFull && Canvas.Scene is { } scene ? scene.ItemAt(world) : -1;
        if (!_problemWhy.ContainsKey(index)) index = -1;
        if (index == _hoverProblem) return;
        _hoverProblem = index;
        if (index >= 0) Message(_problemWhy[index]);
    }

    /// <summary>Tints the placed buildings the game wouldn't build as they stand, and says how many there are.</summary>
    private string CheckPlaced(Format.Blueprint blueprint, Scene scene)
    {
        ReadTileMasks(blueprint);
        var problems = new List<(Rect, bool)>();
        _problemWhy = [];
        _hoverProblem = -1;
        int refused = 0, waiting = 0;
        string? first = null;
        if (_prototypes is not null && _surface is not null)
            for (int i = 0; i < blueprint.Entities.Count && i < scene.Items.Length; i++)
            {
                var e = blueprint.Entities[i];
                if (_prototypes.Find(e.Name) is not { } info) continue;
                var check = CheckSurface(info, e);
                if (check.Verdict == Verdict.Allowed) continue;
                ref readonly var it = ref scene.Items[i];
                problems.Add((new Rect(it.X, it.Y, it.W, it.H), check.Verdict == Verdict.Refused));
                if (check.Verdict == Verdict.Refused) refused++; else waiting++;
                first ??= check.Why;
                if (check.Why is not null) _problemWhy[i] = check.Why;
            }
        Canvas.Problems = problems;
        var parts = new List<string>();
        if (refused > 0) parts.Add($"{refused:N0} can't go on {_surface!.Title}");
        if (waiting > 0) parts.Add(_surface!.Platform ? $"{waiting:N0} off the foundation" : $"{waiting:N0} on tiles they can't stand on");
        if (parts.Count > 0) EntitiesText.ToolTip = first;
        return parts.Count == 0 ? "" : " · " + string.Join(", ", parts);
    }
}
