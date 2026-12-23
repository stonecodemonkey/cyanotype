using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Blueprint.GameData;

/// <summary>An enabled mod as installed: its <c>info.json</c>, where it is, and the buildings it adds (mod-support §3).</summary>
/// <param name="Location">Its folder, or its zip, at its path in <c>mods\</c> (a link as the link).</param>
public sealed record ModInfo(string Name, string Title, string Version, string Location, bool Zip,
    IReadOnlyList<string> Dependencies, IReadOnlyList<string> Buildings);

/// <summary>
/// Which of the game data's buildings are which mod's (docs/mod-support.md §3), from what an installed mod leaves on
/// disk: <c>mod-list.json</c>, each mod's <c>info.json</c> and locale, and the icons in the dump. Nothing is run.
/// </summary>
public sealed partial class ModCatalog
{
    /// <summary>Enabled mods with buildings, in load order.</summary>
    public IReadOnlyList<ModInfo> Mods { get; private init; } = [];

    /// <summary>Buildings no rule gives to a mod or to the game (§3.2, rule 3).</summary>
    public IReadOnlyList<string> OtherBuildings { get; private init; } = [];

    private IReadOnlyDictionary<string, string> Owners { get; init; } = new Dictionary<string, string>();

    /// <summary>The mod a building is from; null for the game's own buildings and for Other mods.</summary>
    public string? OwnerOf(string building) => Owners.GetValueOrDefault(building);

    /// <summary>The mod by name, among <see cref="Mods"/>.</summary>
    public ModInfo? Find(string mod) => Mods.FirstOrDefault(m => m.Name == mod);

    /// <summary>The game's own parts in the install's <c>data\</c>: never mods.</summary>
    public static bool IsGame(FactorioInstall install, string mod) => File.Exists(Path.Combine(install.DataPath, mod, "info.json"));

    public static ModCatalog Build(FactorioInstall install, Prototypes prototypes, string language = "en")
    {
        // The game's buildings: names in [entity-name] of the game's own locale (§3.1).
        var gameNames = new HashSet<string>(StringComparer.Ordinal);
        var gameMods = new HashSet<string>(StringComparer.Ordinal);
        if (Directory.Exists(install.DataPath))
            foreach (var folder in Directory.EnumerateDirectories(install.DataPath))
            {
                if (!File.Exists(Path.Combine(folder, "info.json"))) continue;
                gameMods.Add(Path.GetFileName(folder));
                string locale = Path.Combine(folder, "locale", language);
                if (!Directory.Exists(locale)) locale = Path.Combine(folder, "locale", "en");
                if (!Directory.Exists(locale)) continue;
                foreach (var file in Directory.EnumerateFiles(locale, "*.cfg"))
                    gameNames.UnionWith(LocaleKeys(File.ReadLines(file), "entity-name"));
            }

        var mods = new List<InstalledMod>();
        foreach (var mod in LoadOrder(Enabled(install).Where(m => !gameMods.Contains(m.Name)).ToList()))
            mods.Add(mod with { EntityNames = mod.ReadLocaleKeys(language, "entity-name"), ItemNames = mod.ReadLocaleKeys(language, "item-name") });

        var buildings = prototypes.Blueprintable.Select(b =>
            (Name: b.Key, Item: b.Value, IconPath: prototypes.Find(b.Key)?.Icon.FirstOrDefault()?.Path)).ToList();
        return Assign(gameNames, mods, buildings);
    }

    /// <summary>The rules of §3.2, given what was read: the game's names, the mods in load order, the buildings.</summary>
    internal static ModCatalog Assign(IReadOnlySet<string> gameNames, IReadOnlyList<InstalledMod> modsInLoadOrder,
        IReadOnlyList<(string Name, string Item, string? IconPath)> buildings)
    {
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);
        var other = new List<string>();
        var byName = modsInLoadOrder.ToDictionary(m => m.Name, StringComparer.Ordinal);
        foreach (var (name, item, iconPath) in buildings)
        {
            if (gameNames.Contains(name)) continue; // the game's, whatever a mod's locale says (§3.1)
            // Rule 1: the last mod loaded that names it (or the item placing it) in its locale wins.
            string? owner = modsInLoadOrder.LastOrDefault(m => m.EntityNames.Contains(name) || m.ItemNames.Contains(item))?.Name;
            // Rule 2: its art, when that names an enabled mod that isn't the game's.
            if (owner is null && iconPath is not null && ArtMod().Match(iconPath) is { Success: true } art && byName.ContainsKey(art.Groups[1].Value))
                owner = art.Groups[1].Value;
            if (owner is null) other.Add(name);
            else owners[name] = owner;
        }
        var mods = modsInLoadOrder
            .Select(m => new ModInfo(m.Name, m.Title, m.Version, m.Location, m.Zip, m.Dependencies,
                owners.Where(o => o.Value == m.Name).Select(o => o.Key).Order(StringComparer.Ordinal).ToList()))
            .Where(m => m.Buildings.Count > 0)
            .ToList();
        return new ModCatalog { Mods = mods, OtherBuildings = other.Order(StringComparer.Ordinal).ToList(), Owners = owners };
    }

    [GeneratedRegex("^__([^/]+)__/")]
    private static partial Regex ArtMod();

    // ---- Finding the mods (§2) ----

    /// <summary>A mod found in <c>mods\</c>, with what §3 reads from it.</summary>
    internal sealed record InstalledMod(string Name, string Title, string Version, string Location, bool Zip, IReadOnlyList<string> Dependencies)
    {
        public IReadOnlySet<string> EntityNames { get; init; } = new HashSet<string>();
        public IReadOnlySet<string> ItemNames { get; init; } = new HashSet<string>();

        /// <summary>The keys of a section across the mod's locale files, in a language, else English.</summary>
        public IReadOnlySet<string> ReadLocaleKeys(string language, string section)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var files = LocaleFiles(language);
            if (files.Count == 0 && language != "en") files = LocaleFiles("en");
            foreach (var lines in files) keys.UnionWith(LocaleKeys(lines, section));
            return keys;
        }

        /// <summary>The lines of each of the mod's locale files in a language, else English.</summary>
        public IReadOnlyList<IReadOnlyList<string>> LocaleTexts(string language)
        {
            var files = LocaleFiles(language);
            return files.Count == 0 && language != "en" ? LocaleFiles("en") : files;
        }

        private List<IReadOnlyList<string>> LocaleFiles(string language)
        {
            var result = new List<IReadOnlyList<string>>();
            try
            {
                if (!Zip)
                {
                    string folder = Path.Combine(Location, "locale", language);
                    if (Directory.Exists(folder))
                        foreach (var file in Directory.EnumerateFiles(folder, "*.cfg").Order(StringComparer.Ordinal))
                            result.Add(File.ReadAllLines(file));
                    return result;
                }
                using var zip = ZipFile.OpenRead(Location);
                foreach (var entry in zip.Entries.OrderBy(e => e.FullName, StringComparer.Ordinal))
                {
                    var parts = entry.FullName.Split('/');
                    if (parts.Length == 4 && parts[1] == "locale" && parts[2] == language && parts[3].EndsWith(".cfg", StringComparison.OrdinalIgnoreCase))
                    {
                        using var reader = new StreamReader(entry.Open());
                        result.Add(reader.ReadToEnd().Split('\n'));
                    }
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { }
            return result;
        }

        /// <summary>The mod's thumbnail, or null.</summary>
        public Stream? OpenThumbnail() => ModCatalog.OpenThumbnail(Location, Zip);
    }

    /// <summary>A mod's <c>thumbnail.png</c>, from its folder or zip; null when it has none.</summary>
    public static Stream? OpenThumbnail(ModInfo mod) => OpenThumbnail(mod.Location, mod.Zip);

    private static Stream? OpenThumbnail(string location, bool zip)
    {
        try
        {
            if (!zip)
            {
                string file = Path.Combine(location, "thumbnail.png");
                return File.Exists(file) ? File.OpenRead(file) : null;
            }
            using var archive = ZipFile.OpenRead(location);
            var entry = archive.Entries.FirstOrDefault(e => e.FullName.Split('/') is { Length: 2 } p && p[1] == "thumbnail.png");
            if (entry is null) return null;
            var copy = new MemoryStream();
            using (var s = entry.Open()) s.CopyTo(copy);
            copy.Position = 0;
            return copy;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { return null; }
    }

    /// <summary>
    /// The enabled mods of <c>mod-list.json</c>, each found in <c>mods\</c> by its <c>info.json</c>: a folder whatever
    /// its name (a link followed), or a zip with one top folder; of several versions, the pinned one, else the newest.
    /// </summary>
    private static IEnumerable<InstalledMod> Enabled(FactorioInstall install)
    {
        string list = Path.Combine(install.ModsPath, "mod-list.json");
        if (!File.Exists(list)) yield break;
        var enabled = new Dictionary<string, string?>(StringComparer.Ordinal); // name -> pinned version
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(list));
            if (doc.RootElement.TryGetProperty("mods", out var mods) && mods.ValueKind == JsonValueKind.Array)
                foreach (var m in mods.EnumerateArray())
                    if (m.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String
                        && m.TryGetProperty("enabled", out var e) && e.ValueKind == JsonValueKind.True)
                        enabled[n.GetString()!] = m.TryGetProperty("version", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        }
        catch (Exception e) when (e is IOException or JsonException) { yield break; }

        var found = new List<InstalledMod>();
        foreach (var entry in Directory.EnumerateFileSystemEntries(install.ModsPath))
            if (ReadMod(entry) is { } mod && enabled.ContainsKey(mod.Name)) found.Add(mod);
        foreach (var group in found.GroupBy(m => m.Name))
        {
            string? pinned = enabled[group.Key];
            yield return group.FirstOrDefault(m => pinned is not null && m.Version == pinned)
                ?? group.OrderByDescending(m => Version.TryParse(m.Version, out var v) ? v : new Version(0, 0)).First();
        }
    }

    private static InstalledMod? ReadMod(string entry)
    {
        try
        {
            if (Directory.Exists(entry))
            {
                string info = Path.Combine(entry, "info.json");
                return File.Exists(info) ? ParseInfo(File.ReadAllText(info), entry, zip: false) : null;
            }
            if (!entry.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) return null;
            using var archive = ZipFile.OpenRead(entry);
            var infoEntry = archive.Entries.FirstOrDefault(e => e.FullName.Split('/') is { Length: 2 } p && p[1] == "info.json");
            if (infoEntry is null) return null;
            using var reader = new StreamReader(infoEntry.Open());
            return ParseInfo(reader.ReadToEnd(), entry, zip: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or JsonException) { return null; }
    }

    internal static InstalledMod? ParseInfo(string json, string location, bool zip)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        string? S(string key) => r.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        if (S("name") is not { Length: > 0 } name) return null;
        var deps = r.TryGetProperty("dependencies", out var d) && d.ValueKind == JsonValueKind.Array
            ? d.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList()
            : [];
        return new InstalledMod(name, S("title") ?? name, S("version") ?? "", location, zip, deps);
    }

    // ---- Load order (§3.2) ----

    /// <summary>
    /// The game's load order: a mod after the mods it needs (its required and optional dependencies that are present),
    /// and otherwise by name. The game's own parts load first and aren't in the list.
    /// </summary>
    internal static List<InstalledMod> LoadOrder(IReadOnlyList<InstalledMod> mods)
    {
        var names = mods.Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
        var needs = mods.ToDictionary(m => m.Name, m => m.Dependencies.Select(DependencyName).OfType<string>().Where(names.Contains).ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal);
        var left = mods.OrderBy(m => m.Name, StringComparer.Ordinal).ToList();
        var loaded = new HashSet<string>(StringComparer.Ordinal);
        var order = new List<InstalledMod>();
        while (left.Count > 0)
        {
            // The first by name whose needs are loaded; a cycle (which the game refuses) breaks by name.
            var next = left.FirstOrDefault(m => needs[m.Name].All(loaded.Contains)) ?? left[0];
            order.Add(next);
            loaded.Add(next.Name);
            left.Remove(next);
        }
        return order;
    }

    /// <summary>
    /// The mod a dependency names, when it orders loading: required (<c>base &gt;= 2.0</c>), optional (<c>? name</c>,
    /// <c>(?) name</c>); null for incompatible (<c>! name</c>) and does-not-affect-load-order (<c>~ name</c>).
    /// </summary>
    internal static string? DependencyName(string dependency)
    {
        string d = dependency.Trim();
        if (d.StartsWith('!') || d.StartsWith('~')) return null;
        if (d.StartsWith("(?)", StringComparison.Ordinal)) d = d[3..].TrimStart();
        else if (d.StartsWith('?')) d = d[1..].TrimStart();
        var match = DependencyPattern().Match(d);
        return match.Success ? match.Groups[1].Value : null;
    }

    [GeneratedRegex(@"^([^<>=\s]+(?:\s[^<>=\s]+)*?)\s*(?:[<>]=?|=)?\s*[\d.]*$")]
    private static partial Regex DependencyPattern();

    // ---- Locale ----

    // ---- Labels for fields (§6.4) ----

    /// <summary>
    /// The texts a mod's locale gives in <c>[mod-setting-name]</c> and in sections whose name ends in <c>gui</c>, by key,
    /// leaving out messages: text with a parameter (<c>__1__</c>) or rich text (<c>[color=…]</c>). Read once a mod.
    /// </summary>
    public static IReadOnlyDictionary<string, string> FieldLabels(ModInfo mod, string language = "en")
    {
        var installed = new InstalledMod(mod.Name, mod.Title, mod.Version, mod.Location, mod.Zip, mod.Dependencies);
        return LabelTexts(installed.LocaleTexts(language));
    }

    internal static Dictionary<string, string> LabelTexts(IEnumerable<IReadOnlyList<string>> files)
    {
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var lines in files)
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
                if (eq <= 0 || !(section == "mod-setting-name" || section.EndsWith("gui", StringComparison.Ordinal))) continue;
                string text = line[(eq + 1)..].Trim();
                if (text.Length == 0 || text.Contains('[') || Parameter().IsMatch(text)) continue;
                labels[line[..eq]] = text;
            }
        }
        return labels;
    }

    /// <summary>A field's label on an exact match: its key as written, or with <c>_</c> changed to <c>-</c>; else null.</summary>
    public static string? LabelFor(IReadOnlyDictionary<string, string> labels, string key) =>
        labels.TryGetValue(key, out var text) || labels.TryGetValue(key.Replace('_', '-'), out text) ? text : null;

    [GeneratedRegex(@"__\d+__")]
    private static partial Regex Parameter();

    /// <summary>The keys of one section in a .cfg file's lines.</summary>
    internal static IEnumerable<string> LocaleKeys(IEnumerable<string> lines, string section)
    {
        string current = "";
        foreach (var raw in lines)
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] is ';' or '#') continue;
            if (line[0] == '[' && line[^1] == ']')
            {
                current = line[1..^1];
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq > 0 && current == section) yield return line[..eq];
        }
    }
}
