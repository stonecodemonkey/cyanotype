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
public sealed class PanTimer(BlueprintCanvas canvas, Func<SpriteCache?> freshSprites)
{
    private sealed record Frame(double X, double Ms, double RenderMs, double PauseMs, int Gen2, int Sprites, int Images, long At)
    {
        public bool Slow => Ms > 25; // a frame missed at 60 a second
    }

    private const int StartFrames = 20;
    private readonly double frame = ScreenClock.FrameSeconds();

    public async Task<string> RunAsync(double scale)
    {
        var b = canvas.Scene!.Bounds;
        double middle = b.Y + b.Height / 2, centre = b.X + b.Width / 2;
        var report = new StringBuilder();
        report.AppendLine($"{canvas.Scene.Items.Length:N0} entities, {b.Width:0} x {b.Height:0} tiles, view {canvas.ActualWidth:0} x {canvas.ActualHeight:0}, {scale} px a tile");
        var passes = new Dictionary<string, List<List<Frame>>>();
        var preloads = new System.Collections.Concurrent.ConcurrentQueue<long>();
        bool zoomedOut = scale < BlueprintCanvas.DetailMinScale;
        for (int round = 0; round < 4; round++)
        {
            canvas.Sprites = freshSprites();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            _ = canvas.PreloadSprites().ContinueWith(_ => preloads.Enqueue(watch.ElapsedMilliseconds), TaskScheduler.Default); // as opening a blueprint does
            canvas.CenterOn(new Point(b.Left, middle), scale);
            await Task.Delay(zoomedOut ? 500 : 1500); // what is in view at the start loads
            foreach (var (name, direction, held) in new[] { ("cold, right", 1, false), ("warm, left", -1, false), ("held key, right", 1, true) })
            {
                var frames = await PassAsync(direction, held, b);
                (passes.TryGetValue(name, out var l) ? l : passes[name] = []).Add(frames.Skip(2).ToList()); // the first interval began before the pass
                await Task.Delay(300);
            }
            // And down and up the middle, over as long a way.
            canvas.CenterOn(new Point(centre, middle - b.Width / 2), scale);
            await Task.Delay(300);
            foreach (var (name, direction) in new[] { ("warm, down", 1), ("warm, up", -1) })
            {
                var frames = await PassAsync(direction, false, new Rect(b.X, middle - b.Width / 2, b.Width, b.Width), vertical: true);
                (passes.TryGetValue(name, out var l) ? l : passes[name] = []).Add(frames.Skip(2).ToList());
                await Task.Delay(300);
            }
        }
        report.AppendLine($"sprites loaded ahead in {string.Join(", ", preloads)} ms; {canvas.Sprites?.Loaded} in all, {canvas.Sprites?.Failed} failed; "
                          + $"most memory used {System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64 >> 20} MB");
        foreach (var (name, l) in passes) report.Append(Summary(name, l));
        // Each frame's own clock time, to find it in a trace (PerfView, logman) of the same run.
        report.AppendLine("frames: pass, clock, ms");
        foreach (var (name, l) in passes)
            for (int k = 0; k < l.Count; k++)
                foreach (var f in l[k]) report.AppendLine($"{name} {k + 1};{f.At};{f.Ms:0.00};{f.X * scale:0.00}");
        return report.ToString();
    }

    private Task<List<Frame>> PassAsync(int direction, bool held, Rect bounds, bool vertical = false)
    {
        var done = new TaskCompletionSource<List<Frame>>();
        var frames = new List<Frame>();
        var paused = GC.GetTotalPauseDuration();
        int gen2 = GC.CollectionCount(2), sprites = canvas.Sprites?.Loaded ?? 0;
        ScreenClock? clock = null;
        long last = 0;
        void OnFrame(double ms)
        {
            double x = vertical ? canvas.Origin.Y + canvas.ActualHeight / 2 / canvas.Scale : canvas.Origin.X + canvas.ActualWidth / 2 / canvas.Scale;
            var pause = GC.GetTotalPauseDuration();
            int g = GC.CollectionCount(2), loaded = canvas.Sprites?.Loaded ?? 0;
            frames.Add(new Frame(x, ms, canvas.LastRenderMs, (pause - paused).TotalMilliseconds, g - gen2, loaded - sprites, canvas.LastImageCount, System.Diagnostics.Stopwatch.GetTimestamp()));
            (paused, gen2, sprites) = (pause, g, loaded);
            if (direction > 0 ? x >= (vertical ? bounds.Bottom : bounds.Right) : x <= (vertical ? bounds.Top : bounds.Left))
            {
                clock!.Stop();
                done.SetResult(frames);
                return;
            }
            if (held && frames.Count % 2 == 0 && PresentationSource.FromVisual(canvas) is { } source) // Windows repeats a held key about 30 times a second
                InputManager.Current.ProcessInput(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, Key.Right) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            canvas.PanStep(vertical ? 0 : direction, vertical ? direction : 0, Math.Min(Math.Max(1, Math.Round(ms / 1000 / frame)) * frame, 0.1), held ? new Point(canvas.ActualWidth / 2, canvas.ActualHeight / 2) : null);
        }
        clock = new ScreenClock(canvas.Dispatcher, () => // as a held key's own frames are timed
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            double ms = last == 0 ? 1000.0 / 60 : System.Diagnostics.Stopwatch.GetElapsedTime(last, now).TotalMilliseconds;
            last = now;
            OnFrame(ms);
        });
        clock.Start();
        return done.Task;
    }

    private static string Summary(string name, List<List<Frame>> passes)
    {
        var middle = passes.SelectMany(p => p.Skip(StartFrames)).ToList();
        if (middle.Count == 0) return $"{name,-16} too short to time: the blueprint is hardly wider than the view\n";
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
