using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.GameData;

namespace Blueprint.Render;

/// <summary>
/// Draws a <see cref="Scene"/> in OnRender: one element for the whole blueprint, never a control
/// per entity. The view maps world tiles to screen pixels: screen = (world - Origin) * Scale,
/// with 32 pixels a tile at zoom 1.
/// </summary>
public sealed partial class BlueprintCanvas : FrameworkElement
{
    public const double PixelsPerTile = 32;
    public const double MaxScale = 256;
    /// <summary>
    /// Below this many pixels a tile (the game's zoom 0.3) only footprints are drawn, as the game turns to shaded squares
    /// when zoomed out: two roboports at their greatest distance are seen in detail, as there. It was 24 until 2027-01-01,
    /// for speed: drawing every picture again for each frame was too slow farther out, so scrolling slides blocks drawn
    /// before (BlueprintCanvas.Blocks.cs). Set only by --detail, to time others.
    /// </summary>
    public static double DetailMinScale { get; set; } = 9.6;
    /// <summary>
    /// Below this, footprints are drawn without outlines, as shaded squares like the game's zoomed-out view.
    /// Outlines cost far more than fills: at 10 px/tile, outlining about 9,000 footprints dropped frames.
    /// </summary>
    public const double OutlineMinScale = 16;
    public const double GridMinScale = 16;
    /// <summary>How dark shadows are: the game draws them at about half strength.</summary>
    public const double ShadowOpacity = 0.5;
    /// <summary>A quality badge's side on a building of two tiles or more, in tiles (half that on one of one tile).</summary>
    public const double QualityBadgeTiles = 0.5;

    private static readonly Brush Background = Frozen(new SolidColorBrush(Color.FromRgb(0x1E, 0x1F, 0x22)));
    private Pen _gridPen = GridPenOf(Color.FromRgb(0x2A, 0x2C, 0x30));
    private static Pen GridPenOf(Color color) => Frozen(new Pen(Frozen(new SolidColorBrush(color)), 1));

    /// <summary>The grid lines' colour, set by the app from its theme (docs/theme.md §5); the dark grey of before by default.</summary>
    public Color GridColor
    {
        get => _gridColor;
        set
        {
            _gridColor = value;
            _gridPen = GridPenOf(value);
            InvalidateVisual();
        }
    }
    private Color _gridColor = Color.FromRgb(0x2A, 0x2C, 0x30);
    /// <summary>Wires are this thick, in tiles (about 1 pixel at the game's default zoom, as the game draws them), and their shadows likewise.</summary>
    public const double WireThickness = 0.03;
    private static readonly Pen[] WirePens =
    [
        Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromRgb(0xD8, 0x84, 0x48))), WireThickness)), // copper
        Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromRgb(0xD0, 0x30, 0x2C))), WireThickness)), // red
        Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromRgb(0x3C, 0xB0, 0x40))), WireThickness)), // green
    ];
    private static readonly Pen WireShadowPen = Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromArgb(0x60, 0, 0, 0))), WireThickness));
    private static readonly Brush QuestionBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xE0, 0xE0, 0xE0)));

    private readonly List<int> _visible = [];
    /// <summary>Sprite draws of a frame: render layer, then entity order from the top down, then the entity's own layer order.</summary>
    private readonly List<(int Layer, double Y, int Rank, int Item, int Index)> _draws = [];
    private readonly List<int> _sorted = [];
    private SpriteCache? _sprites;
    private readonly List<int> _cells = [];
    private Pen?[] _outlinePens = new Pen?[Styles.Count];
    private double _outlineScale;
    private readonly Stopwatch _renderWatch = new();
    private Scene? _scene;
    private IconCache? _icons;
    private Geometry? _question;
    private Point _dragStart;
    private Point _pressedAt; // where the button went down: a zoom during the drag moves _dragStart, and a click is told by this
    private readonly WheelClicks _wheel = new();
    private Point _dragOrigin;
    private int _iconInvalidatePending;
    private readonly HashSet<Key> _panKeys = [];
    private ScreenClock? _panClock;
    private long _lastPanFrame;
    private double _panFrameSeconds = 1.0 / 60;
    private bool _panning, _panStepping, _dragArmed, _dragPanning, _pressing;

    /// <summary>The view is moving, under a held key or dragged: what the cursor passes over isn't being pointed at.</summary>
    public bool Panning => MovingByKey || _dragPanning;

    private bool MovingByKey => _panning || _panStepping;

    /// <summary>A mouse button is at work on the blueprint (placing, a box, settings pasted, mining), not moving the view.</summary>
    public bool ButtonBusy => _pressing || _placing || _selecting || _shiftDragging || _rightHeld;

    /// <summary>How fast W, A, S, D and the arrow keys move the view, in screen pixels a second, as the game's remote view does at any zoom (matched by eye with the user).</summary>
    public const double KeyPanSpeed = 2000;

    /// <summary>
    /// A still picture, as a building's window shows the building: on the game's checkered ground, with no
    /// grid, and no mouse or keys.
    /// </summary>
    public bool Picture
    {
        get => _picture;
        set
        {
            _picture = value;
            IsHitTestVisible = !value;
            Focusable = !value;
            InvalidateVisual();
        }
    }
    private bool _picture;

    /// <summary>Whether the tile grid is drawn (when zoomed in far enough); off for a plain dark ground, as the blueprint
    /// tool's Preview pane has (blueprint-tool §4.1).</summary>
    public bool ShowGrid
    {
        get => _showGrid;
        set
        {
            _showGrid = value;
            InvalidateVisual();
        }
    }
    private bool _showGrid = true;

    /// <summary>The checkered ground of the game's building windows: squares of one tile, in two greys.</summary>
    private Brush Checkers
    {
        get
        {
            double size = Scale * 2;
            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(CheckerLight, null, new RectangleGeometry(new Rect(0, 0, size, size))));
            group.Children.Add(new GeometryDrawing(CheckerDark, null, new RectangleGeometry(new Rect(0, 0, size / 2, size / 2))));
            group.Children.Add(new GeometryDrawing(CheckerDark, null, new RectangleGeometry(new Rect(size / 2, size / 2, size / 2, size / 2))));
            var brush = new DrawingBrush(group)
            {
                TileMode = TileMode.Tile, Viewport = new Rect(-Origin.X * Scale, -Origin.Y * Scale, size, size),
                ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.None,
            };
            brush.Freeze();
            return brush;
        }
    }
    private static readonly Brush CheckerLight = Frozen(new SolidColorBrush(Color.FromRgb(0x4A, 0x4A, 0x4A)));
    private static readonly Brush CheckerDark = Frozen(new SolidColorBrush(Color.FromRgb(0x3E, 0x3E, 0x3E)));

    public BlueprintCanvas()
    {
        ClipToBounds = true;
        Focusable = true;
        Loaded += (_, _) => Focus(); // so W, A, S, D pan straight away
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

    /// <summary>The building or buildings in hand, drawn see-through at the cursor; null for an empty hand.</summary>
    public Ghost? Ghost
    {
        get => _ghost;
        set
        {
            _ghost = value;
            InvalidateVisual();
        }
    }

    private Ghost? _ghost;
    private bool _placing;

    /// <summary>
    /// Placed buildings the game wouldn't build as they stand: footprints tinted red where it
    /// refuses them (the surface's conditions), amber where it waits for the tiles (off the foundation).
    /// </summary>
    public IReadOnlyList<(Rect Footprint, bool Refused)> Problems
    {
        get => _problems;
        set
        {
            _problems = value;
            InvalidateVisual();
        }
    }

    private IReadOnlyList<(Rect Footprint, bool Refused)> _problems = [];

    /// <summary>
    /// The building being mined with the right button held: its footprint, outlined, and how far
    /// along it is (0 to 1), drawn as a bar under it; null when nothing is being mined.
    /// </summary>
    public (Rect Footprint, double Progress)? Mining
    {
        get => _mining;
        set
        {
            if (_mining == value) return;
            _mining = value;
            InvalidateVisual();
        }
    }

    private (Rect Footprint, double Progress)? _mining;

    /// <summary>
    /// The areas of beacons to draw on the ground, in world tiles, in the game's yellow; Layers: how many times over (the
    /// hand's own is drawn twice). Areas that overlap get stronger there, as in the game.
    /// </summary>
    public IReadOnlyList<(Rect Box, int Layers)> Areas
    {
        get => _areas;
        set
        {
            if (_areas.Count == 0 && value.Count == 0) return;
            _areas = value;
            InvalidateVisual();
        }
    }
    private IReadOnlyList<(Rect Box, int Layers)> _areas = [];

    /// <summary>
    /// Turrets' ranges to draw on the ground (docs/turret-range.md), each at its turret's quality. Those of one look are
    /// one shape, so the tint stays even where they overlap; the hand's green goes over the placed turrets' red.
    /// </summary>
    public IReadOnlyList<(TurretRange Range, double X, double Y, int Direction, RangeLook Look)> Ranges
    {
        set
        {
            if (_ranges.Count == 0 && value.Count == 0) return;
            // The placed turrets' stay the same as the hand moves, and there can be hundreds: their shape is kept.
            var placed = value.Where(r => r.Look == RangeLook.Placed).ToList();
            if (!placed.SequenceEqual(_placedRanges.Of)) _placedRanges = (placed, RangeShape(placed));
            _ranges = value.GroupBy(r => r.Look).OrderBy(g => g.Key)
                .Select(g => (RangeBrush(g.Key), g.Key == RangeLook.Placed ? _placedRanges.Shape : RangeShape(g))).ToList();
            InvalidateVisual();
        }
    }
    private IReadOnlyList<(Brush Brush, Geometry Shape)> _ranges = [];
    private (List<(TurretRange Range, double X, double Y, int Direction, RangeLook Look)> Of, Geometry Shape) _placedRanges = ([], Geometry.Empty);

    private static Brush RangeBrush(RangeLook look) => look switch
    {
        RangeLook.Placed => PlacedRangeBrush,
        RangeLook.Artillery => ArtilleryRangeBrush,
        _ => OwnRangeBrush,
    };

    private static Geometry RangeShape(IEnumerable<(TurretRange Range, double X, double Y, int Direction, RangeLook Look)> ranges)
    {
        var shape = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var c = shape.Open())
            foreach (var r in ranges)
                foreach (var edge in TurretRanges.Edges(r.Range, r.X, r.Y, r.Direction))
                {
                    c.BeginFigure(new Point(edge[0].X, edge[0].Y), isFilled: true, isClosed: true);
                    c.PolyLineTo(edge.Skip(1).Select(p => new Point(p.X, p.Y)).ToList(), isStroked: false, isSmoothJoin: false);
                }
        shape.Freeze();
        return shape;
    }

    /// <summary>
    /// What poles power and roboports cover, to draw on the ground (docs/power-and-robots.md §4). Each look is one shape,
    /// so its tint stays even where areas overlap, and green is left out where orange is: the game doesn't mix them.
    /// </summary>
    public IReadOnlyList<(Rect Box, AreaLook Look)> Coverage
    {
        set
        {
            if (value.SequenceEqual(_coverageOf)) return; // the same over one building: its shapes are kept
            _coverageOf = value;
            List<Box> Boxes(AreaLook look) => value.Where(a => a.Look == look).Select(a => new Box(a.Box.Left, a.Box.Top, a.Box.Right, a.Box.Bottom)).ToList();
            _coverage = value.Select(a => a.Look).Distinct().Order().Select(look => (CoverageBrushes[(int)look],
                Union(AreaCut.Without(Boxes(look), look == AreaLook.Construction ? Boxes(AreaLook.Logistic) : [])))).ToList();
            InvalidateVisual();
        }
    }
    private IReadOnlyList<(Rect Box, AreaLook Look)> _coverageOf = [];
    private IReadOnlyList<(Brush Brush, Geometry Shape)> _coverage = [];

    private static Geometry Union(List<Box> boxes)
    {
        var union = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var c = union.Open())
            foreach (var box in boxes)
            {
                c.BeginFigure(new Point(box.Left, box.Top), isFilled: true, isClosed: true);
                c.LineTo(new Point(box.Right, box.Top), isStroked: false, isSmoothJoin: false);
                c.LineTo(new Point(box.Right, box.Bottom), isStroked: false, isSmoothJoin: false);
                c.LineTo(new Point(box.Left, box.Bottom), isStroked: false, isSmoothJoin: false);
            }
        union.Freeze();
        return union;
    }

    /// <summary>The lines between joined roboports, middle to middle, in world tiles; drawn over the buildings.</summary>
    public IReadOnlyList<(Point From, Point To)> Links
    {
        set
        {
            if (value.SequenceEqual(_links)) return;
            _links = value;
            InvalidateVisual();
        }
    }
    private IReadOnlyList<(Point From, Point To)> _links = [];
    private (double Scale, Pen? Edge, Pen? Middle) _linkPens;

    /// <summary>The pipe networks under the cursor (docs/pipe-network.md), drawn over buildings and wires, under alt mode's icons; null for none.</summary>
    public NetworkPicture? Network
    {
        get => _network;
        set
        {
            if (ReferenceEquals(_network, value)) return;
            _network = value;
            InvalidateVisual();
        }
    }

    private NetworkPicture? _network;

    /// <summary>The overextended pipelines (docs/pipeline-extent.md), always drawn.</summary>
    public IReadOnlyList<OverextendedPipeline> Overextended
    {
        get => _overextended;
        set
        {
            if (_overextended.Count == 0 && value.Count == 0) return;
            _overextended = value;
            InvalidateVisual();
        }
    }

    private IReadOnlyList<OverextendedPipeline> _overextended = [];

    /// <summary>The red drop on an overextended pipeline (<see cref="Prototypes.PipelineDisabled"/>).</summary>
    public SpriteLayer? OverextendedMark { get; set; }

    /// <summary>
    /// The game's cursor boxes to draw, in world tiles: yellow round what is under the cursor, red
    /// where it can't be acted on, blue round what a pole in hand would power, ...
    /// </summary>
    public IReadOnlyList<(Rect Box, CursorBox Art, double Angle)> CursorBoxes
    {
        get => _cursorBoxes;
        set
        {
            if (value.SequenceEqual(_cursorBoxes)) return; // the cursor moved within one building: nothing to redraw
            _cursorBoxes = value;
            InvalidateVisual();
        }
    }

    private IReadOnlyList<(Rect Box, CursorBox Art, double Angle)> _cursorBoxes = [];

    /// <summary>
    /// A gridded blueprint's cell, in world tiles (docs/blueprint-setup.md §4.2): a green dashed frame, as the game's
    /// preview draws it, and faint ones a cell around it to line neighbours up by. Null for none.
    /// </summary>
    public Rect? GridCell
    {
        get => _gridCell;
        set
        {
            if (_gridCell == value) return;
            _gridCell = value;
            InvalidateVisual();
        }
    }

    private Rect? _gridCell;

    private static readonly Brush GridCellBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x50, 0xE0, 0x50)));
    private static readonly Brush GridRepeatBrush = Frozen(new SolidColorBrush(Color.FromArgb(0x60, 0x50, 0xE0, 0x50)));

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }

    private void DrawGridCell(DrawingContext dc)
    {
        if (_gridCell is not { } cell) return;
        double s = Scale;
        var repeat = new Pen(GridRepeatBrush, 1 / s) { DashStyle = new DashStyle([4, 4], 0) };
        repeat.Freeze();
        for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
                if (i != 0 || j != 0) dc.DrawRectangle(null, repeat, new Rect(cell.X + i * cell.Width, cell.Y + j * cell.Height, cell.Width, cell.Height));
        var pen = new Pen(GridCellBrush, 2 / s) { DashStyle = new DashStyle([4, 3], 0) };
        pen.Freeze();
        dc.DrawRectangle(null, pen, cell);
    }

    /// <summary>
    /// The blueprint tool's box while "Set up new blueprint" is open (docs/blueprint-tool.md §4.1): it stays drawn in the
    /// tool's blue. Null for none.
    /// </summary>
    public Rect? KeptBox
    {
        get => _keptBox;
        set
        {
            if (_keptBox == value) return;
            _keptBox = value;
            InvalidateVisual();
        }
    }

    private Rect? _keptBox;

    /// <summary>The kept box's border: the blueprint tool's select.border_color.</summary>
    public Color KeptBoxBorder { get; set; } = Color.FromRgb(57, 156, 251);

    /// <summary>
    /// What "Set up new blueprint" leaves out (§4.1), tinted cyan as the game's preview tints a building removed from it:
    /// selection boxes in world tiles, each turned by its angle.
    /// </summary>
    public IReadOnlyList<(Rect Box, double Angle)> LeftOut
    {
        get => _leftOut;
        set
        {
            if (_leftOut.Count == 0 && value.Count == 0) return;
            _leftOut = value;
            InvalidateVisual();
        }
    }

    private IReadOnlyList<(Rect Box, double Angle)> _leftOut = [];

    private static readonly Brush LeftOutBrush = Frozen(new SolidColorBrush(Color.FromArgb(0x80, 0x20, 0xB8, 0xD0)));

    private void DrawLeftOut(DrawingContext dc)
    {
        foreach (var (box, angle) in _leftOut)
        {
            if (angle != 0) dc.PushTransform(new RotateTransform(angle, box.X + box.Width / 2, box.Y + box.Height / 2));
            dc.DrawRectangle(LeftOutBrush, null, box);
            if (angle != 0) dc.Pop();
        }
        if (_keptBox is { } kept)
        {
            var pen = new Pen(new SolidColorBrush(KeptBoxBorder), 1.5 / Scale);
            pen.Freeze();
            dc.DrawRectangle(null, pen, kept);
        }
    }

    /// <summary>
    /// The game's marks over everything, at points in world tiles, each layer turned its way: an
    /// inserter's yellow bar where it picks up and yellow triangle where it drops.
    /// </summary>
    public IReadOnlyList<(double X, double Y, SpriteLayer Sprite)> Marks
    {
        get => _marks;
        set
        {
            if (value.SequenceEqual(_marks)) return;
            _marks = value;
            InvalidateVisual();
        }
    }

    private IReadOnlyList<(double X, double Y, SpriteLayer Sprite)> _marks = [];

    /// <summary>
    /// Alt mode, as the game's: what each building is set to drawn over it (<see cref="AltMarks"/>),
    /// and buildings' quality badges, which the game shows only then.
    /// </summary>
    public bool AltMode
    {
        get => _altMode;
        set
        {
            if (_altMode == value) return;
            _altMode = value;
            InvalidateVisual();
        }
    }

    private bool _altMode;

    /// <summary>
    /// The right button went down over the canvas (true) or came up (false): held, it mines
    /// what is under the cursor, as in the game.
    /// </summary>
    public event Action<bool>? MiningButton;

    private bool _rightHeld;

    /// <summary>The world point under the mouse, as it moves over the canvas.</summary>
    public event Action<Point>? WorldMouseMove;

    /// <summary>
    /// Left click, or left drag over new ground, with something in hand: place it at this world
    /// point. The flag is true for the click, false along the drag.
    /// </summary>
    public event Action<Point, bool>? PlaceRequested;

    /// <summary>The left button came up (or the mouse was taken away) after a click or drag that placed.</summary>
    public event Action? PlaceEnded;

    /// <summary>A left click with nothing in hand (pressed and let go without dragging), at this world point.</summary>
    public event Action<Point>? Clicked;

    /// <summary>
    /// Shift+right press at this world point: true when it was taken (the game's copy of settings), so the button
    /// doesn't also start mining; false lets it mine as without Shift.
    /// </summary>
    public Func<Point, bool>? ShiftRightPress;

    /// <summary>
    /// Shift+left press with nothing placing, at this world point: true when it starts a Shift drag (the game's paste
    /// of settings), reported along the drag by <see cref="ShiftDragged"/> and ended by <see cref="ShiftDragEnded"/>;
    /// false lets it pan or click as without Shift.
    /// </summary>
    public Func<Point, bool>? ShiftLeftPress;

    /// <summary>The mouse moved along a Shift drag, to this world point.</summary>
    public event Action<Point>? ShiftDragged;

    /// <summary>A Shift drag ended (the button came up, or the mouse was taken away).</summary>
    public event Action? ShiftDragEnded;

    private bool _shiftDragging;

    /// <summary>
    /// The copy or cut tool is in hand: a left drag draws a box (<see cref="SelectionBox"/>) instead
    /// of placing or panning, reported as it grows and when the button comes up.
    /// </summary>
    public bool SelectionTool
    {
        get => _selectionTool;
        set
        {
            if (_selectionTool == value) return;
            _selectionTool = value;
            if (!value && _selecting)
            {
                _selecting = false;
                ReleaseMouseCapture();
            }
            SelectionBox = null;
            Cursor = value ? Cursors.Cross : null;
        }
    }

    /// <summary>The box's border: the tool's own <c>select.border_color</c> (white for copy and cut, red for the deconstruction planner).</summary>
    public Color SelectionBorder
    {
        get => _selectionBorder;
        set
        {
            _selectionBorder = value;
            InvalidateVisual();
        }
    }

    /// <summary>A right drag draws the box too (the tool's <c>reverse_select</c>: the upgrade planner downgrades), in
    /// place of mining.</summary>
    public bool ReverseSelection { get; set; }

    /// <summary>Whether the box being dragged, or just made, came from a right drag.</summary>
    public bool SelectionReversed => _reversed;

    private Color _selectionBorder = Colors.White;
    private bool _selectionTool, _selecting, _reversed;
    private Point _selectFrom;

    /// <summary>The box being dragged with the copy or cut tool, in world tiles; null when none.</summary>
    public Rect? SelectionBox
    {
        get => _selectionBox;
        private set
        {
            if (_selectionBox == value) return;
            _selectionBox = value;
            InvalidateVisual();
        }
    }

    private Rect? _selectionBox;

    /// <summary>The tool's box changed as it is dragged (world tiles).</summary>
    public event Action<Rect>? SelectionChanged;

    /// <summary>The tool's box is done: the left button came up (world tiles; no size for a click).</summary>
    public event Action<Rect>? SelectionMade;

    /// <summary>The box being dragged is gone without being used: the mouse was taken away (a dialog, Alt+Tab).</summary>
    public event Action? SelectionDropped;

    /// <summary>The world point under a point of the control.</summary>
    public Point ToWorld(Point screen) => new(Origin.X + screen.X / Scale, Origin.Y + screen.Y / Scale);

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

    public SpriteCache? Sprites
    {
        get => _sprites;
        set
        {
            if (_sprites is not null) _sprites.SpriteLoaded -= OnIconLoaded;
            _sprites = value;
            if (_sprites is not null) _sprites.SpriteLoaded += OnIconLoaded;
            InvalidateVisual();
        }
    }

    /// <summary>Loads the sprites of the whole scene in the background, those out of view too (<see cref="SpriteCache.Preload"/>).</summary>
    public Task PreloadSprites() => _scene is { } scene && _sprites is { } sprites
        ? sprites.Preload(scene.Items.SelectMany(i => i.Sprites ?? [])
            .Concat(scene.Tiles.SelectMany(t => (t.Under ?? []).Concat(t.Over ?? [])).Select(e => e.Layer)))
        : Task.CompletedTask;

    /// <summary>How long the last OnRender took, in milliseconds (building the drawing, not composing it).</summary>
    public double LastRenderMs { get; private set; }

    /// <summary>Images (icons and sprite layers) drawn in the last frame.</summary>
    public int LastImageCount { get; private set; }

    /// <summary>Entities in the last frame: those in view with icons on, else all in the cells drawn.</summary>
    public int LastVisibleCount { get; private set; }

    /// <summary>
    /// Where the world's zero is drawn, on a whole screen pixel: as the view moves, every edge then keeps its place among
    /// the pixels, and so its look. At fractions of a pixel the small squares of a zoomed-out view shimmered.
    /// </summary>
    private Vector Shift
    {
        get
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            return new Vector(Math.Round(-Origin.X * Scale * dpi.DpiScaleX) / dpi.DpiScaleX, Math.Round(-Origin.Y * Scale * dpi.DpiScaleY) / dpi.DpiScaleY);
        }
    }

    public Rect ViewInWorld => new(Origin, new Size(ActualWidth / Scale, ActualHeight / Scale));

    /// <summary>Screen pixels to a WPF unit: Windows' display scaling.</summary>
    private double ScreenPixels => VisualTreeHelper.GetDpi(this).DpiScaleX;

    private double FarthestScale => ZoomSteps.Farthest / ScreenPixels;

    /// <summary>Screen pixels a tile: whole at each of the zoom's steps.</summary>
    public double ScreenPixelsPerTile => Scale * ScreenPixels;

    /// <summary>Shows the view from a point at a scale, which need not be one of the zoom's steps.</summary>
    public void SetView(Point origin, double scale)
    {
        Origin = origin;
        Scale = Math.Clamp(scale, FarthestScale, MaxScale);
        InvalidateVisual();
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Centres the view on a world point.</summary>
    public void CenterOn(Point world, double scale)
    {
        scale = Math.Clamp(scale, FarthestScale, MaxScale);
        SetView(new Point(world.X - ActualWidth / 2 / scale, world.Y - ActualHeight / 2 / scale), scale);
    }

    /// <summary>
    /// The zoom's largest step at which so many tiles fit this canvas with a tile to spare on each side, no closer than
    /// twice the game's default zoom; the farthest step when none does.
    /// </summary>
    public double FittingScale(Size tiles) => ZoomSteps.Fitting(
        Math.Min(PixelsPerTile * 2, Math.Min(ActualWidth / (tiles.Width + 2), ActualHeight / (tiles.Height + 2))), ScreenPixels);

    /// <summary>Fits the whole blueprint in view, with a margin.</summary>
    public void FitToView()
    {
        if (_scene is null || _scene.Bounds.IsEmpty || ActualWidth <= 0 || ActualHeight <= 0) return;
        Rect b = _scene.Bounds;
        CenterOn(new Point(b.X + b.Width / 2, b.Y + b.Height / 2), FittingScale(b.Size));
    }

    /// <summary>Zooms so many steps in, or out below 0 (docs/zoom-steps.md), keeping the world point under <paramref name="screen"/> still.</summary>
    private void ZoomStep(Point screen, int steps)
    {
        double newScale = Scale;
        for (int i = 0; i < Math.Abs(steps); i++)
        {
            double next = ZoomSteps.Next(newScale, steps, ScreenPixels, MaxScale);
            if (next == newScale) _wheel.Reset(); // the end
            newScale = next;
        }
        if (newScale == Scale) return;
        var world = new Point(Origin.X + screen.X / Scale, Origin.Y + screen.Y / Scale);
        SetView(new Point(world.X - screen.X / newScale, world.Y - screen.Y / newScale), newScale);
        // The view held by a drag: it goes on from here, or the next mouse move would go back to where it was before the zoom.
        _dragStart = screen;
        _dragOrigin = Origin;
    }

    protected override void OnRender(DrawingContext dc)
    {
        _renderWatch.Restart();
        dc.DrawRectangle(Picture ? Checkers : Background, null, new Rect(RenderSize));

        var scene = _scene;
        if (scene is null)
        {
            DropBlocks();
            LastVisibleCount = 0;
            LastRenderMs = _renderWatch.Elapsed.TotalMilliseconds;
            return;
        }

        if (DrawBlocks(dc, scene))
        {
            LastRenderMs = _renderWatch.Elapsed.TotalMilliseconds;
            return;
        }

        double s = Scale;
        Rect view = ViewInWorld;
        if (s >= GridMinScale && !Picture && _showGrid) DrawGrid(dc, view);

        var world = new MatrixTransform(s, 0, 0, s, Shift.X, Shift.Y);
        world.Freeze();
        dc.PushTransform(world);
        // Footprints: one shape per cell and style (WPF's cost is per draw, not per rectangle).
        // Where sprites are drawn, only the entities still drawn as icons keep a footprint.
        bool sprites = s >= DetailMinScale && _sprites is not null;

        DrawGround(dc, scene, view, sprites);
        DrawAreas(dc, view);

        if (s < DetailMinScale)
        {
            DrawFootprintsAndTrack(dc, scene, view, sprites);
            // Zoomed out, buildings are their footprints; the hand and the tools still show, as in the game.
            // Vehicles are their map pictures, as on the game's map.
            _visible.Clear();
            scene.Query(view, _visible);
            foreach (int i in _visible)
                if (scene.Items[i].Vehicle) DrawMinimap(dc, scene.Items[i]);
            DrawProblems(dc, view);
            DrawGhost(dc, sprites: false, devicePixelsPerTile: 0, far: true);
            DrawNetworks(dc, view, s, s * VisualTreeHelper.GetDpi(this).DpiScaleX);
            DrawTools(dc);
            dc.Pop();
            LastImageCount = 0;
            LastRenderMs = _renderWatch.Elapsed.TotalMilliseconds;
            return;
        }

        int images = DrawBuildings(dc, scene, view, sprites);
        DrawProblems(dc, view);
        DrawGhost(dc, sprites, s * VisualTreeHelper.GetDpi(this).DpiScaleX, far: false);
        images += DrawWiresAndIcons(dc, scene, view);
        DrawTools(dc);

        dc.Pop();
        LastVisibleCount = _visible.Count;
        LastImageCount = images;
        LastRenderMs = _renderWatch.Elapsed.TotalMilliseconds;
    }

    /// <summary>
    /// Tiles: their art where sprites are drawn (one repeating patch per kind), else their map colour. Where sprites are
    /// drawn, their edges too: the platform's underside below them, hole covers above.
    /// </summary>
    /// <param name="part">Only what reaches into the view, for a block: whole, the shapes of a big blueprint are slow to draw again and again.</param>
    private void DrawGround(DrawingContext dc, Scene scene, Rect view, bool sprites, bool part = false)
    {
        if (sprites)
            foreach (var tile in scene.Tiles)
                DrawEdges(dc, tile.Under, view);
        foreach (var tile in scene.Tiles)
            if ((part ? tile.Within(view) : tile.Geometry) is { } shape)
                dc.DrawGeometry(sprites && tile.Art is { } art && _sprites!.TileBrush(art) is { } texture ? texture : tile.Fill, null, shape);
        if (sprites)
            foreach (var tile in scene.Tiles)
                DrawEdges(dc, tile.Over, view);
    }

    private void DrawFootprintsAndTrack(DrawingContext dc, Scene scene, Rect view, bool sprites)
    {
        // Where sprites aren't drawn, track is its centre line, as on the game's map, under the trains and buildings.
        if (!sprites && scene.RailLines is { } railLines) dc.DrawGeometry(null, RailLinePen(Scale), railLines);
        if (!sprites && scene.ElevatedRailLines is { } raisedLines) dc.DrawGeometry(null, ElevatedRailLinePen(Scale), raisedLines);
        DrawFootprints(dc, scene, view, outlines: Scale >= OutlineMinScale, iconsOnly: sprites);
    }

    /// <summary>The buildings in view, in detail; how many pictures that took.</summary>
    private int DrawBuildings(DrawingContext dc, Scene scene, Rect view, bool sprites)
    {
        DrawFootprintsAndTrack(dc, scene, view, sprites);
        _visible.Clear();
        scene.Query(view, _visible);
        var items = scene.Items;
        int images = 0;
        double devicePixelsPerTile = Scale * VisualTreeHelper.GetDpi(this).DpiScaleX;

        // Buildings the hand would change (belts that would bend) are drawn by the ghost instead.
        if (_ghost?.Replaced is { Count: > 0 } replaced) _visible.RemoveAll(replaced.Contains);

        // Icons, for entities not drawn as sprites.
        foreach (int i in _visible)
        {
            ref readonly var it = ref items[i];
            if (sprites && it.Sprites is not null || !sprites && it.Rail) continue;
            if (!sprites && it.Vehicle)
            {
                if (DrawMinimap(dc, it)) images++;
                continue;
            }
            var iconRect = new Rect(it.IconX, it.IconY, it.IconSize, it.IconSize);
            if (it.Unknown) DrawQuestion(dc, iconRect);
            else if (it.Icon is not null && _icons?.Get(it.Icon, it.IconSize * devicePixelsPerTile) is { } image)
                { dc.DrawImage(image, iconRect); images++; }
            if (it.Facing > 0) DrawArrow(dc, iconRect, it.Facing - 1);
        }

        if (sprites)
        {
            // Shadows first, under everything, at the game's shadow strength; then each entity's
            // layers, entities in order of their position from the top down, as the game sorts them.
            dc.PushOpacity(ShadowOpacity);
            foreach (int i in _visible)
            {
                ref readonly var it = ref items[i];
                if (it.Sprites is null) continue;
                foreach (var layer in it.Sprites)
                    if (layer.Shadow && _sprites!.Get(layer) is { } image)
                    {
                        DrawLayer(dc, image, it.PosX, it.PosY, layer);
                        images++;
                    }
            }
            dc.Pop();

            _sorted.Clear();
            foreach (int i in _visible)
                if (items[i].Sprites is not null) _sorted.Add(i);
            _sorted.Sort((a, b) =>
            {
                int byY = items[a].PosY.CompareTo(items[b].PosY);
                return byY != 0 ? byY : items[a].PosX.CompareTo(items[b].PosX);
            });
            // Then by render layer: the hub's lower parts sit under the bays' tops beside it, and so on; within a layer by
            // position, a sliced picture's strips each at its own (SortY: a ramp's front over a train on it).
            _draws.Clear();
            for (int rank = 0; rank < _sorted.Count; rank++)
            {
                var layers = items[_sorted[rank]].Sprites!;
                for (int k = 0; k < layers.Count; k++)
                    if (!layers[k].Shadow) _draws.Add((layers[k].Layer, items[_sorted[rank]].PosY + layers[k].SortY, rank, _sorted[rank], k));
            }
            _draws.Sort();
            foreach (var (_, _, _, i, k) in _draws)
            {
                ref readonly var it = ref items[i];
                var layer = it.Sprites![k];
                if (_sprites!.Get(layer) is { } image)
                {
                    DrawLayer(dc, image, it.PosX, it.PosY, layer);
                    images++;
                }
            }
        }

        return images;
    }

    /// <summary>What goes over the buildings <see cref="DrawBuildings"/> just drew; how many pictures that took.</summary>
    private int DrawWiresAndIcons(DrawingContext dc, Scene scene, Rect view, bool part = false)
    {
        double devicePixelsPerTile = Scale * VisualTreeHelper.GetDpi(this).DpiScaleX;
        // Wires above everything, shadows first, as the game draws them.
        var wires = part ? scene.Wires.Select(w => w.Within(view)).ToList() : scene.Wires;
        foreach (var wire in wires) dc.DrawGeometry(null, WireShadowPen, wire.Shadows);
        foreach (var wire in wires) dc.DrawGeometry(null, WirePens[(int)wire.Color], wire.Wires);

        DrawNetworks(dc, view, Scale, devicePixelsPerTile);
        return _altMode && _icons is not null ? DrawAlt(dc, scene.Items, devicePixelsPerTile) : 0;
    }

    /// <summary>
    /// Alt mode over the buildings in view: every icon's halo first, so neighbours' halos merge under
    /// their icons as in the game, then the icons and arrows, then the quality badges (in the footprint's
    /// lower left corner, half a tile, a quarter on a building of one tile). Drawn in world tiles.
    /// </summary>
    private static readonly Typeface AltTextFace = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    private int DrawAlt(DrawingContext dc, SceneItem[] items, double devicePixelsPerTile)
    {
        int images = 0;
        foreach (int i in _visible)
            foreach (var mark in items[i].Alt ?? [])
                if (mark is { Shadow: true, Icon: { } icon } && !Replaced(mark) && _icons!.Shadow(icon) is { } shadow)
                {
                    double side = mark.Size * (1 + 2 * AltMark.HaloReach);
                    dc.DrawImage(shadow, new Rect(mark.X - side / 2, mark.Y - side / 2, side, side));
                    images++;
                }
        foreach (int i in _visible)
            foreach (var mark in items[i].Alt ?? [])
            {
                if (Replaced(mark)) continue;
                if (mark.Icon is { } icon)
                {
                    if (_icons!.Get(icon, mark.Size * devicePixelsPerTile) is { } image)
                    {
                        dc.DrawImage(image, new Rect(mark.X - mark.Size / 2, mark.Y - mark.Size / 2, mark.Size, mark.Size));
                        images++;
                    }
                }
                else if (mark.Sprite is { } sprite && _sprites?.Get(sprite) is { } picture)
                {
                    double w = mark.Size, h = sprite.Width > 0 ? mark.Size * sprite.Height / sprite.Width : mark.Size;
                    var rect = new Rect(mark.X - w / 2, mark.Y - h / 2, w, h);
                    dc.PushTransform(new RotateTransform(mark.Angle, mark.X, mark.Y));
                    dc.DrawImage(picture, rect);
                    dc.Pop();
                    images++;
                }
                else if (mark.Text is { } text)
                {
                    // A filter's comparator (quality-filters §5): white on a dark edge, centred on its spot.
                    var white = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, AltTextFace, mark.Size, Brushes.White, 1.0);
                    var dark = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, AltTextFace, mark.Size, Brushes.Black, 1.0);
                    var at = new Point(mark.X - white.Width / 2, mark.Y - white.Height / 2);
                    double edge = mark.Size * 0.06;
                    foreach (var (dx, dy) in new[] { (-edge, 0.0), (edge, 0.0), (0.0, -edge), (0.0, edge) })
                        dc.DrawText(dark, new Point(at.X + dx, at.Y + dy));
                    dc.DrawText(white, at);
                }
            }
        foreach (int i in _visible)
        {
            ref readonly var it = ref items[i];
            if (it.QualityIcon is null) continue;
            // In the corner of the tiles it stands on, not of its collision box (an assembling machine's is 2.4 wide).
            double tilesW = Scene.Footprint(it.W), tilesH = Scene.Footprint(it.H);
            double size = Math.Min(tilesW, tilesH) >= 2 ? QualityBadgeTiles : QualityBadgeTiles / 2;
            if (_icons!.Get(it.QualityIcon, size * devicePixelsPerTile) is { } badge)
            {
                dc.DrawImage(badge, new Rect(it.PosX - tilesW / 2, it.PosY + tilesH / 2 - size, size, size));
                images++;
            }
        }
        return images;
    }

    /// <summary>The pipe network under the cursor draws its own arrow, or fluid icon, at this mark's connection.</summary>
    private bool Replaced(in AltMark mark)
    {
        if (mark.Port is not { } port) return false;
        if (_network is not null && (mark.Icon is null ? _network.Arrows : _network.IconsAt).Contains(port)) return true;
        if (mark.Icon is null)
            foreach (var pipeline in _overextended)
                if (pipeline.Picture.Arrows.Contains(port)) return true;
        return false;
    }

    private static readonly Brush OverextendedBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xFF, 0, 0)));
    private Pen? _overextendedPen;

    /// <summary>
    /// The overextended pipelines, those under the cursor, then the marks. One that is both is drawn once: close up by the
    /// cursor's picture, which leaves its yellow box; zoomed out by its plain line.
    /// </summary>
    private void DrawNetworks(DrawingContext dc, Rect view, double scale, double devicePixelsPerTile)
    {
        bool pictures = scale >= OverextendedPipeline.PictureMinScale;
        foreach (var pipeline in _overextended)
            if (!pictures)
            {
                double width = Math.Max(1.5 * NetworkPicture.LineWidth, 2 / scale);
                if (_overextendedPen?.Thickness != width)
                {
                    _overextendedPen = new Pen(OverextendedBrush, width) { StartLineCap = PenLineCap.Square, EndLineCap = PenLineCap.Square };
                    _overextendedPen.Freeze();
                }
                dc.DrawGeometry(null, _overextendedPen, pipeline.Line);
            }
            else if (_network?.Lines.Any(l => ReferenceEquals(l.Network, pipeline.Network)) != true)
                DrawNetwork(dc, pipeline.Picture, view, devicePixelsPerTile, overextendedLines: true);
        if (_network is { } hovered) DrawNetwork(dc, hovered, view, devicePixelsPerTile, overextendedLines: pictures);
        if (_overextended.Count == 0 || OverextendedMark is not { } mark || _sprites?.Get(mark) is not { } drop) return;
        double size = Math.Max(1, 16 / scale);
        foreach (var pipeline in _overextended)
            foreach (var (x, y) in pipeline.Network.Marks)
            {
                var rect = new Rect(x - size / 2, y - size / 2, size, size);
                if (rect.IntersectsWith(view)) dc.DrawImage(drop, rect);
            }
    }

    /// <summary>
    /// A picture of pipe networks: boxes, lines, drops and arrows, then the icons where fluids meet. Drawn in world tiles.
    /// Without <paramref name="overextendedLines"/>, an overextended one's lines are left out: its plain line is there.
    /// </summary>
    private void DrawNetwork(DrawingContext dc, NetworkPicture network, Rect view, double devicePixelsPerTile, bool overextendedLines)
    {
        var near = view;
        near.Inflate(1, 1);
        foreach (var (of, _, plain) in network.Lines)
            if (overextendedLines || !of.Overextended)
                foreach (var (from, to, color) in plain)
                {
                    var pen = new Pen(new SolidColorBrush(Color.FromRgb((byte)(color.R * 255), (byte)(color.G * 255), (byte)(color.B * 255))), NetworkPicture.LineWidth);
                    pen.Freeze();
                    dc.DrawLine(pen, from, to);
                }
        foreach (var (box, art, angle) in network.Boxes)
        {
            if (!near.IntersectsWith(box)) continue;
            if (angle != 0) dc.PushTransform(new RotateTransform(angle, box.X + box.Width / 2, box.Y + box.Height / 2));
            DrawCursorBox(dc, box, art);
            if (angle != 0) dc.Pop();
        }
        foreach (var (of, lines, _) in network.Lines)
            if (overextendedLines || !of.Overextended)
                foreach (var (x, y, layer) in lines)
                    if (near.Contains(x, y) && _sprites?.Get(layer) is { } image) DrawLayer(dc, image, x, y, layer);
        foreach (var (x, y, layer) in network.Sprites)
            if (near.Contains(x, y) && _sprites?.Get(layer) is { } image) DrawLayer(dc, image, x, y, layer);
        foreach (var mark in network.Icons)
        {
            if (!near.Contains(mark.X, mark.Y) || mark.Icon is not { } icon || _icons is null) continue;
            double side = mark.Size * (1 + 2 * AltMark.HaloReach);
            if (_icons.Shadow(icon) is { } shadow) dc.DrawImage(shadow, new Rect(mark.X - side / 2, mark.Y - side / 2, side, side));
            if (_icons.Get(icon, mark.Size * devicePixelsPerTile) is { } picture)
                dc.DrawImage(picture, new Rect(mark.X - mark.Size / 2, mark.Y - mark.Size / 2, mark.Size, mark.Size));
        }
    }

    /// <summary>Buildings refused or not buildable yet, tinted. Drawn in world tiles.</summary>
    private void DrawProblems(DrawingContext dc, Rect view)
    {
        foreach (var (footprint, refused) in _problems)
            if (footprint.IntersectsWith(view)) dc.DrawRectangle(refused ? BlockedBrush : WarningBrush, null, footprint);
    }

    /// <summary>The cursor boxes, the mining bar and the copy and cut tools' box, over everything. Drawn in world tiles.</summary>
    private void DrawTools(DrawingContext dc)
    {
        DrawGridCell(dc);
        DrawLeftOut(dc);
        DrawLinks(dc);
        DrawCursorBoxes(dc);
        foreach (var (x, y, sprite) in _marks)
            if (_sprites?.Get(sprite) is { } image) DrawLayer(dc, image, x, y, sprite);
        DrawMining(dc);
        if (_selectionBox is { } selection)
        {
            // The tool's own border colour (its select.border_color).
            var pen = new Pen(new SolidColorBrush(_selectionBorder), 1.5 / Scale);
            pen.Freeze();
            dc.DrawRectangle(SelectionFill, pen, selection);
        }
    }

    private static readonly Pen MiningPen = Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromArgb(230, 255, 210, 80))), 1));
    private static readonly Brush MiningBarBack = Frozen(new SolidColorBrush(Color.FromArgb(200, 20, 20, 20)));
    private static readonly Brush MiningBarFill = Frozen(new SolidColorBrush(Color.FromArgb(240, 255, 190, 50)));

    /// <summary>A sprite layer at (x, y), turned about its centre when it has an angle (an inserter's arm).</summary>
    private static void DrawLayer(DrawingContext dc, ImageSource image, double x, double y, SpriteLayer layer)
    {
        var rect = Scene.SpriteRect(x, y, layer);
        if (layer.Angle == 0)
        {
            dc.DrawImage(image, rect);
            return;
        }
        dc.PushTransform(new RotateTransform(layer.Angle, rect.X + rect.Width / 2, rect.Y + rect.Height / 2));
        dc.DrawImage(image, rect);
        dc.Pop();
    }

    /// <summary>
    /// Each cursor box as the game draws it: a box of a tile or less whole, centred on it; a bigger
    /// one as four corners (the top-left one, sized by the box's shorter side, turned for the rest).
    /// Without the game's sprites, a plain outline. Drawn in world tiles.
    /// </summary>
    private void DrawCursorBoxes(DrawingContext dc)
    {
        foreach (var (box, art, angle) in _cursorBoxes)
        {
            // Track's box lies along the piece: drawn turned about its centre.
            if (angle != 0) dc.PushTransform(new RotateTransform(angle, box.X + box.Width / 2, box.Y + box.Height / 2));
            DrawCursorBox(dc, box, art);
            if (angle != 0) dc.Pop();
        }
    }

    private void DrawCursorBox(DrawingContext dc, Rect box, CursorBox art)
    {
        if (art.Whole is { } whole && box.Width <= art.WholeWidth + 1e-6 && box.Height <= art.WholeHeight + 1e-6
            && _sprites?.Get(whole) is { } image)
        {
            dc.DrawImage(image, Scene.SpriteRect(box.X + box.Width / 2, box.Y + box.Height / 2, whole));
            return;
        }
        if (art.Corners.Count == 0) return;
        double side = Math.Min(box.Width, box.Height);
        var corner = art.Corners.FirstOrDefault(c => c.MaxSide >= side - 1e-6).Corner ?? art.Corners[^1].Corner;
        if (_sprites?.Get(corner) is not { } piece)
        {
            var pen = MiningPen.Clone();
            pen.Thickness = 2 / Scale;
            pen.Freeze();
            dc.DrawRectangle(null, pen, box);
            return;
        }
        var local = Scene.SpriteRect(0, 0, corner);
        foreach (var (sx, sy) in Corners)
        {
            var m = Matrix.Identity;
            m.Scale(sx, sy);
            m.Translate(sx > 0 ? box.Left : box.Right, sy > 0 ? box.Top : box.Bottom);
            dc.PushTransform(new MatrixTransform(m));
            dc.DrawImage(piece, local);
            dc.Pop();
        }
    }

    /// <summary>
    /// The lines between joined roboports: the game's yellow dashes with their orange edge, a dash's middle at one end.
    /// They keep one size on screen at every zoom (the user's choice, 2027-01-01; the game's grow and shrink): the game's
    /// size at 24 pixels a tile. Zoomed out to footprints they go, as in the game. Each line is drawn by itself: one shape with all their crossings is slow.
    /// </summary>
    private void DrawLinks(DrawingContext dc)
    {
        if (_links.Count == 0 || Scale < DetailMinScale) return;
        if (_linkPens.Scale != Scale)
        {
            Pen Dashed(Brush brush, double width, double dash) => Frozen(new Pen(brush, width / Scale)
            {
                DashCap = PenLineCap.Flat,
                DashStyle = new DashStyle([dash / width, (24 - dash) / width], dash / 2 / width),
            });
            _linkPens = (Scale, Dashed(LinkEdgeBrush, 5, 15), Dashed(LinkBrush, 2.6, 13));
        }
        foreach (var (from, to) in _links) dc.DrawLine(_linkPens.Edge, from, to);
        foreach (var (from, to) in _links) dc.DrawLine(_linkPens.Middle, from, to);
    }

    private static readonly (int X, int Y)[] Corners = [(1, 1), (-1, 1), (1, -1), (-1, -1)];

    /// <summary>The building being mined: its progress as a bar just under it (the cursor box marks the building). Drawn in world tiles.</summary>
    private void DrawMining(DrawingContext dc)
    {
        if (_mining is not { } mining) return;
        var box = mining.Footprint;
        double pixel = 1 / Scale;
        double height = Math.Max(0.16, 5 * pixel), width = Math.Max(box.Width, 24 * pixel);
        var bar = new Rect(box.X + (box.Width - width) / 2, box.Bottom + Math.Max(0.08, 3 * pixel), width, height);
        dc.DrawRectangle(MiningBarBack, null, bar);
        double done = Math.Clamp(mining.Progress, 0, 1);
        if (done > 0) dc.DrawRectangle(MiningBarFill, null, new Rect(bar.X, bar.Y, bar.Width * done, bar.Height));
    }

    /// <summary>
    /// What beacons reach and poles power, on the ground, under every building and its shadow, as the game draws them:
    /// beacons' areas, then a pole in hand's own over the placed poles'.
    /// </summary>
    private void DrawAreas(DrawingContext dc, Rect view)
    {
        foreach (var (box, layers) in _areas)
            if (box.IntersectsWith(view))
                for (int k = 0; k < layers; k++) dc.DrawRectangle(BeaconAreaBrush, null, box);
        foreach (var (brush, shape) in _coverage) dc.DrawGeometry(brush, null, shape);
        foreach (var (brush, shape) in _ranges) dc.DrawGeometry(brush, null, shape);
        if (_ghost?.PlacedSupply is { Count: > 0 } areas)
        {
            // One shape, so where areas overlap the tint stays even.
            var union = new GeometryGroup { FillRule = FillRule.Nonzero };
            foreach (var area in areas) union.Children.Add(new RectangleGeometry(area));
            union.Freeze();
            dc.DrawGeometry(PlacedSupplyBrush, null, union);
        }
        if (_ghost?.Supply is { } supply) dc.DrawRectangle(SupplyBrush, SupplyPen, supply);
    }

    private static readonly Brush SelectionFill = Frozen(new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)));
    private static readonly Brush BlockedBrush = Frozen(new SolidColorBrush(Color.FromArgb(110, 230, 40, 40)));
    private static readonly Pen TileGhostPen = Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromArgb(120, 255, 255, 255))), 0.04));
    private static readonly Brush MarkBrush = Frozen(new SolidColorBrush(Color.FromArgb(150, 230, 40, 40)));
    private static readonly Pen MarkPen = Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromArgb(230, 255, 70, 70))), 0.06));
    private static readonly Brush WarningBrush = Frozen(new SolidColorBrush(Color.FromArgb(100, 240, 170, 20)));
    // The game's own picture for it (radius_visualisation_picture, one plain colour), at the strength measured in its window.
    private static readonly Brush BeaconAreaBrush = Frozen(new SolidColorBrush(Color.FromArgb(68, 217, 192, 55)));
    // By AreaLook: the one plain colour of the game's construction_radius_visualization, logistic_radius_visualization and a
    // pole's radius_visualisation_picture, at the strengths measured in its window.
    private static readonly Brush[] CoverageBrushes =
    [
        Frozen(new SolidColorBrush(Color.FromArgb(90, 131, 217, 55))),
        Frozen(new SolidColorBrush(Color.FromArgb(89, 255, 136, 0))),
        Frozen(new SolidColorBrush(Color.FromArgb(70, 55, 85, 217))),
    ];
    private static readonly Brush LinkBrush = Frozen(new SolidColorBrush(Color.FromRgb(255, 255, 0)));
    private static readonly Brush LinkEdgeBrush = Frozen(new SolidColorBrush(Color.FromRgb(255, 153, 0)));
    // The game's turret_range_visualization_color, its chart's turret_range_color as its window shows it, and its
    // artillery_range_visualization_color.
    private static readonly Brush OwnRangeBrush = Frozen(new SolidColorBrush(Color.FromArgb(38, 85, 170, 85)));
    private static readonly Brush PlacedRangeBrush = Frozen(new SolidColorBrush(Color.FromArgb(128, 204, 64, 64)));
    private static readonly Brush ArtilleryRangeBrush = Frozen(new SolidColorBrush(Color.FromArgb(38, 204, 64, 64)));
    private static readonly Brush SupplyBrush = Frozen(new SolidColorBrush(Color.FromArgb(40, 70, 160, 255)));
    private static readonly Pen SupplyPen = Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromArgb(110, 90, 180, 255))), 0.04));
    private static readonly Pen[] GhostWirePens =
    [
        Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromArgb(170, 0xD8, 0x84, 0x48))), WireThickness * 1.5)),
        Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromArgb(170, 0xD0, 0x30, 0x2C))), WireThickness * 1.5)),
        Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromArgb(170, 0x3C, 0xB0, 0x40))), WireThickness * 1.5)),
    ];
    private static readonly Brush PlacedSupplyBrush = Frozen(new SolidColorBrush(Color.FromArgb(22, 70, 160, 255)));
    private static readonly Brush GhostFootprintBrush = Frozen(new SolidColorBrush(Color.FromArgb(40, 120, 200, 255)));
    private static readonly Brush FarGhostBrush = Frozen(new SolidColorBrush(Color.FromArgb(150, 120, 200, 255)));
    private static readonly Pen FarGhostPen = Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromArgb(200, 200, 235, 255))), 0.1));

    /// <summary>
    /// The hand: each building see-through, as the game draws a building in hand, over a faint
    /// footprint; red over the footprint where it can't go.
    /// </summary>
    /// <summary>
    /// The hand. With <paramref name="far"/> (zoomed out past icons, where buildings are their
    /// footprints), each building in hand is a brighter see-through footprint instead of its picture.
    /// </summary>
    private void DrawGhost(DrawingContext dc, bool sprites, double devicePixelsPerTile, bool far)
    {
        if (_ghost is not { } ghost) return;
        if (ghost.Tiles is { Count: > 0 } tiles)
        {
            var fill = new SolidColorBrush(Color.FromArgb(150, ghost.TileColor.R, ghost.TileColor.G, ghost.TileColor.B));
            fill.Freeze();
            foreach (var cell in tiles) dc.DrawRectangle(fill, TileGhostPen, cell);
        }
        if (far)
        {
            foreach (var part in ghost.Parts)
                if (!part.Solid)
                {
                    var fill = ghost.Blocked || part.Blocked ? BlockedBrush : ghost.Warning || part.Warning ? WarningBrush : FarGhostBrush;
                    if (part.Line is { } line) dc.DrawGeometry(null, GhostRailPen(fill, Scale), line);
                    else dc.DrawRectangle(fill, FarGhostPen, part.Footprint);
                }
            foreach (var mark in ghost.Marks ?? []) dc.DrawRectangle(BlockedBrush, null, mark);
            DrawRailArrows(dc, ghost, sprites: false);
            return;
        }
        // The track's blocks and the free spots, with a signal or stop in hand.
        if (sprites && ghost.Overlay is { Count: > 0 } overlay)
            foreach (var o in overlay)
                if (_sprites!.Get(o.Layer) is { } image) DrawLayer(dc, image, o.X, o.Y, o.Layer);
        // Placed buildings as they would become, whole, shadows first as the scene draws them; then the hand, see-through.
        if (sprites)
        {
            dc.PushOpacity(ShadowOpacity);
            foreach (var part in ghost.Parts)
                if (part.Solid && part.Sprites is { } changed)
                    foreach (var layer in changed)
                        if (layer.Shadow && _sprites!.Get(layer) is { } image)
                            DrawLayer(dc, image, part.X, part.Y, layer);
            dc.Pop();
        }
        foreach (var part in ghost.Parts)
            if (part.Solid && sprites && part.Sprites is { } changed)
                foreach (var layer in changed.OrderBy(l => l.Layer).ThenBy(l => l.SortY))
                    if (!layer.Shadow && _sprites!.Get(layer) is { } image)
                        DrawLayer(dc, image, part.X, part.Y, layer);
        dc.PushOpacity(0.6);
        foreach (var part in ghost.Parts)
        {
            if (part.Solid) continue;
            if (sprites && part.Sprites is { Count: > 0 } layers)
            {
                foreach (var layer in layers.OrderBy(l => l.Layer).ThenBy(l => l.SortY))
                    if (!layer.Shadow && _sprites!.Get(layer) is { } image)
                        DrawLayer(dc, image, part.X, part.Y, layer);
            }
            else if (part.Line is { } line)
                dc.DrawGeometry(null, GhostRailPen(ghost.Blocked || part.Blocked ? BlockedBrush : FarGhostBrush, Scale), line);
            else
            {
                var rect = new Rect(part.Footprint.X + (part.Footprint.Width - part.IconSize) / 2,
                    part.Footprint.Y + (part.Footprint.Height - part.IconSize) / 2, part.IconSize, part.IconSize);
                if (part.Icon is not null && _icons?.Get(part.Icon, part.IconSize * devicePixelsPerTile) is { } icon) dc.DrawImage(icon, rect);
                if (part.Facing > 0) DrawArrow(dc, rect, part.Facing - 1);
            }
        }
        dc.Pop();
        // The quality each is held at, in the footprint's lower left corner, as alt mode badges placed buildings.
        foreach (var part in ghost.Parts)
        {
            if (part.Solid || part.QualityIcon is null) continue;
            double tilesW = Scene.Footprint(part.Footprint.Width), tilesH = Scene.Footprint(part.Footprint.Height);
            double size = Math.Min(tilesW, tilesH) >= 2 ? QualityBadgeTiles : QualityBadgeTiles / 2;
            if (_icons?.Get(part.QualityIcon, size * devicePixelsPerTile) is { } badge)
                dc.DrawImage(badge, new Rect(part.X - tilesW / 2, part.Y + tilesH / 2 - size, size, size));
        }
        DrawRailArrows(dc, ghost, sprites);
        // The wires a pole in hand would take, see-through, sagging as placed ones do.
        foreach (var (from, to, color) in ghost.Wires ?? [])
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open()) Scene.AddWire(ctx, null, from, to);
            g.Freeze();
            dc.DrawGeometry(null, GhostWirePens[(int)color], g);
        }
        foreach (var part in ghost.Parts)
            if (!part.Solid)
                dc.DrawRectangle(ghost.Blocked || part.Blocked ? BlockedBrush : ghost.Warning || part.Warning ? WarningBrush : GhostFootprintBrush,
                    null, part.Footprint);
        // The game's red marks: a small box on each cell missing foundation, or a whole area.
        foreach (var mark in ghost.Marks ?? [])
        {
            bool cell = mark.Width == 1 && mark.Height == 1;
            var r = cell ? new Rect(mark.X + 0.2, mark.Y + 0.2, 0.6, 0.6) : mark;
            dc.DrawRectangle(cell ? MarkBrush : BlockedBrush, cell ? MarkPen : null, r);
        }
    }

    /// <summary>An arrow pointing north, in a 1-tile square centred on the origin.</summary>
    private static readonly Geometry ArrowShape = Frozen(Geometry.Parse("M 0,-0.42 L 0.34,0.02 L 0.13,0.02 L 0.13,0.38 L -0.13,0.38 L -0.13,0.02 L -0.34,0.02 Z"));
    private static readonly Brush ArrowFill = Frozen(new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)));
    private static readonly Pen ArrowPen = Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromArgb(200, 0, 0, 0))), 0.05));

    /// <summary>
    /// The way a building faces, over its icon, for buildings still drawn as icons (belts,
    /// splitters, rails): an icon looks the same whichever way the building turns.
    /// </summary>
    private static void DrawArrow(DrawingContext dc, Rect icon, int direction16)
    {
        double size = icon.Width * 0.6;
        var m = Matrix.Identity;
        m.Rotate(direction16 * 22.5);
        m.Scale(size, size);
        m.Translate(icon.X + icon.Width / 2, icon.Y + icon.Height / 2);
        dc.PushTransform(new MatrixTransform(m));
        dc.DrawGeometry(ArrowFill, ArrowPen, ArrowShape);
        dc.Pop();
    }

    /// <summary>Edge pieces in view, in their order (lower pieces cover the ones above). Drawn in world tiles.</summary>
    private void DrawEdges(DrawingContext dc, IReadOnlyList<EdgeDraw>? edges, Rect view)
    {
        if (edges is null) return;
        foreach (var edge in edges)
            if (edge.Rect.IntersectsWith(view) && _sprites!.Get(edge.Layer) is { } image)
                dc.DrawImage(image, edge.Rect);
    }

    /// <summary>Every cell's footprints as one shape per style; outlined when zoomed in enough. Drawn in world tiles.</summary>
    private static readonly Brush RailLineBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x8A, 0x74, 0x5C)));
    private static readonly Brush ElevatedRailLineBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xC8, 0xB4, 0x9A)));
    private Pen? _railLinePen, _elevatedRailLinePen;

    private Pen ElevatedRailLinePen(double scale)
    {
        if (_elevatedRailLinePen is { } pen && pen.Thickness == RailLineWidth(scale)) return pen;
        pen = new Pen(ElevatedRailLineBrush, RailLineWidth(scale)) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        pen.Freeze();
        return _elevatedRailLinePen = pen;
    }

    /// <summary>Track's width zoomed out: its 2 tiles of stone, but never thinner than 2 pixels.</summary>
    private static double RailLineWidth(double scale) => Math.Max(1.5, 2 / scale);

    private Pen RailLinePen(double scale)
    {
        if (_railLinePen is { } pen && pen.Thickness == RailLineWidth(scale)) return pen;
        pen = new Pen(RailLineBrush, RailLineWidth(scale)) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        pen.Freeze();
        return _railLinePen = pen;
    }

    private static Pen GhostRailPen(Brush brush, double scale)
    {
        var pen = new Pen(brush, RailLineWidth(scale));
        pen.Freeze();
        return pen;
    }

    /// <summary>The game's little yellow arrowhead (its <c>indication_arrow</c>), for the arrows on rail ends; null to draw one.</summary>
    public SpriteLayer? RailArrowSprite { get; set; }

    private static readonly Brush RailArrowFill = Frozen(new SolidColorBrush(Color.FromRgb(0xFF, 0xD2, 0x3C)));

    /// <summary>
    /// The arrows on the ends of the piece of track under the cursor, pointing out along the track: the game's
    /// yellow arrowhead where sprites are drawn, else one drawn the same colour at a size that stays visible.
    /// The end a click would not continue from is dimmed.
    /// </summary>
    private void DrawRailArrows(DrawingContext dc, Ghost ghost, bool sprites)
    {
        if (ghost.Arrows is not { Count: > 0 } arrows) return;
        foreach (var arrow in arrows)
        {
            if (!arrow.Hot) dc.PushOpacity(0.45);
            if (sprites && RailArrowSprite is { } sprite && _sprites?.Get(sprite) is { } image)
            {
                var turned = sprite with { Angle = arrow.Angle * 180 / Math.PI + 90 };
                DrawLayer(dc, image, arrow.At.X, arrow.At.Y, turned);
            }
            else
            {
                double size = Math.Max(0.6, 12 / Scale); // tiles
                double cos = Math.Cos(arrow.Angle), sin = Math.Sin(arrow.Angle);
                Point P(double along, double across) =>
                    new(arrow.At.X + cos * along - sin * across, arrow.At.Y + sin * along + cos * across);
                var g = new StreamGeometry();
                using (var ctx = g.Open())
                {
                    ctx.BeginFigure(P(size * 0.5, 0), isFilled: true, isClosed: true);
                    ctx.PolyLineTo([P(-size * 0.5, size * 0.55), P(-size * 0.2, 0), P(-size * 0.5, -size * 0.55)], isStroked: false, isSmoothJoin: false);
                }
                g.Freeze();
                dc.DrawGeometry(RailArrowFill, null, g);
            }
            if (!arrow.Hot) dc.Pop();
        }
    }

    /// <summary>
    /// A vehicle's map picture (<c>minimap_representation</c>, m5-plan §5 B3) over its selection box, turned with it;
    /// false while it loads, or for a vehicle without one (its footprint shows instead).
    /// </summary>
    private bool DrawMinimap(DrawingContext dc, in SceneItem it)
    {
        if (it.Minimap is not { } minimap || _sprites?.Get(minimap) is not { } picture) return false;
        dc.PushTransform(new RotateTransform(it.SelectAngle, it.PosX, it.PosY));
        dc.DrawImage(picture, new Rect(it.PosX - 1, it.PosY - 3, 2, 6));
        dc.Pop();
        return true;
    }

    private void DrawFootprints(DrawingContext dc, Scene scene, Rect view, bool outlines, bool iconsOnly)
    {
        _cells.Clear();
        scene.CellsInView(view, _cells);
        // The shapes are in tiles, so a 1-pixel outline is 1/Scale tiles thick: one pen per style per zoom.
        if (outlines && _outlineScale != Scale)
        {
            for (int style = 0; style < _outlinePens.Length; style++) _outlinePens[style] = null;
            _outlineScale = Scale;
        }
        int count = 0;
        foreach (int cell in _cells)
        {
            foreach (var shape in scene.ShapesOf(cell, iconsOnly))
                dc.DrawGeometry(Styles.Fill(shape.Style), outlines ? OutlinePen(shape.Style) : null, shape.Geometry);
            count += scene.CountIn(cell);
        }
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
        double px = ScreenPixels; // rounded to the screen's pixels, as the tiles' edges are (Shift)
        for (double x = Math.Floor(view.Left); x <= view.Right; x++)
        {
            double sx = Math.Round((x * s + Shift.X) * px) / px + half;
            dc.DrawLine(_gridPen, new Point(sx, 0), new Point(sx, ActualHeight));
        }
        for (double y = Math.Floor(view.Top); y <= view.Bottom; y++)
        {
            double sy = Math.Round((y * s + Shift.Y) * px) / px + half;
            dc.DrawLine(_gridPen, new Point(0, sy), new Point(ActualWidth, sy));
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
        if (_rightHeld) return; // mining: the game neither builds nor pans meanwhile
        _pressing = true; // capturing the mouse can move it, before the press is known for what it is
        try
        {
            // What is in hand is hidden while the view moves, and a press acts on it: shown again first.
            if (MovingByKey) WorldMouseMove?.Invoke(ToWorld(e.GetPosition(this)));
            Press(e);
        }
        finally { _pressing = false; }
    }

    private void Press(MouseButtonEventArgs e)
    {
        // The copy or cut tool: the left button drags its box.
        if ((e.ChangedButton == MouseButton.Left || e.ChangedButton == MouseButton.Right && ReverseSelection) && _selectionTool && CaptureMouse())
        {
            _selecting = true;
            _reversed = e.ChangedButton == MouseButton.Right;
            _selectFrom = ToWorld(e.GetPosition(this));
            SelectionBox = new Rect(_selectFrom, _selectFrom);
            SelectionChanged?.Invoke(SelectionBox.Value);
            e.Handled = true;
            return;
        }
        bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        // Shift+left with nothing placing: the game's paste of settings, along a drag.
        if (e.ChangedButton == MouseButton.Left && shift && _ghost is not { Places: true }
            && ShiftLeftPress?.Invoke(ToWorld(e.GetPosition(this))) == true && CaptureMouse())
        {
            _shiftDragging = true;
            e.Handled = true;
            return;
        }
        // Shift+right: the game's copy of settings, when taken; it doesn't mine.
        if (e.ChangedButton == MouseButton.Right && shift && !_placing && ShiftRightPress?.Invoke(ToWorld(e.GetPosition(this))) == true)
        {
            e.Handled = true;
            return;
        }
        // With something in hand, the left button places it (and keeps placing along a drag).
        if (e.ChangedButton == MouseButton.Left && _ghost is { Places: true } && CaptureMouse())
        {
            _placing = true;
            PlaceRequested?.Invoke(ToWorld(e.GetPosition(this)), true);
            e.Handled = true;
            return;
        }
        // The right button, held, mines what is under the cursor (deletes it), as in the game.
        if (e.ChangedButton == MouseButton.Right && !_placing && !IsMouseCaptured && CaptureMouse())
        {
            _rightHeld = true;
            MiningButton?.Invoke(true);
            e.Handled = true;
            return;
        }
        // Left drag pans, as in the game's map and remote views; the middle button too.
        if (e.ChangedButton is MouseButton.Left or MouseButton.Middle && CaptureMouse())
        {
            _dragStart = _pressedAt = e.GetPosition(this);
            _dragOrigin = Origin;
            _dragArmed = true;
            Cursor = Cursors.SizeAll;
            e.Handled = true;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Point p = e.GetPosition(this);
        // A drag that moves the view, once it is more than a click.
        if (_dragArmed && !IsClick(p)) _dragPanning = true;
        WorldMouseMove?.Invoke(ToWorld(p));
        if (_selecting || _placing || _shiftDragging)
        {
            if (_selecting || e.LeftButton == MouseButtonState.Pressed) DragOn(ToWorld(p));
            return;
        }
        if (!_dragArmed) return; // not a drag of the view: where the last one began says nothing now
        Slide(new Point(_dragOrigin.X - (p.X - _dragStart.X) / Scale, _dragOrigin.Y - (p.Y - _dragStart.Y) / Scale));
    }

    /// <summary>
    /// The held button's work goes on to where the cursor now is in the world: the next buildings of a line, the box, settings
    /// pasted. The mouse moved there, or the view moved under it, as when a line is built by walking in the game.
    /// </summary>
    private void DragOn(Point world)
    {
        if (_selecting)
        {
            SelectionBox = new Rect(_selectFrom, world);
            SelectionChanged?.Invoke(SelectionBox.Value);
        }
        else if (_placing) PlaceRequested?.Invoke(world, false);
        else if (_shiftDragging) ShiftDragged?.Invoke(world);
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (_rightHeld && e.ChangedButton == MouseButton.Right)
        {
            ReleaseMouseCapture(); // OnLostMouseCapture ends the mining
            e.Handled = true;
            return;
        }
        if (_selecting && e.ChangedButton == (_reversed ? MouseButton.Right : MouseButton.Left))
        {
            _selecting = false;
            var box = new Rect(_selectFrom, ToWorld(e.GetPosition(this)));
            SelectionBox = null;
            ReleaseMouseCapture();
            e.Handled = true;
            SelectionMade?.Invoke(box);
            return;
        }
        if (_shiftDragging && e.ChangedButton == MouseButton.Left)
        {
            ReleaseMouseCapture(); // OnLostMouseCapture ends the drag
            e.Handled = true;
            return;
        }
        if (_placing && e.ChangedButton == MouseButton.Left)
        {
            ReleaseMouseCapture(); // OnLostMouseCapture ends the placing
            e.Handled = true;
            return;
        }
        if (IsMouseCaptured && !_rightHeld && e.ChangedButton is MouseButton.Left or MouseButton.Middle)
        {
            ReleaseMouseCapture();
            Cursor = _selectionTool ? Cursors.Cross : null;
            e.Handled = true;
            // Barely moved: a click, not a pan.
            var p = e.GetPosition(this);
            if (e.ChangedButton == MouseButton.Left && IsClick(p))
                Clicked?.Invoke(ToWorld(p));
        }
    }

    private bool IsClick(Point p) => Math.Abs(p.X - _pressedAt.X) < 4 && Math.Abs(p.Y - _pressedAt.Y) < 4;

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _dragArmed = false;
        if (_dragPanning)
        {
            _dragPanning = false;
            if (IsMouseOver) WorldMouseMove?.Invoke(ToWorld(e.GetPosition(this))); // at rest: what is under the cursor counts again
        }
        if (_selecting) // taken away: a box let go of has ended before this (OnMouseUp)
        {
            _selecting = false;
            SelectionBox = null;
            SelectionDropped?.Invoke();
        }
        // Released, or taken away (another window, Alt+Tab): placing and mining stop either way.
        if (_placing)
        {
            _placing = false;
            PlaceEnded?.Invoke();
        }
        if (_shiftDragging)
        {
            _shiftDragging = false;
            ShiftDragEnded?.Invoke();
        }
        if (!_rightHeld) return;
        _rightHeld = false;
        MiningButton?.Invoke(false);
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        ZoomStep(e.GetPosition(this), _wheel.Turn(e.Delta));
        WorldMouseMove?.Invoke(ToWorld(e.GetPosition(this)));
        e.Handled = true;
    }

    /// <summary>The direction (x, y) a key moves the view in, or (0, 0) for any other key.</summary>
    private static (int X, int Y) PanDirection(Key key) => key switch
    {
        Key.W or Key.Up => (0, -1),
        Key.S or Key.Down => (0, 1),
        Key.A or Key.Left => (-1, 0),
        Key.D or Key.Right => (1, 0),
        _ => (0, 0),
    };

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (StartPan(e.Key)) e.Handled = true;
    }

    /// <summary>
    /// Starts panning while <paramref name="key"/> (W, A, S, D or an arrow, no modifiers) is held;
    /// false for any other key. The window calls it for W, A, S, D when another control has focus.
    /// </summary>
    public bool StartPan(Key key)
    {
        // Shift too: in the game, Shift+W/A/S/D pans while the rail planner reaches as far as the view goes.
        if (PanDirection(key) == (0, 0) || Keyboard.Modifiers is not (ModifierKeys.None or ModifierKeys.Shift)) return false;
        if (_panKeys.Add(key) && !_panning)
        {
            _panning = true;
            _lastPanFrame = 0;
            _panFrameSeconds = ScreenClock.FrameSeconds();
            (_panClock ??= new ScreenClock(Dispatcher, PanFrame)).Start();
        }
        return true;
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (_panKeys.Remove(e.Key)) e.Handled = true;
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        _panKeys.Clear();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    /// <summary>Whether a key or button is down this moment, by Windows itself, not by the messages read so far.</summary>
    private static bool IsDown(int virtualKey) => GetAsyncKeyState(virtualKey) < 0;

    /// <summary>Whether the button a drag began with is still down (the physical one, when left and right are swapped).</summary>
    private bool DragButtonDown()
    {
        const int SwapButtons = 23, LeftButton = 1, RightButton = 2;
        bool right = _selecting && _reversed;
        return IsDown(right != (GetSystemMetrics(SwapButtons) != 0) ? RightButton : LeftButton);
    }

    /// <summary>Moves the view each frame while a pan key is held; stops when none is.</summary>
    private void PanFrame()
    {
        _panKeys.RemoveWhere(k => !IsDown(KeyInterop.VirtualKeyFromKey(k))); // let go: its message may still wait, or went to another window
        if (_panKeys.Count == 0)
        {
            _panClock?.Stop();
            _panning = false;
            if (IsMouseOver) WorldMouseMove?.Invoke(ToWorld(Mouse.GetPosition(this))); // at rest: what is under the cursor counts again
            return;
        }
        // By whole frames of the screen: a tick comes a little early or late, but what it draws is shown for a whole frame.
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        double passed = _lastPanFrame == 0 ? 0 : System.Diagnostics.Stopwatch.GetElapsedTime(_lastPanFrame, now).TotalSeconds;
        double seconds = Math.Min(Math.Max(1, Math.Round(passed / _panFrameSeconds)) * _panFrameSeconds, 0.1);
        _lastPanFrame = now;
        int dx = 0, dy = 0;
        foreach (var key in _panKeys)
        {
            var (x, y) = PanDirection(key);
            dx += x;
            dy += y;
        }
        dx = Math.Sign(dx);
        dy = Math.Sign(dy);
        if (dx == 0 && dy == 0) return;
        PanStep(dx, dy, seconds, IsMouseOver ? Mouse.GetPosition(this) : null);
    }

    private readonly double[] _panIntervals = Enumerable.Repeat(1.0 / 60, 9).ToArray();
    private int _panInterval;

    /// <summary>
    /// How long a frame to move by: what the quicker of the last frames took (their lower quartile), not the latest one:
    /// a late frame then shows as a short wait, never a leap.
    /// </summary>
    private double PanSeconds(double interval)
    {
        _panIntervals[_panInterval++ % _panIntervals.Length] = interval;
        Span<double> sorted = stackalloc double[_panIntervals.Length];
        _panIntervals.CopyTo(sorted);
        sorted.Sort();
        return sorted[sorted.Length / 4];
    }

    /// <summary>Moves the view as a held key does in <paramref name="seconds"/>, with the cursor still at <paramref name="cursor"/> (null when it is elsewhere).</summary>
    public void PanStep(int dx, int dy, double seconds, Point? cursor)
    {
        seconds = PanSeconds(seconds);
        double length = Math.Sqrt(dx * dx + dy * dy);
        double step = KeyPanSpeed * seconds / Scale / length;
        Slide(new Point(Origin.X + dx * step, Origin.Y + dy * step));
        // The world moves under a still cursor: what is in hand follows it (the rail planner's path, a building).
        if (cursor is not { } at) return;
        _panStepping = true;
        try
        {
            WorldMouseMove?.Invoke(ToWorld(at));
            if (!_panning || DragButtonDown()) DragOn(ToWorld(at)); // let go: nothing more, though its message may still wait
        }
        finally { _panStepping = false; }
    }

    private static T Frozen<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }
}
