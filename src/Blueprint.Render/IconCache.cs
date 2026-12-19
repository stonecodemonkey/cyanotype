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
    private int _failed;

    /// <summary>Raised on a background thread when an icon has finished loading.</summary>
    public event Action? IconLoaded;

    public int Loaded => _loaded;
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
        IconLoaded?.Invoke();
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

    private sealed class Entry
    {
        public volatile BitmapSource[]? Levels;
    }
}
