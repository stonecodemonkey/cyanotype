using System.Windows.Media;

namespace Blueprint.App;

/// <summary>
/// Times frames with CompositionTarget.Rendering: the interval between two frames the UI thread
/// gets to draw. With vsync an idle screen reads about 16.7 ms; anything slower is a dropped frame.
/// </summary>
public sealed class FrameMeter : IDisposable
{
    private readonly Queue<(TimeSpan At, double Ms)> _recent = new();
    private TimeSpan _last = TimeSpan.MinValue;

    /// <summary>Starts timing. Only for development runs: it keeps WPF drawing frames when nothing changes.</summary>
    public void Start() => CompositionTarget.Rendering += OnRendering;

    /// <summary>Raised once per frame, with the interval since the last frame in milliseconds.</summary>
    public event Action<double>? Frame;

    public double AverageMs { get; private set; }
    public double WorstMs { get; private set; }

    private void OnRendering(object? sender, EventArgs e)
    {
        var at = ((RenderingEventArgs)e).RenderingTime;
        if (at == _last) return; // Rendering may fire more than once per frame
        if (_last == TimeSpan.MinValue)
        {
            _last = at;
            return;
        }
        double ms = (at - _last).TotalMilliseconds;
        _last = at;

        _recent.Enqueue((at, ms));
        while (_recent.Count > 0 && at - _recent.Peek().At > TimeSpan.FromSeconds(1)) _recent.Dequeue();
        AverageMs = _recent.Average(f => f.Ms);
        WorstMs = _recent.Max(f => f.Ms);
        Frame?.Invoke(ms);
    }

    public void Dispose() => CompositionTarget.Rendering -= OnRendering;
}
