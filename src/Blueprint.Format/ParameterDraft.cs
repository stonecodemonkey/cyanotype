using System.Globalization;
using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>
/// One row of the Parametrise window (docs/blueprint-parameters.md §5.2) while it is open: what it was, what the user
/// has made of it, and the sites bound to it when the window opened (§4.3).
/// </summary>
public sealed class DraftRow
{
    internal DraftRow(ParameterRow? stored, bool isNumber, string value, string type, List<ParameterSite> sites)
    {
        Stored = stored;
        IsNumber = isNumber;
        Original = Value = value;
        OriginalType = ValueType = type;
        Sites = sites;
    }

    /// <summary>The stored row, or null for a value found with no row.</summary>
    public ParameterRow? Stored { get; }

    public bool IsNumber { get; }

    /// <summary>The value when the window opened: an id's name (a placeholder for a ticked row) or a number.</summary>
    public string Original { get; }

    public string OriginalType { get; }

    /// <summary>The value its sites will hold when unticked: picked by the user, or the original.</summary>
    public string Value { get; set; }

    /// <summary>The signal type of <see cref="Value"/> ("item", "fluid", "recipe", …); "number" for a number row.</summary>
    public string ValueType { get; set; }

    public List<ParameterSite> Sites { get; }

    /// <summary>Ticked: an id row holds <see cref="Parameter"/>; a number row is asked for in the build.</summary>
    public bool Ticked { get; set; }

    /// <summary>A ticked id row's placeholder number, or -1.</summary>
    public int Parameter { get; set; } = -1;

    public string? Name { get; set; }

    public string? Variable { get; set; }

    public string? Formula { get; set; }

    /// <summary>The formula is on (<c>dependent</c>).</summary>
    public bool FormulaOn { get; set; }

    /// <summary>The source an Ingredient of row depends on, as its placeholder number; null for Independent.</summary>
    public int? IngredientOf { get; set; }

    /// <summary>A placeholder found with no row: written as a row on Confirm (§5.2).</summary>
    public bool MustWrite { get; init; }

    /// <summary>Whether a stored row was found nowhere in the blueprint (its buildings removed since, §5.2).</summary>
    public bool NotFound => Stored is not null && Sites.Count == 0;
}

/// <summary>The Parametrise window's rows (§5) and what Confirm does with them (§5.4).</summary>
public sealed class ParameterDraft
{
    private readonly Blueprint _blueprint;

    private ParameterDraft(Blueprint blueprint, List<DraftRow> rows, List<ParameterSite> sites)
    {
        _blueprint = blueprint;
        Rows = rows;
        Sites = sites;
    }

    /// <summary>The rows, top to bottom: the stored rows in their order, then the values found with no row (§5.2).</summary>
    public List<DraftRow> Rows { get; }

    public IReadOnlyList<ParameterSite> Sites { get; }

    /// <summary>
    /// The window's rows for a blueprint. Every site is bound once: an id site to the first row of its name, a number
    /// site to the first row of its number (two stored rows of one number: the first binds, as the game does, §4.2).
    /// </summary>
    public static ParameterDraft Open(Blueprint blueprint, Func<string, bool>? known = null)
    {
        var sites = ParameterSites.Collect(blueprint, known);
        var bound = new HashSet<ParameterSite>(ReferenceEqualityComparer.Instance);
        var rows = new List<DraftRow>();

        List<ParameterSite> Take(Func<ParameterSite, bool> match)
        {
            var list = sites.Where(s => !bound.Contains(s) && match(s)).ToList();
            foreach (var s in list) bound.Add(s);
            return list;
        }

        foreach (var stored in Parameters.Rows(blueprint.Json))
        {
            if (stored.IsNumber)
            {
                long? n = long.TryParse(stored.Number, NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : null;
                var mine = n is long number ? Take(s => s.Kind == SiteKind.Number && s.Number == number) : [];
                rows.Add(new DraftRow(stored, true, stored.Number ?? "0", "number", mine)
                {
                    Ticked = stored.Ticked, Name = stored.Name, Variable = stored.Variable, Formula = stored.Formula, FormulaOn = stored.Dependent,
                });
            }
            else if (stored.IsId)
            {
                string id = stored.Id ?? "";
                var mine = Take(s => s.Kind != SiteKind.Number && s.Name == id);
                rows.Add(new DraftRow(stored, false, id, mine.FirstOrDefault()?.Type ?? "item", mine)
                {
                    Ticked = stored.Ticked, Parameter = stored.Ticked ? Parameters.PlaceholderNumber(id) : -1, Name = stored.Name,
                    IngredientOf = Parameters.PlaceholderNumber(stored.IngredientOfSource) is int src and >= 0 ? src : null,
                });
            }
            // A row of another type is kept as stored by Confirm and not shown.
        }

        foreach (var site in sites)
        {
            if (bound.Contains(site)) continue;
            if (site.Kind == SiteKind.Number)
            {
                long number = site.Number;
                rows.Add(new DraftRow(null, true, site.Value, "number", Take(s => s.Kind == SiteKind.Number && s.Number == number)));
            }
            else
            {
                string name = site.Name;
                int placeholder = Parameters.PlaceholderNumber(name);
                rows.Add(new DraftRow(null, false, name, site.Type ?? "item", Take(s => s.Kind != SiteKind.Number && s.Name == name))
                {
                    Ticked = placeholder >= 0, Parameter = placeholder, MustWrite = placeholder >= 0,
                });
            }
        }
        return new ParameterDraft(blueprint, rows, sites);
    }

    /// <summary>The placeholder numbers taken by rows and sites (§5.3), as the draft now stands.</summary>
    public ISet<int> UsedNumbers()
    {
        var used = new HashSet<int>();
        foreach (var r in Rows)
            if (!r.IsNumber && r.Ticked && r.Parameter >= 0) used.Add(r.Parameter);
        foreach (var s in Sites)
            if (s.Kind != SiteKind.Number && Parameters.PlaceholderNumber(s.Name) is int n and >= 0) used.Add(n);
        foreach (var r in Parameters.Rows(_blueprint.Json))
            if (r.IsId && Parameters.PlaceholderNumber(r.Id) is int m and >= 0 && Rows.All(d => d.Stored?.Json != r.Json)) used.Add(m);
        return used;
    }

    /// <summary>
    /// Ticks or unticks an id row (§5.3): ticking takes the lowest free number (false when all ten are taken);
    /// unticking goes back to the value it had when the window opened, or, for a row stored ticked, keeps the
    /// placeholder until a value is picked.
    /// </summary>
    public bool SetTicked(DraftRow row, bool ticked)
    {
        if (row.IsNumber)
        {
            row.Ticked = ticked;
            if (!ticked) row.FormulaOn = false; // a formula belongs to a ticked row: the library's 207 all are
            return true;
        }
        if (ticked == row.Ticked) return true;
        if (ticked)
        {
            int n = row.Parameter >= 0 && Rows.All(r => r == row || r.Parameter != row.Parameter) ? row.Parameter : Parameters.LowestFree(UsedNumbers());
            if (n < 0) return false;
            row.Ticked = true;
            row.Parameter = n;
            return true;
        }
        row.Ticked = false;
        row.IngredientOf = null;
        foreach (var r in Rows)
            if (r.IngredientOf == row.Parameter) r.IngredientOf = null;
        if (!Parameters.IsPlaceholder(row.Original)) row.Parameter = -1;
        return true;
    }

    /// <summary>Turns a number row's formula on or off; on ticks the row, as every formula row the game writes is ticked.</summary>
    public static void SetFormula(DraftRow row, bool on)
    {
        row.FormulaOn = on;
        if (on) row.Ticked = true;
    }

    /// <summary>Whether a row's Value is still a placeholder with no real value: Confirm waits for a pick (§5.3).</summary>
    public static bool NeedsValue(DraftRow row) => !row.IsNumber && !row.Ticked && Parameters.IsPlaceholder(row.Value);

    /// <summary>
    /// What would keep Confirm from applying, per row (§5.4): a dependency or a variable on a row below, a formula
    /// that doesn't parse, a Variable that isn't a name or is used twice, a value still to pick. Empty: Confirm can go.
    /// </summary>
    public Dictionary<DraftRow, string> Problems()
    {
        var problems = new Dictionary<DraftRow, string>();
        var variables = new HashSet<string>(StringComparer.Ordinal);
        var ticked = new HashSet<int>();
        foreach (var row in Rows)
        {
            if (NeedsValue(row)) problems[row] = "Pick a value or tick Parameter.";
            if (!row.IsNumber && row.Ticked && row.IngredientOf is int src)
            {
                if (src == row.Parameter) problems[row] = "Parameter " + row.Parameter + " is set to be ingredient of itself.";
                else if (!ticked.Contains(src)) problems[row] = "Source of dependency isn't above.";
            }
            if (row.IsNumber && row.FormulaOn)
            {
                if (MathExpression.Parse(row.Formula ?? "", out string? error) is not { } f) problems[row] = error ?? "The formula doesn't read.";
                else
                    foreach (string v in f.Variables)
                    {
                        bool known = variables.Contains(v)
                            || MathExpression.BuiltInParts(v) is { } b && ticked.Contains(b.Parameter);
                        if (!known)
                        {
                            problems[row] = v + " is used, but it is not available at this position. (You can always use only parameters above)";
                            break;
                        }
                    }
            }
            if (row.IsNumber && row.Variable is { Length: > 0 } name)
            {
                bool edited = row.Stored is null || row.Stored.Variable != name;
                if (edited && !MathExpression.IsVariableName(name)) problems[row] = "\"" + name + "\" can't be a variable's name.";
                else if (!variables.Add(name) && edited) problems[row] = "The variable " + name + " is already used above.";
            }
            if (!row.IsNumber && row.Ticked && row.Parameter >= 0) ticked.Add(row.Parameter);
        }
        return problems;
    }

    /// <summary>
    /// The edit Confirm makes (§5.4), or null when nothing changed: every site written from its row in one pass, and
    /// the new <c>parameters</c>, as one step. <paramref name="accepts"/> says whether a site takes a value (a machine
    /// that can't make a recipe; the App's game rules), <paramref name="range"/> a number site's range. Sites left as
    /// they were are counted in <paramref name="refused"/>, with the first named.
    /// </summary>
    public IEdit? Confirm(Func<ParameterSite, string, string, bool>? accepts, Func<ParameterSite, (long Min, long Max)?>? range,
        out int refused, out string? firstRefused)
    {
        refused = 0;
        firstRefused = null;
        var writes = new List<(ParameterSite Site, string Type, string Name, long Number)>();
        foreach (var row in Rows)
        {
            if (row.IsNumber)
            {
                if (!long.TryParse(row.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long n)) continue;
                foreach (var s in row.Sites)
                {
                    if (s.Number == n) continue;
                    if (range?.Invoke(s) is { } r && (n < r.Min || n > r.Max))
                    {
                        refused++;
                        firstRefused ??= n + " is outside " + r.Min + " to " + r.Max + ", " + s.Context;
                        continue;
                    }
                    writes.Add((s, "number", "", n));
                }
                continue;
            }
            string name = row.Ticked && row.Parameter >= 0 ? Parameters.PlaceholderName(row.Parameter) : row.Value;
            bool placeholder = Parameters.IsPlaceholder(name);
            foreach (var s in row.Sites)
            {
                if (s.Name == name) continue;
                string type = placeholder ? s.Type ?? "item" : row.ValueType;
                if (!placeholder && !Fits(s, type, name, accepts))
                {
                    refused++;
                    firstRefused ??= name + ", " + s.Context;
                    continue;
                }
                writes.Add((s, type, name, 0));
            }
        }

        var edits = new List<IEdit>();
        var byOwner = new Dictionary<BlueprintEntity, List<(ParameterSite Site, string Type, string Name, long Number)>>(ReferenceEqualityComparer.Instance);
        foreach (var w in writes)
            if (w.Site.Owner is { } owner)
            {
                if (!byOwner.TryGetValue(owner, out var list)) byOwner[owner] = list = [];
                list.Add(w);
            }
        if (byOwner.Count > 0)
            edits.Add(new ChangeEntities("Parametrised", byOwner.Keys, entity =>
            {
                foreach (var w in byOwner[entity]) Write(w.Site, w.Type, w.Name, w.Number);
            }));
        var scheduleWrites = writes.Where(w => w.Site.Owner is null).ToList();
        if (scheduleWrites.Count > 0 && _blueprint.Json["schedules"] is JsonArray live)
        {
            int index = _blueprint.Json.IndexOf("schedules");
            var before = live.DeepClone();
            foreach (var w in scheduleWrites) Write(w.Site, w.Type, w.Name, w.Number);
            var after = live.DeepClone().AsArray();
            _blueprint.Json.RemoveAt(index);
            _blueprint.Json.Insert(index, "schedules", before);
            edits.Add(new SetSchedules("Parametrised", after));
        }

        var oldRows = _blueprint.Json["parameters"]?.DeepClone();
        var newRows = RowsNode();
        if (!JsonNode.DeepEquals(oldRows, newRows))
            edits.Add(new SetKeys("Parametrised", [("parameters", newRows)]));
        if (edits.Count == 0) return null;
        return edits.Count == 1 ? edits[0] : new CombinedEdit("Parametrised", [.. edits]);
    }

    private static bool Fits(ParameterSite s, string type, string name, Func<ParameterSite, string, string, bool>? accepts)
    {
        bool shape = s.Kind switch
        {
            SiteKind.Recipe => type == "recipe",
            SiteKind.Item or SiteKind.Request => type == "item",
            SiteKind.Chunk => type == "asteroid-chunk",
            SiteKind.Signal => type is not "recipe",
            _ => true,
        };
        return shape && (accepts?.Invoke(s, type, name) ?? true);
    }

    internal static readonly string[] SignalOrder = ["index", "type", "name", "quality", "comparator", "count", "max_count"];

    /// <summary>Writes one site's new value in its own shape (§4.1, §4.2).</summary>
    internal static void Write(ParameterSite s, string type, string name, long number)
    {
        switch (s.Kind)
        {
            case SiteKind.Number:
                bool deciderDefault = s.Key == "constant" && (s.Context == "in" && number == 0 || s.Context == "Output" && number == 1);
                if (deciderDefault) s.Holder.Remove(s.Key);
                else s.Holder[s.Key] = number;
                break;
            case SiteKind.Recipe:
                s.Holder["recipe"] = name;
                break;
            case SiteKind.Tag:
                if (s.Holder[s.Key] is JsonValue v && v.TryGetValue(out string? text))
                {
                    int index = 0;
                    s.Holder[s.Key] = RichText.Tag.Replace(text, m =>
                        index++ != s.TagIndex ? m.Value
                            : "[" + (Parameters.IsPlaceholder(name) ? m.Groups[1].Value : RichText.TagOf(type)) + "=" + name
                              + (m.Groups[3].Success ? ",quality=" + m.Groups[3].Value : "") + "]");
                }
                break;
            default:
                s.Holder["name"] = name;
                if (s.Kind is SiteKind.Chunk) break;
                if (type == "item") s.Holder.Remove("type");
                else if (s.Kind is SiteKind.Signal or SiteKind.Request) BlueprintSetup.Put(s.Holder, "type", type, SignalOrder);
                break;
        }
    }

    /// <summary>The rows Confirm writes: stored rows kept as they were unless changed; new rows only when they carry something (§3.1).</summary>
    private JsonArray? RowsNode()
    {
        var shown = new HashSet<JsonObject>(Rows.Where(r => r.Stored is not null).Select(r => r.Stored!.Json), ReferenceEqualityComparer.Instance);
        var list = new List<JsonObject>();
        // Rows of other types (not shown) keep their place before the shown rows that followed them.
        int next = 0;
        var stored = Parameters.Rows(_blueprint.Json);
        foreach (var row in Rows)
        {
            if (row.Stored is { } s)
                for (; next < stored.Count && !ReferenceEquals(stored[next].Json, s.Json); next++)
                    if (!shown.Contains(stored[next].Json)) list.Add((JsonObject)stored[next].Json.DeepClone());
            if (row.Stored is not null) next++;
            if (Written(row) is { } json) list.Add(json);
        }
        for (; next < stored.Count; next++)
            if (!shown.Contains(stored[next].Json)) list.Add((JsonObject)stored[next].Json.DeepClone());
        if (list.Count == 0) return null;
        var a = new JsonArray();
        foreach (var o in list) a.Add(o);
        return a;
    }

    private static JsonObject? Written(DraftRow row)
    {
        if (row.Stored is null)
        {
            bool carries = row.Ticked || row.MustWrite || row.Name is { Length: > 0 } || row.IsNumber && (row.Variable is { Length: > 0 } || row.FormulaOn);
            if (!carries) return null;
            if (row.IsNumber)
                return ParameterRow.NewNumber(long.TryParse(row.Value, out long n) ? n : 0, row.Name, row.Variable, row.FormulaOn ? row.Formula : null, row.Ticked).Json;
            return ParameterRow.NewId(row.Ticked ? Parameters.PlaceholderName(row.Parameter) : row.Value, row.Name, row.Ticked,
                row.Ticked && row.IngredientOf is int src ? Parameters.PlaceholderName(src) : null).Json;
        }

        var r = new ParameterRow((JsonObject)row.Stored.Json.DeepClone());
        r.Put("name", row.Name is { Length: > 0 } ? row.Name : null);
        if (row.IsNumber)
        {
            r.Put("number", row.Value);
            r.Put("variable", row.Variable is { Length: > 0 } ? row.Variable : null);
            if (row.FormulaOn)
            {
                r.Put("formula", row.Formula ?? "");
                r.Put("dependent", true);
            }
            else
            {
                if (row.Formula is not { Length: > 0 }) r.Put("formula", null);
                else if (row.Formula != row.Stored.Formula) r.Put("formula", row.Formula);
                r.Put("dependent", null);
            }
            r.Put("not-parametrised", row.Ticked ? null : true);
            return r.Json;
        }
        bool wasTicked = row.Stored.Ticked;
        r.Put("id", row.Ticked ? Parameters.PlaceholderName(row.Parameter) : row.Value);
        if (row.Ticked)
        {
            r.Put("parameter", null);
            if (!wasTicked) r.Put("quality-condition", new JsonObject { ["quality"] = "normal", ["comparator"] = "=" });
            r.Put(ParameterRow.IngredientOf, row.IngredientOf is int src ? Parameters.PlaceholderName(src) : null);
        }
        else
        {
            r.Put("parameter", false);
            if (wasTicked) r.Put("quality-condition", null);
            r.Put(ParameterRow.IngredientOf, null);
        }
        return r.Json;
    }
}
