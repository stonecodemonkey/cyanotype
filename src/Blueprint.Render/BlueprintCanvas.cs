using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Blueprint.Render;

/// <summary>
/// Draws a <see cref="Scene"/> in OnRender: one element for the whole blueprint, never a control
/// per entity. The view maps world tiles to screen pixels: screen = (world - Origin) * Scale,
/// with 32 pixels a tile at zoom 1.
/// </summary>
public sealed class BlueprintCanvas : FrameworkElement
{
    public const double PixelsPerTile = 32;
    public const double MinScale = 0.5, MaxScale = 256;
    /// <summary>
    /// Below this many pixels a tile (zoom 0.75) only footprints are drawn, as the game turns to
    /// shaded squares when zoomed out. Detail costs one draw per entity, and WPF manages about
    /// 1,500 to 2,000 image draws a frame (see docs/m0-results.md); at this zoom a dense build on
    /// a 1920×960 view shows about 900 entities.
    /// </summary>
    public const double IconMinScale = 24;
    /// <summary>
    /// Below this, footprints are drawn without outlines, as shaded squares like the game's zoomed-out view.
    /// Outlines cost far more than fills: at 10 px/tile, outlining about 9,000 footprints dropped frames.
    /// </summary>
    public const double OutlineMinScale = 16;
    public const double GridMinScale = 16;

    private static readonly Brush Background = Frozen(new SolidColorBrush(Color.FromRgb(0x1E, 0x1F, 0x22)));
    private static readonly Pen GridPen = Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromRgb(0x2A, 0x2C, 0x30))), 1));
    private static readonly Brush QuestionBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xE0, 0xE0, 0xE0)));

    private readonly List<int> _visible = [];
    private readonly List<int> _cells = [];
    private Pen?[] _outlinePens = new Pen?[Styles.Count];
    private double _outlineScale;
    private readonly Stopwatch _renderWatch = new();
    private Scene? _scene;
    private IconCache? _icons;
    private Geometry? _question;
    private Point _dragStart;
    private Point _dragOrigin;
    private int _iconInvalidatePending;

    public BlueprintCanvas()
    {
        ClipToBounds = true;
        Focusable = true;
        // Text and lines look better snapped; images keep their quality when shrunk.
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
    }

    /// <summary>Raised after the view moves (pan or zoom) or the scene changes.</summary>
    public event EventHandler? ViewChanged;

    /// <summary>The world tile at the top-left corner of the control.</summary>
    public Point Origin { get; private set; }

    /// <summary>Pixels per tile.</summary>
    public double Scale { get; private set; } = PixelsPerTile;

    public double Zoom => Scale / PixelsPerTile;

    public Scene? Scene
    {
        get => _scene;
        set
        {
            _scene = value;
            InvalidateVisual();
            ViewChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public IconCache? Icons
    {
        get => _icons;
        set
        {
            if (_icons is not null) _icons.IconLoaded -= OnIconLoaded;
            _icons = value;
            if (_icons is not null) _icons.IconLoaded += OnIconLoaded;
            InvalidateVisual();
        }
    }

    /// <summary>How long the last OnRender took, in milliseconds (building the drawing, not composing it).</summary>
    public double LastRenderMs { get; private set; }

    /// <summary>Entities in the last frame: those in view with icons on, else all in the cells drawn.</summary>
    public int LastVisibleCount { get; private set; }

    public Rect ViewInWorld => new(Origin, new Size(ActualWidth / Scale, ActualHeight / Scale));

    public void SetView(Point origin, double scale)
    {
        Origin = origin;
        Scale = Math.Clamp(scale, MinScale, MaxScale);
        InvalidateVisual();
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Centres the view on a world point.</summary>
    public void CenterOn(Point world, double scale)
    {
        scale = Math.Clamp(scale, MinScale, MaxScale);
        SetView(new Point(world.X - ActualWidth / 2 / scale, world.Y - ActualHeight / 2 / scale), scale);
    }

    /// <summary>Fits the whole blueprint in view, with a margin.</summary>
    public void FitToView()
    {
        if (_scene is null || _scene.Bounds.IsEmpty || ActualWidth <= 0 || ActualHeight <= 0) return;
        Rect b = _scene.Bounds;
        double scale = Math.Min(ActualWidth / (b.Width + 4), ActualHeight / (b.Height + 4));
        scale = Math.Min(scale, PixelsPerTile * 2);
        CenterOn(new Point(b.X + b.Width / 2, b.Y + b.Height / 2), scale);
    }

    /// <summary>Zooms by <paramref name="factor"/>, keeping the world point under <paramref name="screen"/> still.</summary>
    public void ZoomAt(Point screen, double factor)
    {
        double newScale = Math.Clamp(Scale * factor, MinScale, MaxScale);
        var world = new Point(Origin.X + screen.X / Scale, Origin.Y + screen.Y / Scale);
        SetView(new Point(world.X - screen.X / newScale, world.Y - screen.Y / newScale), newScale);
    }

    protected override void OnRender(DrawingContext dc)
    {
        _renderWatch.Restart();
        var size = new Rect(RenderSize);
        dc.DrawRectangle(Background, null, size);

        var scene = _scene;
        if (scene is null)
        {
            LastVisibleCount = 0;
            LastRenderMs = _renderWatch.Elapsed.TotalMilliseconds;
            return;
        }

        double s = Scale, ox = Origin.X, oy = Origin.Y;
        Rect view = ViewInWorld;
        if (s >= GridMinScale) DrawGrid(dc, view);

        // Footprints: one shape per cell and style (WPF's cost is per draw, not per rectangle).
        DrawFootprints(dc, scene, view, outlines: s >= OutlineMinScale);
        if (s < IconMinScale || _icons is null)
        {
            LastRenderMs = _renderWatch.Elapsed.TotalMilliseconds;
            return;
        }

        // Icons: one draw each, only for entities in view.
        _visible.Clear();
        scene.Query(view, _visible);
        double devicePixelsPerTile = s * VisualTreeHelper.GetDpi(this).DpiScaleX;
        var items = scene.Items;
        foreach (int i in _visible)
        {
            ref readonly var it = ref items[i];
            var iconRect = new Rect((it.IconX - ox) * s, (it.IconY - oy) * s, it.IconSize * s, it.IconSize * s);
            if (it.Unknown)
                DrawQuestion(dc, iconRect);
            else if (it.Icon is not null && _icons.Get(it.Icon, it.IconSize * devicePixelsPerTile) is { } image)
                dc.DrawImage(image, iconRect);
        }

        LastVisibleCount = _visible.Count;
        LastRenderMs = _renderWatch.Elapsed.TotalMilliseconds;
    }

    /// <summary>Every cell's footprints as one shape per style, under one transform; outlined when zoomed in enough.</summary>
    private void DrawFootprints(DrawingContext dc, Scene scene, Rect view, bool outlines)
    {
        _cells.Clear();
        scene.CellsInView(view, _cells);
        // The shapes are in tiles, so a 1-pixel outline is 1/Scale tiles thick: one pen per style per frame.
        if (outlines && _outlineScale != Scale)
        {
            for (int style = 0; style < _outlinePens.Length; style++) _outlinePens[style] = null;
            _outlineScale = Scale;
        }
        int count = 0;
        dc.PushTransform(new MatrixTransform(Scale, 0, 0, Scale, -Origin.X * Scale, -Origin.Y * Scale));
        foreach (int cell in _cells)
        {
            foreach (var shape in scene.ShapesOf(cell))
                dc.DrawGeometry(Styles.Fill(shape.Style), outlines ? OutlinePen(shape.Style) : null, shape.Geometry);
            count += scene.CountIn(cell);
        }
        dc.Pop();
        LastVisibleCount = count;
    }

    private Pen OutlinePen(int style)
    {
        if (style >= _outlinePens.Length) Array.Resize(ref _outlinePens, Styles.Count);
        if (_outlinePens[style] is { } pen) return pen;
        pen = new Pen(Styles.Outline(style).Brush, 1 / Scale);
        pen.Freeze();
        return _outlinePens[style] = pen;
    }

    private void DrawGrid(DrawingContext dc, Rect view)
    {
        double s = Scale;
        double half = 0.5; // a 1-pixel line on a pixel's centre stays crisp
        for (double x = Math.Floor(view.Left); x <= view.Right; x++)
        {
            double sx = Math.Round((x - Origin.X) * s) + half;
            dc.DrawLine(GridPen, new Point(sx, 0), new Point(sx, ActualHeight));
        }
        for (double y = Math.Floor(view.Top); y <= view.Bottom; y++)
        {
            double sy = Math.Round((y - Origin.Y) * s) + half;
            dc.DrawLine(GridPen, new Point(0, sy), new Point(ActualWidth, sy));
        }
    }

    private void DrawQuestion(DrawingContext dc, Rect target)
    {
        _question ??= BuildQuestion();
        dc.PushTransform(new MatrixTransform(target.Width, 0, 0, target.Height, target.X, target.Y));
        dc.DrawGeometry(QuestionBrush, null, _question);
        dc.Pop();
    }

    /// <summary>A "?" in a unit square.</summary>
    private Geometry BuildQuestion()
    {
        var text = new FormattedText("?", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 100, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        Geometry g = text.BuildGeometry(new Point(0, 0));
        Rect b = g.Bounds;
        double k = 0.7 / Math.Max(b.Width, b.Height);
        var placed = g.Clone();
        placed.Transform = new MatrixTransform(k, 0, 0, k, 0.5 - (b.X + b.Width / 2) * k, 0.5 - (b.Y + b.Height / 2) * k);
        var flat = placed.GetFlattenedPathGeometry();
        flat.Freeze();
        return flat;
    }

    private void OnIconLoaded()
    {
        // Icons arrive in bursts: one redraw for the lot.
        if (Interlocked.Exchange(ref _iconInvalidatePending, 1) == 0)
            Dispatcher.BeginInvoke(() =>
            {
                Interlocked.Exchange(ref _iconInvalidatePending, 0);
                InvalidateVisual();
            }, System.Windows.Threading.DispatcherPriority.Background);
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.ChangedButton is MouseButton.Right or MouseButton.Middle && CaptureMouse())
        {
            _dragStart = e.GetPosition(this);
            _dragOrigin = Origin;
            Cursor = Cursors.SizeAll;
            e.Handled = true;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!IsMouseCaptured) return;
        Point p = e.GetPosition(this);
        SetView(new Point(_dragOrigin.X - (p.X - _dragStart.X) / Scale, _dragOrigin.Y - (p.Y - _dragStart.Y) / Scale), Scale);
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (IsMouseCaptured && e.ChangedButton is MouseButton.Right or MouseButton.Middle)
        {
            ReleaseMouseCapture();
            Cursor = null;
            e.Handled = true;
        }
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        ZoomAt(e.GetPosition(this), Math.Pow(1.2, e.Delta / 120.0));
        e.Handled = true;
    }

    private static T Frozen<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }
}
