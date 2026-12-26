using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Blueprint.Format;

/// <summary>
/// One row of a blueprint's <c>parameters</c> (docs/blueprint-parameters.md §3.1), read from its own JSON object,
/// which is kept whole: keys the designer doesn't know, and the key order, stay as they are.
/// </summary>
public sealed class ParameterRow(JsonObject json)
{
    /// <summary>Id rows' keys, in the order new rows are written.</summary>
    public static readonly string[] IdOrder = ["type", "name", "id", "quality-condition", "parameter", "ingredient-of"];

    /// <summary>Number rows' keys, in the order new rows are written.</summary>
    public static readonly string[] NumberOrder = ["type", "number", "name", "variable", "formula", "dependent", "not-parametrised"];

    /// <summary>The id rows' dependency key the library uses; the game's other five kinds have keys no blueprint shows (§3.1).</summary>
    public const string IngredientOf = "ingredient-of";

    public JsonObject Json { get; } = json;

    public bool IsNumber => Str("type") == "number";

    public bool IsId => Str("type") == "id";

    public string? Name => Str("name");

    /// <summary>An id row's value: <c>parameter-N</c> when ticked, else the real name.</summary>
    public string? Id => Str("id");

    /// <summary>A number row's value, as the string the game stores.</summary>
    public string? Number => Str("number");

    public string? Variable => Str("variable");

    public string? Formula => Str("formula");

    public bool Dependent => Json["dependent"] is JsonValue v && v.TryGetValue(out bool b) && b;

    /// <summary>Ticked: an id row unless <c>parameter: false</c>, a number row unless <c>not-parametrised: true</c>.</summary>
    public bool Ticked => IsNumber
        ? !(Json["not-parametrised"] is JsonValue n && n.TryGetValue(out bool np) && np)
        : !(Json["parameter"] is JsonValue p && p.TryGetValue(out bool pv) && !pv);

    /// <summary>The source an Ingredient of row depends on (<c>parameter-N</c>), or null.</summary>
    public string? IngredientOfSource => Str(IngredientOf);

    /// <summary>An id row's dependency keys other than <c>ingredient-of</c>: kept as stored, never resolved (§3.1).</summary>
    public IEnumerable<string> OtherDependencies =>
        IsId ? Json.Select(p => p.Key).Where(k => Array.IndexOf(IdOrder, k) < 0) : [];

    /// <summary>The parameter number of a ticked id row (0 to 9), or -1.</summary>
    public int ParameterNumber => IsId && Ticked ? Parameters.PlaceholderNumber(Id) : -1;

    /// <summary>A new id row, ticked as <c>parameter-N</c> with the library's quality condition, normal "=" (§5.3).</summary>
    public static ParameterRow NewId(string id, string? name = null, bool ticked = true, string? ingredientOf = null)
    {
        var o = new JsonObject { ["type"] = "id" };
        if (name is { Length: > 0 }) o["name"] = name;
        o["id"] = id;
        if (ticked) o["quality-condition"] = new JsonObject { ["quality"] = "normal", ["comparator"] = "=" };
        else o["parameter"] = false;
        if (ingredientOf is not null) o[IngredientOf] = ingredientOf;
        return new ParameterRow(o);
    }

    /// <summary>A new number row in the game's key order.</summary>
    public static ParameterRow NewNumber(long number, string? name = null, string? variable = null, string? formula = null, bool ticked = true)
    {
        var o = new JsonObject { ["type"] = "number", ["number"] = number.ToString(System.Globalization.CultureInfo.InvariantCulture) };
        if (name is { Length: > 0 }) o["name"] = name;
        if (variable is { Length: > 0 }) o["variable"] = variable;
        if (formula is { Length: > 0 })
        {
            o["formula"] = formula;
            o["dependent"] = true;
        }
        if (!ticked) o["not-parametrised"] = true;
        return new ParameterRow(o);
    }

    /// <summary>Sets one key, or removes it when <paramref name="value"/> is null, keeping the row's own order (§3.1).</summary>
    public void Put(string key, JsonNode? value) => BlueprintSetup.Put(Json, key, value, IsNumber ? NumberOrder : IdOrder);

    private string? Str(string key) => Json[key] is JsonValue v && v.TryGetValue(out string? s) ? s : null;
}

/// <summary>A blueprint's parameters (§3): its rows, and what makes a name a placeholder.</summary>
public static class Parameters
{
    private static readonly Regex Placeholder = new(@"^parameter-([0-9])$", RegexOptions.Compiled);

    /// <summary>Whether a name is one of the ten placeholders, <c>parameter-0</c> to <c>parameter-9</c>.</summary>
    public static bool IsPlaceholder(string? name) => name is not null && Placeholder.IsMatch(name);

    /// <summary>A placeholder's number, or -1 for any other name.</summary>
    public static int PlaceholderNumber(string? name) =>
        name is not null && Placeholder.Match(name) is { Success: true } m ? m.Groups[1].Value[0] - '0' : -1;

    public static string PlaceholderName(int number) => "parameter-" + number;

    /// <summary>The blueprint's rows in their stored order (the window's order); none when it has no <c>parameters</c>.</summary>
    public static IReadOnlyList<ParameterRow> Rows(JsonObject blueprint) =>
        blueprint["parameters"] is JsonArray a ? a.OfType<JsonObject>().Select(o => new ParameterRow(o)).ToList() : [];

    /// <summary>The <c>parameters</c> node for these rows, or null to remove the key when there are none (§3.1).</summary>
    public static JsonArray? RowsNode(IEnumerable<ParameterRow> rows)
    {
        var list = rows.ToList();
        if (list.Count == 0) return null;
        var a = new JsonArray();
        foreach (var r in list) a.Add(r.Json.Parent is null ? r.Json : r.Json.DeepClone());
        return a;
    }

    /// <summary>The placeholder numbers held by rows or by any site: the numbers a new parameter can't take (§5.3).</summary>
    public static ISet<int> UsedNumbers(JsonObject blueprint, IEnumerable<ParameterSite> sites)
    {
        var used = new HashSet<int>();
        foreach (var r in Rows(blueprint))
            if (r.IsId && Parameters.PlaceholderNumber(r.Id) is int n and >= 0) used.Add(n);
        foreach (var s in sites)
            if (s.Kind != SiteKind.Number && PlaceholderNumber(s.Name) is int n and >= 0) used.Add(n);
        return used;
    }

    /// <summary>The lowest placeholder number not in <paramref name="used"/>, or -1 when all ten are taken.</summary>
    public static int LowestFree(ISet<int> used)
    {
        for (int n = 0; n < 10; n++)
            if (!used.Contains(n)) return n;
        return -1;
    }
}

/// <summary>
/// Rich-text tags in text the game writes (<c>[item=iron-plate]</c>, <c>[virtual-signal=signal-A,quality=rare]</c>),
/// and the signal types they stand for (§4.1).
/// </summary>
public static class RichText
{
    /// <summary>A tag naming a signal: its tag name, the name, and an optional quality part.</summary>
    public static readonly Regex Tag = new(
        @"\[(item|fluid|virtual-signal|entity|recipe|planet|space-location|quality|asteroid-chunk)=([^\],]+)(?:,quality=([^\]]+))?\]",
        RegexOptions.Compiled);

    /// <summary>A tag name's signal type: <c>virtual-signal</c> is "virtual", <c>planet</c> a space location.</summary>
    public static string TypeOf(string tag) => tag switch
    {
        "virtual-signal" => "virtual",
        "planet" => "space-location",
        _ => tag,
    };

    /// <summary>The tag name the game writes for a signal type.</summary>
    public static string TagOf(string type) => type == "virtual" ? "virtual-signal" : type;
}

/// <summary>What a site holds (§4).</summary>
public enum SiteKind
{
    /// <summary>A recipe name (<c>recipe</c>).</summary>
    Recipe,
    /// <summary>An item only: an inserter's, splitter's or wagon slot's filter.</summary>
    Item,
    /// <summary>An item or a signal: a chest's or a section's request.</summary>
    Request,
    /// <summary>An asteroid chunk (the collector's chunk filters).</summary>
    Chunk,
    /// <summary>A signal of any type.</summary>
    Signal,
    /// <summary>A rich-text tag in a text field.</summary>
    Tag,
    /// <summary>A whole number.</summary>
    Number,
}

/// <summary>
/// One place in a building or schedule that holds an id or a number (§4): the JSON holding it, its kind, the game's
/// context words, and its value. For a tag, <see cref="TagIndex"/> says which tag of the text it is.
/// </summary>
/// <param name="Owner">The building, or null for a schedule.</param>
/// <param name="Holder">The object whose <see cref="Key"/> holds the value (for a signal, the object holding name and type).</param>
/// <param name="Type">The id's signal type ("item", "fluid", "recipe", …); null for a number.</param>
public sealed record ParameterSite(BlueprintEntity? Owner, JsonObject Holder, string Key, SiteKind Kind, string Context,
    string? Type, string Name, string Quality = "normal", long Number = 0, int TagIndex = -1)
{
    /// <summary>The value as a row names it: an id's name, or a number as the game stores it.</summary>
    public string Value => Kind == SiteKind.Number ? Number.ToString(System.Globalization.CultureInfo.InvariantCulture) : Name;
}

/// <summary>
/// Finds the sites of §4 in a blueprint: only the keys listed there, only in the game's own buildings (the caller says
/// which), and never the special signals (each, anything, everything), which stand for many.
/// </summary>
public static class ParameterSites
{
    private static readonly HashSet<string> Special = new(StringComparer.Ordinal) { "signal-each", "signal-anything", "signal-everything" };

    // A building's id sites, by the path of the object holding the value (arrays as "[]"), and their context words.
    private static readonly (Regex Path, SiteKind Kind, string Context)[] IdPaths =
    [
        (P(@"filter"), SiteKind.Item, "Filter"),
        (P(@"filters\[\]"), SiteKind.Item, "Filter"),
        (P(@"chunk-filter\[\]"), SiteKind.Chunk, "Filter"),
        (P(@"inventory\.filters\[\]"), SiteKind.Item, "Inventory filter"),
        (P(@"request_filters\.sections\[\]\.filters\[\]"), SiteKind.Request, "Request"),
        (P(@"control_behavior\.sections\.sections\[\]\.filters\[\]"), SiteKind.Signal, "Signal"),
        (P(@"control_behavior\.(circuit_condition|logistic_condition)\.(first_signal|second_signal)"), SiteKind.Signal, "in circuit condition"),
        (P(@"control_behavior\.parameters\[\]\.condition\.(first_signal|second_signal)"), SiteKind.Signal, "in circuit condition"),
        (P(@"control_behavior\.arithmetic_conditions\.(first_signal|second_signal|output_signal)"), SiteKind.Signal, "in"),
        (P(@"control_behavior\.decider_conditions\.conditions\[\]\.(first_signal|second_signal)"), SiteKind.Signal, "in"),
        (P(@"control_behavior\.decider_conditions\.(outputs|else_outputs)\[\]\.signal"), SiteKind.Signal, "Output"),
        (P(@"control_behavior\.parameters\[\]\.icon"), SiteKind.Signal, "Signal"),
        (P(@"control_behavior\.[a-z_]+_signal"), SiteKind.Signal, "Signal"),
        (P(@"icon"), SiteKind.Signal, "Signal"),
        (P(@"parameters\.volume_signal_id"), SiteKind.Signal, "Signal"),
        (P(@"alert_parameters\.icon_signal_id"), SiteKind.Signal, "Signal"),
    ];

    // A building's text fields that hold tags.
    private static readonly (Regex Path, string Context)[] TagPaths =
    [
        (P(@"player_description"), "Description"),
        (P(@"text"), "Description"),
        (P(@"control_behavior\.parameters\[\]\.text"), "Description"),
        (P(@"station"), "Name"),
        (P(@"request_filters\.sections\[\]\.group"), "Name"),
        (P(@"control_behavior\.sections\.sections\[\]\.group"), "Name"),
    ];

    // A building's number sites.
    private static readonly (Regex Path, string Context)[] NumberPaths =
    [
        (P(@"request_filters\.sections\[\]\.filters\[\]\.(count|max_count)"), "Request"),
        (P(@"control_behavior\.sections\.sections\[\]\.filters\[\]\.count"), "Signal"),
        (P(@"control_behavior\.(circuit_condition|logistic_condition)\.constant"), "in circuit condition"),
        (P(@"control_behavior\.parameters\[\]\.condition\.constant"), "in circuit condition"),
        (P(@"control_behavior\.arithmetic_conditions\.(first_constant|second_constant)"), "in"),
        (P(@"control_behavior\.decider_conditions\.conditions\[\]\.constant"), "in"),
        (P(@"control_behavior\.decider_conditions\.(outputs|else_outputs)\[\]\.constant"), "Output"),
        (P(@"override_stack_size"), "Stack size"),
        (P(@"manual_trains_limit"), "Train stop limit"),
        (P(@"priority"), "Train stop priority"),
    ];

    // A schedule's sites, by path from the schedule (records, interrupts and their targets alike).
    private static readonly Regex ScheduleSignal = P(@"(.*\.)?(wait_conditions|conditions)\[\]\.condition\.(first_signal|second_signal)");
    private static readonly Regex ScheduleNumber = P(@"(.*\.)?(wait_conditions|conditions)\[\]\.(condition\.constant|ticks|damage)");
    private static readonly Regex ScheduleTag = P(@"(.*\.)?(records|targets)\[\]\.station|schedule\.group|schedule\.interrupts\[\]\.name");

    private static Regex P(string path) => new("^(" + path + ")$", RegexOptions.Compiled);

    /// <summary>
    /// The sites of a blueprint, buildings in their order, then schedules. <paramref name="known"/> says which
    /// buildings are the game's own (the designer's <c>WindowCoverage</c>); without it every building counts.
    /// </summary>
    public static List<ParameterSite> Collect(Blueprint blueprint, Func<string, bool>? known = null)
    {
        var sites = new List<ParameterSite>();
        foreach (var entity in blueprint.Entities)
        {
            if (known is not null && !known(entity.Name)) continue;
            if (entity.Json["recipe"] is JsonValue r && r.TryGetValue(out string? recipe))
                sites.Add(new ParameterSite(entity, entity.Json, "recipe", SiteKind.Recipe, "Recipe", "recipe", recipe,
                    entity.Json["recipe_quality"] is JsonValue q && q.TryGetValue(out string? rq) ? rq : "normal"));
            Walk(entity.Json, "", entity, sites, schedule: false);
        }
        if (blueprint.Json["schedules"] is JsonArray schedules)
            foreach (var s in schedules.OfType<JsonObject>())
                if (s["schedule"] is JsonObject plan) Walk(plan, "schedule", null, sites, schedule: true);
        return sites;
    }

    private static void Walk(JsonObject node, string path, BlueprintEntity? owner, List<ParameterSite> sites, bool schedule)
    {
        foreach (var (key, value) in node.ToList())
        {
            string at = path.Length == 0 ? key : path + "." + key;
            switch (value)
            {
                case JsonObject o:
                    if (IsSignalPath(at, schedule, out var kind, out string context)) AddSignal(o, at, kind, context, owner, sites);
                    else Walk(o, at, owner, sites, schedule);
                    break;
                case JsonArray a:
                    foreach (var item in a.OfType<JsonObject>())
                    {
                        string each = at + "[]";
                        if (IsSignalPath(each, schedule, out var k2, out string c2)) AddSignal(item, each, k2, c2, owner, sites);
                        // Entries holding an id may hold numbers too (a request's count): walk them as well.
                        Walk(item, each, owner, sites, schedule);
                    }
                    break;
                case JsonValue v when v.TryGetValue(out string? text):
                    if (IsTagPath(at, schedule, out string tagContext))
                    {
                        int index = 0;
                        foreach (Match m in RichText.Tag.Matches(text))
                        {
                            string type = RichText.TypeOf(m.Groups[1].Value);
                            string name = m.Groups[2].Value;
                            if (!Special.Contains(name))
                                sites.Add(new ParameterSite(owner, node, key, SiteKind.Tag, tagContext, type, name,
                                    m.Groups[3].Success ? m.Groups[3].Value : "normal", TagIndex: index));
                            index++;
                        }
                    }
                    break;
                case JsonValue v when Whole(v, out long number):
                    if (IsNumberPath(at, schedule, out string numberContext))
                        sites.Add(new ParameterSite(owner, node, key, SiteKind.Number, numberContext, null, "", Number: number));
                    break;
            }
        }
    }

    /// <summary>A whole number, however it is held (parsed, or set as int, long or double); float fields aren't sites (§4.2).</summary>
    public static bool Whole(JsonValue v, out long number)
    {
        if (v.TryGetValue(out number)) return true;
        if (v.TryGetValue(out int i)) { number = i; return true; }
        if (v.TryGetValue(out double d) && d == Math.Floor(d) && Math.Abs(d) < 9e15) { number = (long)d; return true; }
        number = 0;
        return false;
    }

    private static bool IsSignalPath(string path, bool schedule, out SiteKind kind, out string context)
    {
        kind = SiteKind.Signal;
        context = "";
        if (schedule)
        {
            if (!ScheduleSignal.IsMatch(path)) return false;
            context = path.Contains("interrupts", StringComparison.Ordinal) ? "Interrupt" : "Wait condition";
            return true;
        }
        foreach (var (p, k, c) in IdPaths)
            if (p.IsMatch(path))
            {
                kind = k;
                context = c;
                return true;
            }
        return false;
    }

    private static bool IsTagPath(string path, bool schedule, out string context)
    {
        context = "";
        if (schedule)
        {
            if (!ScheduleTag.IsMatch(path)) return false;
            context = path.EndsWith("group", StringComparison.Ordinal) ? "Train group"
                : path.EndsWith("name", StringComparison.Ordinal) || path.Contains("interrupts", StringComparison.Ordinal) ? "Interrupt" : "Schedule entry";
            return true;
        }
        foreach (var (p, c) in TagPaths)
            if (p.IsMatch(path))
            {
                context = c;
                return true;
            }
        return false;
    }

    private static bool IsNumberPath(string path, bool schedule, out string context)
    {
        context = "";
        if (schedule)
        {
            if (!ScheduleNumber.IsMatch(path)) return false;
            context = path.Contains("interrupts", StringComparison.Ordinal) ? "Interrupt" : "Wait condition";
            return true;
        }
        foreach (var (p, c) in NumberPaths)
            if (p.IsMatch(path))
            {
                context = c;
                return true;
            }
        return false;
    }

    private static void AddSignal(JsonObject o, string path, SiteKind kind, string context, BlueprintEntity? owner, List<ParameterSite> sites)
    {
        if (o["name"] is not JsonValue n || !n.TryGetValue(out string? name) || Special.Contains(name)) return;
        string type = o["type"] is JsonValue t && t.TryGetValue(out string? ts) ? ts
            : kind == SiteKind.Chunk ? "asteroid-chunk" : "item";
        string quality = o["quality"] is JsonValue q && q.TryGetValue(out string? qs) ? qs : "normal";
        if (o["index"] is JsonValue i && i.TryGetValue(out int index) && kind is SiteKind.Item or SiteKind.Chunk && path.EndsWith("[]", StringComparison.Ordinal))
            context += " " + index;
        sites.Add(new ParameterSite(owner, o, "name", kind, context, type, name, quality));
    }
}
