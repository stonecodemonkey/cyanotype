using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Blueprint.Render;

/// <summary>
/// Ticks once for each frame Windows puts on the screen, on the dispatcher's thread. CompositionTarget.Rendering is timed by
/// WPF's own estimate of the next refresh, and now and then sends two frames for one refresh and then none for two (a trace
/// of the graphics kernel, 2027-01-01): a hitch every few seconds of scrolling.
/// <para>
/// Ticks go before the keyboard and the mouse. When they take longer than a frame, one is always waiting, and a key let go
/// was never heard: the view scrolled on. So after a tick that came late, the next waits until all input has been handled.
/// </para>
/// </summary>
public sealed class ScreenClock(Dispatcher dispatcher, Action tick)
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmFlush();

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetCompositionTimingInfo(nint window, byte[] info);

    [DllImport("kernel32.dll")]
    private static extern bool QueryPerformanceFrequency(out long frequency);

    /// <summary>How long one frame of the screen lasts, in seconds; a sixtieth when Windows won't say.</summary>
    public static double FrameSeconds()
    {
        var info = new byte[292]; // DWM_TIMING_INFO, packed: its size, the refresh rate (two numbers), then the refresh period in clock ticks
        BitConverter.TryWriteBytes(info, info.Length);
        if (DwmGetCompositionTimingInfo(0, info) != 0 || !QueryPerformanceFrequency(out long frequency)) return 1.0 / 60;
        double seconds = (double)BitConverter.ToInt64(info, 12) / frequency;
        return seconds is > 0.001 and < 0.1 ? seconds : 1.0 / 60;
    }

    private volatile bool _running;
    private int _pending;
    private volatile bool _late; // a frame of the screen went by with a tick still waiting
    private int _run;

    public void Start()
    {
        if (_running) return;
        _running = true;
        int run = ++_run;
        new Thread(() =>
        {
            while (_running && run == Volatile.Read(ref _run))
            {
                if (DwmFlush() != 0) Thread.Sleep(15); // no composition to wait for (a locked or remote screen)
                if (Interlocked.Exchange(ref _pending, 1) == 1)
                {
                    _late = true; // the last tick hasn't run yet
                    continue;
                }
                dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
                {
                    bool late = _late;
                    _late = false;
                    if (!late) Volatile.Write(ref _pending, 0);
                    try
                    {
                        if (_running && run == _run) tick();
                    }
                    finally
                    {
                        // At this priority the dispatcher waits while there is input to read.
                        if (late) dispatcher.BeginInvoke(DispatcherPriority.Input, () => Volatile.Write(ref _pending, 0));
                    }
                });
            }
        }) { IsBackground = true, Name = "Screen clock", Priority = ThreadPriority.AboveNormal }.Start();
    }

    public void Stop() => _running = false;
}
