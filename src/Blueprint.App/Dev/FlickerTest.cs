using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Blueprint.Render;

namespace Blueprint.App.Dev;

/// <summary>
/// Dev only (<c>--flicker FILE</c>): scrolls a step at a time and compares each picture with the one before, moved over.
/// Whatever differs changed its look, not its place: that is what shows as flicker. With and without a cursor over the canvas.
/// </summary>
public static class FlickerTest
{
    public static string Run(BlueprintCanvas canvas, IReadOnlyList<double> scales)
    {
        var report = new StringBuilder();
        int w = (int)canvas.ActualWidth, h = (int)canvas.ActualHeight;
        var b = canvas.Scene!.Bounds;
        var offset = VisualTreeHelper.GetOffset(canvas); // a visual is rendered where it stands in its parent
        int left = (int)Math.Ceiling(offset.X), top = (int)Math.Ceiling(offset.Y);
        foreach (double scale in scales)
        foreach (bool down in new[] { false, true })
            foreach (double? cursorY in new double?[] { null, 0.35, 0.5, 0.65 })
            {
                canvas.CenterOn(down ? new Point(b.X + b.Width / 2, b.Top) : new Point(b.Left, b.Y + b.Height / 2), scale);
                Point? cursor = cursorY is { } at ? new Point(w / 2, h * at) : null;
                int[]? before = null;
                double x = 0;
                var changed = new List<int>();
                while (down ? canvas.Origin.Y + h / 2 / scale < b.Bottom : canvas.Origin.X + w / 2 / scale < b.Right)
                {
                    canvas.PanStep(down ? 0 : 1, down ? 1 : 0, 1.0 / 60, cursor);
                    canvas.UpdateLayout();
                    var target = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                    target.Render(canvas);
                    var now = new int[w * h];
                    target.CopyPixels(now, w * 4, 0);
                    double at2 = Math.Round(-(down ? canvas.Origin.Y : canvas.Origin.X) * scale);
                    if (before is not null)
                    {
                        int shift = (int)(x - at2), n = 0;
                        for (int row = top; row + (down ? shift : 0) < h; row++)
                            for (int col = left; col + (down ? 0 : shift) < w; col++)
                                if (now[row * w + col] != before[down ? (row + shift) * w + col : row * w + col + shift]) n++;
                        changed.Add(n);
                    }
                    (before, x) = (now, at2);
                }
                report.AppendLine($"{scale,4} px a tile, {(down ? "down  " : "across")}, {(cursorY is null ? "no cursor     " : $"cursor at {cursorY:0%}")}: {changed.Count(n => n > 1000),3} of {changed.Count} steps changed over 1,000 pixels; "
                                  + $"most {changed.Max():N0}   {string.Join(' ', changed.Take(60).Select(n => n > 1000 ? $"{n / 1000}k" : "."))}");
            }
        return report.ToString();
    }
}
