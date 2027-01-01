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
            ShowScene(scene, _history?.Blueprint ?? _blueprint);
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

    /// <summary>Counts the edits that laid or took tiles: what was read from the tiles stays good until it moves.</summary>
    private int _tileVersion;

    private (Format.Blueprint? Blueprint, int Version, Prototypes? Prototypes) _tilesReadFor;

    /// <summary>The tiles' names and masks, read again only when the tiles may have changed (step 5b: 11 ms on a 19,000-tile platform).</summary>
    private void ReadTileMasksIfStale(Format.Blueprint blueprint)
    {
        var key = (blueprint, _tileVersion, _prototypes);
        if (_tilesReadFor == key) return;
        ReadTileMasks(blueprint);
        _tilesReadFor = key;
        _looseFor = default;
        _surfaceChecks.Clear();
    }

    private void ReadTileMasks(Format.Blueprint blueprint)
    {
        ReadTileNames(blueprint);
        _tileMasks = [];
        if (_prototypes is null) return;
        foreach (var t in blueprint.Tiles)
            if (_prototypes.TileMask(t.Name) is { } mask) _tileMasks[(t.X, t.Y)] = mask;
    }

    /// <summary>
    /// Whether a building can go where it stands: other buildings in the way, then the surface's rules.
    /// With <paramref name="replace"/> (placed by hand), a building of the same fast-replace group on the
    /// same spot isn't in the way: the new one replaces it, as in the game (<see cref="ReplaceTarget"/>).
    /// With <paramref name="clear"/> (the game's super-forced build, Ctrl+Shift+click), what's in the way
    /// isn't either: it is removed, but only where the building could go once it is (every rule of the
    /// surface holds) and only if all of it can be removed (not the hub), as the game does (checked in the
    /// game, 2026-12-19: a thruster on Nauvis or a chest on a platform is refused, and what's under it stays).
    /// </summary>
    private PlacementCheck CheckPlacement(EntityInfo info, BlueprintEntity entity, bool replace = false, bool clear = false)
    {
        // By hand, a signal goes only on a spot the rules allow and a stop only beside straight track (m5-plan C3, C5).
        if (replace && TakesTrackFacing(info) && TrackRefusal(info, entity) is { } offTrack) return new(Verdict.Refused, offTrack);
        var mask = info.Rules?.Mask;
        var blueprint = _history?.Blueprint;
        bool InTheWay(int i)
        {
            if (mask is not { } own || blueprint is null || i >= blueprint.Entities.Count) return true;
            var there = blueprint.Entities[i];
            if (info.Type == "gate" && GateCrosses(entity, there)) return false; // a gate goes across straight track (m5-plan §3.3)
            // Rails never block a signal: their masks share floor, item and rail, and a spot at a crossing lies inside the
            // other piece's box, yet the game allows it (m5-plan C3); the spot rules stand in for the mask.
            if (info.Type is "rail-signal" or "rail-chain-signal" && RailPieceOf(there) is not null) return false;
            // A ramp: track of either layer inside its box is in the way, but the pieces joined at its two ends (D3).
            if (info.Type == "rail-ramp" && RailPieceOf(there) is { } crossed && RailPieceOf(entity) is { } ramp && _prototypes!.Find(there.Name) is { } crossedInfo)
            {
                var rampEnds = Rails.Ends(ramp);
                if (Rails.Ends(crossed).Any(e => rampEnds.Any(r => r.SamePlace(e)))) return false;
                var foot = FootprintOf(info, entity);
                if (!Rails.CollisionHits(crossed, crossedInfo.CollisionBox, foot.Left, foot.Top, foot.Right, foot.Bottom)) return false;
            }
            // Track's box lies turned along the piece (a curve's along its chord), so its upright footprint says too much.
            if (RailPieceOf(there) is { } piece && Rails.ShapeOf(info.Type) is null && _prototypes!.Find(there.Name) is { } railInfo)
            {
                var foot = FootprintOf(info, entity);
                if (!Rails.CollisionHits(piece, railInfo.CollisionBox, foot.Left, foot.Top, foot.Right, foot.Bottom)) return false;
            }
            return _prototypes!.Find(there.Name)?.Rules?.Mask is not { } other || own.Collides(other);
        }
        if (Canvas.Scene?.OverlapsAll(FootprintOf(info, entity), InTheWay) is { Count: > 0 } hits)
        {
            if (replace && ReplaceTarget(info, entity, InTheWay) is int old) return CheckSurface(info, entity) with { Replaces = old };
            if (!clear || blueprint is null) return new(Verdict.Refused, "Something is in the way: Ctrl+Shift+click removes it, as the game's super-forced build does.");
            foreach (int i in hits)
                if (i >= blueprint.Entities.Count || _prototypes!.Find(blueprint.Entities[i].Name) is not { MiningTime: not null })
                    return new(Verdict.Refused, $"{(i < blueprint.Entities.Count ? blueprint.Entities[i].Name : "Something")} is in the way, and it can't be removed.");
            var check = CheckSurface(info, entity);
            return check.Verdict == Verdict.Refused ? check : check with { Clears = hits };
        }
        return CheckSurface(info, entity);
    }

    /// <summary>
    /// The building a building placed by hand replaces, as the game's fast replace does (checked in the game,
    /// 2026-12-19: a gate on a wall, an iron chest on a wooden one, a fast belt on a belt): the only one in
    /// the way, of the same <c>fast_replaceable_group</c>, on the same footprint, and not the same building
    /// facing the same way at the same quality (that one stays, and nothing is placed); one of another quality is
    /// replaced, as the game upgrades it. Null when there is none.
    /// </summary>
    /// <summary>
    /// Whether a gate stands across a piece of track, as the game allows (the probe, m5-plan §3.3; the session's case 14:
    /// gates facing north across track running east): straight track along the grid, the gate facing the other way.
    /// Along the track, or on a curve or a diagonal, the game refuses it.
    /// </summary>
    private bool GateCrosses(BlueprintEntity gate, BlueprintEntity rail) =>
        RailPieceOf(rail) is { Shape: RailShape.Straight, Elevated: false, Direction: 0 or 4 } piece && gate.Direction % 8 != piece.Direction;

    private int? ReplaceTarget(EntityInfo info, BlueprintEntity entity, Func<int, bool> inTheWay)
    {
        if (info.FastReplace is not { } group || _history is null || Canvas.Scene is not { } scene) return null;
        var box = FootprintOf(info, entity);
        var hits = scene.OverlapsAll(box, inTheWay);
        if (hits.Count != 1 || hits[0] >= _history.Blueprint.Entities.Count) return null;
        var old = _history.Blueprint.Entities[hits[0]];
        if (_prototypes!.Find(old.Name) is not { } oldInfo || oldInfo.FastReplace != group) return null;
        var oldBox = FootprintOf(oldInfo, old);
        if (Math.Abs(oldBox.X - box.X) > 1e-6 || Math.Abs(oldBox.Y - box.Y) > 1e-6
            || Math.Abs(oldBox.Width - box.Width) > 1e-6 || Math.Abs(oldBox.Height - box.Height) > 1e-6) return null;
        if (old.Name == entity.Name && old.Direction == entity.Direction && old.Quality == entity.Quality) return null;
        return hits[0];
    }

    private PlacementCheck CheckSurface(EntityInfo info, BlueprintEntity entity) =>
        _surface is null || _prototypes is null
            ? PlacementCheck.Allowed
            : Placement.Check(info, entity.X, entity.Y, entity.Direction, _surface, TileMaskAt, _prototypes.Layers,
                FoundationTile is { } f ? _prototypes.TileMask(f) : null);

    /// <summary>The tile force build lays where foundation is missing: platform foundation on a platform; none on a planet.</summary>
    private string? FoundationTile => _surface?.Platform == true && _prototypes?.TileMask("space-platform-foundation") is not null
        ? "space-platform-foundation" : null;

    private HashSet<(int X, int Y)> _looseTiles = [];

    private const string LooseWhy = "This foundation isn't joined to the hub's: the game takes it as a ghost but builds it only once it joins the platform.";

    /// <summary>
    /// On a platform with a hub, the foundation not joined to the hub's (side by side, cell to
    /// cell): the game takes it, as a ghost, but builds it only once it joins the platform
    /// (checked by the user, 2026-12-19). Without a hub (a part of a ship) nothing is checked.
    /// </summary>
    private (Format.Blueprint? Blueprint, int Version, Surface? Surface, string Hubs) _looseFor;

    /// <summary>As <see cref="LooseFoundation"/>, walked again only when the tiles, the surface or a hub moved.</summary>
    private HashSet<(int X, int Y)> LooseFoundationIfStale(Format.Blueprint blueprint)
    {
        var hubs = new System.Text.StringBuilder();
        if (_prototypes is not null)
            foreach (var e in blueprint.Entities)
                if (_prototypes.Find(e.Name) is { Type: "space-platform-hub" }) hubs.Append(e.X).Append(',').Append(e.Y).Append(',').Append(e.Direction).Append(';');
        var key = (blueprint, _tileVersion, _surface, hubs.ToString());
        if (_looseFor == key) return _looseTiles;
        LooseFoundation(blueprint);
        _looseFor = key;
        return _looseTiles;
    }

    private HashSet<(int X, int Y)> LooseFoundation(Format.Blueprint blueprint)
    {
        _looseTiles = [];
        if (_surface?.Platform != true || _prototypes is null || _tileNames.Count == 0) return _looseTiles;
        var start = new List<(int X, int Y)>();
        foreach (var e in blueprint.Entities)
            if (_prototypes.Find(e.Name) is { Type: "space-platform-hub" } hub)
            {
                var box = Placement.Turn(hub.CollisionBox, SpriteReader.Direction4(e.Direction));
                start.AddRange(Placement.TilesTouching(e.X + box.Left, e.Y + box.Top, e.X + box.Right, e.Y + box.Bottom).Where(_tileNames.ContainsKey));
            }
        if (start.Count == 0) return _looseTiles;
        var joined = new HashSet<(int X, int Y)>(start);
        var queue = new Queue<(int X, int Y)>(start);
        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            foreach (var next in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                if (_tileNames.ContainsKey(next) && joined.Add(next)) queue.Enqueue(next);
        }
        foreach (var cell in _tileNames.Keys)
            if (!joined.Contains(cell)) _looseTiles.Add(cell);
        return _looseTiles;
    }

    /// <summary>Why each placed building the game wouldn't build as it stands, by its index: shown when the mouse is over it.</summary>
    private Dictionary<int, string> _problemWhy = [];
    private int _hoverProblem = -1;

    /// <summary>With an empty hand, says why the building under the mouse is tinted, as the game says next to the cursor.</summary>
    private void ShowProblemUnder(Point world)
    {
        if (Canvas.Panning) return; // no message for what only passes under the cursor
        int index = !HandFull && Canvas.Scene is { } scene ? scene.ItemAt(world) : -1;
        if (!_problemWhy.ContainsKey(index)) index = -1;
        // A loose foundation cell, when no building there has a reason of its own.
        if (index < 0 && !HandFull && _looseTiles.Contains(((int)Math.Floor(world.X), (int)Math.Floor(world.Y)))) index = int.MaxValue;
        if (index == _hoverProblem) return;
        _hoverProblem = index;
        if (index == int.MaxValue) Message(LooseWhy);
        else if (index >= 0) Message(_problemWhy[index]);
    }

    /// <summary>Tints the placed buildings the game wouldn't build as they stand, and says how many there are.</summary>
    /// <summary>
    /// Each building's last surface check, by its JSON, with what it was checked at: good while the tiles and the surface
    /// stay (cleared when they change) and the building keeps its name, place and direction.
    /// </summary>
    private readonly Dictionary<System.Text.Json.Nodes.JsonObject, (string Name, double X, double Y, int Direction, Surface? Surface, PlacementCheck Check)> _surfaceChecks =
        new(ReferenceEqualityComparer.Instance);

    private PlacementCheck CheckSurfaceCached(EntityInfo info, BlueprintEntity e)
    {
        if (_surfaceChecks.TryGetValue(e.Json, out var c) && c.Name == e.Name && c.X == e.X && c.Y == e.Y && c.Direction == e.Direction
            && ReferenceEquals(c.Surface, _surface))
            return c.Check;
        var check = CheckSurface(info, e);
        _surfaceChecks[e.Json] = (e.Name, e.X, e.Y, e.Direction, _surface, check);
        return check;
    }

    private string CheckPlaced(Format.Blueprint blueprint, Scene scene)
    {
        ReadTileMasksIfStale(blueprint);
        if (_surfaceChecks.Count > 2 * blueprint.Entities.Count + 1000) _surfaceChecks.Clear(); // removed buildings' entries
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
                var check = CheckSurfaceCached(info, e);
                if (check.Verdict == Verdict.Allowed) continue;
                ref readonly var it = ref scene.Items[i];
                problems.Add((new Rect(it.X, it.Y, it.W, it.H), check.Verdict == Verdict.Refused));
                if (check.Verdict == Verdict.Refused) refused++; else waiting++;
                first ??= check.Why;
                if (check.Why is not null) _problemWhy[i] = check.Why;
            }
        var loose = LooseFoundationIfStale(blueprint);
        foreach (var (x, y) in loose) problems.Add((new Rect(x, y, 1, 1), false));
        Canvas.Problems = problems;
        var parts = new List<string>();
        if (refused > 0) parts.Add($"{refused:N0} can't go on {_surface!.Title}");
        if (waiting > 0) parts.Add(_surface!.Platform ? $"{waiting:N0} off the foundation" : $"{waiting:N0} on tiles they can't stand on");
        if (loose.Count > 0)
        {
            parts.Add($"{loose.Count:N0} foundation not joined to the hub");
            first ??= LooseWhy;
        }
        if (parts.Count > 0) EntitiesText.ToolTip = first;
        return parts.Count == 0 ? "" : " · " + string.Join(", ", parts);
    }
}
