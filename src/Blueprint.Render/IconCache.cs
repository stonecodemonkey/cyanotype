using System.Collections.Concurrent;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Blueprint.GameData;

namespace Blueprint.Render;

/// <summary>
/// Icons cut from the user's own game files, loaded lazily on a background thread the first
/// time they are asked for. A 2.x icon file holds the icon at its full size on the left, then
/// its mipmaps (half, quarter, eighth) to the right: 64, 32, 16 and 8 px in a 120×64 file.
/// Each is cut out, so a small icon on screen is drawn from a small image: shrinking a 64 px
/// image to 8 px every frame is what slowed WPF down.
/// </summary>
public sealed class IconCache(FactorioInstall install)
{
    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private int _loaded;
    private int _ready;
    private int _failed;

    /// <summary>Raised on a background thread when an icon has finished loading.</summary>
    public event Action? IconLoaded;

    public int Loaded => _loaded;

    /// <summary>How many pictures have become ready, halos too: what was drawn at a lower count may lack some.</summary>
    public int PicturesReady => _ready;

    private void Ready()
    {
        Interlocked.Increment(ref _ready);
        IconLoaded?.Invoke();
    }

    public int Failed => _failed;

    /// <summary>
    /// The icon cut to suit <paramref name="devicePixels"/> on screen (the smallest mipmap at least
    /// that big), or null while it loads (or when it can't be loaded).
    /// </summary>
    public ImageSource? Get(IconLayer layer, double devicePixels)
    {
        if (!_entries.TryGetValue(layer.Path, out var entry))
        {
            entry = new Entry();
            if (_entries.TryAdd(layer.Path, entry))
                Task.Run(() => Load(layer, entry));
            return null;
        }
        var levels = entry.Levels;
        if (levels is null) return null;
        // Levels run largest first; take the last one still at least as big as the screen size.
        int pick = 0;
        while (pick + 1 < levels.Length && levels[pick + 1].PixelWidth >= devicePixels) pick++;
        return levels[pick];
    }

    /// <summary>
    /// The dark halo alt mode draws behind an icon, or null while the icon or its halo is being made.
    /// It covers the icon's square grown by <see cref="AltMark.HaloReach"/> of its side each way.
    /// </summary>
    public ImageSource? Shadow(IconLayer layer)
    {
        if (!_entries.TryGetValue(layer.Path, out var entry) || entry.Levels is not { Length: > 0 } levels)
        {
            Get(layer, 64);
            return null;
        }
        if (entry.Shadow is { } shadow) return shadow;
        if (Interlocked.Exchange(ref entry.ShadowStarted, 1) == 0)
            Task.Run(() =>
            {
                try { entry.Shadow = MakeShadow(levels[0]); }
                catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException) { return; }
                Ready();
            });
        return null;
    }

    /// <summary>
    /// The game's icon shadow (<c>icon_shadow_radius</c> and the rest, checked against its screenshots,
    /// 2026-12-19): black, nearly opaque over the icon and within 3 of a 64 px icon's pixels of it, fading
    /// out smoothly by 30 pixels from it, so it follows the icon's shape.
    /// </summary>
    internal static BitmapSource MakeShadow(BitmapSource icon)
    {
        var bgra = new FormatConvertedBitmap(icon, PixelFormats.Bgra32, null, 0);
        int n = bgra.PixelWidth, h = bgra.PixelHeight;
        var source = new byte[n * h * 4];
        bgra.CopyPixels(source, n * 4, 0);
        int pad = (int)Math.Ceiling(n * AltMark.HaloReach), m = n + 2 * pad, mh = h + 2 * pad;
        const double Far = 1e10;
        var f = new double[m * mh];
        for (int i = 0; i < f.Length; i++) f[i] = Far;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < n; x++)
                if (source[(y * n + x) * 4 + 3] > 127) f[(y + pad) * m + x + pad] = 0;
        // Squared distances to the icon, rows then columns (Felzenszwalb and Huttenlocher's method).
        var line = new double[Math.Max(m, mh)];
        var result = new double[line.Length];
        var v = new int[line.Length];
        var z = new double[line.Length + 1];
        for (int y = 0; y < mh; y++)
        {
            for (int x = 0; x < m; x++) line[x] = f[y * m + x];
            Distances(line, m, result, v, z);
            for (int x = 0; x < m; x++) f[y * m + x] = result[x];
        }
        for (int x = 0; x < m; x++)
        {
            for (int y = 0; y < mh; y++) line[y] = f[y * m + x];
            Distances(line, mh, result, v, z);
            for (int y = 0; y < mh; y++) f[y * m + x] = result[y];
        }
        double toIconPixels = 64.0 / n;
        var pixels = new byte[m * mh * 4];
        for (int i = 0; i < f.Length; i++)
        {
            double d = Math.Sqrt(f[i]) * toIconPixels;
            double t = Math.Clamp((d - 3) / 27, 0, 1);
            double alpha = 0.98 * (1 - t * t * (3 - 2 * t));
            pixels[i * 4 + 3] = (byte)Math.Round(alpha * 255); // black, premultiplied
        }
        var shadow = BitmapSource.Create(m, mh, 96, 96, PixelFormats.Pbgra32, null, pixels, m * 4);
        shadow.Freeze();
        return shadow;
    }

    private static void Distances(double[] f, int n, double[] d, int[] v, double[] z)
    {
        int k = 0;
        v[0] = 0;
        z[0] = double.NegativeInfinity;
        z[1] = double.PositiveInfinity;
        for (int q = 1; q < n; q++)
        {
            double s;
            while (true)
            {
                int p = v[k];
                s = (f[q] + (double)q * q - (f[p] + (double)p * p)) / (2.0 * (q - p));
                if (s <= z[k]) { k--; continue; } // never past the first: z[0] is minus infinity
                break;
            }
            k++;
            v[k] = q;
            z[k] = s;
            z[k + 1] = double.PositiveInfinity;
        }
        k = 0;
        for (int q = 0; q < n; q++)
        {
            while (z[k + 1] < q) k++;
            double dq = q - v[k];
            d[q] = dq * dq + f[v[k]];
        }
    }

    private void Load(IconLayer layer, Entry entry)
    {
        try
        {
            using Stream? stream = install.Open(layer.Path);
            if (stream is null)
            {
                Interlocked.Increment(ref _failed);
                return;
            }
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            entry.Levels = CutLevels(image, layer.Size);
            Interlocked.Increment(ref _loaded);
        }
        catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException or UnauthorizedAccessException)
        {
            Interlocked.Increment(ref _failed);
            return;
        }
        Ready();
    }

    /// <summary>The full-size icon and each mipmap the file holds, largest first.</summary>
    internal static BitmapSource[] CutLevels(BitmapSource image, int iconSize)
    {
        int size = Math.Min(iconSize, Math.Min(image.PixelWidth, image.PixelHeight));
        var levels = new List<BitmapSource>();
        int x = 0;
        while (size >= 1 && x + size <= image.PixelWidth && size <= image.PixelHeight)
        {
            BitmapSource level = x == 0 && size == image.PixelWidth && size == image.PixelHeight
                ? image
                : new CroppedBitmap(image, new Int32Rect(x, 0, size, size));
            level.Freeze();
            levels.Add(level);
            x += size;
            size /= 2;
        }
        return levels.ToArray();
    }

    private readonly ConcurrentDictionary<string, Entry> _sprites = new(StringComparer.Ordinal);

    /// <summary>
    /// A sprite's rectangle of its file, whole (an equipment's picture in a grid, vehicles.md §8.5), or null while it
    /// loads or when it can't be loaded. Loaded on a background thread; <see cref="IconLoaded"/> says when.
    /// </summary>
    public ImageSource? Sprite(SpriteLayer sprite)
    {
        string key = $"{sprite.File}|{sprite.X}|{sprite.Y}|{sprite.Width}|{sprite.Height}";
        if (_sprites.TryGetValue(key, out var entry)) return entry.Levels is { Length: > 0 } l ? l[0] : null;
        entry = new Entry();
        if (_sprites.TryAdd(key, entry))
            Task.Run(() =>
            {
                try
                {
                    using Stream? stream = install.Open(sprite.File);
                    if (stream is null) return;
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                    image.StreamSource = stream;
                    image.EndInit();
                    image.Freeze();
                    int w = Math.Min(sprite.Width, image.PixelWidth - sprite.X), h = Math.Min(sprite.Height, image.PixelHeight - sprite.Y);
                    if (w <= 0 || h <= 0) return;
                    BitmapSource part = sprite.X == 0 && sprite.Y == 0 && w == image.PixelWidth && h == image.PixelHeight
                        ? image : new CroppedBitmap(image, new Int32Rect(sprite.X, sprite.Y, w, h));
                    part.Freeze();
                    entry.Levels = [part];
                }
                catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException or UnauthorizedAccessException) { return; }
                Ready();
            });
        return null;
    }

    private sealed class Entry
    {
        public volatile BitmapSource[]? Levels;
        public volatile BitmapSource? Shadow;
        public int ShadowStarted;
    }
}
