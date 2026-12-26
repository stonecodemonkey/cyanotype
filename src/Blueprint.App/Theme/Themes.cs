using System.Windows;
using System.Windows.Media;

namespace Blueprint.App;

/// <summary>The app's two themes (docs/theme.md): Cyanotype, the default, and Dark, the MonolithTheme as it is.</summary>
public enum ThemeName { Cyanotype, Dark }

/// <summary>
/// Which theme is on, and the switch between them. Theme.xaml loads Palette.xaml (Dark) in XAML, so the app always
/// opens even if Cyanotype is broken; <see cref="Start"/> then puts Cyanotype in its place inside a try (§8 step 1, §9).
/// </summary>
internal static class Themes
{
    private static readonly Uri CyanotypeUri = new("pack://application:,,,/Theme/Cyanotype.xaml", UriKind.Absolute);
    private static readonly Uri DarkUri = new("pack://application:,,,/Theme/Palette.xaml", UriKind.Absolute);

    /// <summary>The theme the palette holds now.</summary>
    public static ThemeName Current { get; private set; } = ThemeName.Dark;

    /// <summary>Why Cyanotype couldn't be loaded at start, for the status bar once the main window exists; null when it could.</summary>
    public static string? LoadError { get; private set; }

    /// <summary>The canvas's grid lines (§5): pale blue at 30% for Cyanotype, the dark grey of before for Dark.</summary>
    public static Color GridColor => Current == ThemeName.Cyanotype ? Color.FromArgb(0x4D, 0x5B, 0x8D, 0xB8) : Color.FromRgb(0x2A, 0x2C, 0x30);

    /// <summary>A theme by name, as settings.json and --theme give it; anything else is Cyanotype (§7).</summary>
    public static ThemeName Parse(string? name) =>
        string.Equals(name?.Trim(), "dark", StringComparison.OrdinalIgnoreCase) ? ThemeName.Dark : ThemeName.Cyanotype;

    /// <summary>At the top of App.OnStartup, before any window: the theme chosen, or Dark if Cyanotype won't load.</summary>
    public static void Start(ThemeName chosen)
    {
        if (!Set(chosen, out var error))
            LoadError = $"The Cyanotype theme couldn't be loaded, so the Dark theme is on: {error!.Message}";
    }

    /// <summary>Replaces the palette (the theme's first merged dictionary); false, with the palette unchanged, when it won't load.</summary>
    public static bool Set(ThemeName theme, out Exception? error)
    {
        error = null;
        var merged = Application.Current.Resources.MergedDictionaries;
        try
        {
            var palette = new ResourceDictionary { Source = theme == ThemeName.Cyanotype ? CyanotypeUri : DarkUri };
            if (merged.Count > 0) merged[0] = palette; else merged.Add(palette);
            Current = theme;
            return true;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            error = e;
            App.Log(e);
            return false;
        }
    }
}
