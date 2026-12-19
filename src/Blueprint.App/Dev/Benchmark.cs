using System.Text;
using System.Windows;
using Blueprint.Render;

namespace Blueprint.App.Dev;

/// <summary>
/// Dev only: pans the canvas in a circle at several zooms, one phase each, and records how long
/// frames take. The first 2 seconds of each phase are a warm-up (icons and sprites load lazily) and are not counted.
/// </summary>
public sealed class Benchmark
{
    /// <summary>Pixels a tile in each phase; 0 means "the whole blueprint in view".</summary>
    public static readonly double[] Scales = [0, 4, 10, 16, 24, 32, 64];
    private static readonly TimeSpan PhaseLength = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan WarmUp = TimeSpan.FromSeconds(2);

    private readonly BlueprintCanvas _canvas;
    private readonly FrameMeter _meter;
    private readonly Point _center;
    private readonly List<PhaseResult> _results = [];
    private readonly TaskCompletionSource<IReadOnlyList<PhaseResult>> _done = new();
    private int _phase = -1;
    private DateTime _phaseStart;
    private List<double> _frames = [], _renders = [], _visible = [], _images = [];

    public Benchmark(BlueprintCanvas canvas, FrameMeter meter)
    {
        _canvas = canvas;
        _meter = meter;
        var b = canvas.Scene?.Bounds ?? Rect.Empty;
        _center = b.IsEmpty ? new Point() : new Point(b.X + b.Width / 2, b.Y + b.Height / 2);
    }

    public sealed record PhaseResult(double Scale, int Frames, double AverageMs, double P95Ms, double WorstMs,
        double AverageRenderMs, double AverageVisible, double AverageImages);

    public Task<IReadOnlyList<PhaseResult>> Run()
    {
        _meter.Frame += OnFrame;
        NextPhase();
        return _done.Task;
    }

    private void NextPhase()
    {
        if (_phase >= 0)
        {
            _frames.Sort();
            _results.Add(new PhaseResult(ScaleOf(_phase), _frames.Count,
                _frames.Count > 0 ? _frames.Average() : 0,
                _frames.Count > 0 ? _frames[(int)(_frames.Count * 0.95)] : 0,
                _frames.Count > 0 ? _frames[^1] : 0,
                _renders.Count > 0 ? _renders.Average() : 0,
                _visible.Count > 0 ? _visible.Average() : 0,
                _images.Count > 0 ? _images.Average() : 0));
        }
        _phase++;
        if (_phase >= Scales.Length)
        {
            _meter.Frame -= OnFrame;
            _done.SetResult(_results);
            return;
        }
        _frames = [];
        _renders = [];
        _visible = [];
        _images = [];
        _phaseStart = DateTime.UtcNow;
        Move(0);
    }

    private void OnFrame(double ms)
    {
        if (_phase < 0 || _phase >= Scales.Length) return;
        TimeSpan elapsed = DateTime.UtcNow - _phaseStart;
        if (elapsed > WarmUp)
        {
            // The frame just timed drew the view set on the frame before.
            _frames.Add(ms);
            _renders.Add(_canvas.LastRenderMs);
            _visible.Add(_canvas.LastVisibleCount);
            _images.Add(_canvas.LastImageCount);
        }
        if (elapsed > PhaseLength)
        {
            NextPhase();
            return;
        }
        Move(elapsed.TotalSeconds);
    }

    private double ScaleOf(int phase)
    {
        if (Scales[phase] > 0) return Scales[phase];
        var b = _canvas.Scene?.Bounds ?? Rect.Empty;
        return b.IsEmpty ? 1 : Math.Min(_canvas.ActualWidth / (b.Width + 4), _canvas.ActualHeight / (b.Height + 4));
    }

    private void Move(double seconds)
    {
        double scale = ScaleOf(_phase);
        // A circle a quarter of the view wide, once round every 2 seconds.
        double radius = Scales[_phase] > 0 ? _canvas.ActualWidth / scale / 4 : 2;
        double angle = seconds * Math.PI;
        _canvas.CenterOn(new Point(_center.X + radius * Math.Cos(angle), _center.Y + radius * Math.Sin(angle)), scale);
    }

    public static string Report(IReadOnlyList<PhaseResult> results, int entities, Size viewport)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{entities} entities, viewport {viewport.Width:0}x{viewport.Height:0} px, "
                      + $"WPF render tier {System.Windows.Media.RenderCapability.Tier >> 16}");
        sb.AppendLine("px/tile  frames  frame avg  p95     worst    OnRender avg  entities  images");
        foreach (var r in results)
            sb.AppendLine($"{r.Scale,7:0.#}  {r.Frames,6}  {r.AverageMs,7:0.0} ms {r.P95Ms,5:0.0} ms {r.WorstMs,6:0.0} ms  {r.AverageRenderMs,9:0.00} ms  {r.AverageVisible,8:0}  {r.AverageImages,6:0}");
        return sb.ToString();
    }
}
