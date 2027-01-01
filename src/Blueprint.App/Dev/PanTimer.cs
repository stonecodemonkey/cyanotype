using System.Text;
using System.Windows;
using System.Windows.Input;
using Blueprint.Render;

namespace Blueprint.App.Dev;

/// <summary>
/// Dev only (<c>--time-pan FILE</c>): pans straight across the blueprint as a held arrow key does, and records every frame.
/// Each round goes right cold (its sprites cut from the game's files afresh), back left warm, then right again with the
/// cursor over the canvas's centre and the key repeating, as when a user holds it. A pass's first moments are counted
/// apart from its middle: starting to move drops a frame or two whatever is drawn. Slow frames are listed.
/// </summary>
public sealed class PanTimer(BlueprintCanvas canvas, FrameMeter meter, Func<SpriteCache?> freshSprites)
{
    private sealed record Frame(double X, double Ms, double RenderMs, double PauseMs, int Gen2, int Sprites, int Images)
    {
        public bool Slow => Ms > 25; // a frame missed at 60 a second
    }

    private const int Rounds = 4, StartFrames = 20;

    public async Task<string> RunAsync(double scale)
    {
        var b = canvas.Scene!.Bounds;
        double middle = b.Y + b.Height / 2;
        var report = new StringBuilder();
        report.AppendLine($"{canvas.Scene.Items.Length:N0} entities, {b.Width:0} x {b.Height:0} tiles, view {canvas.ActualWidth:0} x {canvas.ActualHeight:0}, {scale} px a tile");
        var passes = new Dictionary<string, List<List<Frame>>>();
        var preloads = new System.Collections.Concurrent.ConcurrentQueue<long>();
        for (int round = 0; round < Rounds; round++)
        {
            canvas.Sprites = freshSprites();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            _ = canvas.PreloadSprites().ContinueWith(_ => preloads.Enqueue(watch.ElapsedMilliseconds), TaskScheduler.Default); // as opening a blueprint does
            canvas.CenterOn(new Point(b.Left, middle), scale);
            await Task.Delay(1500); // what is in view at the start loads
            foreach (var (name, direction, held) in new[] { ("cold, right", 1, false), ("warm, left", -1, false), ("held key, right", 1, true) })
            {
                var frames = await PassAsync(direction, held, b);
                (passes.TryGetValue(name, out var l) ? l : passes[name] = []).Add(frames.Skip(2).ToList()); // the first interval began before the pass
                await Task.Delay(300);
            }
        }
        report.AppendLine($"sprites loaded ahead in {string.Join(", ", preloads)} ms; {canvas.Sprites?.Loaded} in all, {canvas.Sprites?.Failed} failed; "
                          + $"most memory used {System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64 >> 20} MB");
        foreach (var (name, l) in passes) report.Append(Summary(name, l));
        return report.ToString();
    }

    private Task<List<Frame>> PassAsync(int direction, bool held, Rect bounds)
    {
        var done = new TaskCompletionSource<List<Frame>>();
        var frames = new List<Frame>();
        var paused = GC.GetTotalPauseDuration();
        int gen2 = GC.CollectionCount(2), sprites = canvas.Sprites?.Loaded ?? 0;
        void OnFrame(double ms)
        {
            double x = canvas.Origin.X + canvas.ActualWidth / 2 / canvas.Scale;
            var pause = GC.GetTotalPauseDuration();
            int g = GC.CollectionCount(2), loaded = canvas.Sprites?.Loaded ?? 0;
            frames.Add(new Frame(x, ms, canvas.LastRenderMs, (pause - paused).TotalMilliseconds, g - gen2, loaded - sprites, canvas.LastImageCount));
            (paused, gen2, sprites) = (pause, g, loaded);
            if (direction > 0 ? x >= bounds.Right : x <= bounds.Left)
            {
                meter.Frame -= OnFrame;
                done.SetResult(frames);
                return;
            }
            if (held && frames.Count % 2 == 0 && PresentationSource.FromVisual(canvas) is { } source) // Windows repeats a held key about 30 times a second
                InputManager.Current.ProcessInput(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, Key.Right) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            canvas.PanStep(direction, 0, Math.Min(ms / 1000, 0.1), held ? new Point(canvas.ActualWidth / 2, canvas.ActualHeight / 2) : null);
        }
        meter.Frame += OnFrame;
        return done.Task;
    }

    private static string Summary(string name, List<List<Frame>> passes)
    {
        var middle = passes.SelectMany(p => p.Skip(StartFrames)).ToList();
        var s = new StringBuilder();
        s.AppendLine($"{name,-16} slow frames a pass: start {string.Join(' ', passes.Select(p => p.Take(StartFrames).Count(f => f.Slow)))}, "
                     + $"middle {string.Join(' ', passes.Select(p => p.Skip(StartFrames).Count(f => f.Slow)))} of {middle.Count / passes.Count}"
                     + $"   worst middle {middle.Max(f => f.Ms):0} ms   OnRender avg {middle.Average(f => f.RenderMs):0.0}, worst {middle.Max(f => f.RenderMs):0.0} ms"
                     + $"   GC {middle.Sum(f => f.PauseMs) / passes.Count:0.0} ms, {(double)middle.Sum(f => f.Gen2) / passes.Count:0.#} gen 2   sprites {middle.Sum(f => f.Sprites) / passes.Count} a pass");
        for (int k = 0; k < passes.Count; k++)
            foreach (var f in passes[k].Skip(StartFrames).Where(f => f.Slow))
                s.AppendLine($"     pass {k + 1}, x {f.X,5:0}: {f.Ms,5:0} ms  OnRender {f.RenderMs,5:0.0}  GC {f.PauseMs,5:0.0} ({f.Gen2} gen 2)  sprites +{f.Sprites}  images {f.Images}");
        return s.ToString();
    }
}
