using System.Diagnostics;
using System.IO;

namespace Blueprint.App.Dev;

/// <summary>Dev only (<c>--time-start FILE</c>): when each step of a start ends, in milliseconds since the process began.</summary>
internal static class StartClock
{
    private static readonly List<string> Lines = [];
    private static double _last;

    public static bool On { get; set; }

    public static void Mark(string step)
    {
        if (!On) return;
        double now = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;
        Lines.Add($"{now,6:0} ms  (+{now - _last,4:0})  {step}");
        _last = now;
    }

    public static void Write(string path) => File.WriteAllLines(path, Lines);
}
