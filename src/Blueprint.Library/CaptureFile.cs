using System.Globalization;

namespace Blueprint.Library;

/// <summary>What a capture of the canvas is called (docs/capture.md §2).</summary>
public static class CaptureFile
{
    /// <summary>The blueprint's name and the local time, without an extension: "Sulfur Miner 2027-01-02 06.15.30".</summary>
    public static string Name(string? blueprint, DateTime time) =>
        Library.SafeName(blueprint, "Blueprint") + time.ToString(" yyyy-MM-dd HH.mm.ss", CultureInfo.InvariantCulture);
}
