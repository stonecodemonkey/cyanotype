using System.Text.Json;
using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData;

/// <summary>Which save's names the lists offer (docs/world-export.md §3): the last exported, none, or one save by its ID and name.</summary>
public sealed record WorldChoice(WorldChoiceKind Kind, string? Id = null, string? Name = null)
{
    public static readonly WorldChoice Last = new(WorldChoiceKind.Last);
    public static readonly WorldChoice None = new(WorldChoiceKind.None);

    public static WorldChoice Of(WorldSave save) => new(WorldChoiceKind.Save, save.Id, save.Name);
}

public enum WorldChoiceKind { Last, None, Save }

/// <summary>
/// A logistic group of the save. The game keeps roboports' groups and all others in two lists, so a name can be in
/// both. <paramref name="Filters"/> is a section's <c>filters</c>, empty for a group with no requests; copy before use.
/// </summary>
public sealed record WorldLogisticGroup(string Name, bool Roboport, JsonArray Filters);

/// <summary>One export file of the World export mod, turned into a blueprint's JSON (docs/world-export.md §5).</summary>
public sealed class WorldSave
{
    private readonly Dictionary<string, JsonObject> _interrupts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (JsonArray Records, List<string> Interrupts)> _groups = new(StringComparer.Ordinal);

    private WorldSave(string file, DateTime exported, string? id, string? name)
    {
        File = file;
        Exported = exported;
        Id = id;
        Name = name;
    }

    public string File { get; }

    /// <summary>When it was exported: the file's write time (UTC); the file itself holds only the game's tick.</summary>
    public DateTime Exported { get; }

    public string? Id { get; }

    /// <summary>The "Save name" map setting; null when the player left it empty.</summary>
    public string? Name { get; }

    /// <summary>Written in a later format than this program reads: listed, but not used.</summary>
    public bool NeedsNewer { get; private init; }

    /// <summary>The station names, in the file's order.</summary>
    public IReadOnlyList<string> Stations { get; private set; } = [];

    public IReadOnlyCollection<string> TrainGroups => _groups.Keys;

    /// <summary>The trains' interrupts by name, each its first version (the one most trains have); copy before use.</summary>
    public IReadOnlyDictionary<string, JsonObject> Interrupts => _interrupts;

    public IReadOnlyList<WorldLogisticGroup> LogisticGroups { get; private set; } = [];

    /// <summary>What the save's research adds to artillery's range (<c>artillery_range_modifier</c>: 0.3 a level); null when the file hasn't it (World export 1.0.0).</summary>
    public double? ArtilleryRange { get; private set; }

    /// <summary>What a list or menu calls it: its name, or "Unnamed" with its ID.</summary>
    public string Title => Name ?? (Id is null ? "Unnamed" : $"Unnamed ({Id})");

    /// <summary>"Main base, exported 2 days ago" (§2).</summary>
    public string Label(DateTime utcNow) => $"{Title}, exported {Ago(utcNow - Exported)}";

    private static string Ago(TimeSpan age)
    {
        static string Of(double n, string unit) => (int)n == 1 ? $"1 {unit} ago" : $"{(int)n} {unit}s ago";
        return age.TotalMinutes < 1 ? "just now"
            : age.TotalHours < 1 ? Of(age.TotalMinutes, "minute")
            : age.TotalDays < 1 ? Of(age.TotalHours, "hour")
            : Of(age.TotalDays, "day");
    }

    /// <summary>
    /// A new copy of a train group's schedule: its records, <c>group</c> and interrupts; null for a name the save
    /// hasn't. An interrupt <paramref name="mine"/> knows (the blueprint's own) is taken from there, else the save's
    /// first version; one the file only names is left out.
    /// </summary>
    public JsonObject? Schedule(string group, Func<string, JsonObject?>? mine = null)
    {
        if (!_groups.TryGetValue(group, out var g)) return null;
        var schedule = new JsonObject();
        if (g.Records.Count > 0) schedule[ScheduleEdits.Records] = g.Records.DeepClone();
        ScheduleEdits.SetGroup(schedule, group);
        foreach (string name in g.Interrupts)
            if ((mine?.Invoke(name) ?? _interrupts.GetValueOrDefault(name)) is { } interrupt)
                ScheduleEdits.AddInterrupt(schedule, interrupt);
        return schedule;
    }

    /// <summary>Reads an export's text; null when it isn't one. A part missing or of the wrong type is left out, the rest used.</summary>
    internal static WorldSave? Parse(string text, string file, DateTime exported)
    {
        JsonObject root;
        try
        {
            // Refused here, else a repeated key throws only when the object is first looked into.
            if (JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false }) is not JsonObject o) return null;
            root = o;
        }
        catch (JsonException)
        {
            return null;
        }
        if (Str(root["format"]) != WorldExport.Format || Whole(root["format_version"]) is not { } version || version < 1) return null;
        var about = root["save"] as JsonObject;
        string? id = Str(about?["id"]), name = Str(about?["name"]);
        if (version > WorldExport.FormatVersion) return new WorldSave(file, exported, id, name) { NeedsNewer = true };

        var save = new WorldSave(file, exported, id, name)
        {
            Stations = Objects(root["train_stops"]).Select(s => Str(s["name"])).OfType<string>().Distinct(StringComparer.Ordinal).ToList(),
        };
        foreach (var i in Objects(root["interrupts"]))
            if (Str(i["name"]) is { } n && Objects(i["versions"]).FirstOrDefault() is { } first)
                save._interrupts.TryAdd(n, Interrupt(n, first));
        foreach (var g in Objects(root["train_groups"]))
            if (Str(g["name"]) is { } n)
                save._groups.TryAdd(n, (Records(g["records"]), Items(g["interrupts"]).Select(Str).OfType<string>().ToList()));
        save.LogisticGroups = Objects(root["logistic_groups"]).Select(LogisticGroup).OfType<WorldLogisticGroup>().ToList();
        // Not by Number, which takes whole numbers only.
        if (root["artillery_range_modifier"] is JsonValue artillery && artillery.TryGetValue(out double modifier) && modifier >= 0) save.ArtilleryRange = modifier;
        return save;
    }

    // ---- The file's layout to a blueprint's (§5) ----

    private static JsonObject Interrupt(string name, JsonObject version)
    {
        var interrupt = new JsonObject { ["name"] = name };
        if (Conditions(version["conditions"]) is { Count: > 0 } conditions) interrupt[ScheduleEdits.Conditions] = conditions;
        if (Records(version["targets"]) is { Count: > 0 } targets) interrupt[ScheduleEdits.Targets] = targets;
        interrupt["inside_interrupt"] = version["inside_interrupt"] is JsonValue v && v.TryGetValue(out bool inside) && inside;
        return interrupt;
    }

    /// <summary>The records that go to a station; one that goes to a rail has no form in a blueprint.</summary>
    private static JsonArray Records(JsonNode? list)
    {
        var records = new JsonArray();
        foreach (var r in Objects(list))
        {
            if (Str(r["station"]) is not { } station) continue;
            var record = new JsonObject { ["station"] = station };
            if (Conditions(r["wait_conditions"]) is { Count: > 0 } conditions) record[ScheduleEdits.WaitConditions] = conditions;
            records.Add(record);
        }
        return records;
    }

    private static JsonArray Conditions(JsonNode? list)
    {
        var conditions = new JsonArray();
        foreach (var c in Objects(list))
        {
            if (Str(c["type"]) is not { } type) continue;
            var condition = new JsonObject { ["type"] = type, ["compare_type"] = Str(c["compare_type"]) == "or" ? "or" : "and" };
            ScheduleEdits.SetField(condition, "ticks", Number(c["ticks"]));
            if (c["item"] is JsonObject item) ScheduleEdits.SetRequestItem(condition, Str(item["name"]), Str(item["quality"]));
            else ScheduleEdits.SetField(condition, "condition", Condition.Read(c["condition"]).ToJson());
            ScheduleEdits.SetField(condition, "station", Str(c["station"]));
            ScheduleEdits.SetPlanet(condition, Str(c["planet"]));
            ScheduleEdits.SetField(condition, "damage", Number(c["damage"]));
            conditions.Add(condition);
        }
        return conditions;
    }

    private static WorldLogisticGroup? LogisticGroup(JsonObject group)
    {
        if (Str(group["name"]) is not { } name || Str(group["kind"]) is not ("with_trash" or "roboport")) return null;
        var filters = new JsonArray();
        foreach (var item in Objects(group["items"]))
        {
            if (Str(item["name"]) is not { } itemName) continue;
            // The game's key order, as Requests writes it. The quality stays, normal too; none means any quality.
            var filter = new JsonObject { ["index"] = filters.Count + 1 };
            void Put(string key, JsonNode? value)
            {
                if (value is not null) filter[key] = value;
            }
            Put("type", Str(item["type"]) is { } type && type != "item" ? type : null);
            filter["name"] = itemName;
            Put("quality", Str(item["quality"]));
            Put("comparator", Str(item["comparator"]));
            filter["count"] = Number(item["min"]) ?? 0;
            Put("max_count", Number(item["max"]));
            Put("minimum_delivery_count", Number(item["minimum_delivery_count"]));
            Put("import_from", Str(item["import_from"]));
            Put("request_from", Str(item["request_from"]) is { } from && from != "planet" ? from : null);
            filters.Add(filter);
        }
        return new WorldLogisticGroup(name, Str(group["kind"]) == "roboport", filters);
    }

    // ---- Reading what may not be there ----

    private static IEnumerable<JsonNode?> Items(JsonNode? node) => node as JsonArray ?? Enumerable.Empty<JsonNode?>();

    private static IEnumerable<JsonObject> Objects(JsonNode? node) => Items(node).OfType<JsonObject>();

    private static string? Str(JsonNode? node) => node is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    private static long? Whole(JsonNode? node) =>
        node is not JsonValue v ? null
        : v.TryGetValue(out long n) ? n
        : v.TryGetValue(out double d) && d == Math.Floor(d) && Math.Abs(d) < 1e15 ? (long)d
        : null;

    /// <summary>A whole number as a new node: an int where it fits, as the designer reads them.</summary>
    private static JsonNode? Number(JsonNode? node) =>
        Whole(node) is not { } n ? null : n is >= int.MinValue and <= int.MaxValue ? JsonValue.Create((int)n) : JsonValue.Create(n);
}

/// <summary>
/// The World export mod's files (docs/world-export.md §4): <c>script-output\world-export\*.json</c> in the game's user
/// data. Only ever read. <see cref="Saves"/> looks at the folder each time and reads a file again only when its write
/// time or size changed.
/// </summary>
public sealed class WorldExport(string? userDataPath)
{
    public const string Format = "world-export";
    public const int FormatVersion = 1;

    private readonly Dictionary<string, (DateTime Written, long Length, WorldSave? Save)> _read = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Every export, the latest first, those that need a newer Cyanotype included. A file that can't be read now
    /// (the game may be writing it) keeps its last good reading. Never throws for a missing or unreadable file.
    /// </summary>
    public IReadOnlyList<WorldSave> Saves()
    {
        if (userDataPath is null) return [];
        FileInfo[] files;
        try
        {
            files = new DirectoryInfo(Path.Combine(userDataPath, "script-output", "world-export")).GetFiles("*.json");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            files = [];
        }
        foreach (string gone in _read.Keys.Except(files.Select(f => f.FullName), StringComparer.OrdinalIgnoreCase).ToList()) _read.Remove(gone);
        foreach (var file in files)
        {
            bool known = _read.TryGetValue(file.FullName, out var last);
            try
            {
                // The stamp is from before the reading, so a file written meanwhile is read again next time.
                var (written, length) = (file.LastWriteTimeUtc, file.Length);
                if (known && last.Written == written && last.Length == length) continue;
                using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream);
                _read[file.FullName] = (written, length, WorldSave.Parse(reader.ReadToEnd(), file.FullName, written) ?? last.Save);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Locked, or gone since the listing: tried again next time.
            }
        }
        return _read.Values.Select(r => r.Save).OfType<WorldSave>()
            .OrderByDescending(s => s.Exported).ThenBy(s => s.File, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// The save the lists offer (§3): the one chosen while its file is there and can be used, else the last exported
    /// that can be; null for None, or with no file.
    /// </summary>
    public static WorldSave? Choose(IReadOnlyList<WorldSave> saves, WorldChoice choice)
    {
        if (choice.Kind == WorldChoiceKind.None) return null;
        var usable = saves.Where(s => !s.NeedsNewer).OrderByDescending(s => s.Exported).ToList();
        return (choice.Kind == WorldChoiceKind.Save ? usable.FirstOrDefault(s => s.Id == choice.Id && s.Name == choice.Name) : null) ?? usable.FirstOrDefault();
    }
}
