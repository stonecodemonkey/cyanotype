using System.Text;
using System.Text.RegularExpressions;

namespace Blueprint.GameData;

/// <summary>One script of the Ratio mod's library (<c>ratio/library.lua</c>): its title in the dropdown and its program.</summary>
public sealed record RatioScript(string Title, string Source);

/// <summary>One built-in of the Ratio mod's reference (<c>ratio/builtins.lua</c>, an <c>add(G, kind, name, sig, m, desc, example)</c> line).</summary>
public sealed record RatioBuiltin(string Group, string Kind, string Name, string Signature, int Milestone, string Description, string Example);

/// <summary>
/// What the designer's Ratio window (m4-design-step6 §5) reads from the user's own copy of the Ratio mod, as the game's
/// files are read: its wording (<c>locale/&lt;language&gt;/*.cfg</c>), its script library and its reference. Each part
/// is empty when its file doesn't read as expected, and the window leaves it out. Nothing of the mod is copied.
/// </summary>
public sealed class RatioMod
{
    public const string Name = "ratio-combinator";

    /// <summary>The mod's words, by "section.key" (<see cref="GameLocale"/>).</summary>
    public GameLocale Locale { get; } = new();

    public IReadOnlyList<RatioScript> Library { get; private init; } = [];

    /// <summary>The reference's groups, in order (<c>M.GROUPS</c>).</summary>
    public IReadOnlyList<string> Groups { get; private init; } = [];

    /// <summary>The milestone built so far (<c>M.CURRENT</c>): a built-in from a later one is shown greyed.</summary>
    public int Current { get; private init; }

    public IReadOnlyList<RatioBuiltin> Builtins { get; private init; } = [];

    /// <summary>A word of the mod's, with <c>__1__</c>, <c>__2__</c> filled in; the key itself when the mod has none.</summary>
    public string Text(string key, params object[] args)
    {
        string text = Locale.Get(key) ?? key;
        for (int i = 0; i < args.Length; i++) text = text.Replace($"__{i + 1}__", Convert.ToString(args[i], System.Globalization.CultureInfo.InvariantCulture));
        return text.Replace("\\n", "\n");
    }

    /// <summary>The mod as installed, or null when the user hasn't it.</summary>
    public static RatioMod? Load(FactorioInstall install, string language = "en")
    {
        string? Read(string path)
        {
            using var stream = install.Open(path);
            if (stream is null) return null;
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }
        if (Read($"__{Name}__/info.json") is null) return null;
        var library = Read($"__{Name}__/ratio/library.lua");
        var builtins = Read($"__{Name}__/ratio/builtins.lua");
        var (groups, current, entries) = builtins is null ? ([], 0, []) : ParseBuiltins(builtins);
        var mod = new RatioMod
        {
            Library = library is null ? [] : ParseLibrary(library),
            Groups = groups,
            Current = current,
            Builtins = entries,
        };
        var files = install.ListFiles($"__{Name}__/locale/{language}");
        if (files.Count == 0 && language != "en") files = install.ListFiles($"__{Name}__/locale/en");
        foreach (var file in files.Where(f => f.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase)))
            if (Read(file) is { } text) mod.Locale.Read(text.Split('\n'));
        return mod;
    }

    /// <summary>Each entry's <c>title = "..."</c> and <c>source = [==[...]==]</c>, in the file's order.</summary>
    internal static List<RatioScript> ParseLibrary(string lua)
    {
        var result = new List<RatioScript>();
        var pattern = new Regex("""title\s*=\s*"((?:[^"\\]|\\.)*)"\s*,\s*source\s*=\s*\[(=*)\[(.*?)\]\2\]""", RegexOptions.Singleline);
        foreach (Match m in pattern.Matches(lua))
        {
            string source = m.Groups[3].Value.Replace("\r", "");
            if (source.StartsWith('\n')) source = source[1..]; // Lua drops a long string's first newline
            result.Add(new RatioScript(Unescape(m.Groups[1].Value), source));
        }
        return result;
    }

    /// <summary>The groups, the current milestone and each single-line <c>add(...)</c>, its group the last <c>G = "..."</c> above it.</summary>
    internal static (List<string> Groups, int Current, List<RatioBuiltin> Entries) ParseBuiltins(string lua)
    {
        var groups = new List<string>();
        int current = 0;
        var entries = new List<RatioBuiltin>();
        string group = "";
        var str = new Regex("\"((?:[^\"\\\\]|\\\\.)*)\"");
        foreach (var raw in lua.Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith("M.CURRENT", StringComparison.Ordinal) && Regex.Match(line, @"=\s*(\d+)") is { Success: true } c)
                current = int.Parse(c.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            else if (line.StartsWith("M.GROUPS", StringComparison.Ordinal))
                groups = str.Matches(line).Select(m => Unescape(m.Groups[1].Value)).ToList();
            else if (Regex.Match(line, "^(?:local\\s+)?G\\s*=\\s*\"((?:[^\"\\\\]|\\\\.)*)\"") is { Success: true } g)
                group = Unescape(g.Groups[1].Value);
            else if (line.StartsWith("add(G,", StringComparison.Ordinal) && Args(line) is [var kind, var name, var sig, var m, var desc, var example]
                && int.TryParse(m, System.Globalization.CultureInfo.InvariantCulture, out int milestone))
                entries.Add(new RatioBuiltin(group, kind, name, sig, milestone, desc, example));
        }
        return (groups, current, entries);
    }

    /// <summary>The arguments after <c>G</c> of a one-line call: strings unescaped, numbers as written.</summary>
    private static List<string>? Args(string line)
    {
        var result = new List<string>();
        int i = line.IndexOf(',') + 1;
        while (i < line.Length)
        {
            while (i < line.Length && line[i] is ' ' or ',' or '\t') i++;
            if (i >= line.Length || line[i] == ')') break;
            if (line[i] == '"')
            {
                var sb = new StringBuilder();
                for (i++; i < line.Length && line[i] != '"'; i++)
                {
                    if (line[i] == '\\' && i + 1 < line.Length) sb.Append(line[++i] switch { 'n' => '\n', 't' => '\t', var ch => ch });
                    else sb.Append(line[i]);
                }
                i++;
                result.Add(sb.ToString());
            }
            else
            {
                int start = i;
                while (i < line.Length && line[i] is not (',' or ')')) i++;
                result.Add(line[start..i].Trim());
            }
        }
        return result;
    }

    private static string Unescape(string s) => s.Replace("\\\"", "\"").Replace("\\n", "\n").Replace("\\\\", "\\");
}

/// <summary>
/// The shortest Ratio literal that names a signal, as the mod's <c>gui.lua</c> writes one when a signal is picked
/// (with its <c>resolver.lua</c>): <c>#A</c> for a letter signal; <c>#name</c> when a bare name finds this signal
/// first, looking in item, fluid, virtual, recipe, entity, space location, asteroid chunk; otherwise <c>#kind:name</c>.
/// <c>@quality</c> follows when it isn't normal.
/// </summary>
public static class RatioLiteral
{
    /// <summary>The order a bare name is looked up in, as signal types.</summary>
    private static readonly string[] Search = ["item", "fluid", "virtual", "recipe", "entity", "space-location", "asteroid-chunk"];

    private static readonly Dictionary<string, string> KindWord = new()
    {
        ["item"] = "item", ["fluid"] = "fluid", ["virtual"] = "virtual", ["recipe"] = "recipe", ["entity"] = "entity",
        ["space-location"] = "location", ["asteroid-chunk"] = "asteroid", ["quality"] = "quality",
    };

    /// <param name="type">The signal's type ("item", "virtual", ...; null for item).</param>
    /// <param name="exists">Whether a signal of a type has a name.</param>
    public static string Of(string? type, string name, string? quality, Func<string, string, bool> exists)
    {
        type ??= "item";
        string suffix = quality is null or "normal" ? "" : "@" + quality;
        if (type == "virtual" && Regex.IsMatch(name, @"^signal-\w$")) return "#" + name[^1] + suffix;
        if (name.Length != 1 && Search.FirstOrDefault(t => exists(t, name)) == type) return "#" + name + suffix;
        return "#" + KindWord.GetValueOrDefault(type, type) + ":" + name + suffix;
    }
}
