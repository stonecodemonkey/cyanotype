using System.Windows;
using System.Windows.Media;
using Blueprint.GameData;

namespace Blueprint.Render;

/// <summary>One entity, ready to draw. All positions are in world tiles.</summary>
public struct SceneItem
{
    /// <summary>The entity's position (its centre, as the blueprint gives it).</summary>
    public double PosX, PosY;
    /// <summary>The collision box (left, top, width, height).</summary>
    public double X, Y, W, H;
    /// <summary>The icon's square: its left, top and side.</summary>
    public double IconX, IconY, IconSize;
    /// <summary>Everything drawn for the entity: footprint, icon and sprites.</summary>
    public Rect Bounds;
    public int Style;
    public IconLayer? Icon;
    /// <summary>The sprite layers for the entity's direction, or null to draw its icon.</summary>
    public IReadOnlyList<SpriteLayer>? Sprites;
    /// <summary>The quality's icon, or null for normal quality.</summary>
    public IconLayer? QualityIcon;
    /// <summary>The entity's name isn't in the prototypes (a mod that isn't installed).</summary>
    public bool Unknown;

    /// <summary>For a building that turns but is drawn as its icon: its direction (0 to 15) plus one, for an arrow; else 0.</summary>
    public int Facing;

    /// <summary>The selection box, in world tiles: what the cursor picks it by (bigger than a small pole's collision box).</summary>
    public Rect Select;

    /// <summary>
    /// How far <see cref="Select"/> is turned about its centre, in degrees clockwise: track's selection box lies
    /// along the piece (across it at its middle, as the game draws it); 0 for every other building.
    /// </summary>
    public double SelectAngle;

    /// <summary>What alt mode shows on it (<see cref="AltMarks"/>), or null for nothing.</summary>
    public AltMark[]? Alt;

    /// <summary>A piece of track: drawn by <see cref="Scene.RailLines"/> where sprites are not, instead of a footprint and an icon.</summary>
    public bool Rail;

    /// <summary>
    /// A locomotive or wagon: where sprites are not drawn, its <see cref="Minimap"/> picture stands for it, turned to
    /// <see cref="SelectAngle"/> (m5-plan §5 B3).
    /// </summary>
    public bool Vehicle;

    /// <summary>Its <c>selection_priority</c>: where selection boxes overlap, the higher wins (elevated track 55, ground 45).</summary>
    public int Priority;

    /// <summary>A vehicle's <c>minimap_representation</c>, or null.</summary>
    public SpriteLayer? Minimap;

    /// <summary>A vehicle's collision box turned with it, the footprint drawn for it; null for a building.</summary>
    public Point[]? Outline;
}

/// <summary>A layer of merged squares in one colour (a blueprint's tiles).</summary>
/// <param name="Art">The tile's art, drawn instead of Fill where sprites are drawn; null for none.</param>
/// <param name="Under">Edge pieces drawn under all tiles where sprites are drawn (the platform's underside), top down.</param>
/// <param name="Over">Edge pieces drawn over the tiles (holes closed on all sides).</param>
/// <param name="Runs">The squares themselves, a row's neighbours merged; null when only the shape is known.</param>
public sealed record TileShape(Brush Fill, Geometry Geometry, TileArt? Art = null,
    IReadOnlyList<EdgeDraw>? Under = null, IReadOnlyList<EdgeDraw>? Over = null, IReadOnlyList<Rect>? Runs = null)
{
    /// <summary>The part of the shape that reaches into <paramref name="view"/>; null for none.</summary>
    public Geometry? Within(Rect view)
    {
        if (Runs is null) return Geometry;
        var near = Runs.Where(r => r.IntersectsWith(view)).ToList();
        if (near.Count == 0) return null;
        var geometry = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var ctx = geometry.Open())
            foreach (var run in near) Scene.AddRect(ctx, Rect.Intersect(run, new Rect(Math.Floor(view.X), Math.Floor(view.Y), Math.Ceiling(view.Width) + 1, Math.Ceiling(view.Height) + 1)));
        geometry.Freeze();
        return geometry;
    }

    /// <summary>The tiles and their edges, in world tiles.</summary>
    public Rect Bounds
    {
        get
        {
            var bounds = Geometry.Bounds;
            foreach (var edge in Under ?? []) bounds.Union(edge.Rect);
            foreach (var edge in Over ?? []) bounds.Union(edge.Rect);
            return bounds;
        }
    }
}

/// <summary>One edge piece and where it lands, in world tiles.</summary>
public sealed record EdgeDraw(Rect Rect, SpriteLayer Layer);

/// <summary>All wires of one colour, and their shadows, in world tiles.</summary>
/// <param name="Spans">Each wire's ends, with the box it and its shadow hang in.</param>
public sealed record WireShape(WireColor Color, Geometry Wires, Geometry Shadows, IReadOnlyList<(Rect Box, WirePoint From, WirePoint To)> Spans)
{
    /// <summary>The same with only the wires that may reach into <paramref name="view"/>.</summary>
    public WireShape Within(Rect view)
    {
        var (lines, shadows) = Shapes(Spans.Where(s => s.Box.IntersectsWith(view)).Select(s => (s.From, s.To)));
        return this with { Wires = lines, Shadows = shadows };
    }

    internal static (Geometry Wires, Geometry Shadows) Shapes(IEnumerable<(WirePoint From, WirePoint To)> wires)
    {
        var lines = new StreamGeometry();
        var shadows = new StreamGeometry();
        using (var ctx = lines.Open())
        using (var sctx = shadows.Open())
            foreach (var (from, to) in wires) Scene.AddWire(ctx, sctx, from, to);
        lines.Freeze();
        shadows.Freeze();
        return (lines, shadows);
    }
}

public enum WireColor { Copper, Red, Green }

/// <summary>
/// The entities of one blueprint, laid out for drawing, with a spatial grid so a frame
/// visits only the cells in view.
/// </summary>
public sealed class Scene
{
    public const int CellSize = 32;

    private readonly int _cellsX, _cellsY, _originCellX, _originCellY;
    private readonly int[] _cellStart; // index into _cellItems where each cell starts (CSR layout)
    private readonly int[] _cellItems;
    private readonly double _maxReach; // how far an item's bounds reach past the cell of its centre
    private CellShapes[]?[]? _allShapes, _iconShapes;

    public Scene(SceneItem[] items, IReadOnlyList<TileShape>? tiles = null, IReadOnlyList<WireShape>? wires = null)
    {
        Items = items;
        Tiles = tiles ?? [];
        Wires = wires ?? [];
        if (items.Length == 0)
        {
            Rect tileBounds = Rect.Empty;
            foreach (var tile in Tiles) tileBounds.Union(tile.Bounds);
            Bounds = tileBounds;
            _cellStart = [0, 0];
            _cellItems = [];
            _cellsX = _cellsY = 1;
            return;
        }

        Rect bounds = Rect.Empty;
        foreach (ref readonly var it in items.AsSpan())
        {
            bounds.Union(it.Bounds);
            double cx = it.X + it.W / 2, cy = it.Y + it.H / 2;
            _maxReach = Math.Max(_maxReach, Math.Max(
                Math.Max(cx - it.Bounds.Left, it.Bounds.Right - cx),
                Math.Max(cy - it.Bounds.Top, it.Bounds.Bottom - cy)));
        }
        foreach (var tile in Tiles) bounds.Union(tile.Bounds);
        Bounds = bounds;

        _originCellX = (int)Math.Floor(bounds.Left / CellSize);
        _originCellY = (int)Math.Floor(bounds.Top / CellSize);
        _cellsX = (int)Math.Floor(bounds.Right / CellSize) - _originCellX + 1;
        _cellsY = (int)Math.Floor(bounds.Bottom / CellSize) - _originCellY + 1;

        // Each item goes in the cell of its footprint's centre; a query widens the view by the furthest reach.
        var cellOf = new int[items.Length];
        _cellStart = new int[_cellsX * _cellsY + 1];
        for (int i = 0; i < items.Length; i++)
        {
            ref readonly var it = ref items[i];
            int cx = (int)Math.Floor((it.X + it.W / 2) / CellSize) - _originCellX;
            int cy = (int)Math.Floor((it.Y + it.H / 2) / CellSize) - _originCellY;
            cellOf[i] = cy * _cellsX + cx;
            _cellStart[cellOf[i] + 1]++;
        }
        for (int c = 0; c < _cellsX * _cellsY; c++) _cellStart[c + 1] += _cellStart[c];
        _cellItems = new int[items.Length];
        var fill = (int[])_cellStart.Clone();
        for (int i = 0; i < items.Length; i++) _cellItems[fill[cellOf[i]]++] = i;
    }

    public SceneItem[] Items { get; }

    /// <summary>The belt-like buildings by tile (belts, undergrounds, splitters), for working out belt shapes.</summary>
    /// <summary>Poles' pictures by their copper wires, by entity number (<see cref="PoleFacing"/>).</summary>
    public IReadOnlyDictionary<int, int> PoleFacings { get; private init; } = new Dictionary<int, int>();

    public IReadOnlyDictionary<(int X, int Y), Conveyor> Conveyors { get; private init; } = new Dictionary<(int X, int Y), Conveyor>();

    /// <summary>
    /// Every open fluid connection in the blueprint: the tile it is on, the way it points (0 to 3), and
    /// a category it joins by (one entry per category).
    /// </summary>
    public IReadOnlySet<(int X, int Y, int Way, string Category)> Ports { get; private init; } = new HashSet<(int X, int Y, int Way, string Category)>();

    /// <summary>The pipes by tile (pipes and infinity pipes), for working out pipe shapes.</summary>
    public IReadOnlyDictionary<(int X, int Y), PipeAt> Pipes { get; private init; } = new Dictionary<(int X, int Y), PipeAt>();

    /// <summary>Fusion reactors' connections to their neighbours, for working out their ends (<see cref="ReactorLinks"/>).</summary>
    public IReadOnlyDictionary<(long X, long Y, int Way), ReactorLinks.Link> ReactorEnds { get; private init; } = new Dictionary<(long X, long Y, int Way), ReactorLinks.Link>();

    private static void AddReactorEnds(Dictionary<(long X, long Y, int Way), ReactorLinks.Link> into, Format.BlueprintEntity e, Prototypes? prototypes)
    {
        if (prototypes?.Find(e.Name)?.Links is not { } links) return;
        foreach (var (key, link) in links.Placed(e.X, e.Y, e.Direction)) into[key] = link;
    }

    private Lazy<PipeNetworks> _networks = new(() => PipeNetworks.None);

    /// <summary>The pipe networks (docs/pipe-network.md), worked out the first time they are asked for.</summary>
    public PipeNetworks Networks => _networks.Value;

    /// <summary>Which tiles of a platform have foundation; null when the blueprint holds none, which says nothing about gaps.</summary>
    private static Func<int, int, bool>? FoundationOf(Format.Blueprint blueprint)
    {
        var tiles = new HashSet<(int X, int Y)>();
        bool any = false;
        foreach (var tile in blueprint.Tiles)
        {
            tiles.Add((tile.X, tile.Y));
            any |= tile.Name == "space-platform-foundation";
        }
        return any ? (x, y) => tiles.Contains((x, y)) : null;
    }

    /// <summary>The name of the picture a pipe is drawn with (<see cref="PipeShapes.Name"/>); null for anything else.</summary>
    internal string? PipeShape(Format.BlueprintEntity e, EntityInfo info) =>
        info.Pipe is null ? null : PipeShapeOf(e, info, Ports.Contains, (x, y) => Pipes.TryGetValue((x, y), out var p) ? p.Info : null);

    /// <summary>The walls and gates by tile, for working out their pictures.</summary>
    public IReadOnlyDictionary<(int X, int Y), WallAt> Walls { get; private init; } = new Dictionary<(int X, int Y), WallAt>();

    /// <summary>How many rail ends meet at each point (by half tile and layer): an end alone is open, and draws a rail ending.</summary>
    public IReadOnlyDictionary<(long X, long Y, bool Elevated), int> RailEnds { get; private init; } = new Dictionary<(long X, long Y, bool Elevated), int>();

    /// <summary>Every signal spot of the ground track, with its turn (<see cref="SignalArt.SpotTurns"/>): where a signal draws its plate.</summary>
    public IReadOnlyDictionary<(long X, long Y, int Direction), int> SignalSpots { get; private init; } = new Dictionary<(long X, long Y, int Direction), int>();

    /// <summary>Every piece of track's centre line, one shape: what is drawn zoomed out, as the game's map draws track.</summary>
    public Geometry? RailLines { get; private init; }

    /// <summary>
    /// Elevated track's centre lines, drawn zoomed out over the ground's in a lighter shade so the two layers can be told
    /// apart (D2: the designer's own choice; the game's map draws both alike). At the track's own position, as a map does.
    /// </summary>
    public Geometry? ElevatedRailLines { get; private init; }

    /// <summary>A piece's centre line, as a figure in <paramref name="ctx"/>; false when it has none.</summary>
    public static bool AddRailLine(StreamGeometryContext ctx, RailPiece piece)
    {
        if (Rails.CentreLine(piece) is not { } c) return false;
        ctx.BeginFigure(new Point(c[0].X, c[0].Y), isFilled: false, isClosed: false);
        ctx.BezierTo(new Point(c[1].X, c[1].Y), new Point(c[2].X, c[2].Y), new Point(c[3].X, c[3].Y), isStroked: true, isSmoothJoin: false);
        return true;
    }

    /// <summary>A rail entity's centre line as a frozen shape, or null when it isn't track.</summary>
    public static Geometry? RailLineOf(Format.BlueprintEntity e, Prototypes? prototypes)
    {
        if (RailOf(e, prototypes?.Find(e.Name)) is not { } piece) return null;
        var g = new StreamGeometry();
        bool any;
        using (var ctx = g.Open()) any = AddRailLine(ctx, piece);
        if (!any) return null;
        g.Freeze();
        return g;
    }

    /// <summary>The middle of a piece's centre line, and the track's heading there in degrees clockwise from north.</summary>
    public static (double X, double Y, double Angle)? RailMiddle(RailPiece piece)
    {
        if (Rails.CentreLine(piece) is not { } c) return null;
        double x = (c[0].X + 3 * c[1].X + 3 * c[2].X + c[3].X) / 8, y = (c[0].Y + 3 * c[1].Y + 3 * c[2].Y + c[3].Y) / 8;
        double tx = c[3].X + c[2].X - c[1].X - c[0].X, ty = c[3].Y + c[2].Y - c[1].Y - c[0].Y;
        return (x, y, Math.Atan2(tx, -ty) * 180 / Math.PI);
    }

    /// <summary>Whether a point is in a box turned <paramref name="angle"/> degrees clockwise about its centre.</summary>
    public static bool InBox(Rect box, double angle, Point p)
    {
        double cx = box.X + box.Width / 2, cy = box.Y + box.Height / 2;
        double dx = p.X - cx, dy = p.Y - cy;
        if (angle != 0)
        {
            double a = angle * Math.PI / 180, cos = Math.Cos(a), sin = Math.Sin(a);
            (dx, dy) = (dx * cos + dy * sin, -dx * sin + dy * cos);
        }
        return Math.Abs(dx) <= box.Width / 2 && Math.Abs(dy) <= box.Height / 2;
    }

    /// <summary>The upright box around a box turned <paramref name="angle"/> degrees about its centre.</summary>
    public static Rect TurnedBounds(Rect box, double angle)
    {
        if (angle == 0) return box;
        double a = angle * Math.PI / 180, cos = Math.Abs(Math.Cos(a)), sin = Math.Abs(Math.Sin(a));
        double w = box.Width * cos + box.Height * sin, h = box.Width * sin + box.Height * cos;
        return new Rect(box.X + box.Width / 2 - w / 2, box.Y + box.Height / 2 - h / 2, w, h);
    }

    private static (long, long, bool) RailKey(RailEnd end) => ((long)Math.Round(end.X * 2), (long)Math.Round(end.Y * 2), end.Elevated);

    /// <summary>A rail piece for an entity, when it is one of the game's 2.0 rails.</summary>
    private static RailPiece? RailOf(Format.BlueprintEntity e, EntityInfo? info) =>
        info is not null && Rails.ShapeOf(info.Type) is { } s ? new RailPiece(s.Shape, s.Elevated, e.Direction, e.X, e.Y) : null;

    private static void AddRailEnds(Dictionary<(long, long, bool), int> into, Format.BlueprintEntity e, Prototypes? prototypes)
    {
        if (RailOf(e, prototypes?.Find(e.Name)) is not { } piece) return;
        foreach (var end in Rails.Ends(piece)) into[RailKey(end)] = into.GetValueOrDefault(RailKey(end)) + 1;
    }

    /// <summary>
    /// A rail piece's picture (<see cref="RailArt"/>): its parts in their render layers, and a rail ending at each end no
    /// other piece meets. <paramref name="railEnds"/> counts the ends at a point (this piece's own included); null draws no endings.
    /// </summary>
    private static List<SpriteLayer>? RailSprites(Format.BlueprintEntity e, EntityInfo info, Func<RailEnd, int>? railEnds)
    {
        if (info.Rail is not { } art || RailOf(e, info) is not { } piece || art.Picture(e.Direction, e.X, e.Y) is not { } picture) return null;
        var layers = new List<SpriteLayer>(picture);
        if (piece.Elevated || piece.Shape == RailShape.Ramp)
        {
            // fences (D2, fitted to the game's shots): railings on curves and half-diagonals; on a straight, a section where
            // its back end joins another piece
            if (piece.Shape != RailShape.Straight) { if (art.Railings(e.Direction) is { } railings) layers.AddRange(railings); }
            else if (railEnds is not null && art.Section(e.Direction) is { } section
                && Rails.Ends(piece).FirstOrDefault(end => end.Direction == (e.Direction + 8) % 16) is var backEnd && railEnds(backEnd) > 1)
                layers.AddRange(section);
        }
        if (piece.Shape == RailShape.Ramp && e.Direction is 4 or 12) layers = SliceRamp(layers);
        if (railEnds is not null)
            foreach (var end in Rails.Ends(piece))
                if (railEnds(end) <= 1 && art.Ending(end.Direction) is { } ending)
                    foreach (var l in ending) layers.Add(l with { ShiftX = l.ShiftX + end.X - e.X, ShiftY = l.ShiftY + end.Y - e.Y });
        return layers;
    }

    /// <summary>How tall each strip of a sliced ramp is, in tiles, and where it sorts from its own middle.</summary>
    public static double RampStrip { get; set; } = 0.5;
    public static double RampStripSort { get; set; }

    /// <summary>
    /// An east or west ramp's picture in the object layer, cut across into strips, each sorted at its own row
    /// (<c>slice_origin</c>, undocumented; fitted to the game's shots of trains on a ramp, D8 step 5): its front draws
    /// over a train on it, its back under.
    /// </summary>
    private static List<SpriteLayer> SliceRamp(List<SpriteLayer> layers)
    {
        var result = new List<SpriteLayer>(layers.Count + 32);
        foreach (var l in layers)
        {
            if (l.Layer != RenderLayers.Object || l.Shadow || l.Angle != 0 || l.Scale <= 0) { result.Add(l); continue; }
            double tilesPerPixel = l.Scale * l.Stretch / SpriteLayer.PixelsPerTile;
            int step = Math.Max(1, (int)Math.Round(RampStrip / tilesPerPixel));
            double top = l.ShiftY - l.TilesHigh / 2;
            for (int r0 = 0; r0 < l.Height; r0 += step)
            {
                int r1 = Math.Min(l.Height, r0 + step);
                double middle = top + (r0 + r1) / 2.0 * tilesPerPixel;
                result.Add(l with { Y = l.Y + r0, Height = r1 - r0, ShiftY = middle, SortY = middle + RampStripSort });
            }
        }
        return result;
    }

    /// <summary>The blueprint's tiles, one merged shape per colour, drawn under everything.</summary>
    public IReadOnlyList<TileShape> Tiles { get; }

    public IReadOnlyList<WireShape> Wires { get; }

    /// <summary>Everything drawn, in world tiles.</summary>
    public Rect Bounds { get; }

    public int UnknownCount => Items.Count(i => i.Unknown);

    /// <summary>Adds to <paramref name="result"/> the index of every item whose drawing may touch <paramref name="view"/>.</summary>
    public void Query(Rect view, List<int> result)
    {
        if (Items.Length == 0 || view.IsEmpty) return;
        var (x0, y0, x1, y1) = CellRange(view);
        for (int cy = y0; cy <= y1; cy++)
        {
            for (int cx = x0; cx <= x1; cx++)
            {
                int cell = cy * _cellsX + cx;
                for (int k = _cellStart[cell]; k < _cellStart[cell + 1]; k++)
                {
                    int i = _cellItems[k];
                    if (Items[i].Bounds.IntersectsWith(view)) result.Add(i);
                }
            }
        }
    }

    /// <summary>Adds the index of every cell that may hold something in <paramref name="view"/>.</summary>
    public void CellsInView(Rect view, List<int> result)
    {
        if (Items.Length == 0 || view.IsEmpty) return;
        var (x0, y0, x1, y1) = CellRange(view);
        for (int cy = y0; cy <= y1; cy++)
            for (int cx = x0; cx <= x1; cx++)
                if (_cellStart[cy * _cellsX + cx + 1] > _cellStart[cy * _cellsX + cx])
                    result.Add(cy * _cellsX + cx);
    }

    private (int, int, int, int) CellRange(Rect view) => (
        Math.Max(0, (int)Math.Floor((view.Left - _maxReach) / CellSize) - _originCellX),
        Math.Max(0, (int)Math.Floor((view.Top - _maxReach) / CellSize) - _originCellY),
        Math.Min(_cellsX - 1, (int)Math.Floor((view.Right + _maxReach) / CellSize) - _originCellX),
        Math.Min(_cellsY - 1, (int)Math.Floor((view.Bottom + _maxReach) / CellSize) - _originCellY));

    public int CountIn(int cell) => _cellStart[cell + 1] - _cellStart[cell];

    /// <summary>One cell's footprints in one style, as a single frozen shape in world tiles.</summary>
    public readonly record struct CellShapes(int Style, Geometry Geometry);

    /// <summary>
    /// A cell's footprints merged into one shape per style, built the first time it is asked for.
    /// WPF's cost is per draw, not per rectangle. With <paramref name="iconsOnly"/>, only the
    /// entities without sprites (those drawn as icons, which keep their footprint at every zoom).
    /// </summary>
    public CellShapes[] ShapesOf(int cell, bool iconsOnly)
    {
        ref var cache = ref iconsOnly ? ref _iconShapes : ref _allShapes;
        cache ??= new CellShapes[]?[_cellsX * _cellsY];
        if (cache[cell] is { } built) return built;

        var byStyle = new Dictionary<int, (StreamGeometry Geometry, StreamGeometryContext Context)>();
        for (int k = _cellStart[cell]; k < _cellStart[cell + 1]; k++)
        {
            ref readonly var it = ref Items[_cellItems[k]];
            if (iconsOnly && it.Sprites is not null) continue;
            if (!iconsOnly && it.Rail) continue; // track is drawn as its centre line (RailLines)
            if (!byStyle.TryGetValue(it.Style, out var entry))
            {
                var geometry = new StreamGeometry { FillRule = FillRule.Nonzero };
                byStyle[it.Style] = entry = (geometry, geometry.Open());
            }
            if (it.Outline is { } outline)
            {
                entry.Context.BeginFigure(outline[0], isFilled: true, isClosed: true);
                entry.Context.PolyLineTo(outline[1..], isStroked: false, isSmoothJoin: false);
            }
            else AddRect(entry.Context, new Rect(it.X, it.Y, it.W, it.H));
        }
        var shapes = new CellShapes[byStyle.Count];
        int n = 0;
        foreach (var (style, (geometry, context)) in byStyle)
        {
            context.Close();
            geometry.Freeze();
            shapes[n++] = new CellShapes(style, geometry);
        }
        return cache[cell] = shapes;
    }

    internal static void AddRect(StreamGeometryContext ctx, Rect r)
    {
        ctx.BeginFigure(r.TopLeft, isFilled: true, isClosed: true);
        ctx.PolyLineTo([r.TopRight, r.BottomRight, r.BottomLeft], isStroked: false, isSmoothJoin: false);
    }

    /// <summary>
    /// Lays out a blueprint for drawing; without prototypes every entity is unknown.
    /// <paramref name="tiles"/>: the tile shapes of an earlier scene of the same blueprint, when
    /// an edit left its tiles alone (they are most of the cost: 34 of 43 ms on a 19,000-tile platform).
    /// </summary>
    /// <param name="platform">Draw it as on a space platform (or not); null works it out from the blueprint.</param>
    /// <summary>Dev (step 5b timing): called with a stage's name as each stage of <see cref="Build"/> ends.</summary>
    public static Action<string>? Mark { get; set; }

    public static Scene Build(Format.Blueprint blueprint, Prototypes? prototypes, IReadOnlyList<TileShape>? tiles = null, bool? platform = null)
    {
        var entities = blueprint.Entities;
        var items = new SceneItem[entities.Count];
        bool onPlatform = platform ?? IsPlatform(blueprint, prototypes);
        var circuitWired = CircuitWired(blueprint);
        var conveyors = new Dictionary<(int X, int Y), Conveyor>();
        for (int i = 0; i < entities.Count; i++) AddConveyor(conveyors, i, entities[i], prototypes);
        var at = Lookup(conveyors);
        var ports = new HashSet<(int X, int Y, int Way, string Category)>();
        var pipes = new Dictionary<(int X, int Y), PipeAt>();
        var walls = new Dictionary<(int X, int Y), WallAt>();
        var railEnds = new Dictionary<(long, long, bool), int>();
        var reactorEnds = new Dictionary<(long X, long Y, int Way), ReactorLinks.Link>();
        for (int i = 0; i < entities.Count; i++)
        {
            AddReactorEnds(reactorEnds, entities[i], prototypes);
            AddPorts(ports, entities[i], prototypes);
            AddPipe(pipes, i, entities[i], prototypes);
            AddWall(walls, i, entities[i], prototypes);
            AddRailEnds(railEnds, entities[i], prototypes);
        }
        Mark?.Invoke("maps");
        Func<RailEnd, int> railAt = end => railEnds.GetValueOrDefault(RailKey(end));
        // Vehicles turn their wheels to the track under them.
        TrainTrack? track = entities.Any(e => e.Orientation is not null)
            ? new TrainTrack(entities.Select(e => RailOf(e, prototypes?.Find(e.Name))).OfType<RailPiece>())
            : null;
        var below = track is null ? null : VehiclesBelow(entities);
        StreamGeometry? railLines = null, elevatedLines = null;
        if (railEnds.Count > 0)
        {
            railLines = new StreamGeometry();
            var raised = new StreamGeometry();
            bool anyRaised = false;
            using (var ctx = railLines.Open())
            using (var high = raised.Open())
                foreach (var e in entities)
                    if (RailOf(e, prototypes?.Find(e.Name)) is { } piece)
                        if (piece.Elevated) anyRaised |= AddRailLine(high, piece);
                        else AddRailLine(ctx, piece);
            railLines.Freeze();
            raised.Freeze();
            if (anyRaised) elevatedLines = raised;
        }
        var signalSpots = railEnds.Count > 0
            ? SignalArt.SpotTurns(entities.Select(e => RailOf(e, prototypes?.Find(e.Name))).OfType<RailPiece>())
            : new Dictionary<(long, long, int), int>();
        Func<double, double, int, int?> signalTurn = (x, y, d) => signalSpots.TryGetValue(SignalArt.SpotKey(x, y, d % 16, d >= 16), out int t) ? t : null;
        Func<int, int, EntityInfo?> pipeAt = (x, y) => pipes.TryGetValue((x, y), out var p) ? p.Info : null;
        Func<int, int, WallAt?> wallAt = (x, y) => walls.TryGetValue((x, y), out var w) ? w : null;
        Mark?.Invoke("rails");
        var facings = FacingsOf(blueprint, prototypes);
        Mark?.Invoke("facings");
        var straightAt = StraightAt(entities, prototypes);
        for (int i = 0; i < items.Length; i++)
            items[i] = Layout(entities[i], prototypes, onPlatform, circuitWired.Contains(entities[i].EntityNumber), at, ports.Contains, pipeAt, wallAt,
                facings.TryGetValue(entities[i].EntityNumber, out int picture) ? picture : null, railAt, track, signalTurn, straightAt, below,
                reactorEnds.GetValueOrDefault);
        Mark?.Invoke("layout");
        AddConnections(items, entities, prototypes, onPlatform);
        AddBeltReaders(items, entities, prototypes, circuitWired, at);
        Mark?.Invoke("connections");
        var wires = BuildWires(blueprint, items, prototypes, at, facings);
        Mark?.Invoke("wires");
        var builtTiles = tiles ?? BuildTiles(blueprint, prototypes);
        Mark?.Invoke("tiles");
        return new Scene(items, builtTiles, wires)
        {
            PoleFacings = facings,
            Conveyors = conveyors,
            Ports = ports,
            Pipes = pipes,
            ReactorEnds = reactorEnds,
            Walls = walls,
            RailEnds = railEnds,
            SignalSpots = signalSpots,
            RailLines = railLines,
            ElevatedRailLines = elevatedLines,
            _networks = new Lazy<PipeNetworks>(() => prototypes is null ? PipeNetworks.None
                : PipeNetworks.Build(entities, prototypes, onPlatform ? FoundationOf(blueprint) : null)),
        };
    }

    /// <summary>
    /// Each pole's picture by its copper wires (<see cref="PoleFacing"/>), by entity number; poles without copper wires
    /// keep their direction's.
    /// </summary>
    private static Dictionary<int, int> FacingsOf(Format.Blueprint blueprint, Prototypes? prototypes)
    {
        var result = new Dictionary<int, int>();
        if (prototypes is null || blueprint.Wires.Count == 0) return result;
        var poles = new Dictionary<int, Format.BlueprintEntity>();
        foreach (var e in blueprint.Entities)
            if (prototypes.Find(e.Name)?.Pole is not null) poles.TryAdd(e.EntityNumber, e);
        var others = new Dictionary<int, List<(double X, double Y)>>();
        var all = blueprint.Entities.GroupBy(e => e.EntityNumber).ToDictionary(g => g.Key, g => g.First());
        foreach (var w in blueprint.Wires)
        {
            if (w.Connector1 is not (5 or 6) || w.Connector2 is not (5 or 6)) continue; // copper only (a switch's sides are 5 and 6)
            if (!all.TryGetValue(w.Entity1, out var a) || !all.TryGetValue(w.Entity2, out var b)) continue;
            if (w.Connector1 == PoleWiring.Copper && poles.ContainsKey(a.EntityNumber))
                (others.TryGetValue(a.EntityNumber, out var la) ? la : others[a.EntityNumber] = []).Add((b.X, b.Y));
            if (w.Connector2 == PoleWiring.Copper && poles.ContainsKey(b.EntityNumber))
                (others.TryGetValue(b.EntityNumber, out var lb) ? lb : others[b.EntityNumber] = []).Add((a.X, a.Y));
        }
        foreach (var (number, list) in others)
            result[number] = PoleFacing.Of(poles[number].X, poles[number].Y, list);
        return result;
    }

    private static void AddWall(Dictionary<(int X, int Y), WallAt> into, int index, Format.BlueprintEntity e, Prototypes? prototypes)
    {
        if (prototypes?.Find(e.Name) is { } info && (info.Wall is not null || info.Gate is not null))
            into[((int)Math.Floor(e.X), (int)Math.Floor(e.Y))] = new WallAt(index, info, e.Direction);
    }

    /// <summary>
    /// Whether a wall or gate joins the one beside it a way (0 up to 3 left), as the game's <c>wall_neighbours</c>
    /// has it: walls of the same group join on every side, a gate only along its own line, to a wall or a gate.
    /// </summary>
    private static bool WallJoins(WallAt self, int way, WallAt? other)
    {
        if (other is not { } o) return false;
        if (self.Info.Gate is not null && GateArt.Upright(self.Direction) != (way % 2 == 0)) return false;
        if (o.Info.Gate is not null) return GateArt.Upright(o.Direction) == (way % 2 == 0);
        if (self.Info.Wall is { } a && o.Info.Wall is { } b) return a.MergeGroup == b.MergeGroup;
        return o.Info.Wall is not null;
    }

    /// <summary>
    /// A wall's or gate's pictures among its neighbours (see <see cref="WallArt"/> and <see cref="GateArt"/>):
    /// a wall's picture for the walls it joins, the filling where it is the top-left of a square of four,
    /// and a patch and a red light towards each gate it joins; a gate's picture for its line, and an upright
    /// gate's piece reaching down onto what it joins below.
    /// </summary>
    private static List<SpriteLayer>? WallSprites(Format.BlueprintEntity e, EntityInfo info, Func<int, int, WallAt?> walls,
        Func<double, double, bool, RailPiece?>? straightAt = null)
    {
        int x = (int)Math.Floor(e.X), y = (int)Math.Floor(e.Y);
        var self = new WallAt(-1, info, e.Direction);
        if (info.Gate is { } gate)
        {
            bool upright = GateArt.Upright(e.Direction);
            // Across straight track: the rail pictures, the half of the track it stands on picking left or right (m5-plan C6).
            if (straightAt?.Invoke(e.X, e.Y, upright) is { } across && (upright ? e.Y < across.Y : e.X < across.X) is var left
                && gate.OnRail[upright ? 1 : 0, left ? 0 : 1] is { } onRail)
            {
                var drawn = new List<SpriteLayer>();
                // the west or north half draws the base, once, centred on the track
                if (left && gate.RailBase[upright ? 1 : 0] is { } railBase)
                    foreach (var l in railBase)
                        drawn.Add(upright ? l with { ShiftY = l.ShiftY + across.Y - e.Y } : l with { ShiftX = l.ShiftX + across.X - e.X });
                drawn.AddRange(onRail);
                return drawn;
            }
            var layers = new List<SpriteLayer>(upright ? gate.Vertical : gate.Horizontal);
            if (upright && gate.WallPatch is { } patch && WallJoins(self, 2, walls(x, y + 1))) layers.AddRange(patch);
            return layers;
        }
        if (info.Wall is not { } wall) return null;
        int joins = 0, gates = 0;
        for (int way = 0; way < 4; way++)
        {
            var (sx, sy) = FluidPort.Step(way);
            var other = walls(x + sx, y + sy);
            if (!WallJoins(self, way, other)) continue;
            if (other!.Value.Info.Gate is not null) gates |= PipeShapes.Bit(way);
            else joins |= PipeShapes.Bit(way);
        }
        if (wall.Picture(joins, x, y) is not { } picture) return null;
        var result = new List<SpriteLayer>(picture);
        // The square's top-right wall draws the filling: on the top two walls, under the bottom two (the game's screenshots).
        const int LeftDown = PipeShapes.Left | PipeShapes.Down;
        if ((joins & LeftDown) == LeftDown && wall.Filling.Length > 0
            && walls(x - 1, y + 1) is { Info.Wall: { } corner } && corner.MergeGroup == wall.MergeGroup)
            foreach (var layer in wall.Filling[WallArt.Variation(x, y, wall.Filling.Length)])
                result.Add(layer with { ShiftX = layer.ShiftX - 0.5 });
        for (int way = 0; way < 4; way++)
        {
            if ((gates & PipeShapes.Bit(way)) == 0) continue;
            if (wall.GatePatch is { } patches) result.AddRange(patches[way]);
            if (wall.Light is { } lights) result.AddRange(lights[way]);
        }
        return result;
    }

    private static void AddPipe(Dictionary<(int X, int Y), PipeAt> into, int index, Format.BlueprintEntity e, Prototypes? prototypes)
    {
        if (prototypes?.Find(e.Name) is { Pipe: not null } info) into[((int)Math.Floor(e.X), (int)Math.Floor(e.Y))] = new PipeAt(index, info);
    }

    /// <summary>Whether a connection on a tile, pointing a way, is joined by an open connection there of a category it shares.</summary>
    private static bool Joins(Func<(int X, int Y, int Way, string Category), bool> has, int x, int y, int way, FluidPort port)
    {
        foreach (var category in port.JoinsBy)
            if (has((x, y, way, category))) return true;
        return false;
    }

    /// <summary>The ways a pipe on (<paramref name="x"/>, <paramref name="y"/>) joins its neighbours, as a <see cref="PipeShapes"/> mask.</summary>
    private static int PipeJoins(int x, int y, EntityInfo info, Func<(int X, int Y, int Way, string Category), bool> joined)
    {
        int joins = 0;
        foreach (var port in info.Ports ?? [])
        {
            var (_, _, way) = port.Place(0, false);
            var (sx, sy) = FluidPort.Step(way);
            if (Joins(joined, x + sx, y + sy, (way + 2) % 4, port)) joins |= PipeShapes.Bit(way);
        }
        return joins;
    }

    /// <summary>
    /// A pipe's picture among its neighbours: its shape from the ways it joins, and a straight piece's
    /// window from its tile and the pipes beside it along its line (see <see cref="PipeShapes.Window"/>).
    /// </summary>
    private static IReadOnlyList<SpriteLayer>? PipeSprites(Format.BlueprintEntity e, EntityInfo info,
        Func<(int X, int Y, int Way, string Category), bool> joined, Func<int, int, EntityInfo?> pipes)
    {
        string name = PipeShapeOf(e, info, joined, pipes);
        return info.Pipe![name] ?? info.Pipe[name.Replace("_window", "")]; // heat pipes have no windows
    }

    private static string PipeShapeOf(Format.BlueprintEntity e, EntityInfo info,
        Func<(int X, int Y, int Way, string Category), bool> joined, Func<int, int, EntityInfo?> pipes)
    {
        int x = (int)Math.Floor(e.X), y = (int)Math.Floor(e.Y);
        int joins = PipeJoins(x, y, info, joined);
        bool window = false;
        if (PipeShapes.IsStraight(joins))
        {
            var (dx, dy) = joins == (PipeShapes.Up | PipeShapes.Down) ? (0, 1) : (1, 0);
            window = PipeShapes.Window(x, y, Straight(x - dx, y - dy), Straight(x + dx, y + dy));
        }
        return PipeShapes.Name(joins, window);

        bool Straight(int px, int py) => pipes(px, py) is { } other && PipeJoins(px, py, other, joined) == joins;
    }

    private static Func<int, int, Conveyor?> Lookup(IReadOnlyDictionary<(int X, int Y), Conveyor> conveyors) =>
        (x, y) => conveyors.TryGetValue((x, y), out var c) ? c : null;

    /// <summary>Whether an underground is an exit (the game writes "type": "output"; an entrance "input").</summary>
    public static bool IsExit(Format.BlueprintEntity e) =>
        e.Json["type"] is System.Text.Json.Nodes.JsonValue t && t.TryGetValue(out string? s) && s == "output";

    private static void AddPorts(HashSet<(int X, int Y, int Way, string Category)> into, Format.BlueprintEntity e, Prototypes? prototypes)
    {
        if (prototypes?.Find(e.Name) is not { } info) return;
        foreach (var (x, y, way, port, open) in FluidPort.Placed(e, info, prototypes))
            if (open)
                foreach (var category in port.JoinsBy) into.Add((x, y, way, category));
    }

    /// <summary>
    /// The pipe ends and pipe stubs drawn at a building's fluid connections, as the game draws them on
    /// the tile just outside each: its pipe picture always, its cover where nothing there joins it
    /// (an open connection on that tile pointing back, to an open one here). <paramref name="joined"/> says
    /// whether an open connection of a category is on a tile pointing a way. Those drawn before the building's
    /// own pictures (<c>Under</c>), and after them (<c>Over</c>, <see cref="FluidPort.Over"/>). A pipe picture goes by
    /// the building's own place; a pipe end by its own tile's, so one north of the building's centre is under it and
    /// one south of it over, and only one level with it goes by that order (matched to the game's pictures of every
    /// fluid building each way and mirrored, 2026-12-29).
    /// </summary>
    private static (List<SpriteLayer> Under, List<SpriteLayer> Over) PortLayers(Format.BlueprintEntity e, EntityInfo info, Prototypes prototypes,
        Func<(int X, int Y, int Way, string Category), bool> joined)
    {
        List<SpriteLayer> under = [], over = [];
        HashSet<string>? shown = null;
        foreach (var (x, y, way, port, isOpen) in FluidPort.Placed(e, info, prototypes))
        {
            var (sx, sy) = FluidPort.Step(way);
            var picture = !isOpen ? null : e.Mirror && port.MirroredPicture is { } mirrored ? mirrored : port.Picture;
            bool open = !isOpen || !Joins(joined, x + sx, y + sy, (way + 2) % 4, port);
            // Pictures of the building this connection switches on, each once.
            if (isOpen && port.Shows is { } shows && !(port.ShowsWhenJoined && open))
                foreach (string name in shows)
                    if (info.Switched?.GetValueOrDefault(name) is { } art && (shown ??= new(StringComparer.Ordinal)).Add(name))
                    {
                        int dir = SpriteReader.Direction4(e.Direction);
                        (art.Under[dir] ? under : over).AddRange(art.Layers[dir]);
                    }
            // A reactor's patch, on the connection's own tile: joined or not.
            if ((open ? port.Unjoined : port.Joined) is { } patch)
            {
                double px = x + 0.5 - e.X, py = y + 0.5 - e.Y;
                foreach (var layer in patch) under.Add(layer with { ShiftX = layer.ShiftX + px, ShiftY = layer.ShiftY + py });
            }
            if (picture is null && (!open || port.Covers is null)) continue;
            // From the building's position to the centre of the tile outside the connection.
            double dx = x + sx + 0.5 - e.X, dy = y + sy + 0.5 - e.Y;
            var result = port.Over?[way] == true ? over : under;
            if (picture is not null)
                foreach (var layer in picture[way]) result.Add(layer with { ShiftX = layer.ShiftX + dx, ShiftY = layer.ShiftY + dy, Layer = port.Layer });
            if (open && port.Covers is { } covers)
                foreach (var layer in covers[way]) result.Add(layer with { ShiftX = layer.ShiftX + dx, ShiftY = layer.ShiftY + dy, SortY = dy, Layer = port.Layer });
        }
        return (under, over);
    }

    /// <summary>Notes a belt, underground or splitter on each tile it covers.</summary>
    private static void AddConveyor(Dictionary<(int X, int Y), Conveyor> into, int index, Format.BlueprintEntity e, Prototypes? prototypes)
    {
        if (prototypes?.Find(e.Name) is not { } info) return;
        ConveyorKind kind;
        switch (info.Type)
        {
            case "transport-belt": kind = ConveyorKind.Belt; break;
            case "underground-belt": kind = IsExit(e) ? ConveyorKind.UndergroundOut : ConveyorKind.UndergroundIn; break;
            case "splitter" or "lane-splitter": kind = ConveyorKind.Splitter; break;
            default: return;
        }
        var c = new Conveyor(index, kind, BeltShapes.Way(e.Direction));
        foreach (var tile in TilesUnder(e, info)) into[tile] = c;
    }

    /// <summary>The tiles a building covers.</summary>
    private static IEnumerable<(int X, int Y)> TilesUnder(Format.BlueprintEntity e, EntityInfo info)
    {
        Box box = Placement.Facing(info.CollisionBox, e.Direction);
        for (int x = (int)Math.Floor(e.X + box.Left + 0.01); x <= (int)Math.Floor(e.X + box.Right - 0.01); x++)
            for (int y = (int)Math.Floor(e.Y + box.Top + 0.01); y <= (int)Math.Floor(e.Y + box.Bottom - 0.01); y++)
                yield return (x, y);
    }

    /// <summary>A belt's, underground's or splitter's pictures among the conveyors <paramref name="at"/>; null for anything else.</summary>
    private static List<SpriteLayer>? ConveyorSprites(Format.BlueprintEntity e, EntityInfo info, Func<int, int, Conveyor?> at)
    {
        int x = (int)Math.Floor(e.X), y = (int)Math.Floor(e.Y), way = BeltShapes.Way(e.Direction);
        if (info.Belt is { } belt) return BeltShapes.Pieces(belt, at, x, y, way);
        if (info.Underground is { } underground) return BeltShapes.UndergroundPieces(underground, at, x, y, way, exit: IsExit(e));
        if (info.Splitter is { } splitter) return BeltShapes.SplitterPieces(splitter, at, e.X, e.Y, way, TilesUnder(e, info));
        return null;
    }

    /// <summary>
    /// The buildings in hand, laid out where they stand: pictures (or icons) and footprints.
    /// <paramref name="platform"/>: drawn as on a space platform.
    /// </summary>
    /// <remarks>
    /// With the <paramref name="blueprint"/> and its <paramref name="scene"/>, belts in hand take the
    /// shape they would take among the belts there, and belts nearby that would change shape are
    /// shown changed (<see cref="Ghost.Replaced"/>), as the game shows them before a belt is placed.
    /// </remarks>
    public static Ghost GhostOf(IReadOnlyList<Format.BlueprintEntity> entities, Prototypes? prototypes, bool platform, bool blocked,
        Format.Blueprint? blueprint = null, Scene? scene = null, TrainTrack? track = null)
    {
        var hand = new Dictionary<(int X, int Y), Conveyor>();
        for (int k = 0; k < entities.Count; k++) AddConveyor(hand, -1 - k, entities[k], prototypes);
        var placed = scene?.Conveyors;
        Func<int, int, Conveyor?> at = (x, y) =>
            hand.TryGetValue((x, y), out var c) ? c : placed is not null && placed.TryGetValue((x, y), out var p) ? p : null;
        var handPorts = new HashSet<(int X, int Y, int Way, string Category)>();
        var handPipes = new Dictionary<(int X, int Y), PipeAt>();
        for (int k = 0; k < entities.Count; k++)
        {
            AddPorts(handPorts, entities[k], prototypes);
            AddPipe(handPipes, -1 - k, entities[k], prototypes);
        }
        var placedPorts = scene?.Ports;
        Func<(int X, int Y, int Way, string Category), bool> joined = p => handPorts.Contains(p) || placedPorts is not null && placedPorts.Contains(p);
        var placedPipes = scene?.Pipes;
        Func<int, int, EntityInfo?> pipeAt = (x, y) => handPipes.TryGetValue((x, y), out var h) ? h.Info
            : placedPipes is not null && placedPipes.TryGetValue((x, y), out var p) ? p.Info : null;
        var handWalls = new Dictionary<(int X, int Y), WallAt>();
        for (int k = 0; k < entities.Count; k++) AddWall(handWalls, -1 - k, entities[k], prototypes);
        var placedWalls = scene?.Walls;
        Func<int, int, WallAt?> wallAt = (x, y) => handWalls.TryGetValue((x, y), out var h) ? h
            : placedWalls is not null && placedWalls.TryGetValue((x, y), out var p) ? p : null;

        var handEnds = new Dictionary<(long X, long Y, int Way), ReactorLinks.Link>();
        foreach (var e in entities) AddReactorEnds(handEnds, e, prototypes);
        var placedEnds = scene?.ReactorEnds;
        Func<(long X, long Y, int Way), ReactorLinks.Link?> reactorEnd = key => handEnds.GetValueOrDefault(key) ?? placedEnds?.GetValueOrDefault(key);

        var handRails = new Dictionary<(long, long, bool), int>();
        for (int k = 0; k < entities.Count; k++) AddRailEnds(handRails, entities[k], prototypes);
        var placedRails = scene?.RailEnds;
        Func<RailEnd, int> railAt = end => handRails.GetValueOrDefault(RailKey(end))
            + (placedRails is not null ? placedRails.GetValueOrDefault(RailKey(end)) : 0);

        var handSignals = SignalArt.SpotTurns(entities.Select(e => RailOf(e, prototypes?.Find(e.Name))).OfType<RailPiece>());
        var placedSignals = scene?.SignalSpots;
        Func<double, double, int, int?> signalTurn = (x, y, d) =>
            handSignals.TryGetValue(SignalArt.SpotKey(x, y, d % 16, d >= 16), out int t) ? t
            : placedSignals is not null && placedSignals.TryGetValue(SignalArt.SpotKey(x, y, d % 16, d >= 16), out t) ? t : null;

        var parts = new List<GhostPart>();
        foreach (var e in entities)
        {
            var it = Layout(e, prototypes, platform, wired: false, at, joined, pipeAt, wallAt, railEnds: railAt, track: track, signalTurn: signalTurn, reactorEnd: reactorEnd);
            // Elevated track and signals on it show their box where they are drawn, 3 tiles up.
            double up = RailOf(e, prototypes?.Find(e.Name)) is { Elevated: true } || IsElevated(e) ? Rails.ElevatedHeight : 0;
            parts.Add(new GhostPart(it.PosX, it.PosY, it.Sprites, it.Icon, it.IconSize, new Rect(it.X, it.Y - up, it.W, it.H), it.Facing, QualityIcon: it.QualityIcon,
                Line: it.Rail ? RailLineOf(e, prototypes) : null));
        }

        HashSet<int>? replaced = null;
        if (!blocked && hand.Count > 0 && placed is not null && blueprint is not null && prototypes is not null)
        {
            // A belt's shape depends on the tiles around it, and its end piece on how the next belt curves: two tiles reach.
            var near = new HashSet<int>();
            foreach (var (x, y) in hand.Keys)
                for (int dx = -2; dx <= 2; dx++)
                    for (int dy = -2 + Math.Abs(dx); dy <= 2 - Math.Abs(dx); dy++)
                        if (placed.TryGetValue((x + dx, y + dy), out var c) && !hand.ContainsKey((x + dx, y + dy)))
                            near.Add(c.Index);
            foreach (int i in near)
            {
                if (i >= blueprint.Entities.Count || i >= scene!.Items.Length) continue;
                var e = blueprint.Entities[i];
                if (prototypes.Find(e.Name) is not { } info || ConveyorSprites(e, info, at) is not { } pieces) continue;
                if (scene.Items[i].Sprites is { } now && now.SequenceEqual(pieces)) continue;
                ref readonly var it = ref scene.Items[i];
                parts.Add(new GhostPart(it.PosX, it.PosY, pieces, null, 0, new Rect(it.X, it.Y, it.W, it.H), Solid: true));
                (replaced ??= []).Add(i);
            }
        }
        if (!blocked && handPorts.Count > 0 && scene is not null && blueprint is not null && prototypes is not null)
        {
            // What a fluid connection in hand touches changes: a pipe beside it takes another shape (and the
            // pipes beside that one may show or lose a window), a machine's pipe end goes.
            var near = new HashSet<int>();
            foreach (var (x, y, way, _) in handPorts)
            {
                var (sx, sy) = FluidPort.Step(way);
                int i = scene.ItemAt(new Point(x + sx + 0.5, y + sy + 0.5));
                if (i < 0) continue;
                near.Add(i);
                if (placedPipes is not null && placedPipes.ContainsKey((x + sx, y + sy)))
                    for (int w = 0; w < 4; w++)
                    {
                        var (tx, ty) = FluidPort.Step(w);
                        if (placedPipes.TryGetValue((x + sx + tx, y + sy + ty), out var beside)) near.Add(beside.Index);
                    }
            }
            HashSet<int>? wired = null;
            foreach (int i in near)
            {
                if (i >= blueprint.Entities.Count || i >= scene.Items.Length || replaced?.Contains(i) == true) continue;
                var e = blueprint.Entities[i];
                if (prototypes.Find(e.Name) is not { Ports: not null }) continue;
                wired ??= CircuitWired(blueprint);
                var again = Layout(e, prototypes, platform, wired.Contains(e.EntityNumber), at, joined, pipeAt, wallAt, reactorEnd: reactorEnd);
                ref readonly var it = ref scene.Items[i];
                if (again.Sprites is null || it.Sprites is { } now && now.SequenceEqual(again.Sprites)) continue;
                parts.Add(new GhostPart(it.PosX, it.PosY, again.Sprites, null, 0, new Rect(it.X, it.Y, it.W, it.H), Solid: true));
                (replaced ??= []).Add(i);
            }
        }
        if (!blocked && handWalls.Count > 0 && placedWalls is { Count: > 0 } && blueprint is not null && prototypes is not null)
        {
            // A wall's picture follows the walls and gates beside it, and its filling the square below and to its left.
            var near = new HashSet<int>();
            foreach (var (x, y) in handWalls.Keys)
                foreach (var (dx, dy) in (ReadOnlySpan<(int, int)>)[(0, -1), (1, 0), (0, 1), (-1, 0), (1, -1)])
                    if (placedWalls.TryGetValue((x + dx, y + dy), out var w) && !handWalls.ContainsKey((x + dx, y + dy)))
                        near.Add(w.Index);
            foreach (int i in near)
            {
                if (i >= blueprint.Entities.Count || i >= scene!.Items.Length || replaced?.Contains(i) == true) continue;
                var e = blueprint.Entities[i];
                if (prototypes.Find(e.Name) is not { } info || WallSprites(e, info, wallAt) is not { } pieces) continue;
                if (scene.Items[i].Sprites is { } now && now.SequenceEqual(pieces)) continue;
                ref readonly var it = ref scene.Items[i];
                parts.Add(new GhostPart(it.PosX, it.PosY, pieces, null, 0, new Rect(it.X, it.Y, it.W, it.H), Solid: true));
                (replaced ??= []).Add(i);
            }
        }
        return new Ghost(parts, blocked, replaced);
    }

    /// <summary>Whether a blueprint is drawn as a space platform (it has foundation or a hub).</summary>
    public static bool OnPlatform(Format.Blueprint blueprint, Prototypes? prototypes) => IsPlatform(blueprint, prototypes);

    private static SceneItem Layout(Format.BlueprintEntity e, Prototypes? prototypes, bool platform, bool wired,
        Func<int, int, Conveyor?>? conveyors = null, Func<(int X, int Y, int Way, string Category), bool>? joined = null,
        Func<int, int, EntityInfo?>? pipes = null, Func<int, int, WallAt?>? walls = null, int? picture = null,
        Func<RailEnd, int>? railEnds = null, TrainTrack? track = null, Func<double, double, int, int?>? signalTurn = null,
        Func<double, double, bool, RailPiece?>? straightAt = null, ISet<Format.BlueprintEntity>? below = null,
        Func<(long X, long Y, int Way), ReactorLinks.Link?>? reactorEnd = null)
    {
        EntityInfo? info = prototypes?.Find(e.Name);
        int dir4 = picture ?? SpriteReader.Direction4(e.Direction); // a pole's picture follows its wires
        var sprites = e.Mirror && info?.FlippedSprites is { } flipped ? flipped
            : platform && info?.PlatformSprites is { } onPlatform ? onPlatform : info?.Sprites;
        var circuitConnector = e.Mirror && info?.FlippedCircuitConnector is { } flippedConnector ? flippedConnector : info?.CircuitConnector;
        Box box = Placement.Facing(info?.CollisionBox ?? new Box(-0.5, -0.5, 0.5, 0.5), e.Direction);
        Box select = info?.SelectionBox is { } own ? Placement.Facing(own, e.Direction) : box;

        // The icon fills most of the entity's footprint in whole tiles (a pipe's box is under a tile).
        double tilesW = Footprint(box.Width), tilesH = Footprint(box.Height);
        double iconSize = Math.Min(tilesW, tilesH) * 0.8;
        double cx = e.X + (box.Left + box.Right) / 2, cy = e.Y + (box.Top + box.Bottom) / 2;

        var item = new SceneItem
        {
            PosX = e.X,
            PosY = e.Y,
            X = e.X + box.Left,
            Y = e.Y + box.Top,
            W = box.Width,
            H = box.Height,
            IconX = cx - iconSize / 2,
            IconY = cy - iconSize / 2,
            IconSize = iconSize,
            Style = info is null ? Styles.UnknownStyle : Styles.For(info.Type),
            Icon = info?.Icon.Count > 0 ? info.Icon[0] : null,
            Sprites = sprites?[dir4] is { Count: > 0 } layers
                ? wired && circuitConnector?[dir4] is { Count: > 0 } connector
                    ? [.. layers, .. connector]
                    : layers
                : null,
            QualityIcon = prototypes?.QualityIcon(e.Quality),
            Unknown = info is null,
            Select = new Rect(e.X + select.Left, e.Y + select.Top, select.Width, select.Height),
        };
        // A train stop's top mask is drawn as an overlay tint in its own colour, else the prototype's (m5-plan C4).
        if (info?.Type == "train-stop" && item.Sprites is { } stop && ColorOf(e) is { } stopColour)
            item.Sprites = stop.Select(l => l.Overlay ? l with { Tint = stopColour } : l).ToList();
        if (info is not null && ConveyorSprites(e, info, conveyors ?? ((_, _) => null)) is { } pieces) item.Sprites = pieces;
        if (info?.Links is { } links && item.Sprites is not null)
            item.Sprites = [.. item.Sprites, .. links.Layers(e.X, e.Y, e.Direction, reactorEnd ?? (_ => null))];
        if (info?.InputArms?[dir4] is { } arms && item.Sprites is not null && joined is not null)
        {
            int input = 0;
            foreach (var (x, y, way, port, _) in FluidPort.Placed(e, info, prototypes!))
            {
                if (port.Flow != 'i') continue;
                var (sx, sy) = FluidPort.Step(way);
                if (input < arms.Length && Joins(joined, x + sx, y + sy, (way + 2) % 4, port)) item.Sprites = [.. item.Sprites, .. arms[input]];
                input++;
            }
        }
        if (info?.Pipe is not null && PipeSprites(e, info, joined ?? (_ => false), pipes ?? ((_, _) => null)) is { } pipe) item.Sprites = pipe;
        if (info is { Wall: not null } or { Gate: not null } && WallSprites(e, info, walls ?? ((_, _) => null), straightAt) is { } wallLayers)
            // a wired wall shows its circuit connector, as the game draws it (the stage C check's Safe Crossing)
            item.Sprites = wired && circuitConnector?[0] is { Count: > 0 } wallPlug ? [.. wallLayers, .. wallPlug] : wallLayers;
        if (info?.Rail is not null && RailSprites(e, info, railEnds) is { } railLayers) item.Sprites = railLayers;
        if (info?.Support is { } support) item.Sprites = [.. support.Picture(e.Direction)];
        // A beacon shows its modules, and its empty slots, in its picture.
        if (info?.Beacon is { } beacon && prototypes is not null)
        {
            var held = e.Slots(AltIcons.ModuleInventory(info.Type));
            var modules = Enumerable.Range(0, Prototypes.ModuleSlots(info))
                .Select(s => held.TryGetValue(s, out var m) ? prototypes.Settings.Module(m.Name) : null);
            item.Sprites = [.. item.Sprites ?? [], .. beacon.Layers(modules)];
        }
        item.Priority = info?.SelectionPriority ?? 50;
        if (RailOf(e, info) is { } railPiece)
        {
            item.Rail = true;
            // The selection box stands at the middle of the piece, turned to the track there. The prototype's box (3.4 by 1.6)
            // is for a piece running east: its long side lies along the track (the user, against the game, 2026-12-24).
            if (info?.SelectionBox is { } railBox && RailMiddle(railPiece) is { } middle)
            {
                // Elevated track is picked where it is drawn, 3 tiles up (D7 item 6).
                double up = railPiece.Elevated ? Rails.ElevatedHeight : 0;
                item.Select = new Rect(middle.X + railBox.Left, middle.Y - up + railBox.Top, railBox.Width, railBox.Height);
                item.SelectAngle = middle.Angle - 90;
            }
        }
        if (info?.Signal is { } groundSignal && (IsElevated(e) ? groundSignal.Elevated : groundSignal) is { } signal)
        {
            // On ground track a signal draws as the game's ground_picture_set: the post, its plate when it stands at a
            // rail's spot, and its connector when wired (m5-plan C2). The selection box moves by the slot's shift.
            // (on elevated track, the elevated_picture_set and the elevated spots, D2: the signal's own rail_layer decides)
            int? turn = signalTurn?.Invoke(e.X, e.Y, IsElevated(e) ? e.Direction + 16 : e.Direction);
            item.Sprites = signal.Layers(e.Direction, e.X, e.Y, turn, wired);
            var (dx, dy) = signal.SelectionShift(SignalArt.Slot(e.Direction, e.X, e.Y, turn ?? SignalArt.Straight));
            item.Select = new Rect(item.Select.X + dx, item.Select.Y + dy, item.Select.Width, item.Select.Height);
        }
        if (info?.Train is { } train && e.Orientation is { } orientation) LayOutVehicle(ref item, e, info, train, orientation, track, below?.Contains(e) == true);
        if (info?.Car is { } car) LayOutCar(ref item, e, car);
        if (info?.Inserter is { } inserter)
        {
            var arm = inserter.Layers(e.Direction, e.Mirror);
            item.Sprites = wired && circuitConnector?[SpriteReader.Direction4(e.Direction)] is { Count: > 0 } plug ? [.. arm, .. plug] : arm;
        }
        if (item.Sprites is null && info?.Directions > 0) item.Facing = e.Direction + 1;
        // Pipe ends go over or under the building, for one drawn with its pictures (a pipe draws its own ends).
        if (item.Sprites is not null && info?.Ports is not null && info.Pipe is null
            && PortLayers(e, info, prototypes!, joined ?? (_ => false)) is var (under, over) && under.Count + over.Count > 0)
            item.Sprites = [.. under, .. item.Sprites, .. over];
        var bounds = new Rect(item.X, item.Y, item.W, item.H);
        bounds.Union(new Rect(item.IconX, item.IconY, iconSize, iconSize));
        bounds.Union(TurnedBounds(item.Select, item.SelectAngle));
        if (item.Sprites is not null)
            foreach (var layer in item.Sprites) bounds.Union(SpriteBounds(e.X, e.Y, layer));
        if (info is not null && prototypes is not null) item.Alt = AltMarks.Of(e, info, prototypes);
        foreach (var mark in item.Alt ?? []) bounds.Union(mark.Bounds);
        item.Bounds = bounds;
        return item;
    }

    /// <summary>
    /// A locomotive or wagon (m5-plan §5 B3): its picture at its orientation, coloured, its wheels turned to the track
    /// under each joint; its collision box and its selection box turned with it.
    /// </summary>
    /// <summary>
    /// The straight ground piece across which a gate at (x, y) stands, if any: running east-west under an upright gate,
    /// north-south under a lying one (pieces sit on odd coordinates, 2 tiles long).
    /// </summary>
    private static Func<double, double, bool, RailPiece?> StraightAt(IReadOnlyList<Format.BlueprintEntity> entities, Prototypes? prototypes)
    {
        Dictionary<(int X, int Y, bool EastWest), RailPiece>? straights = null;
        return (x, y, upright) =>
        {
            if (straights is null)
            {
                straights = [];
                foreach (var e in entities)
                    if (RailOf(e, prototypes?.Find(e.Name)) is { Shape: RailShape.Straight, Elevated: false, Direction: 0 or 4 } p)
                        straights[((int)p.X, (int)p.Y, p.Direction == 4)] = p;
            }
            static int Odd(double v) => (int)Math.Floor(v) is var f && (f % 2 + 2) % 2 == 1 ? f : f + 1;
            return straights.TryGetValue((Odd(x), Odd(y), upright), out var piece) ? piece : null;
        };
    }

    /// <summary>A signal or stop on elevated track (<c>rail_layer: "elevated"</c>): drawn as before until stage D.</summary>
    private static bool IsElevated(Format.BlueprintEntity e) =>
        e.Json["rail_layer"] is System.Text.Json.Nodes.JsonValue v && v.TryGetValue(out string? layer) && layer == "elevated";

    /// <summary>
    /// The vehicles that stand under another (D6): a blueprint stores no layer for a vehicle, only its position and
    /// orientation, and the game exports a ground vehicle under an elevated one as two at one place. The first there
    /// takes the elevated track, the next the ground.
    /// </summary>
    public static ISet<Format.BlueprintEntity> VehiclesBelow(IEnumerable<Format.BlueprintEntity> entities)
    {
        var below = new HashSet<Format.BlueprintEntity>(ReferenceEqualityComparer.Instance);
        var seen = new HashSet<(long, long)>();
        foreach (var e in entities)
            if (e.Orientation is not null && !seen.Add(((long)Math.Round(e.X * 64), (long)Math.Round(e.Y * 64)))) below.Add(e);
        return below;
    }

    /// <summary>
    /// Where a vehicle at (x, y) stands (D6): the track running its way under it, a ramp first, then elevated unless
    /// <paramref name="below"/>, then the ground; with its height and rise there (climbing the way it faces).
    /// </summary>
    public static (TrackPoint Point, TrackLevel Level, double Height, double Rise)? StandOf(TrainTrack track, double x, double y, double orientation, bool below)
    {
        if (track.PointUnder(x, y, orientation, 1, below) is not { } p) return null;
        double a = orientation * 2 * Math.PI;
        double way = p.Hx * Math.Sin(a) - p.Hy * Math.Cos(a) >= 0 ? 1 : -1;
        return (p, track.LevelOf(p), track.HeightAt(p), track.SlopeAt(p) * way);
    }

    private static void LayOutVehicle(ref SceneItem item, Format.BlueprintEntity e, EntityInfo info, RollingStockArt train,
        double orientation, TrainTrack? track, bool below = false)
    {
        double a = orientation * 2 * Math.PI, hx = Math.Sin(a), hy = -Math.Cos(a), half = train.JointDistance / 2;
        var stand = track is null ? null : StandOf(track, e.X, e.Y, orientation, below);
        // The wheels on the vehicle's layer (a ramp's ends run on to either).
        bool wheelsBelow = stand is { Level: TrackLevel.Ground } || below;
        var frontStand = track is null ? null : StandOf(track, e.X + hx * half, e.Y + hy * half, orientation, wheelsBelow);
        var backStand = track is null ? null : StandOf(track, e.X - hx * half, e.Y - hy * half, orientation, wheelsBelow);
        static double? Heading((TrackPoint Point, TrackLevel Level, double Height, double Rise)? s)
        {
            if (s is not { } t) return null;
            double o = Math.Atan2(t.Point.Hx, -t.Point.Hy) / (2 * Math.PI);
            return o < 0 ? o + 1 : o;
        }
        // A wheel takes the track's heading the vehicle's way round.
        static double? Along(double? heading, double o) =>
            heading is { } h && Math.Abs(Math.IEEERemainder(h - o, 1)) > 0.25 ? (h + 0.5) % 1 : heading;
        Lift? lift = stand is { } st && st.Level != TrackLevel.Ground
            ? new Lift(st.Height, st.Rise, frontStand?.Height ?? st.Height, frontStand?.Rise ?? st.Rise,
                backStand?.Height ?? st.Height, backStand?.Rise ?? st.Rise, st.Level == TrackLevel.Ramp,
                // over elevated track once a wheel is on it (the top of a ramp), as the game draws it
                st.Level == TrackLevel.Elevated || frontStand?.Level == TrackLevel.Elevated || backStand?.Level == TrackLevel.Elevated)
            : null;
        item.Sprites = train.Layers(orientation, ColorOf(e), Along(Heading(frontStand), orientation), Along(Heading(backStand), orientation), lift);
        item.Vehicle = true;
        item.Minimap = train.Minimap;
        var corners = RollingStockArt.Corners(train.Collision, e.X, e.Y, orientation);
        item.Outline = corners.Select(c => new Point(c.X, c.Y)).ToArray();
        double left = corners.Min(c => c.X), top = corners.Min(c => c.Y);
        (item.X, item.Y, item.W, item.H) = (left, top, corners.Max(c => c.X) - left, corners.Max(c => c.Y) - top);
        // A raised vehicle is picked where it is drawn, as elevated track is.
        double raise = lift?.Height ?? 0;
        var (ox, oy) = RollingStockArt.SelectionOffset(info.Type, orientation);
        item.Select = new Rect(e.X + ox - 1, e.Y + oy - 3 - raise, 2, 6);
        item.SelectAngle = orientation * 360;
        item.Facing = 0;
        double side = Math.Min(item.W, item.H) * 0.8;
        (item.IconX, item.IconY, item.IconSize) = (e.X - side / 2, e.Y - raise - side / 2, side);
    }

    /// <summary>
    /// A car or tank at its orientation, its boxes turned with it; a spidertron, which a blueprint never turns, square
    /// (docs/vehicles.md, section 3).
    /// </summary>
    private static void LayOutCar(ref SceneItem item, Format.BlueprintEntity e, VehicleArt car)
    {
        double orientation = car.Spider ? 0 : e.Orientation ?? 0;
        item.Sprites = car.Layers(orientation, ColorOf(e));
        item.Vehicle = true;
        var corners = RollingStockArt.Corners(car.Collision, e.X, e.Y, orientation);
        item.Outline = corners.Select(c => new Point(c.X, c.Y)).ToArray();
        double left = corners.Min(c => c.X), top = corners.Min(c => c.Y);
        (item.X, item.Y, item.W, item.H) = (left, top, corners.Max(c => c.X) - left, corners.Max(c => c.Y) - top);
        var s = car.Selection;
        item.Select = new Rect(e.X + s.Left, e.Y + s.Top, s.Width, s.Height);
        item.SelectAngle = orientation * 360;
        item.Facing = 0;
        double side = Math.Min(s.Width, s.Height) * 0.8;
        (item.IconX, item.IconY, item.IconSize) = (e.X - side / 2, e.Y - side / 2, side);
    }

    /// <summary>A vehicle's own <c>color</c>, or null for the prototype's.</summary>
    public static Tint? ColorOf(Format.BlueprintEntity e)
    {
        if (e.Json["color"] is not System.Text.Json.Nodes.JsonObject c) return null;
        static double Part(System.Text.Json.Nodes.JsonNode? n, double fallback) =>
            n is System.Text.Json.Nodes.JsonValue v && v.TryGetValue(out double d) ? d : fallback;
        double r = Part(c["r"], 0), g = Part(c["g"], 0), b = Part(c["b"], 0), alpha = Part(c["a"], 1);
        if (r > 1 || g > 1 || b > 1) (r, g, b) = (r / 255, g / 255, b / 255);
        return new Tint(r, g, b, alpha > 1 ? alpha / 255 : alpha);
    }

    /// <summary>
    /// What the game draws on wired belts (<see cref="BeltReaders"/>): the frame on every belt with a red or green wire,
    /// by its shape and state; the reader's box on one that reads its contents; and, for Hold (all belts), the rails
    /// along its line. Added to the belts' pictures, each in its own render layer.
    /// </summary>
    private static void AddBeltReaders(SceneItem[] items, IReadOnlyList<Format.BlueprintEntity> entities, Prototypes? prototypes,
        HashSet<int> circuitWired, Func<int, int, Conveyor?> at)
    {
        if (prototypes is null) return;
        static bool Flag(System.Text.Json.Nodes.JsonObject? cb, string key) =>
            cb?[key] is System.Text.Json.Nodes.JsonValue v && v.TryGetValue(out bool b) && b;
        var readers = new HashSet<(int X, int Y)>();
        var line = new HashSet<(int X, int Y)>();
        var wired = new List<int>();
        for (int i = 0; i < entities.Count; i++)
        {
            var e = entities[i];
            if (!circuitWired.Contains(e.EntityNumber) || prototypes.Find(e.Name)?.Belt is null) continue;
            wired.Add(i);
            var cb = e.Json["control_behavior"] as System.Text.Json.Nodes.JsonObject;
            if (!Flag(cb, "circuit_read_hand_contents")) continue;
            int x = (int)Math.Floor(e.X), y = (int)Math.Floor(e.Y);
            readers.Add((x, y));
            int mode = cb!["circuit_contents_read_mode"] is System.Text.Json.Nodes.JsonValue m && m.TryGetValue(out int mv) ? mv : 0;
            if (mode == 2) line.UnionWith(BeltReaders.Line(at, x, y));
        }
        if (wired.Count == 0) return;
        for (int i = 0; i < entities.Count; i++)
        {
            var e = entities[i];
            if (prototypes.Find(e.Name)?.Belt is not { } belt || items[i].Sprites is not { } sprites) continue;
            int x = (int)Math.Floor(e.X), y = (int)Math.Floor(e.Y), way = BeltShapes.Way(e.Direction);
            bool isWired = circuitWired.Contains(e.EntityNumber);
            if (!isWired && !line.Contains((x, y))) continue;
            var added = new List<SpriteLayer>(sprites);
            if (belt.HasReader)
                foreach (var (piece, dx, dy) in BeltReaders.Pieces(at, line, readers, x, y, way))
                    foreach (var layer in belt.Reader(piece))
                        added.Add(layer with { ShiftX = layer.ShiftX + dx, ShiftY = layer.ShiftY + dy });
            if (isWired)
            {
                var cb = e.Json["control_behavior"] as System.Text.Json.Nodes.JsonObject;
                int state = (Flag(cb, "circuit_enabled") ? 1 : 0) + (Flag(cb, "circuit_read_hand_contents") ? 2 : 0);
                added.AddRange(belt.Frame(BeltReaders.FrameVariation(at, x, y, way), state));
            }
            items[i].Sprites = added;
            var bounds = items[i].Bounds;
            foreach (var layer in added) bounds.Union(SpriteBounds(e.X, e.Y, layer));
            items[i].Bounds = bounds;
        }
    }

    /// <summary>The entity numbers with a red or green wire attached (connectors 1 to 4).</summary>
    private static HashSet<int> CircuitWired(Format.Blueprint blueprint)
    {
        var result = new HashSet<int>();
        foreach (var w in blueprint.Wires)
        {
            if (w.Connector1 is >= 1 and <= 4) result.Add(w.Entity1);
            if (w.Connector2 is >= 1 and <= 4) result.Add(w.Entity2);
        }
        return result;
    }

    /// <summary>Where a wire on this connector attaches (5 copper, 1 red, 2 green), else the building's centre; in world tiles.</summary>
    /// <param name="conveyors">The belts around it, which give a belt its shape and so its wire points.</param>
    public static Point WirePointOf(Format.BlueprintEntity e, int connector, Prototypes? prototypes,
        IReadOnlyDictionary<(int X, int Y), Conveyor>? conveyors = null)
    {
        var p = WireEndOf(e, connector, prototypes, conveyors);
        return new Point(p.X, p.Y);
    }

    /// <summary>A wire's end on this connector, with its shadow point, in world tiles; the building's centre, with no height, when it has none.</summary>
    /// <param name="facings">Poles' pictures by entity number (<see cref="FacingsOf"/>), which move their wire points.</param>
    public static WirePoint WireEndOf(Format.BlueprintEntity e, int connector, Prototypes? prototypes,
        IReadOnlyDictionary<(int X, int Y), Conveyor>? conveyors = null, IReadOnlyDictionary<int, int>? facings = null)
    {
        var info = prototypes?.Find(e.Name);
        if (WirePointsOf(e, info, conveyors is null ? null : Lookup(conveyors), facings) is { } points && points.TryGetValue(connector, out var p))
            return p with { X = p.X + e.X, Y = p.Y + e.Y, ShadowX = p.ShadowX + e.X, ShadowY = p.ShadowY + e.Y };
        return new WirePoint(e.X, e.Y, e.X, e.Y);
    }

    /// <summary>
    /// A wire hanging between two points as the game's do (<see cref="WireSag"/>): the wire a quadratic whose control
    /// point lies twice the sag below the middle, so it hangs 4 * S * t * (1 - t) below the line; its shadow bowed
    /// back towards the wire, when a shadow is wanted.
    /// </summary>
    public static void AddWire(StreamGeometryContext wire, StreamGeometryContext? shadow, WirePoint p, WirePoint q)
    {
        double sag = WireSag.Sag(p, q);
        wire.BeginFigure(new Point(p.X, p.Y), isFilled: false, isClosed: false);
        wire.QuadraticBezierTo(new Point((p.X + q.X) / 2, (p.Y + q.Y) / 2 + 2 * sag), new Point(q.X, q.Y), isStroked: true, isSmoothJoin: false);
        if (shadow is null) return;
        shadow.BeginFigure(new Point(p.ShadowX, p.ShadowY), isFilled: false, isClosed: false);
        // The shadow's x is a cubic in t (WireSag.ShadowAt), so it is exactly one cubic Bezier: its control points lie a third
        // of the way along the tangents at each end, x'(0) = dx - 4 S a and x'(1) = dx + 4 S b (a and b the ends' slants).
        double dx = q.ShadowX - p.ShadowX, dy = q.ShadowY - p.ShadowY;
        double a = WireSag.Slant(p), b = WireSag.Slant(q);
        shadow.BezierTo(new Point(p.ShadowX + (dx - 4 * sag * a) / 3, p.ShadowY + dy / 3),
            new Point(q.ShadowX - (dx + 4 * sag * b) / 3, q.ShadowY - dy / 3),
            new Point(q.ShadowX, q.ShadowY), isStroked: true, isSmoothJoin: false);
    }

    /// <summary>A building's wire points as it stands: a belt's by its shape (<see cref="BeltReaders.FrameVariation"/>), else by direction.</summary>
    private static IReadOnlyDictionary<int, WirePoint>? WirePointsOf(Format.BlueprintEntity e, EntityInfo? info, Func<int, int, Conveyor?>? at,
        IReadOnlyDictionary<int, int>? facings = null)
    {
        if (info?.Pole is not null && facings is not null && facings.TryGetValue(e.EntityNumber, out int picture))
            return info.WirePoints?[picture];
        if (info?.Belt?.WirePoints(BeltReaders.FrameVariation(at ?? ((_, _) => null), (int)Math.Floor(e.X), (int)Math.Floor(e.Y),
                BeltShapes.Way(e.Direction))) is { } belt)
            return belt;
        if ((IsElevated(e) ? info?.Signal?.Elevated : info?.Signal)?.WirePoints(e.Direction) is { Count: > 0 } signal) return signal;
        return info?.WirePoints?[SpriteReader.Direction4(e.Direction)];
    }

    private static IReadOnlyList<WireShape> BuildWires(Format.Blueprint blueprint, SceneItem[] items, Prototypes? prototypes,
        Func<int, int, Conveyor?>? at = null, IReadOnlyDictionary<int, int>? facings = null)
    {
        var wires = blueprint.Wires;
        if (wires.Count == 0) return [];
        var entities = blueprint.Entities;
        var byNumber = new Dictionary<int, int>();
        for (int i = 0; i < entities.Count; i++) byNumber.TryAdd(entities[i].EntityNumber, i);

        WirePoint PointOf(int i, int connector)
        {
            var e = entities[i];
            var points = WirePointsOf(e, prototypes?.Find(e.Name), at, facings);
            if (points is not null && (points.TryGetValue(connector, out var p)
                || (connector is 3 or 4 && points.TryGetValue(connector - 2, out p))
                || (connector == 6 && points.TryGetValue(5, out p))))
                return p with { X = p.X + e.X, Y = p.Y + e.Y, ShadowX = p.ShadowX + e.X, ShadowY = p.ShadowY + e.Y };
            ref readonly var it = ref items[i];
            double cx = it.X + it.W / 2, cy = it.Y + it.H / 2;
            return new WirePoint(cx, cy, cx, cy);
        }

        var shapes = new List<WireShape>();
        foreach (var group in wires.GroupBy(w => w.Connector1 switch { 1 or 3 => WireColor.Red, 2 or 4 => WireColor.Green, _ => WireColor.Copper }))
        {
            var spans = new List<(Rect Box, WirePoint From, WirePoint To)>();
            foreach (var w in group)
            {
                if (!byNumber.TryGetValue(w.Entity1, out int a) || !byNumber.TryGetValue(w.Entity2, out int b)) continue;
                var (p, q) = (PointOf(a, w.Connector1), PointOf(b, w.Connector2));
                var (wire, shadow) = WireShape.Shapes([(p, q)]);
                var box = Rect.Union(wire.Bounds, shadow.Bounds);
                box.Inflate(0.1, 0.1); // the line's own width
                spans.Add((box, p, q));
            }
            var (lines, shadows) = WireShape.Shapes(spans.Select(s => (s.From, s.To)));
            shapes.Add(new WireShape(group.Key, lines, shadows, spans));
        }
        return shapes;
    }

    /// <summary>
    /// The side of a connection cell, in tiles: a bay is 2×2 cells, a hub 4×4. (Matched against the
    /// game's screenshots; 1-tile cells draw walls too thin and too many.)
    /// </summary>
    private const int ConnectionCell = 2;

    /// <summary>
    /// Hubs, cargo bays and landing pads that touch draw as one structure: every cell they cover
    /// takes the pieces its neighbour mask maps to (see <see cref="ConnectionSet"/>), added to the
    /// layers of the entity that owns the cell.
    /// </summary>
    private static void AddConnections(SceneItem[] items, IReadOnlyList<Format.BlueprintEntity> entities, Prototypes? prototypes, bool platform)
    {
        if (prototypes is null) return;
        int c = ConnectionCell;
        var owner = new Dictionary<(int X, int Y), int>();
        var sets = new Dictionary<int, ConnectionSet>();
        for (int i = 0; i < items.Length; i++)
        {
            var info = prototypes.Find(entities[i].Name);
            if ((platform ? info?.PlatformConnections ?? info?.Connections : info?.Connections) is not { } set) continue;
            sets[i] = set;
            ref readonly var it = ref items[i];
            int left = (int)Math.Round(it.X), top = (int)Math.Round(it.Y);
            int right = (int)Math.Round(it.X + it.W), bottom = (int)Math.Round(it.Y + it.H);
            for (int x = left; x < right; x++)
                for (int y = top; y < bottom; y++)
                    owner[(FloorDiv(x, c), FloorDiv(y, c))] = i;
        }
        if (owner.Count == 0) return;

        (int dx, int dy)[] ring = [(-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0)];
        var extra = new Dictionary<int, List<SpriteLayer>>();
        void Add(int i, IReadOnlyList<SpriteLayer> variation, double wx, double wy)
        {
            if (!extra.TryGetValue(i, out var list)) extra[i] = list = [.. items[i].Sprites ?? []];
            double ox = wx - items[i].PosX, oy = wy - items[i].PosY;
            foreach (var layer in variation)
                list.Add(layer with { ShiftX = layer.ShiftX + ox, ShiftY = layer.ShiftY + oy });
        }
        foreach (var ((cx, cy), i) in owner)
        {
            int mask = 0;
            for (int bit = 0; bit < 8; bit++)
                if (owner.ContainsKey((cx + ring[bit].dx, cy + ring[bit].dy))) mask |= 1 << bit;
            var set = sets[i];
            if (!set.Mapping.TryGetValue(mask, out var pieces)) continue;
            double wx = cx * c + c / 2.0, wy = cy * c + c / 2.0;
            foreach (int piece in pieces)
            {
                if (piece < 1 || piece > set.Pieces.Count || set.Pieces[piece - 1] is not { Count: > 0 } groups) continue;
                var group = groups[Mod(cx + cy, groups.Count)];
                if (group.Count == 0) continue;
                Add(i, group[Mod(Hash(cx, cy), group.Count)], wx, wy);
            }
        }

        // Bridges join different entities where they meet, on the corners between cells.
        var corners = new HashSet<(int X, int Y)>();
        foreach (var (cx, cy) in owner.Keys)
        {
            corners.Add((cx, cy));
            corners.Add((cx + 1, cy));
            corners.Add((cx, cy + 1));
            corners.Add((cx + 1, cy + 1));
        }
        foreach (var (vx, vy) in corners)
        {
            int Owner(int x, int y) => owner.TryGetValue((x, y), out int o) ? o : -1;
            int a = Owner(vx - 1, vy - 1), b = Owner(vx, vy - 1), d = Owner(vx - 1, vy), e = Owner(vx, vy);
            int any = a >= 0 ? a : b >= 0 ? b : d >= 0 ? d : e;
            if (any < 0) continue;
            var (bridge, dx, dy) = BridgeAt(a, b, d, e, sets[any]);
            if (bridge is not { Count: > 0 }) continue;
            Add(any, bridge[Mod(Hash(vx, vy), bridge.Count)], (vx + dx) * c, (vy + dy) * c);
        }
        foreach (var (i, list) in extra)
        {
            ref var it = ref items[i];
            it.Sprites = list;
            var bounds = it.Bounds;
            foreach (var layer in list) bounds.Union(SpriteBounds(it.PosX, it.PosY, layer));
            it.Bounds = bounds;
        }
    }

    /// <summary>
    /// The bridge for a corner whose four cells (top-left, top-right, bottom-left, bottom-right)
    /// have these owners (-1 for none), and where it goes relative to the corner, in cells; null
    /// when no seam between entities meets there. Wide bridges and crossings sit on the corner; a
    /// narrow one, where a seam reaches the structure's edge, sits on the edge cells' centre line
    /// (matched against the game's own screenshots).
    /// </summary>
    private static (IReadOnlyList<IReadOnlyList<SpriteLayer>>? Bridge, double Dx, double Dy) BridgeAt(
        int tl, int tr, int bl, int br, ConnectionSet set)
    {
        bool all = tl >= 0 && tr >= 0 && bl >= 0 && br >= 0;
        if (all)
        {
            if (tl == bl && tr == br && tl != tr) return (set.BridgeHorizontalWide, 0, 0);
            if (tl == tr && bl == br && tl != bl) return (set.BridgeVerticalWide, 0, 0);
            if (tl == tr && tr == bl && bl == br) return (null, 0, 0);
            return (set.BridgeCrossing, 0, 0);
        }
        if (tl < 0 && tr < 0 && bl >= 0 && br >= 0 && bl != br) return (set.BridgeHorizontalNarrow, 0, 0.5);
        if (bl < 0 && br < 0 && tl >= 0 && tr >= 0 && tl != tr) return (set.BridgeHorizontalNarrow, 0, -0.5);
        if (tl < 0 && bl < 0 && tr >= 0 && br >= 0 && tr != br) return (set.BridgeVerticalNarrow, 0.5, 0);
        if (tr < 0 && br < 0 && tl >= 0 && bl >= 0 && tl != bl) return (set.BridgeVerticalNarrow, -0.5, 0);
        return (null, 0, 0);
    }

    private static int FloorDiv(int a, int b) => (int)Math.Floor(a / (double)b);
    private static int Mod(int a, int b) => ((a % b) + b) % b;
    private static int Hash(int x, int y) => (int)((uint)(x * 73856093 ^ y * 19349663) >> 4);

    /// <summary>
    /// A blueprint is drawn as a space platform when it holds a platform hub or platform
    /// foundation tiles. (The blueprint doesn't say where it was made; this is what it shows.)
    /// </summary>
    private static bool IsPlatform(Format.Blueprint blueprint, Prototypes? prototypes)
    {
        foreach (var tile in blueprint.Tiles)
            if (tile.Name == "space-platform-foundation") return true;
        foreach (var e in blueprint.Entities)
            if (prototypes?.Find(e.Name)?.Type == "space-platform-hub") return true;
        return false;
    }

    /// <summary>The index of the building whose footprint (collision box) holds <paramref name="world"/>, or -1: what an inserter reaches.</summary>
    public int BuildingAt(Point world)
    {
        var near = new List<int>();
        Query(new Rect(world.X - 0.01, world.Y - 0.01, 0.02, 0.02), near);
        foreach (int i in near)
        {
            ref readonly var it = ref Items[i];
            if (world.X >= it.X && world.X < it.X + it.W && world.Y >= it.Y && world.Y < it.Y + it.H) return i;
        }
        return -1;
    }

    /// <summary>The index of the item whose footprint holds <paramref name="world"/> (the smallest, where several do), or -1.</summary>
    public int ItemAt(Point world)
    {
        var near = new List<int>();
        Query(new Rect(world.X - 0.01, world.Y - 0.01, 0.02, 0.02), near);
        int best = -1;
        double bestArea = double.MaxValue;
        bool bestVehicle = false;
        int bestPriority = int.MinValue;
        foreach (int i in near)
        {
            // By the selection box, as the game picks what is under the cursor; the smallest wins, except that a
            // vehicle wins over the track under it (the game's hover and right button take the vehicle, m5-plan §5 B4).
            var s = Items[i].Select;
            if (!InBox(s, Items[i].SelectAngle, world)) continue;
            bool vehicle = Items[i].Vehicle;
            int priority = Items[i].Priority;
            double area = s.Width * s.Height;
            // A vehicle first, then the higher selection_priority, then the smaller box.
            if (best < 0 || vehicle && !bestVehicle
                || vehicle == bestVehicle && (priority > bestPriority || priority == bestPriority && area < bestArea))
            {
                best = i;
                bestArea = area;
                bestVehicle = vehicle;
                bestPriority = priority;
            }
        }
        return best;
    }

    /// <summary>
    /// Whether any item's footprint overlaps <paramref name="box"/> (touching edges don't count);
    /// with <paramref name="collides"/>, only items it says collide (by their collision masks) count.
    /// </summary>
    /// <summary>The items whose footprint overlaps <paramref name="box"/> (and that <paramref name="collides"/> picks).</summary>
    public List<int> OverlapsAll(Rect box, Func<int, bool>? collides = null)
    {
        var near = new List<int>();
        Query(box, near);
        return near.Where(i =>
        {
            ref readonly var it = ref Items[i];
            return box.Left < it.X + it.W - 1e-6 && it.X < box.Right - 1e-6 && box.Top < it.Y + it.H - 1e-6 && it.Y < box.Bottom - 1e-6
                && (collides is null || collides(i));
        }).ToList();
    }

    public bool Overlaps(Rect box, Func<int, bool>? collides = null)
    {
        var near = new List<int>();
        Query(box, near);
        foreach (int i in near)
        {
            ref readonly var it = ref Items[i];
            if (box.Left < it.X + it.W - 1e-6 && it.X < box.Right - 1e-6 && box.Top < it.Y + it.H - 1e-6 && it.Y < box.Bottom - 1e-6
                && (collides is null || collides(i)))
                return true;
        }
        return false;
    }

    /// <summary>Where a sprite layer lands, in world tiles, for an entity at (x, y).</summary>
    public static Rect SpriteRect(double x, double y, SpriteLayer layer)
    {
        double w = layer.TilesWide, h = layer.TilesHigh;
        return new Rect(x + layer.ShiftX - w / 2, y + layer.ShiftY - h / 2, w, h);
    }

    /// <summary>What a sprite layer covers, in world tiles: <see cref="SpriteRect"/>, or the box around it once turned.</summary>
    public static Rect SpriteBounds(double x, double y, SpriteLayer layer)
    {
        var rect = SpriteRect(x, y, layer);
        if (layer.Angle == 0) return rect;
        double a = layer.Angle * Math.PI / 180, c = Math.Abs(Math.Cos(a)), s = Math.Abs(Math.Sin(a));
        double w = rect.Width * c + rect.Height * s, h = rect.Width * s + rect.Height * c;
        double cx = rect.X + rect.Width / 2, cy = rect.Y + rect.Height / 2;
        return new Rect(cx - w / 2, cy - h / 2, w, h);
    }

    /// <summary>Tiles as squares in their map colour, one shape per colour, with each row's runs merged.</summary>
    private static IReadOnlyList<TileShape> BuildTiles(Format.Blueprint blueprint, Prototypes? prototypes)
    {
        var tiles = blueprint.Tiles;
        if (tiles.Count == 0) return [];
        // One shape per kind of tile (its colour on the map, and its art).
        var byKind = tiles
            .GroupBy(t => (Color: prototypes?.TileColor(t.Name) ?? ((byte)90, (byte)90, (byte)90), Art: prototypes?.TileArtOf(t.Name)))
            .ToList();
        var shapes = new List<TileShape>();
        var all = tiles.Select(t => (t.X, t.Y)).ToHashSet();
        foreach (var group in byKind)
        {
            var geometry = new StreamGeometry { FillRule = FillRule.Nonzero };
            var runs = new List<Rect>();
            using (var ctx = geometry.Open())
            {
                foreach (var row in group.GroupBy(t => t.Y))
                {
                    var xs = row.Select(t => t.X).Distinct().Order().ToList();
                    int start = xs[0], end = xs[0];
                    foreach (int x in xs.Skip(1))
                    {
                        if (x == end + 1)
                        {
                            end = x;
                            continue;
                        }
                        runs.Add(new Rect(start, row.Key, end - start + 1, 1));
                        start = end = x;
                    }
                    runs.Add(new Rect(start, row.Key, end - start + 1, 1));
                }
                foreach (var run in runs) AddRect(ctx, run);
            }
            geometry.Freeze();
            var (r, g, b) = group.Key.Color;
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            var (under, over) = BuildEdges(group.Key.Art?.Edges, group, all);
            shapes.Add(new TileShape(brush, geometry, group.Key.Art, under, over, runs));
        }
        return shapes;
    }

    /// <summary>
    /// Edge pieces in the empty cells around one kind of tile (cells holding another kind of tile
    /// aren't empty): those under the tiles, then those over them.
    /// </summary>
    private static (List<EdgeDraw>? Under, List<EdgeDraw>? Over) BuildEdges(
        TileEdges? edges, IEnumerable<Format.BlueprintTile> tiles, HashSet<(int X, int Y)> all)
    {
        if (edges is null) return (null, null);
        var under = new List<EdgeDraw>();
        var over = new List<EdgeDraw>();
        foreach (var piece in TileEdges.Find(tiles.Select(t => (t.X, t.Y)).ToHashSet()))
        {
            if (all.Contains((piece.X, piece.Y)) || edges.Layer(piece) is not { } layer) continue;
            var draw = new EdgeDraw(SpriteRect(piece.X + 0.5, piece.Y + 0.5, layer), layer);
            (piece.Kind == EdgeKind.O ? over : under).Add(draw);
        }
        return (under, over);
    }

    /// <summary>A collision box's size in whole tiles: the game makes boxes a little smaller than their tiles.</summary>
    public static double Footprint(double size) => Placement.Tiles(size);
}

/// <summary>A pipe on a tile: its index among the blueprint's entities (minus one and less for one in hand), and its game data.</summary>
public readonly record struct PipeAt(int Index, EntityInfo Info);

/// <summary>A wall or gate on a tile: its item, its prototype, and its direction (a gate's line).</summary>
public readonly record struct WallAt(int Index, EntityInfo Info, int Direction);
