using System.Text.RegularExpressions;

namespace Blueprint.Format;

/// <summary>
/// A game version as blueprints carry it: four 16-bit parts, major, minor, patch and build, packed into one number
/// (2.1.28.4 is <c>2 &lt;&lt; 48 | 1 &lt;&lt; 32 | 28 &lt;&lt; 16 | 4</c>). What the designer makes new is stamped with the
/// install's (docs/small-functions.md §1).
/// </summary>
public readonly record struct GameVersion(int Major, int Minor, int Patch, int Build)
{
    /// <summary>The number blueprint strings carry.</summary>
    public long Packed => (long)(ushort)Major << 48 | (long)(ushort)Minor << 32 | (long)(ushort)Patch << 16 | (ushort)Build;

    /// <summary>"2.1.28": the first three parts.</summary>
    public string Release => $"{Major}.{Minor}.{Patch}";

    public override string ToString() => $"{Major}.{Minor}.{Patch}.{Build}";

    public static GameVersion Unpack(long packed) =>
        new((int)(packed >> 48 & 0xFFFF), (int)(packed >> 32 & 0xFFFF), (int)(packed >> 16 & 0xFFFF), (int)(packed & 0xFFFF));

    /// <summary>"2.1.28" (data/base/info.json) with build 0, or null when it isn't three numbers.</summary>
    public static GameVersion? ParseRelease(string? text)
    {
        var parts = text?.Split('.');
        if (parts is not { Length: 3 }) return null;
        return ushort.TryParse(parts[0], out var a) && ushort.TryParse(parts[1], out var b) && ushort.TryParse(parts[2], out var c)
            ? new GameVersion(a, b, c, 0)
            : null;
    }

    private static readonly Regex MapVersion = new(@"Map version (\d+)\.(\d+)\.(\d+)-(\d+)", RegexOptions.CultureInvariant);

    /// <summary>
    /// The build from a game log's last "Map version X.Y.Z-N" line whose X.Y.Z is <paramref name="release"/>'s, or
    /// null when it has none (the game opened only to its menu, or another release wrote the log).
    /// </summary>
    public static int? BuildFromLog(string log, GameVersion release)
    {
        int? build = null;
        foreach (Match m in MapVersion.Matches(log))
            if (int.Parse(m.Groups[1].Value) == release.Major && int.Parse(m.Groups[2].Value) == release.Minor
                && int.Parse(m.Groups[3].Value) == release.Patch && ushort.TryParse(m.Groups[4].Value, out var n))
                build = n;
        return build;
    }

    /// <summary>The same release with another build.</summary>
    public GameVersion WithBuild(int build) => this with { Build = build };
}
