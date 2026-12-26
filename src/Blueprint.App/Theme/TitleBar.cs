using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Blueprint.App;

/// <summary>
/// Asks Windows to draw a window's title bar to match the theme (docs/theme.md §6): dark for both themes (Windows 10
/// 20H1 and later, 11); for Cyanotype, on Windows 11, the caption in the theme's window colour and its text in the
/// theme's text colour. Older Windows refuses what it doesn't know and keeps its own bar.
/// </summary>
internal static class TitleBar
{
    private const int UseImmersiveDarkMode = 20;
    private const int CaptionColor = 35;
    private const int TextColor = 36;
    private const uint ColorDefault = 0xFFFFFFFF; // DWMWA_COLOR_DEFAULT: Windows' own colour again

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref uint value, int size);

    /// <summary>Call from the constructor: the bar is set once the window has its handle.</summary>
    public static void Use(Window window) => window.SourceInitialized += (_, _) => Apply(window);

    /// <summary>Sets the bar now, through the window's handle: after a theme switch, for every open window.</summary>
    public static void Apply(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return; // not shown yet: Use sets it when it is
        uint on = 1;
        _ = DwmSetWindowAttribute(handle, UseImmersiveDarkMode, ref on, sizeof(uint));
        bool cyanotype = Themes.Current == ThemeName.Cyanotype;
        uint caption = cyanotype ? ColorRef("WindowBackgroundBrush") : ColorDefault;
        uint text = cyanotype ? ColorRef("TextBrush") : ColorDefault;
        _ = DwmSetWindowAttribute(handle, CaptionColor, ref caption, sizeof(uint));
        _ = DwmSetWindowAttribute(handle, TextColor, ref text, sizeof(uint));
    }

    /// <summary>A palette brush's colour as a COLORREF, 0x00BBGGRR.</summary>
    private static uint ColorRef(string key) =>
        Application.Current.TryFindResource(key) is SolidColorBrush { Color: var c } ? (uint)(c.B << 16 | c.G << 8 | c.R) : ColorDefault;
}
