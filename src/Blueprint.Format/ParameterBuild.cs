using System.Globalization;
using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>What the parametrised build needs to know of the game (docs/blueprint-parameters.md §6.2, §6.3).</summary>
public interface IParameterFacts
{
    /// <summary>A recipe's ingredients in the game's order for Ingredient of (items by menu order, then fluids), with amounts; null for no such recipe.</summary>
    IReadOnlyList<(string Type, string Name, double Amount)>? Ingredients(string recipe);

    /// <summary>The recipe an item or fluid stands for (§6.2), or null.</summary>
    string? DefaultRecipe(string type, string name);

    /// <summary>A recipe's crafting time in seconds, or null.</summary>
    double? CraftingTime(string recipe);

    /// <summary>An item's stack size; null for anything that isn't an item.</summary>
    int? StackSize(string item);

    /// <summary>How many of an item a rocket lifts; null where the designer can't work it out.</summary>
    int? RocketCapacity(string item);
}

/// <summary>One value the build asks for (§6.1): an independent ticked row.</summary>
/// <param name="Row">The row's index in <c>parameters</c>.</param>
/// <param name="Parameter">An id row's placeholder number; -1 for a number row.</param>
/// <param name="Sites">An id row's sites (what its picker offers); empty for a number row.</param>
/// <param name="Number">A number row's stored number.</param>
public sealed record BuildSlot(int Row, ParameterRow Stored, bool IsNumber, int Parameter, string Label, IReadOnlyList<ParameterSite> Sites, long Number);

/// <summary>A value picked for an id slot, with the quality picked with it.</summary>
public sealed record BuildValue(string Type, string Name, string Quality = "normal");

/// <summary>The blueprint as it places with the values chosen, and what couldn't be worked out.</summary>
/// <param name="Unresolved">The placeholder numbers left in it (slots not chosen, and the rows that follow them).</param>
public sealed record BuildResult(Blueprint Blueprint, IReadOnlyList<string> Messages, IReadOnlySet<int> Unresolved);

/// <summary>
/// The parametrised build (§6): which rows ask for a value, and the blueprint with every row worked out top to
/// bottom, as the game evaluates, and written into its sites.
/// </summary>
public static class ParameterBuild
{
    /// <summary>The rows the build asks for, top to bottom: id rows ticked and Independent, number rows ticked without a formula (§6.1).</summary>
    public static IReadOnlyList<BuildSlot> Slots(Blueprint blueprint, Func<string, bool>? known = null)
    {
        var rows = Parameters.Rows(blueprint.Json);
        List<ParameterSite>? sites = null;
        var slots = new List<BuildSlot>();
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row.IsId && row.ParameterNumber is int n and >= 0 && row.IngredientOfSource is null && !row.OtherDependencies.Any())
            {
                sites ??= ParameterSites.Collect(blueprint, known);
                string id = Parameters.PlaceholderName(n);
                slots.Add(new BuildSlot(i, row, false, n, row.Name is { Length: > 0 } name ? name : id,
                    sites.Where(s => s.Kind != SiteKind.Number && s.Name == id).ToList(), 0));
            }
            else if (row.IsNumber && row.Ticked && !row.Dependent)
            {
                long number = Long(row.Number) ?? 0;
                slots.Add(new BuildSlot(i, row, true, -1, row.Name is { Length: > 0 } name ? name : number.ToString(CultureInfo.InvariantCulture),
                    [], number));
            }
        }
        return slots;
    }

    /// <summary>Whether a pasted blueprint asks for values before it places (§6.1).</summary>
    public static bool Asks(Blueprint blueprint) => Slots(blueprint).Count > 0;

    /// <summary>
    /// The blueprint with the values chosen (§6.2): <paramref name="ids"/> by placeholder number, <paramref name="numbers"/>
    /// by row index; a slot left out keeps its placeholder or stored number. A copy is changed, never the blueprint
    /// given. <paramref name="accepts"/> says whether a site takes a value (a machine that can't make a recipe),
    /// <paramref name="range"/> a number site's range, which a result is clamped to.
    /// </summary>
    public static BuildResult Resolve(Blueprint blueprint, IReadOnlyDictionary<int, BuildValue> ids, IReadOnlyDictionary<int, long> numbers,
        IParameterFacts facts, Func<string, bool>? known = null, Func<ParameterSite, string, string, bool>? accepts = null,
        Func<ParameterSite, (long Min, long Max)?>? range = null)
    {
        var copy = new Blueprint((JsonObject)blueprint.Json.DeepClone());
        var rows = Parameters.Rows(copy.Json);
        var messages = new List<string>();
        var values = new Dictionary<int, BuildValue?>();   // a placeholder's value; null: it resolves to nothing
        var unresolved = new HashSet<int>();
        var taken = new Dictionary<int, int>();             // ingredients handed out per source
        var variables = new Dictionary<string, double>(StringComparer.Ordinal);
        var boundNumbers = new Dictionary<long, long>();    // a stored number's new value, from its first row (§4.2)
        var keptRows = new HashSet<int>();

        string? RecipeOf(BuildValue v) => v.Type == "recipe" ? v.Name : facts.DefaultRecipe(v.Type, v.Name);

        double? BuiltIn(string name)
        {
            if (MathExpression.BuiltInParts(name) is not { } b) return null;
            if (!values.TryGetValue(b.Parameter, out var v) || v is null) return null;
            switch (b.Kind)
            {
                case "s": return v.Type == "item" ? facts.StackSize(v.Name) : null;
                case "r": return v.Type == "item" ? facts.RocketCapacity(v.Name) : null;
                case "t": return RecipeOf(v) is { } rt ? facts.CraftingTime(rt) : null;
                default:
                    var list = RecipeOf(v) is { } ri ? facts.Ingredients(ri) : null;
                    return list is not null && b.Ingredient >= 1 && b.Ingredient <= list.Count ? list[b.Ingredient - 1].Amount : null;
            }
        }

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row.IsId)
            {
                int n = row.ParameterNumber;
                if (n < 0) continue;
                if (row.OtherDependencies.Any())
                {
                    unresolved.Add(n);
                    continue;
                }
                if (Parameters.PlaceholderNumber(row.IngredientOfSource) is int src and >= 0)
                {
                    if (!values.TryGetValue(src, out var source))
                    {
                        unresolved.Add(n);
                        continue;
                    }
                    int k = taken.GetValueOrDefault(src);
                    taken[src] = k + 1;
                    var list = source is not null && RecipeOf(source) is { } recipe ? facts.Ingredients(recipe) : null;
                    // The ingredient takes its source's quality, as the game's build does (§8 step 6, checked 2026-12-25).
                    values[n] = list is not null && k < list.Count ? new BuildValue(list[k].Type, list[k].Name, source!.Quality) : null;
                    continue;
                }
                if (ids.TryGetValue(n, out var chosen)) values[n] = chosen;
                else unresolved.Add(n);
                continue;
            }
            if (!row.IsNumber) continue;
            long stored = Long(row.Number) ?? 0;
            long result = stored;
            if (row.Dependent)
            {
                var formula = MathExpression.Parse(row.Formula ?? "", out _);
                var missing = new List<string>();
                double? value = formula?.Evaluate(v =>
                {
                    double? x = variables.TryGetValue(v, out double named) ? named : BuiltIn(v);
                    if (x is null) missing.Add(v);
                    return x;
                });
                if (MathExpression.Whole(value) is long whole) result = whole;
                else
                {
                    bool waits = missing.Any(m => MathExpression.BuiltInParts(m) is { } b && unresolved.Contains(b.Parameter));
                    if (waits) keptRows.Add(i);
                    else
                        messages.Add((row.Name is { Length: > 0 } name ? name : "A formula") + " couldn't be worked out"
                            + (missing.Count > 0 ? " (" + string.Join(", ", missing.Distinct()) + ")" : "") + "; it keeps " + stored + ".");
                }
            }
            else if (row.Ticked && numbers.TryGetValue(i, out long typed)) result = typed;
            if (row.Variable is { Length: > 0 } variable) variables[variable] = result;
            boundNumbers.TryAdd(stored, result);
        }

        // Write every site from the values (§4.3), on the copy.
        var sites = ParameterSites.Collect(copy, known);
        int kept = 0;
        string? firstKept = null;
        // Backwards, so taking away a tag or a filter never moves one still to write.
        for (int at = sites.Count - 1; at >= 0; at--)
        {
            var s = sites[at];
            if (s.Kind == SiteKind.Number)
            {
                if (!boundNumbers.TryGetValue(s.Number, out long n) || n == s.Number) continue;
                if (range?.Invoke(s) is { } r) n = Math.Clamp(n, r.Min, r.Max);
                ParameterDraft.Write(s, "number", "", n);
                continue;
            }
            int p = Parameters.PlaceholderNumber(s.Name);
            if (p < 0 || !values.TryGetValue(p, out var v)) continue;
            if (v is null)
            {
                Empty(s);
                continue;
            }
            if (Fitted(s, v, facts) is not { } fit || accepts?.Invoke(s, fit.Type, fit.Name) == false)
            {
                kept++;
                firstKept ??= v.Name + ", " + s.Context;
                unresolved.Add(p);
                continue;
            }
            ParameterDraft.Write(s, fit.Type, fit.Name, 0);
            if (v.Quality != "normal" && s.Quality == "normal") WriteQuality(s, v.Quality);
        }
        if (kept > 0) messages.Add(kept + (kept == 1 ? " place" : " places") + " couldn't take a value and keep the parameter (" + firstKept + ").");

        // What stays of parameters: the rows of what is left unresolved, and the rows those need (§6.1).
        for (int i = 0; i < rows.Count; i++)
            if (rows[i].IsId && unresolved.Contains(rows[i].ParameterNumber)) keptRows.Add(i);
        for (bool grew = true; grew;)
        {
            grew = false;
            var needed = new HashSet<string>(StringComparer.Ordinal);
            var neededParameters = new HashSet<int>();
            foreach (int i in keptRows)
            {
                if (Parameters.PlaceholderNumber(rows[i].IngredientOfSource) is int src and >= 0) neededParameters.Add(src);
                if (rows[i].Dependent && MathExpression.Parse(rows[i].Formula ?? "", out _) is { } f)
                    foreach (string name in f.Variables)
                        if (MathExpression.BuiltInParts(name) is { } b) neededParameters.Add(b.Parameter);
                        else needed.Add(name);
            }
            for (int i = 0; i < rows.Count; i++)
                if (!keptRows.Contains(i) && (rows[i].IsId && neededParameters.Contains(rows[i].ParameterNumber)
                    || rows[i].IsNumber && rows[i].Variable is { } name && needed.Contains(name)))
                    grew = keptRows.Add(i) || grew;
        }
        if (keptRows.Count == 0) copy.Json.Remove("parameters");
        else copy.Json["parameters"] = Parameters.RowsNode(keptRows.Order().Select(i => new ParameterRow((JsonObject)rows[i].Json.DeepClone())));
        return new BuildResult(copy, messages, unresolved);
    }

    /// <summary>
    /// The value a site takes (§6.2): a recipe site takes an item's recipe; an item site a recipe's item of its name;
    /// a request an item or a fluid; an item-only site no fluid (it keeps the placeholder, as in the game). Null: it can't.
    /// </summary>
    private static (string Type, string Name)? Fitted(ParameterSite s, BuildValue v, IParameterFacts facts)
    {
        switch (s.Kind)
        {
            case SiteKind.Recipe:
                return v.Type == "recipe" ? ("recipe", v.Name) : facts.DefaultRecipe(v.Type, v.Name) is { } r ? ("recipe", r) : null;
            case SiteKind.Item:
                if (v.Type == "item") return ("item", v.Name);
                return v.Type == "recipe" && facts.StackSize(v.Name) is not null ? ("item", v.Name) : null;
            case SiteKind.Request:
                if (v.Type is "item" or "fluid") return (v.Type, v.Name);
                return v.Type == "recipe" && facts.StackSize(v.Name) is not null ? ("item", v.Name) : null;
            case SiteKind.Chunk:
                return v.Type == "asteroid-chunk" ? (v.Type, v.Name) : null;
            case SiteKind.Signal:
                if (v.Type != "recipe") return (v.Type, v.Name);
                return facts.StackSize(v.Name) is not null ? ("item", v.Name) : null;
            default:
                return (v.Type, v.Name);
        }
    }

    /// <summary>Takes away a site whose row resolved to nothing (§6.2): a filter, request or signal removed, a recipe cleared.</summary>
    private static void Empty(ParameterSite s)
    {
        switch (s.Kind)
        {
            case SiteKind.Recipe:
                s.Holder.Remove("recipe");
                s.Holder.Remove("recipe_quality");
                break;
            case SiteKind.Tag:
                if (s.Holder[s.Key] is JsonValue t && t.TryGetValue(out string? text))
                {
                    int index = 0;
                    s.Holder[s.Key] = RichText.Tag.Replace(text, m => index++ == s.TagIndex ? "" : m.Value);
                }
                break;
            default:
                switch (s.Holder.Parent)
                {
                    case JsonArray a:
                        a.Remove(s.Holder);
                        break;
                    case JsonObject o:
                        foreach (var (key, value) in o.ToList())
                            if (ReferenceEquals(value, s.Holder)) o.Remove(key);
                        break;
                }
                break;
        }
    }

    /// <summary>Gives a site at normal the quality picked in its slot (§6.2).</summary>
    private static void WriteQuality(ParameterSite s, string quality)
    {
        switch (s.Kind)
        {
            case SiteKind.Recipe:
                s.Holder["recipe_quality"] = quality;
                break;
            case SiteKind.Tag:
                if (s.Holder[s.Key] is JsonValue t && t.TryGetValue(out string? text))
                {
                    int index = 0;
                    s.Holder[s.Key] = RichText.Tag.Replace(text, m =>
                        index++ != s.TagIndex || m.Groups[3].Success ? m.Value : m.Value[..^1] + ",quality=" + quality + "]");
                }
                break;
            case SiteKind.Number:
                break;
            default:
                BlueprintSetup.Put(s.Holder, "quality", quality, ParameterDraft.SignalOrder);
                break;
        }
    }

    private static long? Long(string? text) =>
        long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long n) ? n : null;
}
