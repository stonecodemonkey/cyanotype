using System.IO.Compression;
using System.Text.RegularExpressions;

namespace Blueprint.GameData;

/// <summary>
/// The user's Factorio: the install (its data folder holds core, base and the official
/// expansions) and the user data folder (mods). Turns the game's "__mod__/path" file
/// names into files on disk.
/// </summary>
public sealed partial class FactorioInstall
{
    private readonly Dictionary<string, ModSource?> _mods = new(StringComparer.Ordinal);

    public FactorioInstall(string installPath, string? userDataPath = null)
    {
        if (!IsInstall(installPath))
            throw new DirectoryNotFoundException($"No Factorio install at {installPath} (looked for data\\base).");
        InstallPath = installPath;
        UserDataPath = userDataPath ?? DefaultUserDataPath;
    }

    public string InstallPath { get; }
    public string DataPath => Path.Combine(InstallPath, "data");
    public string UserDataPath { get; }
    public string ModsPath => Path.Combine(UserDataPath, "mods");

    public bool HasSpaceAge => Directory.Exists(Path.Combine(DataPath, "space-age"));

    public static string DefaultUserDataPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Factorio");

    public static bool IsInstall(string path) =>
        Directory.Exists(Path.Combine(path, "data", "base")) && Directory.Exists(Path.Combine(path, "data", "core"));

    /// <summary>
    /// Finds Factorio: the folder the user chose before, then every Steam library, then the
    /// standalone installer's folder (Program Files); null when none has it (then ask). Its user
    /// data is where the game itself keeps it (see <see cref="GameCheck.UserDataOf"/>).
    /// </summary>
    public static FactorioInstall? Find(string? chosen = null)
    {
        var candidates = new List<string>();
        if (chosen is not null) candidates.Add(chosen);
        candidates.AddRange(SteamCandidates());
        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Factorio"));
        foreach (string candidate in candidates)
            if (HasGame(candidate)) return new FactorioInstall(candidate, GameCheck.UserDataOf(candidate));
        return null;
    }

    /// <summary>Whether a folder holds the game: its data and its program.</summary>
    public static bool HasGame(string path) => IsInstall(path) && File.Exists(Path.Combine(path, "bin", "x64", "factorio.exe"));

    private static IEnumerable<string> SteamCandidates()
    {
        string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var steamRoots = new List<string> { Path.Combine(programFilesX86, "Steam") };
        if (OperatingSystem.IsWindows()
            && Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is string fromRegistry)
            steamRoots.Add(fromRegistry.Replace('/', Path.DirectorySeparatorChar));

        var libraries = new List<string>();
        foreach (string root in steamRoots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            libraries.Add(root);
            string vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdf))
                libraries.AddRange(ParseLibraryFolders(File.ReadAllText(vdf)));
        }
        return libraries.Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(lib => Path.Combine(lib, "steamapps", "common", "Factorio"));
    }

    /// <summary>The "path" entries of Steam's libraryfolders.vdf.</summary>
    public static IEnumerable<string> ParseLibraryFolders(string vdf) =>
        VdfPath().Matches(vdf).Select(m => m.Groups[1].Value.Replace(@"\\", @"\"));

    [GeneratedRegex("\"path\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"")]
    private static partial Regex VdfPath();

    /// <summary>
    /// Opens a game file named the game's way ("__base__/graphics/icons/pipe.png"), from the
    /// install, a mod folder or a mod zip. Returns null when the file or its mod is missing.
    /// </summary>
    public Stream? Open(string gamePath)
    {
        if (!TrySplit(gamePath, out string mod, out string relative)) return null;
        ModSource? source = FindMod(mod);
        return source?.Open(relative);
    }

    /// <summary>The files directly in a game folder ("__mod__/locale/en"), as game paths; none when it or its mod is missing.</summary>
    public IReadOnlyList<string> ListFiles(string gameFolder)
    {
        gameFolder = gameFolder.TrimEnd('/');
        if (!TrySplit(gameFolder, out string mod, out string relative) || FindMod(mod) is not { } source) return [];
        return source.List(relative).Select(name => gameFolder + "/" + name).ToList();
    }

    /// <summary>The file on disk for a game path, or null when it is missing or inside a zip.</summary>
    public string? ResolveFile(string gamePath)
    {
        if (!TrySplit(gamePath, out string mod, out string relative)) return null;
        return FindMod(mod) is { Folder: { } folder } && File.Exists(Path.Combine(folder, relative))
            ? Path.Combine(folder, relative)
            : null;
    }

    private static bool TrySplit(string gamePath, out string mod, out string relative)
    {
        mod = relative = "";
        if (!gamePath.StartsWith("__", StringComparison.Ordinal)) return false;
        int end = gamePath.IndexOf("__/", 2, StringComparison.Ordinal);
        if (end < 0) return false;
        mod = gamePath[2..end];
        relative = gamePath[(end + 3)..].Replace('/', Path.DirectorySeparatorChar);
        return mod.Length > 0 && relative.Length > 0 && !relative.Split(Path.DirectorySeparatorChar).Contains("..");
    }

    private ModSource? FindMod(string mod)
    {
        lock (_mods)
        {
            if (!_mods.TryGetValue(mod, out ModSource? source))
                _mods[mod] = source = LocateMod(mod);
            return source;
        }
    }

    private ModSource? LocateMod(string mod)
    {
        // The install's data folder holds core, base and the official mods (2.1 added "recycler"),
        // each with an info.json. Space Age and its parts load only when the install has them.
        string builtIn = Path.Combine(DataPath, mod);
        if (File.Exists(Path.Combine(builtIn, "info.json"))) return new ModSource(builtIn, null);
        if (!Directory.Exists(ModsPath)) return null;

        string plain = Path.Combine(ModsPath, mod);
        if (Directory.Exists(plain)) return new ModSource(plain, null);

        // "<mod>_<version>" folders and zips: take the highest version.
        var versioned = Directory.EnumerateFileSystemEntries(ModsPath, mod + "_*")
            .Select(p => (Path: p, Version: ParseVersion(Path.GetFileNameWithoutExtension(p)[(mod.Length + 1)..])))
            .Where(c => c.Version is not null && (Directory.Exists(c.Path) || c.Path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(c => c.Version)
            .FirstOrDefault();
        if (versioned.Path is null) return null;
        return Directory.Exists(versioned.Path) ? new ModSource(versioned.Path, null) : new ModSource(null, versioned.Path);
    }

    private static Version? ParseVersion(string text) => Version.TryParse(text, out var v) ? v : null;

    private sealed class ModSource(string? folder, string? zip)
    {
        private ZipArchive? _archive;
        private string? _zipRoot;

        public string? Folder { get; } = folder;

        /// <summary>The names of the files directly in a folder of the mod.</summary>
        public IEnumerable<string> List(string relative)
        {
            if (Folder is not null)
            {
                string dir = Path.Combine(Folder, relative);
                return Directory.Exists(dir) ? Directory.EnumerateFiles(dir).Select(f => Path.GetFileName(f)).OrderBy(n => n, StringComparer.Ordinal).ToList() : [];
            }
            Open("info.json")?.Dispose(); // opens the archive and finds its top folder
            lock (this)
            {
                if (_archive is null) return [];
                string prefix = _zipRoot + relative.Replace(Path.DirectorySeparatorChar, '/') + "/";
                return _archive.Entries.Select(e => e.FullName)
                    .Where(n => n.StartsWith(prefix, StringComparison.Ordinal) && n.Length > prefix.Length && !n[prefix.Length..].Contains('/'))
                    .Select(n => n[prefix.Length..]).OrderBy(n => n, StringComparer.Ordinal).ToList();
            }
        }

        public Stream? Open(string relative)
        {
            if (Folder is not null)
            {
                string file = Path.Combine(Folder, relative);
                return File.Exists(file) ? File.OpenRead(file) : null;
            }
            lock (this)
            {
                if (_archive is null)
                {
                    _archive = ZipFile.OpenRead(zip!);
                    // Mod zips hold one top folder (usually "<mod>_<version>/").
                    string? first = _archive.Entries.FirstOrDefault()?.FullName;
                    _zipRoot = first is not null && first.Contains('/') ? first[..(first.IndexOf('/') + 1)] : "";
                }
                var entry = _archive.GetEntry(_zipRoot + relative.Replace(Path.DirectorySeparatorChar, '/'));
                if (entry is null) return null;
                // Copy out: zip entry streams are not seekable and not thread-safe.
                var copy = new MemoryStream();
                using (var s = entry.Open()) s.CopyTo(copy);
                copy.Position = 0;
                return copy;
            }
        }
    }
}
