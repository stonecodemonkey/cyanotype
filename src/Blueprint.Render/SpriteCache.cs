using System.Collections.Concurrent;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Blueprint.GameData;

namespace Blueprint.Render;

/// <summary>
/// Sprite frames cut from the user's own game files on a background thread, when first drawn or ahead (<see cref="Preload"/>).
/// Only the cut rectangle is kept (sheets run to thousands of pixels a side); a tint is
/// multiplied into the pixels once, at cut time.
/// </summary>
public sealed class SpriteCache(FactorioInstall install)
{
    /// <summary>The colour layers marked apply_runtime_tint take: the game's default player colour.</summary>
    public static readonly Tint PlayerColor = new(0.869, 0.5, 0.130, 0.5);

    private readonly ConcurrentDictionary<Key, Entry> _entries = new();
    private readonly ConcurrentDictionary<string, object> _fileLocks = new(StringComparer.Ordinal);
    private int _loaded, _failed, _ready;

    /// <summary>Raised on a background thread when a sprite has finished loading.</summary>
    // Cuts waiting per file, and a sheet decoded while some wait: a burst of cuts from one big sheet (a rail's
    // 4096 by 8192 pictures, in 8 directions, 4 variations) decodes it once instead of once each.
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> _pending = new(StringComparer.Ordinal);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, BitmapSource> _sheets = new(StringComparer.Ordinal);

    public event Action? SpriteLoaded;

    public int Loaded => _loaded;

    /// <summary>How many pictures asked for have become ready, tiles' patches too: what was drawn at a lower count may lack some.</summary>
    public int PicturesReady => _ready;

    private void Ready()
    {
        Interlocked.Increment(ref _ready);
        SpriteLoaded?.Invoke();
    }

    public int Failed => _failed;

    private readonly record struct Key(string File, int X, int Y, int W, int H, Tint Tint, bool Overlay = false);

    /// <summary>The cut frame, or null while it loads (or when it can't be loaded).</summary>
    public BitmapSource? Get(SpriteLayer layer)
    {
        var key = KeyOf(layer);
        if (_entries.TryGetValue(key, out var entry))
        {
            if (entry.Image is { } image) return image;
            entry.Wanted = true;
            Interlocked.MemoryBarrier(); // Load sets the image, then looks at Wanted: one of the two sees the other
            return entry.Image;
        }
        entry = new Entry { Wanted = true };
        if (_entries.TryAdd(key, entry))
        {
            _pending.AddOrUpdate(key.File, 1, (_, n) => n + 1);
            Task.Run(() => Load(key, entry));
        }
        return null;
    }

    private static Key KeyOf(SpriteLayer layer) => new(layer.File, layer.X, layer.Y, layer.Width, layer.Height,
        layer.RuntimeTint ? Multiply(layer.Tint, PlayerColor) : layer.Tint, layer.Overlay);

    private CancellationTokenSource _preload = new();

    /// <summary>
    /// Cuts these frames in the background before they are drawn, so panning into new ground doesn't wait for them: a
    /// file at a time on two threads, so that few decoded sheets are held at once. A later call stops an earlier one.
    /// </summary>
    public Task Preload(IEnumerable<SpriteLayer> layers)
    {
        _preload.Cancel();
        _preload = new CancellationTokenSource();
        var stop = _preload.Token;
        var files = layers.Select(KeyOf).Where(k => !_entries.ContainsKey(k)).Distinct().GroupBy(k => k.File).Select(g => g.ToList()).ToList();
        if (files.Count == 0) return Task.CompletedTask;
        int next = -1;
        void Work()
        {
            while (!stop.IsCancellationRequested && Interlocked.Increment(ref next) is var at && at < files.Count)
            {
                var taken = new List<(Key Key, Entry Entry)>();
                foreach (var key in files[at])
                {
                    var entry = new Entry();
                    if (_entries.TryAdd(key, entry)) taken.Add((key, entry)); // else drawn, and so loading, meanwhile
                }
                if (taken.Count == 0) continue;
                _pending.AddOrUpdate(files[at][0].File, taken.Count, (_, n) => n + taken.Count);
                foreach (var (key, entry) in taken) Load(key, entry);
            }
        }
        return Task.WhenAll(Task.Run(Work), Task.Run(Work));
    }

    private void Load(Key key, Entry entry)
    {
        try
        {
            // One decode at a time per file: the four directions of a sheet arrive together.
            BitmapSource? cut;
            lock (_fileLocks.GetOrAdd(key.File, _ => new object()))
            {
                try
                {
                    cut = Cut(key);
                }
                finally
                {
                    // The last cut waiting on this sheet lets it go.
                    if (_pending.AddOrUpdate(key.File, 0, (_, n) => n - 1) <= 0) _sheets.TryRemove(key.File, out _);
                }
            }
            if (cut is null)
            {
                Interlocked.Increment(ref _failed);
                return;
            }
            entry.Image = cut;
            Interlocked.Increment(ref _loaded);
        }
        catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException
                                      or UnauthorizedAccessException or ArgumentException)
        {
            Interlocked.Increment(ref _failed);
            return;
        }
        Interlocked.MemoryBarrier();
        if (entry.Wanted) Ready(); // one cut ahead of time has nothing to draw again
    }

    private BitmapSource? Cut(Key key)
    {
        if (!_sheets.TryGetValue(key.File, out var sheet))
        {
            using Stream? stream = install.Open(key.File);
            if (stream is null) return null;
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
            sheet = decoder.Frames[0];
            sheet.Freeze();
            _sheets[key.File] = sheet;
        }
        var rect = new Int32Rect(key.X, key.Y, key.W, key.H);
        if (rect.X + rect.Width > sheet.PixelWidth || rect.Y + rect.Height > sheet.PixelHeight) return null;

        // Copy the rectangle out in premultiplied BGRA, so the sheet can be let go.
        var converted = new FormatConvertedBitmap(sheet, PixelFormats.Pbgra32, null, 0);
        int stride = key.W * 4;
        byte[] pixels = new byte[stride * key.H];
        converted.CopyPixels(rect, pixels, stride, 0);
        if (key.Overlay) Overlay(pixels, key.Tint);
        else if (!key.Tint.IsWhite) Apply(pixels, key.Tint);

        var result = BitmapSource.Create(key.W, key.H, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);
        result.Freeze();
        return result;
    }

    /// <summary>Multiplies premultiplied pixels by a tint (colour and alpha alike, which keeps them premultiplied).</summary>
    private static void Apply(byte[] pixels, Tint tint)
    {
        double b = tint.B * tint.A, g = tint.G * tint.A, r = tint.R * tint.A, a = tint.A;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = (byte)(pixels[i] * b);
            pixels[i + 1] = (byte)(pixels[i + 1] * g);
            pixels[i + 2] = (byte)(pixels[i + 2] * r);
            pixels[i + 3] = (byte)(pixels[i + 3] * a);
        }
    }

    /// <summary>
    /// A mask tinted as an overlay (<c>tint_as_overlay</c>, a train's colour): each channel of the grey mask m blends
    /// with the colour c as 2mc where m is dark and 1 − 2(1 − m)(1 − c) where it is light; alpha is the mask's.
    /// </summary>
    private static void Overlay(byte[] pixels, Tint tint)
    {
        double[] c = [tint.B, tint.G, tint.R];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            int alpha = pixels[i + 3];
            if (alpha == 0) continue;
            for (int k = 0; k < 3; k++)
            {
                double m = pixels[i + k] / (double)alpha;
                double v = m < 0.5 ? 2 * m * c[k] : 1 - 2 * (1 - m) * (1 - c[k]);
                pixels[i + k] = (byte)Math.Clamp(Math.Round(v * alpha), 0, alpha);
            }
        }
    }

    /// <summary>The side of a tile patch, in tiles: the texture repeats this often.</summary>
    public const int TilePatch = 16;

    private readonly ConcurrentDictionary<TileArt, TileEntry> _tiles = new();

    /// <summary>
    /// A brush that fills world tiles with the tile's art, a patch of <see cref="TilePatch"/> tiles
    /// laid out once from random variations and repeated; null while it loads or when it can't.
    /// For drawing under a transform where one unit is one tile.
    /// </summary>
    public Brush? TileBrush(TileArt art)
    {
        if (_tiles.TryGetValue(art, out var entry)) return entry.Brush;
        entry = new TileEntry();
        if (_tiles.TryAdd(art, entry))
            Task.Run(() =>
            {
                try
                {
                    if (BuildPatch(art) is not { } patch) return;
                    var brush = new ImageBrush(patch)
                    {
                        TileMode = TileMode.Tile,
                        ViewportUnits = BrushMappingMode.Absolute,
                        Viewport = new Rect(0, 0, TilePatch, TilePatch),
                        Stretch = Stretch.Fill,
                    };
                    brush.Freeze();
                    entry.Brush = brush;
                }
                catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException
                                              or UnauthorizedAccessException or ArgumentException)
                {
                    return;
                }
                Ready();
            });
        return null;
    }

    /// <summary>
    /// Lays out a patch of tiles. Material textures are copied panel by panel; variation sheets
    /// place their bigger squares first (each free spot takes one with its probability), then fill
    /// the rest with single tiles, as the game mixes them.
    /// </summary>
    private BitmapSource? BuildPatch(TileArt art)
    {
        var first = art.Material ?? art.Main[0];
        int px = (int)Math.Round(32 / first.Scale); // pixels a tile in the sheets
        int side = TilePatch * px;
        var visual = new DrawingVisual();
        var random = new Random(art.GetHashCode());
        using (var dc = visual.RenderOpen())
        {
            if (art.Material is { } m)
            {
                if (Sheet(m.File) is not { } sheet) return null;
                int panel = sheet.PixelHeight; // square panels side by side
                int tilesPerPanel = Math.Max(1, panel / px);
                for (int y = 0; y < TilePatch; y += tilesPerPanel)
                    for (int x = 0; x < TilePatch; x += tilesPerPanel)
                    {
                        int v = random.Next(Math.Max(1, Math.Min(m.Count, sheet.PixelWidth / panel)));
                        dc.DrawImage(new CroppedBitmap(sheet, new Int32Rect(v * panel, 0, panel, panel)),
                            new Rect(x * px, y * px, panel, panel));
                    }
            }
            else
            {
                var taken = new bool[TilePatch, TilePatch];
                foreach (var variants in art.Main.OrderByDescending(v => v.Size))
                {
                    if (Sheet(variants.File) is not { } sheet) continue;
                    int n = variants.Size, cell = n * px;
                    int count = Math.Max(1, Math.Min(variants.Count, sheet.PixelWidth / cell));
                    for (int y = 0; y + n <= TilePatch; y += n)
                        for (int x = 0; x + n <= TilePatch; x += n)
                        {
                            if (Taken(taken, x, y, n) || (n > 1 && random.NextDouble() >= variants.Probability)) continue;
                            for (int dy = 0; dy < n; dy++)
                                for (int dx = 0; dx < n; dx++) taken[x + dx, y + dy] = true;
                            dc.DrawImage(new CroppedBitmap(sheet, new Int32Rect(random.Next(count) * cell, 0, cell, cell)),
                                new Rect(x * px, y * px, cell, cell));
                        }
                }
            }
        }
        var bitmap = new RenderTargetBitmap(side, side, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static bool Taken(bool[,] taken, int x, int y, int n)
    {
        for (int dy = 0; dy < n; dy++)
            for (int dx = 0; dx < n; dx++)
                if (taken[x + dx, y + dy]) return true;
        return false;
    }

    private BitmapSource? Sheet(string file)
    {
        using Stream? stream = install.Open(file);
        if (stream is null) return null;
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
        var frame = new FormatConvertedBitmap(decoder.Frames[0], PixelFormats.Pbgra32, null, 0);
        frame.Freeze();
        return frame;
    }

    private sealed class TileEntry
    {
        public volatile Brush? Brush;
    }

    private static Tint Multiply(Tint a, Tint b) => new(a.R * b.R, a.G * b.G, a.B * b.B, a.A * b.A);

    private sealed class Entry
    {
        public volatile BitmapSource? Image;
        public volatile bool Wanted; // asked for while it loaded: drawn again once it has
    }
}
