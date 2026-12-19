using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Blueprint.App;

/// <summary>Asks Windows (10 20H1 and later, 11) to draw a window's title bar dark, to match the theme.</summary>
internal static class DarkTitleBar
{
    private const int DwmwaUseImmersiveDarkMode = 20;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    /// <summary>Call from the constructor: the bar is set once the window has its handle.</summary>
    public static void Use(Window window) => window.SourceInitialized += (_, _) =>
    {
        int on = 1;
        // Older Windows refuses the attribute and keeps its own bar: nothing to do about it.
        _ = DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, DwmwaUseImmersiveDarkMode, ref on, sizeof(int));
    };
}
