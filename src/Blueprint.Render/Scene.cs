using System.Windows;
using System.Windows.Media;
using Blueprint.GameData;

namespace Blueprint.Render;

/// <summary>One entity, ready to draw: its rectangle in tiles, its style and its icon.</summary>
public struct SceneItem
{
    /// <summary>The collision box in world tiles (left, top, width, height).</summary>
    public double X, Y, W, H;
    /// <summary>The icon's square, in world tiles: its left, top and side.</summary>
    public double IconX, IconY, IconSize;
    public int Style;
    public IconLayer? Icon;
    /// <summary>The entity's name isn't in the prototypes (a mod that isn't installed).</summary>
    public bool Unknown;
}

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
    private readonly double _maxHalfExtent;
    private CellShapes[]?[]? _cellShapes;

    public Scene(SceneItem[] items)
    {
        Items = items;
        if (items.Length == 0)
        {
            Bounds = Rect.Empty;
            _cellStart = [0, 0];
            _cellItems = [];
            _cellsX = _cellsY = 1;
            return;
        }

        double l = double.MaxValue, t = double.MaxValue, r = double.MinValue, b = double.MinValue;
        foreach (ref readonly var it in items.AsSpan())
        {
            l = Math.Min(l, Math.Min(it.X, it.IconX));
            t = Math.Min(t, Math.Min(it.Y, it.IconY));
            r = Math.Max(r, Math.Max(it.X + it.W, it.IconX + it.IconSize));
            b = Math.Max(b, Math.Max(it.Y + it.H, it.IconY + it.IconSize));
            _maxHalfExtent = Math.Max(_maxHalfExtent, Math.Max(Math.Max(it.W, it.H), it.IconSize) / 2);
        }
        Bounds = new Rect(l, t, r - l, b - t);

        _originCellX = (int)Math.Floor(l / CellSize);
        _originCellY = (int)Math.Floor(t / CellSize);
        _cellsX = (int)Math.Floor(r / CellSize) - _originCellX + 1;
        _cellsY = (int)Math.Floor(b / CellSize) - _originCellY + 1;

        // Each item goes in the cell of its centre; a query widens the view by the largest half-size.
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

    /// <summary>Everything drawn, in world tiles.</summary>
    public Rect Bounds { get; }

    public int UnknownCount => Items.Count(i => i.Unknown);

    /// <summary>Adds to <paramref name="result"/> the index of every item that may touch <paramref name="view"/> (world tiles).</summary>
    public void Query(Rect view, List<int> result)
    {
        if (Items.Length == 0 || view.IsEmpty) return;
        int x0 = Math.Max(0, (int)Math.Floor((view.Left - _maxHalfExtent) / CellSize) - _originCellX);
        int y0 = Math.Max(0, (int)Math.Floor((view.Top - _maxHalfExtent) / CellSize) - _originCellY);
        int x1 = Math.Min(_cellsX - 1, (int)Math.Floor((view.Right + _maxHalfExtent) / CellSize) - _originCellX);
        int y1 = Math.Min(_cellsY - 1, (int)Math.Floor((view.Bottom + _maxHalfExtent) / CellSize) - _originCellY);
        for (int cy = y0; cy <= y1; cy++)
        {
            for (int cx = x0; cx <= x1; cx++)
            {
                int cell = cy * _cellsX + cx;
                for (int k = _cellStart[cell]; k < _cellStart[cell + 1]; k++)
                {
                    int i = _cellItems[k];
                    ref readonly var it = ref Items[i];
                    double left = Math.Min(it.X, it.IconX), top = Math.Min(it.Y, it.IconY);
                    double right = Math.Max(it.X + it.W, it.IconX + it.IconSize);
                    double bottom = Math.Max(it.Y + it.H, it.IconY + it.IconSize);
                    if (right >= view.Left && left <= view.Right && bottom >= view.Top && top <= view.Bottom)
                        result.Add(i);
                }
            }
        }
    }

    public int CountIn(int cell) => _cellStart[cell + 1] - _cellStart[cell];

    /// <summary>One cell's footprints in one style, as a single frozen shape in world tiles.</summary>
    public readonly record struct CellShapes(int Style, Geometry Geometry);

    /// <summary>Adds the index of every cell that may hold something in <paramref name="view"/> (world tiles).</summary>
    public void CellsInView(Rect view, List<int> result)
    {
        if (Items.Length == 0 || view.IsEmpty) return;
        int x0 = Math.Max(0, (int)Math.Floor((view.Left - _maxHalfExtent) / CellSize) - _originCellX);
        int y0 = Math.Max(0, (int)Math.Floor((view.Top - _maxHalfExtent) / CellSize) - _originCellY);
        int x1 = Math.Min(_cellsX - 1, (int)Math.Floor((view.Right + _maxHalfExtent) / CellSize) - _originCellX);
        int y1 = Math.Min(_cellsY - 1, (int)Math.Floor((view.Bottom + _maxHalfExtent) / CellSize) - _originCellY);
        for (int cy = y0; cy <= y1; cy++)
            for (int cx = x0; cx <= x1; cx++)
                if (_cellStart[cy * _cellsX + cx + 1] > _cellStart[cy * _cellsX + cx])
                    result.Add(cy * _cellsX + cx);
    }

    /// <summary>
    /// A cell's footprints merged into one shape per style, built the first time it is asked for.
    /// Zoomed far out this turns thousands of rectangles into a few hundred draws: WPF's cost
    /// is per draw, not per rectangle.
    /// </summary>
    public CellShapes[] ShapesOf(int cell)
    {
        _cellShapes ??= new CellShapes[]?[_cellsX * _cellsY];
        if (_cellShapes[cell] is { } built) return built;

        var byStyle = new Dictionary<int, StreamGeometry>();
        var contexts = new Dictionary<int, StreamGeometryContext>();
        for (int k = _cellStart[cell]; k < _cellStart[cell + 1]; k++)
        {
            ref readonly var it = ref Items[_cellItems[k]];
            if (!contexts.TryGetValue(it.Style, out var ctx))
            {
                var geometry = new StreamGeometry { FillRule = FillRule.Nonzero };
                byStyle[it.Style] = geometry;
                contexts[it.Style] = ctx = geometry.Open();
            }
            ctx.BeginFigure(new Point(it.X, it.Y), isFilled: true, isClosed: true);
            ctx.PolyLineTo([new Point(it.X + it.W, it.Y), new Point(it.X + it.W, it.Y + it.H), new Point(it.X, it.Y + it.H)],
                isStroked: false, isSmoothJoin: false);
        }
        var shapes = new CellShapes[byStyle.Count];
        int n = 0;
        foreach (var (style, geometry) in byStyle)
        {
            contexts[style].Close();
            geometry.Freeze();
            shapes[n++] = new CellShapes(style, geometry);
        }
        return _cellShapes[cell] = shapes;
    }

    /// <summary>Lays out a blueprint's entities. Without prototypes every entity is unknown.</summary>
    public static Scene Build(Format.Blueprint blueprint, Prototypes? prototypes)
    {
        var entities = blueprint.Entities;
        var items = new SceneItem[entities.Count];
        for (int i = 0; i < items.Length; i++)
        {
            var e = entities[i];
            EntityInfo? info = prototypes?.Find(e.Name);
            Box box = info?.CollisionBox ?? new Box(-0.5, -0.5, 0.5, 0.5);
            if (e.IsTurned) box = new Box(box.Top, box.Left, box.Bottom, box.Right); // swap width and height

            // The icon fills most of the entity's footprint in whole tiles (a pipe's box is under a tile).
            double tilesW = Footprint(box.Width), tilesH = Footprint(box.Height);
            double iconSize = Math.Min(tilesW, tilesH) * 0.8;
            double cx = e.X + (box.Left + box.Right) / 2, cy = e.Y + (box.Top + box.Bottom) / 2;

            items[i] = new SceneItem
            {
                X = e.X + box.Left,
                Y = e.Y + box.Top,
                W = box.Width,
                H = box.Height,
                IconX = cx - iconSize / 2,
                IconY = cy - iconSize / 2,
                IconSize = iconSize,
                Style = info is null ? Styles.UnknownStyle : Styles.For(info.Type),
                Icon = info?.Icon.Count > 0 ? info.Icon[0] : null,
                Unknown = info is null,
            };
        }
        return new Scene(items);
    }

    /// <summary>A collision box's size in whole tiles: the game makes boxes a little smaller than their tiles.</summary>
    public static double Footprint(double size) => Math.Max(1, Math.Ceiling(size - 0.01));
}
