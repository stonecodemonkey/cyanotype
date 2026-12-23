namespace Blueprint.GameData;

/// <summary>
/// The game's own words, from the user's install: every <c>data/*/locale/&lt;language&gt;/*.cfg</c>, read at run time
/// (nothing shipped). A .cfg file has <c>[section]</c> lines and <c>key=text</c> lines; the first of a key wins.
/// </summary>
public sealed class GameLocale
{
    private readonly Dictionary<string, string> _texts = new(StringComparer.Ordinal);

    /// <summary>The text for "section.key", or null.</summary>
    public string? Get(string sectionDotKey) => _texts.GetValueOrDefault(sectionDotKey);

    /// <summary>The text for a key in a section, or null.</summary>
    public string? Get(string section, string key) => _texts.GetValueOrDefault(section + "." + key);

    public static GameLocale Load(FactorioInstall install, string language = "en")
    {
        var locale = new GameLocale();
        if (!Directory.Exists(install.DataPath)) return locale;
        // core and base first, as the game loads them; then the rest.
        var mods = Directory.EnumerateDirectories(install.DataPath).Select(Path.GetFileName).OfType<string>()
            .OrderBy(m => m switch { "core" => 0, "base" => 1, _ => 2 }).ThenBy(m => m, StringComparer.Ordinal);
        foreach (var mod in mods)
        {
            string folder = Path.Combine(install.DataPath, mod, "locale", language);
            if (!Directory.Exists(folder)) continue;
            foreach (var file in Directory.EnumerateFiles(folder, "*.cfg").OrderBy(f => f, StringComparer.Ordinal))
                locale.Read(File.ReadLines(file));
        }
        return locale;
    }

    internal void Read(IEnumerable<string> lines)
    {
        string section = "";
        foreach (var raw in lines)
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] is ';' or '#') continue;
            if (line[0] == '[' && line[^1] == ']')
            {
                section = line[1..^1];
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            _texts.TryAdd(section + "." + line[..eq], line[(eq + 1)..]);
        }
    }

    /// <summary>A shortcut's tooltip in the game's <c>inline-keybind-format</c>: "Undo (Ctrl+Z)".</summary>
    public string WithKey(string name, string? key) =>
        key is null ? name : (Get("shortcut", "inline-keybind-format") ?? "__1__ (__2__)").Replace("__1__", name).Replace("__2__", key);
}
