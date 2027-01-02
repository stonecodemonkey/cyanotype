using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Blueprint.Library;
using Microsoft.Win32;

namespace Blueprint.App;

/// <summary>Capturing the canvas as a picture (docs/capture.md): F12 or View ▸ Capture canvas, into a folder of the user's.</summary>
public partial class MainWindow
{
    /// <summary>F12. Taken before the editor's keys: "Set up new blueprint" keeps every one of those to itself.</summary>
    private bool CaptureKey(KeyEventArgs e)
    {
        if (e.Key != Key.F12) return false;
        if (!e.IsRepeat) Capture();
        return true;
    }

    /// <summary>From the menu the picture is clean: nothing under the cursor or in hand, as when the cursor leaves the canvas.</summary>
    private void Capture_Click(object sender, RoutedEventArgs e)
    {
        _mouseWorld = null;
        UpdateGhost();
        Capture();
    }

    private void CaptureFolder_Click(object sender, RoutedEventArgs e)
    {
        if (AskForCaptureFolder()) Message($"Captures are saved to {_settings.CaptureFolder}");
    }

    private void OpenCaptureFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_settings.CaptureFolder is not { } folder) return;
        if (!Directory.Exists(folder))
        {
            Message($"The capture folder {folder} isn't there. View ▸ Capture folder… chooses another.");
            return;
        }
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
    }

    /// <summary>Called as the View menu opens.</summary>
    private void ShowCaptureItems()
    {
        CaptureItem.IsEnabled = _blueprint is not null;
        OpenCaptureFolderItem.IsEnabled = _settings.CaptureFolder is not null;
        CaptureFolderItem.ToolTip = _settings.CaptureFolder is { } folder
            ? $"Captures are saved to {folder}. Choose another folder." : "Choose where captures are saved";
    }

    private void Capture()
    {
        if (_blueprint is not { } blueprint)
        {
            Message("Open a blueprint to capture it.");
            return;
        }
        // At once, with no wait: the view may be scrolling, and the folder question may come first.
        Canvas.UpdateLayout();
        var picture = PictureOf(Canvas);
        string name = CaptureFile.Name(blueprint.Label, DateTime.Now);
        if (!Directory.Exists(_settings.CaptureFolder) && !AskForCaptureFolder()) return;

        string? made = null;
        try
        {
            using var png = new MemoryStream();
            new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } }.Save(png);
            string path = Library.Library.UniquePath(_settings.CaptureFolder!, name, ".png");
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            {
                made = path;
                png.WriteTo(file);
            }
            Message($"Captured to {path}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Message($"Couldn't save the capture: {e.Message}");
            if (made is null) return;
            try
            {
                File.Delete(made); // half written
            }
            catch (Exception again) when (again is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    /// <summary>
    /// Asks where captures go and keeps the answer; false when cancelled. There is no default: Windows' Pictures folder is
    /// often in OneDrive, so the question opens at the folder in use, else above the library's.
    /// </summary>
    private bool AskForCaptureFolder()
    {
        Canvas.ReleaseMouseCapture(); // the dialog takes the mouse: what a button held is over
        var dialog = new OpenFolderDialog { Title = "Choose the folder captures are saved to" };
        if ((NearestFolder(_settings.CaptureFolder) ?? NearestFolder(Path.GetDirectoryName(_libraryFolder))) is { } start) dialog.InitialDirectory = start;
        if (dialog.ShowDialog(this) != true) return false;
        _settings.CaptureFolder = dialog.FolderName;
        _settings.Save();
        return true;
    }

    private static string? NearestFolder(string? path)
    {
        while (path is not null && !Directory.Exists(path)) path = Path.GetDirectoryName(path);
        return path;
    }

    /// <summary>A part of the window as it is drawn now, in the screen's own pixels.</summary>
    private static RenderTargetBitmap PictureOf(FrameworkElement shown)
    {
        var dpi = VisualTreeHelper.GetDpi(shown);
        var bitmap = new RenderTargetBitmap(
            (int)Math.Round(shown.ActualWidth * dpi.DpiScaleX), (int)Math.Round(shown.ActualHeight * dpi.DpiScaleY),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        // Through a brush: rendering the canvas itself would keep its place in the window (offset by the library panel).
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
            context.DrawRectangle(new VisualBrush(shown), null, new Rect(0, 0, shown.ActualWidth, shown.ActualHeight));
        bitmap.Render(visual);
        return bitmap;
    }
}
