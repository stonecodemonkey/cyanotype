using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Blueprint.Render;

/// <summary>
/// Scrolling in detail. The graphics side of WPF draws every picture in view again for each frame, and zoomed out there are
/// thousands: a trace of what the screen showed had one refresh in four standing still (2027-01-01, docs/power-and-robots.md
/// §9). So once the view has moved, the blueprint is drawn into square blocks kept as bitmaps on the graphics card, and moving
/// only slides them. Blocks are kept for the view and one round it; those left behind are drawn anew for where the view is
/// going, one a frame. What changes as the cursor moves is drawn between and over them. Zooming, an edit, or anything else
/// that changes the picture goes back to drawing all of it.
/// <para>
/// WPF makes a block's bitmap the first time the block is seen, and a whole column of them at once is a hitch. One that has
/// been seen it draws again even out of view (VisualCache.cpp in dotnet/wpf). So a new block waits where it is seen but not
/// noticed, and old ones are used again: on 28,170 buildings, hitches went from 133 to 3 in 1,110 refreshes.
/// </para>
/// </summary>
public sealed partial class BlueprintCanvas
{
    private const int BlockPixels = 256;

    /// <summary>How many frames a new block waits in sight: one should do, but two of ours may make one of the screen's.</summary>
    private const int FramesToBeSeen = 3;

    /// <summary>Where blocks out of use are kept: taken from the tree they would lose their bitmaps.</summary>
    private static readonly Vector Away = new(-100_000, -100_000);

    /// <summary>Drawn pictures the mouse never lands on: without this, each move of it would search thousands of them.</summary>
    private sealed class Layer : DrawingVisual
    {
        // As the canvas: the contents of a bitmap kept apart don't take it over, and set on the bitmap itself it does nothing for them.
        public Layer() => VisualBitmapScalingMode = BitmapScalingMode.HighQuality;

        protected override HitTestResult? HitTestCore(PointHitTestParameters p) => null;
    }

    /// <summary>One square's two pictures, the ground and what stands on it: the bitmap kept of each, and what is drawn in it.</summary>
    private sealed record Block(ContainerVisual GroundBitmap, Layer Ground, ContainerVisual MainBitmap, Layer Main)
    {
        public int Loaded { get; set; } = -1; // how many pictures had been read when it was drawn
        public int Shown { get; set; }        // frames it has been in sight, up to FramesToBeSeen: then it has its bitmaps
        public bool Seen => Shown >= FramesToBeSeen;
    }

    /// <summary>Everything a block's picture depends on.</summary>
    private sealed record BlockLook(Scene Scene, double Scale, double Dpi, bool Alt, object Problems, object Overextended, SpriteCache Sprites, IconCache? Icons);

    private readonly Dictionary<(int X, int Y), Block> _blocks = [];
    private readonly Stack<Block> _spare = new(); // seen, and left behind
    private readonly ContainerVisual _groundBlocks = new(), _mainBlocks = new();

    private readonly Layer _between = new(), _over = new();
    private VisualCollection? _layers;
    private BlockLook? _blockLook;
    private bool _useBlocks;
    private Vector _blocksAt;
    private DispatcherTimer? _blockTimer;

    private int PicturesLoaded => (_sprites?.PicturesReady ?? 0) + (_icons?.PicturesReady ?? 0);

    protected override int VisualChildrenCount => _layers?.Count ?? 0;

    protected override Visual GetVisualChild(int index) => _layers![index];

    /// <summary>Dev: whether the last frame was blocks moved, not all drawn.</summary>
    public bool DrewBlocks { get; private set; }

    /// <summary>Moves the view at the same zoom, as a held key or a drag does.</summary>
    public void Slide(Point origin)
    {
        _useBlocks = true;
        SetView(origin, Scale);
    }

    /// <summary>
    /// Puts each block in its place. A new one out of view waits a pixel wide at the view's corner first, far too faint to
    /// see, until WPF has made its bitmaps.
    /// </summary>
    private void PlaceBlocks(double size, bool show)
    {
        _layers ??= new VisualCollection(this);
        if (_layers.Count == 0) foreach (var layer in new Visual[] { _groundBlocks, _between, _mainBlocks, _over }) _layers.Add(layer);
        _groundBlocks.Offset = _mainBlocks.Offset = Shift;
        var (x0, y0, x1, y1) = BlocksInView(size);
        foreach (var ((x, y), block) in _blocks)
        {
            bool inView = show && x >= x0 && x <= x1 && y >= y0 && y <= y1;
            bool waits = !block.Seen && !inView;
            foreach (var bitmap in new[] { block.GroundBitmap, block.MainBitmap })
            {
                if (waits != bitmap.Transform is not null)
                {
                    bitmap.Transform = waits ? Waiting(size) : null;
                    bitmap.Opacity = waits ? 0.01 : 1;
                }
                bitmap.Offset = waits ? -Shift : show ? new Vector(x * size, y * size) : Away;
            }
            if (!block.Seen && (waits || inView)) block.Shown++;
        }
    }

    /// <summary>Takes a block out of use: kept for another place when it has its bitmaps, else dropped.</summary>
    private void Spare(Block block)
    {
        if (block.Seen)
        {
            block.GroundBitmap.Offset = block.MainBitmap.Offset = Away;
            _spare.Push(block);
            return;
        }
        _groundBlocks.Children.Remove(block.GroundBitmap);
        _mainBlocks.Children.Remove(block.MainBitmap);
    }

    /// <summary>No blocks at all, and their memory back: zoomed out to footprints, or nothing open.</summary>
    private void DropBlocks()
    {
        if (_blockLook is null && _layers is not { Count: > 0 }) return;
        _blockTimer?.Stop();
        _blockLook = null;
        _useBlocks = false;
        _blocks.Clear();
        _spare.Clear();
        _groundBlocks.Children.Clear();
        _mainBlocks.Children.Clear();
        foreach (var layer in new[] { _between, _over })
            using (layer.RenderOpen()) { }
        _layers?.Clear();
    }

    /// <summary>
    /// Whether what the cursor does changes the blueprint's own picture: pipe networks under it lie between buildings and
    /// icons, and buildings the hand would change go from view. Blocks neither show that nor may be drawn with it.
    /// </summary>
    private bool CursorChangesPicture => _network is not null || _ghost?.Replaced is { Count: > 0 };

    private static ScaleTransform Waiting(double size)
    {
        var small = new ScaleTransform(1 / size, 1 / size);
        small.Freeze();
        return small;
    }

    /// <summary>Draws the frame from blocks, when they can show it; false when all of it has to be drawn.</summary>
    private bool DrawBlocks(DrawingContext dc, Scene scene)
    {
        DrewBlocks = false;
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var look = !Picture && _sprites is not null && Scale >= DetailMinScale
            ? new BlockLook(scene, Scale, dpi, _altMode, _problems, _overextended, _sprites, _icons) : null;
        if (look is null)
        {
            DropBlocks();
            return false;
        }
        if (_blockLook is null || !SameLook(look, _blockLook))
        {
            // Zoomed or edited: none of them holds any more. Scrolling straight on starts afresh; else new ones are made once it rests.
            if (_blockLook is not null) _useBlocks = false;
            if (_blockLook is { } old && old.Dpi != dpi) DropBlocks(); // their bitmaps are another size
            _blockLook = look;
            foreach (var block in _blocks.Values) Spare(block);
            _blocks.Clear();
            _blockTimer?.Stop();
        }
        if (_blockTimer is null)
        {
            _blockTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher);
            _blockTimer.Tick += (_, _) => PrepareBlock();
        }
        if (!_blockTimer.IsEnabled)
        {
            _blockTimer.Interval = TimeSpan.FromMilliseconds(250);
            _blockTimer.Start();
        }
        if (!_useBlocks || CursorChangesPicture)
        {
            PlaceBlocks(BlockPixels / dpi, show: false);
            foreach (var layer in new[] { _between, _over })
                using (layer.RenderOpen()) { }
            return false;
        }

        double size = BlockPixels / dpi;
        var (x0, y0, x1, y1) = BlocksInView(size);
        foreach (var far in _blocks.Where(b => b.Key.X < x0 - 2 || b.Key.X > x1 + 2 || b.Key.Y < y0 - 2 || b.Key.Y > y1 + 2).ToList())
        {
            _blocks.Remove(far.Key);
            Spare(far.Value);
        }
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (!_blocks.ContainsKey((x, y))) DrawBlock(scene, x, y, size);

        // And those the view is moving to, one a frame each way it moves; with none to draw, one drawn before its pictures were read.
        bool drew = false;
        var moved = Shift - _blocksAt;
        _blocksAt = Shift;
        if (moved.X != 0) drew |= DrawFirstMissing(scene, size, Enumerable.Range(y0 - 1, y1 - y0 + 3).Select(y => (moved.X < 0 ? x1 + 1 : x0 - 1, y)));
        if (moved.Y != 0) drew |= DrawFirstMissing(scene, size, Enumerable.Range(x0 - 1, x1 - x0 + 3).Select(x => (x, moved.Y < 0 ? y1 + 1 : y0 - 1)));

        if (!drew) DrawFirstStale(scene, size, _blocks.Keys.Where(k => k.X >= x0 && k.X <= x1 && k.Y >= y0 && k.Y <= y1));

        PlaceBlocks(size, show: true);

        Rect view = ViewInWorld;
        if (Scale >= GridMinScale && _showGrid) DrawGrid(dc, view);
        var world = new MatrixTransform(Scale, 0, 0, Scale, Shift.X, Shift.Y);
        world.Freeze();
        using (var between = _between.RenderOpen())
        {
            between.PushTransform(world);
            DrawAreas(between, view);
        }
        using (var over = _over.RenderOpen())
        {
            over.PushTransform(world);
            DrawGhost(over, sprites: true, Scale * dpi, far: false);
            DrawTools(over);
        }
        return DrewBlocks = true;
    }

    private (int X0, int Y0, int X1, int Y1) BlocksInView(double size) =>
        ((int)Math.Floor(-Shift.X / size), (int)Math.Floor(-Shift.Y / size),
         (int)Math.Floor((ActualWidth - Shift.X) / size), (int)Math.Floor((ActualHeight - Shift.Y) / size));

    private bool DrawFirstMissing(Scene scene, double size, IEnumerable<(int X, int Y)> places)
    {
        foreach (var (x, y) in places)
        {
            if (_blocks.ContainsKey((x, y))) continue;
            DrawBlock(scene, x, y, size);
            return true;
        }
        return false;
    }

    /// <summary>Draws again the first of these drawn before its pictures were read.</summary>
    private bool DrawFirstStale(Scene scene, double size, IEnumerable<(int X, int Y)> places)
    {
        int loaded = PicturesLoaded;
        foreach (var (x, y) in places.ToList())
        {
            if (!_blocks.TryGetValue((x, y), out var block) || block.Loaded == loaded) continue;
            DrawBlock(scene, x, y, size);
            return true;
        }
        return false;
    }

    /// <summary>While the view rests: draws one more of the blocks in view and round it, or again one drawn before its pictures were read.</summary>
    private void PrepareBlock()
    {
        _blockTimer!.Interval = TimeSpan.FromMilliseconds(15);
        if (_blockLook is not { } look || !ReferenceEquals(look.Scene, _scene) || look.Scale != Scale || !IsVisible)
        {
            _blockTimer.Stop(); // the frame to come starts afresh
            return;
        }
        if (MovingByKey) return; // each frame draws its own
        if (CursorChangesPicture)
        {
            _blockTimer.Interval = TimeSpan.FromMilliseconds(250);
            return;
        }
        double size = BlockPixels / look.Dpi;
        var (x0, y0, x1, y1) = BlocksInView(size);
        var near = Enumerable.Range(y0 - 1, y1 - y0 + 3).SelectMany(y => Enumerable.Range(x0 - 1, x1 - x0 + 3).Select(x => (X: x, Y: y)))
            .OrderBy(k => k.X < x0 || k.X > x1 || k.Y < y0 || k.Y > y1).ToList(); // those in view first
        if (_blocks.Values.Any(b => !b.Seen)) PlaceBlocks(size, DrewBlocks); // one more frame in sight
        if (DrawFirstMissing(look.Scene, size, near)) return;
        if (DrawFirstStale(look.Scene, size, near)) return;
        if (_blocks.Values.All(b => b.Seen)) _blockTimer.Stop();
    }

    private static bool SameLook(BlockLook a, BlockLook b) =>
        ReferenceEquals(a.Scene, b.Scene) && a.Scale == b.Scale && a.Dpi == b.Dpi && a.Alt == b.Alt && ReferenceEquals(a.Problems, b.Problems)
        && ReferenceEquals(a.Overextended, b.Overextended) && ReferenceEquals(a.Sprites, b.Sprites) && ReferenceEquals(a.Icons, b.Icons);

    private void DrawBlock(Scene scene, int x, int y, double size)
    {
        if (!_blocks.TryGetValue((x, y), out var block) && _spare.TryPop(out block))
        {
            _blocks[(x, y)] = block;
            block.GroundBitmap.Offset = block.MainBitmap.Offset = DrewBlocks ? new Vector(x * size, y * size) : Away;
        }
        if (block is null)
        {
            (ContainerVisual, Layer) New(ContainerVisual to)
            {
                var layer = new Layer();
                var bitmap = new ContainerVisual
                {
                    Transform = Waiting(size), Opacity = 0.01, Offset = -Shift, // until PlaceBlocks
                    CacheMode = new BitmapCache(BlockPixels / size) { SnapsToDevicePixels = true },
                };
                bitmap.Children.Add(layer);
                to.Children.Add(bitmap);
                return (bitmap, layer);
            }
            var (groundBitmap, ground) = New(_groundBlocks);
            var (mainBitmap, main) = New(_mainBlocks);
            _blocks[(x, y)] = block = new Block(groundBitmap, ground, mainBitmap, main);
        }
        block.Loaded = PicturesLoaded;
        var square = new Rect(0, 0, size, size);
        var clip = new RectangleGeometry(square);
        clip.Freeze();
        var world = new MatrixTransform(Scale, 0, 0, Scale, -x * size, -y * size);
        world.Freeze();
        // Pictures reach past their buildings' places (shadows, icons' halos): a little more than the block is drawn, and cut.
        var view = new Rect(x * size / Scale, y * size / Scale, size / Scale, size / Scale);
        view.Inflate(3, 3);
        void Draw(Layer layer, Action<DrawingContext> draw)
        {
            using var dc = layer.RenderOpen();
            dc.PushClip(clip);
            dc.DrawRectangle(Brushes.Transparent, null, square); // so its bitmap is the whole block, pixel for pixel
            dc.PushTransform(world);
            draw(dc);
        }
        Draw(block.Ground, dc => DrawGround(dc, scene, view, sprites: true, part: true));
        Draw(block.Main, dc =>
        {
            DrawBuildings(dc, scene, view, sprites: true);
            DrawProblems(dc, view);
            DrawWiresAndIcons(dc, scene, view, part: true);
        });
    }
}
