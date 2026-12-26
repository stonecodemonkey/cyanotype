using System.Diagnostics;
using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>What the startup check found about the game data (the prototype dump).</summary>
/// <param name="Path">The dump the designer reads, or null when there is none.</param>
/// <param name="Written">When it was written.</param>
/// <param name="StaleBecause">Why it is older than the game it describes (the game or its mods changed since), or null.</param>
public sealed record DumpState(string? Path, DateTime? Written, string? StaleBecause);

/// <summary>
/// Reads what the user's Factorio is, without starting it: its version, where it keeps its own
/// files, the mods it has on, whether it came through Steam, and whether the game data the
/// designer reads still matches it. Also makes that game data afresh (factorio.exe --dump-data).
/// </summary>
public static class GameCheck
{
    /// <summary>Factorio's app id on Steam, which names its manifest in the Steam library.</summary>
    public const string SteamAppId = "427520";

    /// <summary>The expansions an install can carry, as folders in its data folder.</summary>
    public static readonly string[] Expansions = ["space-age", "quality", "elevated-rails"];

    /// <summary>The game's version, from data/base/info.json ("2.1.25"), or null.</summary>
    public static string? Version(string installPath)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(installPath, "data", "base", "info.json")));
            return doc.RootElement.TryGetProperty("version", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// The version what the designer makes new is stamped with (docs/small-functions.md §1, §3a): the install's
    /// release from data/base/info.json, and the map build from the game's log ("Map version 2.1.28-4" in
    /// factorio-current.log, then factorio-previous.log), else <paramref name="remembered"/> (the last one seen, as
    /// "2.1.28.4") when it is the same release, else build 0. Null with no readable install.
    /// </summary>
    public static Format.GameVersion? NewBlueprintVersion(string installPath, string userDataPath, string? remembered)
    {
        if (Format.GameVersion.ParseRelease(Version(installPath)) is not { } release) return null;
        foreach (var name in new[] { "factorio-current.log", "factorio-previous.log" })
            if (ReadShared(Path.Combine(userDataPath, name)) is { } log && Format.GameVersion.BuildFromLog(log, release) is { } build)
                return release.WithBuild(build);
        var parts = remembered?.Split('.');
        if (parts is { Length: 4 } && Format.GameVersion.ParseRelease(string.Join('.', parts[..3])) == release && ushort.TryParse(parts[3], out var kept))
            return release.WithBuild(kept);
        return release;
    }

    /// <summary>A file's text, read while the game may still have it open; null when it can't be read.</summary>
    private static string? ReadShared(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Whether Steam installed it: its library holds Factorio's app manifest. Where the game came from, not proof of purchase.</summary>
    public static bool FromSteam(string installPath)
    {
        var steamapps = Directory.GetParent(Path.GetFullPath(installPath).TrimEnd('\\', '/'))?.Parent; // ...\steamapps\common\Factorio
        return steamapps is not null && File.Exists(Path.Combine(steamapps.FullName, $"appmanifest_{SteamAppId}.acf"));
    }

    /// <summary>The expansions in the install's data folder.</summary>
    public static IReadOnlyList<string> ExpansionsIn(string installPath) =>
        Expansions.Where(e => Directory.Exists(Path.Combine(installPath, "data", e))).ToList();

    /// <summary>
    /// Where the game keeps its own files (mods, saves, script-output), as the game works it out:
    /// config-path.cfg in the install names the config folder and whether the system folders are
    /// used (%APPDATA%\Factorio, the installers' choice) or the install's own (a zip install);
    /// config.ini there names write-data.
    /// </summary>
    public static string UserDataOf(string installPath, string? appData = null)
    {
        appData ??= Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string cfg = Path.Combine(installPath, "config-path.cfg");
        bool system = true;
        string configPath = "__PATH__system-write-data__/config";
        if (File.Exists(cfg))
            foreach (string line in File.ReadLines(cfg))
            {
                if (Value(line, "use-system-read-write-data-directories") is { } use) system = !use.Equals("false", StringComparison.OrdinalIgnoreCase);
                if (Value(line, "config-path") is { } path) configPath = path;
            }
        string systemWrite = system ? Path.Combine(appData, "Factorio") : installPath;
        string Expand(string path) => Path.GetFullPath(path
            .Replace("__PATH__system-write-data__", systemWrite)
            .Replace("__PATH__system-read-data__", Path.Combine(installPath, "data"))
            .Replace("__PATH__executable__", Path.Combine(installPath, "bin", "x64"))
            .Replace('/', Path.DirectorySeparatorChar));

        string writeData = "__PATH__system-write-data__";
        string ini = Path.Combine(Expand(configPath), "config.ini");
        if (File.Exists(ini))
        {
            bool inPath = false;
            foreach (string raw in File.ReadLines(ini))
            {
                string line = raw.Trim();
                if (line.StartsWith('[')) inPath = line.Equals("[path]", StringComparison.OrdinalIgnoreCase);
                else if (inPath && Value(line, "write-data") is { Length: > 0 } w) writeData = w;
            }
        }
        return Expand(writeData);
    }

    private static string? Value(string line, string key)
    {
        line = line.Trim();
        if (line.StartsWith('#') || line.StartsWith(';')) return null;
        int eq = line.IndexOf('=');
        return eq > 0 && line[..eq].Trim() == key ? line[(eq + 1)..].Trim() : null;
    }

    /// <summary>The mods the game has on (mod-list.json), the game's own included; empty when it has no list yet.</summary>
    public static IReadOnlyList<string> EnabledMods(string userData)
    {
        try
        {
            string list = Path.Combine(userData, "mods", "mod-list.json");
            if (!File.Exists(list)) return [];
            using var doc = JsonDocument.Parse(File.ReadAllText(list));
            return doc.RootElement.TryGetProperty("mods", out var mods) && mods.ValueKind == JsonValueKind.Array
                ? mods.EnumerateArray()
                    .Where(m => m.TryGetProperty("enabled", out var on) && on.ValueKind == JsonValueKind.True)
                    .Select(m => m.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString()! : "")
                    .Where(n => n.Length > 0).ToList()
                : [];
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Where the game writes its prototype dump.</summary>
    public static string DumpPathOf(string userData) => Path.Combine(userData, "script-output", "data-raw-dump.json");

    /// <summary>
    /// The game data's state: missing, or older than what it describes, which would draw the
    /// wrong thing quietly: the game updated since, an enabled mod's files changed since (a
    /// downloaded zip, or the prototype files of a mod in a folder), or, for the same dump, the
    /// mods turned on or their settings no longer what they were when it was last read
    /// (<paramref name="recorded"/>: the dump's time and <see cref="ModsFingerprint"/> then).
    /// Dates of the mod list and settings say nothing: the game rewrites them every time it closes.
    /// </summary>
    public static DumpState Dump(string installPath, string userData, (DateTime Written, string Mods)? recorded = null)
    {
        string path = DumpPathOf(userData);
        if (!File.Exists(path)) return new DumpState(null, null, null);
        var written = File.GetLastWriteTime(path);
        var after = written.AddMinutes(1);
        string? stale = null;
        string exe = Path.Combine(installPath, "bin", "x64", "factorio.exe");
        if (File.Exists(exe) && File.GetLastWriteTime(exe) > after) stale = "the game was updated since";
        string mods = Path.Combine(userData, "mods");
        if (stale is null && Directory.Exists(mods))
            foreach (string name in EnabledMods(userData))
            {
                if (ModChangedSince(mods, name, after)) 
                {
                    stale = $"the mod {name} changed since";
                    break;
                }
            }
        if (stale is null && recorded is { } r && Math.Abs((r.Written - written).TotalSeconds) < 2 && r.Mods != ModsFingerprint(userData))
            stale = "mods were turned on or off, or their settings changed, since";
        return new DumpState(path, written, stale);
    }

    /// <summary>Whether an enabled mod's files changed after a time: its zip, or in a folder its info.json or prototype scripts (control.lua aside).</summary>
    private static bool ModChangedSince(string mods, string name, DateTime after)
    {
        try
        {
            foreach (string zip in Directory.EnumerateFiles(mods, name + "_*.zip"))
                if (File.GetLastWriteTime(zip) > after) return true;
            foreach (string folder in Directory.EnumerateDirectories(mods))
            {
                string leaf = Path.GetFileName(folder);
                if (leaf != name && !leaf.StartsWith(name + "_", StringComparison.Ordinal)) continue;
                foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                {
                    string file_ = Path.GetFileName(file);
                    bool counts = file_ == "info.json" || file.EndsWith(".lua", StringComparison.OrdinalIgnoreCase) && file_ != "control.lua";
                    if (counts && File.GetLastWriteTime(file) > after) return true;
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // An unreadable mod folder says nothing either way.
        }
        return false;
    }

    /// <summary>What the game data depends on that its dates don't show: the mods turned on and their settings, as a short hash.</summary>
    public static string ModsFingerprint(string userData)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        var text = string.Join("\n", EnabledMods(userData).Order(StringComparer.Ordinal));
        var bytes = System.Text.Encoding.UTF8.GetBytes(text).ToList();
        string settings = Path.Combine(userData, "mods", "mod-settings.dat");
        try
        {
            if (File.Exists(settings)) bytes.AddRange(File.ReadAllBytes(settings));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Settings that can't be read count as none.
        }
        return Convert.ToHexString(sha.ComputeHash(bytes.ToArray()))[..16];
    }

    /// <summary>Whether the game is running (it must be closed to make the game data).</summary>
    public static bool GameRunning() => Process.GetProcessesByName("factorio").Length > 0;

    /// <summary>
    /// Makes the game data afresh: runs factorio.exe --dump-data, which loads the game with the
    /// user's mods, writes the dump to script-output and quits (about 5 seconds). Null when it
    /// worked, else why not.
    /// </summary>
    public static async Task<string?> MakeDumpAsync(string installPath, CancellationToken cancel = default)
    {
        string exe = Path.Combine(installPath, "bin", "x64", "factorio.exe");
        if (!File.Exists(exe)) return $"No factorio.exe in {Path.GetDirectoryName(exe)}.";
        if (GameRunning()) return "Factorio is running: close it first (the game data is made by starting it once more).";
        try
        {
            using var process = Process.Start(new ProcessStartInfo(exe, "--dump-data")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(exe)!,
            })!;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            timeout.CancelAfter(TimeSpan.FromMinutes(3));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                process.CloseMainWindow();
                return "Factorio took too long making the game data and was asked to close.";
            }
            return process.ExitCode == 0 ? null : $"Factorio stopped with code {process.ExitCode} (its log is factorio-current.log in its own folder).";
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return $"Couldn't start Factorio: {e.Message}";
        }
    }
}
