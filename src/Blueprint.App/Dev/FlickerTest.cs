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

    /// <summary>
    /// Scrolls by blocks (<see cref="BlueprintCanvas.DrewBlocks"/>), then draws the same view whole, and compares the two;
    /// pictures beside <paramref name="file"/>. <paramref name="edit"/>, when given, changes the blueprint after the first
    /// scroll, so the blocks compared are ones used again.
    /// </summary>
    public static async Task<string> CompareBlocks(BlueprintCanvas canvas, IReadOnlyList<double> scales, string file, Action? edit = null)
    {
        var report = new StringBuilder();
        int w = (int)canvas.ActualWidth, h = (int)canvas.ActualHeight;
        var b = canvas.Scene!.Bounds;
        int[] Shot(string name)
        {
            canvas.UpdateLayout();
            var target = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            target.Render(canvas);
            var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(target) } };
            using (var to = System.IO.File.Create(System.IO.Path.ChangeExtension(file, name + ".png"))) png.Save(to);
            var pixels = new int[w * h];
            target.CopyPixels(pixels, w * 4, 0);
            return pixels;
        }
        foreach (double scale in scales)
        {
            canvas.CenterOn(new Point(b.X + b.Width / 2, b.Y + b.Height / 2), scale);
            canvas.UpdateLayout();
            double whole0 = canvas.LastRenderMs, first = 0;
            async Task Scroll()
            {
                for (int k = 0; k < 40; k++)
                {
                    int way = k is < 10 or >= 30 ? 1 : -1; // there, past, and back: blocks are left behind and used again
                    canvas.PanStep(way, way, 3.0 / 60, null);
                    canvas.UpdateLayout();
                    if (k == 0) first = canvas.LastRenderMs;
                    await Task.Delay(16);
                }
            }
            await Scroll();
            if (edit is not null)
            {
                edit();
                canvas.UpdateLayout();
                await Scroll();
                await Task.Delay(1000); // at rest the blocks round the view are drawn
                await Scroll();
            }
            await Task.Delay(1000); // icons of this zoom's size load
            var origin = canvas.Origin;
            var blocks = Shot($"{scale}-blocks");
            bool drew = canvas.DrewBlocks;
            canvas.SetView(origin, scale * 0.9); // another zoom: the blocks go (out, not in: that would read icons of a bigger size)
            canvas.UpdateLayout();
            canvas.SetView(origin, scale);
            var whole = Shot($"{scale}-whole");
            int any = 0, seen = 0, most = 0;
            for (int i = 0; i < whole.Length; i++)
            {
                if (whole[i] == blocks[i]) continue;
                int d = 0;
                for (int s = 0; s < 24; s += 8) d = Math.Max(d, Math.Abs((whole[i] >> s & 255) - (blocks[i] >> s & 255)));
                any++;
                if (d > 8) seen++;
                most = Math.Max(most, d);
            }
            report.AppendLine($"{scale} px a tile: blocks {drew}, whole {!canvas.DrewBlocks}; {any:N0} of {whole.Length:N0} pixels differ, {seen:N0} by more than 8 of 255, most {most}; drawing whole {whole0:0.0} ms, first scroll step {first:0.0}");
        }
        return report.ToString();
    }
}
