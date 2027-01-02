using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// What a building's settings window offers: the recipes it can make and the modules it takes (checked
/// in game against <c>set_recipe</c> and <c>can_insert</c> for every crafting machine, drill, lab and
/// beacon, 2026-12-19).
/// </summary>
/// <param name="CraftingCategories">The recipe categories it makes; empty for one with no recipe to pick (a furnace picks its own).</param>
/// <param name="FixedRecipe">A recipe it is stuck with (a rocket silo's rocket parts); null for none.</param>
/// <param name="AllowedEffects">The module effects it allows (<c>allowed_effects</c>).</param>
/// <param name="ModuleCategories">The module categories it takes (<c>allowed_module_categories</c>); null for any.</param>
/// <param name="CraftingSpeed">Its <c>crafting_speed</c> (1 when the dump names none).</param>
/// <param name="SpeedByQuality">Its own crafting speed multiplier per quality (<c>crafting_speed_quality_multiplier</c>), which
/// overrides the quality's; null when it has none.</param>
public sealed record MachineRules(IReadOnlyList<string> CraftingCategories, string? FixedRecipe,
    IReadOnlySet<string> AllowedEffects, IReadOnlySet<string>? ModuleCategories,
    double CraftingSpeed = 1, IReadOnlyDictionary<string, double>? SpeedByQuality = null)
{
    /// <summary>Every module effect.</summary>
    public static readonly string[] Effects = ["consumption", "speed", "productivity", "pollution", "quality"];

    /// <summary>Whether it has a recipe to pick.</summary>
    public bool PicksRecipe => CraftingCategories.Count > 0 && FixedRecipe is null;

    public static MachineRules? Read(string type, JsonElement p)
    {
        if (type is not ("assembling-machine" or "rocket-silo" or "furnace" or "mining-drill" or "lab" or "beacon")) return null;
        var categories = new List<string>();
        if (type is "assembling-machine" or "rocket-silo" && p.TryGetProperty("crafting_categories", out var cc) && cc.ValueKind == JsonValueKind.Array)
            foreach (var c in cc.EnumerateArray())
                if (c.ValueKind == JsonValueKind.String) categories.Add(c.GetString()!);
        string? fixedRecipe = p.TryGetProperty("fixed_recipe", out var fr) && fr.ValueKind == JsonValueKind.String && fr.GetString() is { Length: > 0 } f ? f : null;
        // With none named, a lab takes no quality modules and the rest take every kind (as the game's answers show).
        var allowed = p.TryGetProperty("allowed_effects", out var ae)
            ? Strings(ae)
            : new HashSet<string>(type == "lab" ? Effects.Where(e => e != "quality") : Effects, StringComparer.Ordinal);
        var moduleCategories = p.TryGetProperty("allowed_module_categories", out var amc) ? Strings(amc) : null;
        double speed = p.TryGetProperty("crafting_speed", out var cs) && cs.ValueKind == JsonValueKind.Number ? cs.GetDouble() : 1;
        Dictionary<string, double>? byQuality = null;
        if (p.TryGetProperty("crafting_speed_quality_multiplier", out var sq) && sq.ValueKind == JsonValueKind.Object)
        {
            byQuality = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var q in sq.EnumerateObject())
                if (q.Value.ValueKind == JsonValueKind.Number) byQuality[q.Name] = q.Value.GetDouble();
        }
        return new MachineRules(categories, fixedRecipe, allowed, moduleCategories, speed, byQuality);
    }

    /// <summary>A string or a list of them, as the dump writes either; an empty object for none.</summary>
    internal static HashSet<string> Strings(JsonElement e)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (e.ValueKind == JsonValueKind.String) set.Add(e.GetString()!);
        else if (e.ValueKind == JsonValueKind.Array)
            foreach (var s in e.EnumerateArray())
                if (s.ValueKind == JsonValueKind.String) set.Add(s.GetString()!);
        return set;
    }
}

/// <summary>A recipe, as a settings window needs it.</summary>
/// <param name="Categories">Its categories ("crafting" when it names none).</param>
/// <param name="Hidden">Hidden recipes are made by script; the game's window never offers them.</param>
/// <param name="Parameter">A blueprint parameter ("parameter-0"): not a recipe to pick.</param>
/// <param name="Allows">The module effects it allows: all but productivity unless it says otherwise (<c>allow_productivity</c> and the rest).</param>
/// <param name="ModuleCategories">The module categories it takes; null for any.</param>
/// <param name="Group">Its item group, as the game sorts recipes into tabs (its own subgroup's, else its product's).</param>
public sealed record RecipeInfo(string Name, IReadOnlyList<string> Categories, bool Hidden, bool Parameter,
    IReadOnlySet<string> Allows, IReadOnlySet<string>? ModuleCategories, string Group, string Subgroup, string Order,
    IReadOnlyList<(string Type, string Name)>? Ingredients = null, IReadOnlyList<(string Type, string Name)>? Results = null)
{
    /// <summary>Each ingredient's amount, in the order of <see cref="Ingredients"/>.</summary>
    public IReadOnlyList<double> Amounts { get; init; } = [];

    /// <summary>Seconds to craft at speed 1 (<c>energy_required</c>, 0.5 by default).</summary>
    public double Energy { get; init; } = 0.5;

    /// <summary><c>requester_paste_multiplier</c> (30 by default): how much a pasted request asks for.</summary>
    public double PasteMultiplier { get; init; } = 30;
}

/// <summary>A module: its category and effects.</summary>
public sealed record ModuleInfo(string Name, string Category, IReadOnlyDictionary<string, double> Effects, IconLayer? Icon)
{
    /// <summary>Which of a beacon's pictures show it (<c>art_style</c>); null when none do.</summary>
    public string? ArtStyle { get; init; }

    public int Tier { get; init; } = 1;

    /// <summary>Its colours in a beacon (<c>beacon_tint</c>): "primary", "secondary", ...</summary>
    public IReadOnlyDictionary<string, Tint> BeaconTints { get; init; } = new Dictionary<string, Tint>();
}

/// <summary>
/// A quality, by level (normal is 0), and what it adds to an electric pole: wire reach (2 a level unless the
/// quality says, <c>electric_pole_wire_reach_bonus</c>) and supply area (a tile a level). Checked in game:
/// a legendary small pole reaches 17.5; no other building's wire reach changes with quality.
/// </summary>
public sealed record QualityInfo(string Name, int Level, IconLayer? Icon, double PoleReachBonus = 0, double PoleSupplyBonus = 0)
{
    /// <summary>A crafting machine's speed at this quality (<c>crafting_machine_speed_multiplier</c>, else <c>default_multiplier</c>, else 1 + 0.3 a level).</summary>
    public double CraftingSpeed { get; init; } = 1;

    /// <summary>What a module of this quality multiplies its speed bonus by (<c>module_speed_multiplier</c>, defaulted the same way).</summary>
    public double ModuleSpeed { get; init; } = 1;

    /// <summary>A cargo wagon's slots at this quality, where its prototype lets quality count (<c>cargo_wagon_inventory_size_multiplier</c>, defaulted the same way).</summary>
    public double CargoWagonInventory { get; init; } = 1;

    /// <summary>A fluid wagon's capacity at this quality, where its prototype lets quality count (<c>fluid_wagon_capacity_multiplier</c>, defaulted the same way).</summary>
    public double FluidWagonCapacity { get; init; } = 1;

    /// <summary>What an equipment grid grows by at this quality, each way (<c>equipment_grid_width_bonus</c>, <c>_height_bonus</c>; its level by default).</summary>
    public int GridWidthBonus { get; init; }

    public int GridHeightBonus { get; init; }

    /// <summary>What a beacon's reach grows by at this quality, where its prototype lets it (<c>beacon_supply_area_distance_bonus</c>; its level by default, 0 to 64).</summary>
    public double BeaconReachBonus { get; init; }

    /// <summary>What a turret of this quality multiplies its range by (<c>range_multiplier</c>; by default 1 + 0.1 a level, 3 at most).</summary>
    public double RangeMultiplier { get; init; } = 1;
}

/// <summary>A tab of a recipe picker: an item group's icon and its rows (subgroups) of recipe names.</summary>
public sealed record RecipeGroup(string Name, IReadOnlyList<IconLayer> Icon, IReadOnlyList<IReadOnlyList<string>> Rows);

/// <summary>What a logistic request needs to know of an item: its stack size, where it is imported from by
/// default (<c>default_import_location</c>, else nauvis), and whether it places a robot.</summary>
public sealed record ItemFacts(int StackSize, string ImportFrom, bool Robot)
{
    /// <summary>The fuel categories it burns in (<c>fuel_categories</c>, or 2.0's <c>fuel_category</c>); empty for an item that isn't fuel.</summary>
    public IReadOnlyList<string> Fuel { get; init; } = [];

    /// <summary>Its explicit <c>weight</c>, or null where the game works one out from recipes (blueprint-parameters §6.3).</summary>
    public double? Weight { get; init; }

    /// <summary>An ammo item's <c>ammo_category</c>; null for an item that isn't ammo.</summary>
    public string? AmmoCategory { get; init; }

    /// <summary>The equipment it puts in a grid (<c>place_as_equipment_result</c>); null for none.</summary>
    public string? PlacesEquipment { get; init; }
}

/// <summary>Recipes, modules and qualities, read from the dump, and what goes in what.</summary>
public sealed class MachineSettings
{
    private readonly Dictionary<string, ItemFacts> _items = new(StringComparer.Ordinal);

    /// <summary>An item's request facts; null for a name that is no item.</summary>
    public ItemFacts? Item(string name) => _items.GetValueOrDefault(name);

    /// <summary>
    /// An item's place in the game's menus as one key that sorts as the menus do: its group's order, its subgroup's
    /// order, its own order, its name (vehicles.md §9.3); null for an item the menus don't hold.
    /// </summary>
    public string? MenuKey(string item)
    {
        if (!_menuOrder.TryGetValue("item:" + item, out var k)) return null;
        string group = _groups.TryGetValue(k.Group, out var g) ? g.Order : "";
        string sub = _subgroups.TryGetValue(k.Subgroup, out var s) ? s.Order : "";
        return string.Join('\u0001', group, sub, k.Order, item);
    }

    // Each item's and fluid's place in the game's menus ("item:iron-plate"): group, subgroup, then order.
    private readonly Dictionary<string, (string Group, string Subgroup, string Order)> _menuOrder = new(StringComparer.Ordinal);

    // The recipes making each item or fluid ("item:iron-plate"), in the game data's order.
    private readonly Dictionary<string, List<string>> _makers = new(StringComparer.Ordinal);

    /// <summary>What a rocket lifts (<c>utility-constants.default_rocket_lift_weight</c>; 1,000,000 by default).</summary>
    public double RocketLiftWeight { get; private set; } = 1_000_000;

    /// <summary>
    /// A recipe's ingredients in the order the game takes them for a parameter's Ingredient of (blueprint-parameters
    /// §6.2, checked in the game, §9 Q2): the items by their place in the menus (group, subgroup, order), then the
    /// fluids the same way; each with its amount. Null for a recipe the game doesn't have.
    /// </summary>
    public IReadOnlyList<(string Type, string Name, double Amount)>? IngredientsInGameOrder(string recipe)
    {
        if (Recipe(recipe) is not { Ingredients: { } ingredients } info) return null;
        var list = ingredients.Select((x, i) => (x.Type, x.Name, Amount: i < info.Amounts.Count ? info.Amounts[i] : 1)).ToList();
        (string, string, string) Key(string type, string name) =>
            _menuOrder.TryGetValue((type == "fluid" ? "fluid:" : "item:") + name, out var k) ? k : ("", "", "");
        string GroupOrder(string g) => _groups.TryGetValue(g, out var o) ? o.Order : "";
        string SubgroupOrder(string s) => _subgroups.TryGetValue(s, out var o) ? o.Order : "";
        return list
            .OrderBy(x => x.Type == "fluid" ? 1 : 0)
            .ThenBy(x => GroupOrder(Key(x.Type, x.Name).Item1), StringComparer.Ordinal)
            .ThenBy(x => SubgroupOrder(Key(x.Type, x.Name).Item2), StringComparer.Ordinal)
            .ThenBy(x => Key(x.Type, x.Name).Item3, StringComparer.Ordinal)
            .ThenBy(x => x.Name, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// The recipe an item or fluid stands for as a parameter's source (§6.2): the recipe of its name, else the only
    /// recipe making it that isn't recycling, else the first such in the game data's order; null for none.
    /// </summary>
    public string? DefaultRecipe(string type, string name)
    {
        if (Recipe(name) is { Parameter: false }) return name;
        var makers = _makers.GetValueOrDefault((type == "fluid" ? "fluid:" : "item:") + name);
        return makers?.FirstOrDefault(r => Recipe(r) is { } info && !info.Parameter && !info.Categories.Contains("recycling")
            && !r.EndsWith("-recycling", StringComparison.Ordinal));
    }

    /// <summary>How many of an item a rocket lifts (§6.3): its explicit weight into the lift weight, rounded down; null without one.</summary>
    public int? RocketCapacity(string item) =>
        Item(item) is { Weight: double w and > 0 } ? (int)Math.Min(int.MaxValue, Math.Floor(RocketLiftWeight / w)) : null;

    private readonly Dictionary<string, RecipeInfo> _recipes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ModuleInfo> _modules = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string Order, IReadOnlyList<IconLayer> Icon)> _groups = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string Group, string Order)> _subgroups = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<RecipeGroup>> _pickers = new(StringComparer.Ordinal);

    /// <summary>Every module, in the game's order.</summary>
    public IReadOnlyList<ModuleInfo> Modules { get; private set; } = [];

    /// <summary>Every quality the game shows, by level.</summary>
    public IReadOnlyList<QualityInfo> Qualities { get; private set; } = [];

    public RecipeInfo? Recipe(string name) => _recipes.GetValueOrDefault(name);

    public ModuleInfo? Module(string name) => _modules.GetValueOrDefault(name);

    /// <summary>A quality by name; null for one the game doesn't know.</summary>
    public QualityInfo? Quality(string name) => Qualities.FirstOrDefault(q => q.Name == name);

    /// <summary>
    /// A pole as it stands at a quality: its wire reach and supply area grown by the quality's bonuses (as the
    /// game's <c>get_max_wire_distance(quality)</c> answers). Anything else is the same at every quality.
    /// </summary>
    public PoleInfo PoleAt(PoleInfo pole, string quality) => Quality(quality) is { } q
        ? pole with { Reach = pole.Reach + q.PoleReachBonus, SupplyArea = pole.SupplyArea > 0 ? Math.Min(pole.SupplyArea + q.PoleSupplyBonus, PowerReach.MaxReach) : 0 }
        : pole;

    /// <summary>A beacon's reach at a quality, in tiles: the same at every quality unless its prototype says it grows.</summary>
    public double BeaconReachAt(BeaconReach reach, string quality) => reach.GrowsWithQuality && Quality(quality) is { } q
        ? Math.Clamp(reach.Distance + q.BeaconReachBonus, 0, BeaconAreas.MaxReach)
        : reach.Distance;

    /// <summary>A turret's range at a quality, and for artillery at the research's modifier.</summary>
    public TurretRange RangeAt(TurretRange range, string quality, double research = 0) =>
        TurretRanges.At(range, Quality(quality)?.RangeMultiplier ?? 1, research);

    /// <summary>Whether a machine can make a recipe: they share a category (as <c>set_recipe</c> agrees, parameters aside).</summary>
    /// <summary>A recipe's ingredient amounts, in its order (an ingredient with none counts 1).</summary>
    private static IReadOnlyList<double> Amounts(JsonElement recipe)
    {
        var list = new List<double>();
        if (recipe.TryGetProperty("ingredients", out var a) && a.ValueKind == JsonValueKind.Array)
            foreach (var e in a.EnumerateArray())
                if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String)
                    list.Add(e.TryGetProperty("amount", out var am) && am.ValueKind == JsonValueKind.Number ? am.GetDouble() : 1);
        return list;
    }

    /// <summary>A recipe's ingredients or results, as type and name, in the recipe's order.</summary>
    private static IReadOnlyList<(string Type, string Name)> Products(JsonElement recipe, string key)
    {
        var list = new List<(string, string)>();
        if (recipe.TryGetProperty(key, out var a) && a.ValueKind == JsonValueKind.Array)
            foreach (var e in a.EnumerateArray())
                if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String)
                    list.Add((e.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString()! : "item", n.GetString()!));
        return list;
    }

    /// <summary>
    /// Whether a machine can be set to a recipe: by its categories, and a blueprint parameter's placeholder recipe
    /// ("parameter-0", category <c>parameters</c>) on any machine that picks a recipe, as the game's
    /// <c>set_recipe</c> takes it (blueprint-parameters §3.2).
    /// </summary>
    public static bool Makes(MachineRules machine, RecipeInfo recipe) =>
        recipe.Parameter ? machine.PicksRecipe : recipe.Categories.Any(machine.CraftingCategories.Contains);

    /// <summary>
    /// Whether a machine takes a module, with a recipe or none: each of the module's good effects (above zero)
    /// is allowed by the machine and by the recipe, and its category by both where they name categories.
    /// A speed module's small loss of quality doesn't keep it out of a beacon, which allows no quality.
    /// </summary>
    public static bool Takes(MachineRules machine, ModuleInfo module, RecipeInfo? recipe)
    {
        if (machine.ModuleCategories is { } mc && !mc.Contains(module.Category)) return false;
        if (recipe?.ModuleCategories is { } rc && !rc.Contains(module.Category)) return false;
        foreach (var (effect, value) in module.Effects)
        {
            if (value <= 0) continue;
            if (!machine.AllowedEffects.Contains(effect)) return false;
            if (recipe is not null && !recipe.Allows.Contains(effect)) return false;
        }
        return true;
    }

    /// <summary>The recipes a machine's window offers, by the game's groups and subgroups, each sorted by its order.</summary>
    public IReadOnlyList<RecipeGroup> RecipesFor(EntityInfo machine)
    {
        if (machine.Machine is not { PicksRecipe: true } rules) return [];
        if (_pickers.TryGetValue(machine.Name, out var cached)) return cached;
        var groups = _recipes.Values
            .Where(r => !r.Hidden && !r.Parameter && Makes(rules, r))
            .GroupBy(r => r.Group)
            .OrderBy(g => _groups.TryGetValue(g.Key, out var info) ? info.Order : "", StringComparer.Ordinal).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new RecipeGroup(g.Key, _groups.TryGetValue(g.Key, out var info) ? info.Icon : [],
                g.GroupBy(r => r.Subgroup)
                    .OrderBy(s => _subgroups.TryGetValue(s.Key, out var sg) ? sg.Order : "", StringComparer.Ordinal).ThenBy(s => s.Key, StringComparer.Ordinal)
                    .Select(s => (IReadOnlyList<string>)s.OrderBy(r => r.Order, StringComparer.Ordinal).ThenBy(r => r.Name, StringComparer.Ordinal).Select(r => r.Name).ToList())
                    .ToList()))
            .ToList();
        _pickers[machine.Name] = groups;
        return groups;
    }

    internal static MachineSettings Read(JsonElement raw, Func<JsonElement, IReadOnlyList<IconLayer>> readIcon)
    {
        var settings = new MachineSettings();
        static string Str(JsonElement e, string name, string fallback = "") =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : fallback;
        if (raw.TryGetProperty("item-group", out var ig) && ig.ValueKind == JsonValueKind.Object)
            foreach (var g in ig.EnumerateObject())
                settings._groups[g.Name] = (Str(g.Value, "order"), readIcon(g.Value));
        if (raw.TryGetProperty("item-subgroup", out var isg) && isg.ValueKind == JsonValueKind.Object)
            foreach (var s in isg.EnumerateObject())
                settings._subgroups[s.Name] = (Str(s.Value, "group", "other"), Str(s.Value, "order"));

        // Items and fluids by name, for a recipe's product's subgroup and order.
        var products = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var type in raw.EnumerateObject())
        {
            if (type.Value.ValueKind != JsonValueKind.Object) continue;
            bool fluid = type.Name == "fluid";
            foreach (var proto in type.Value.EnumerateObject())
                if (proto.Value.ValueKind == JsonValueKind.Object && (fluid || proto.Value.TryGetProperty("stack_size", out _)))
                    products.TryAdd((fluid ? "fluid:" : "item:") + proto.Name, proto.Value);
        }

        // Robots: the entities of the two robot types, to tell the items that place them (the roboport's requests).
        var robots = new HashSet<string>(StringComparer.Ordinal);
        foreach (var robotType in new[] { "construction-robot", "logistic-robot" })
            if (raw.TryGetProperty(robotType, out var rs) && rs.ValueKind == JsonValueKind.Object)
                foreach (var robot in rs.EnumerateObject()) robots.Add(robot.Name);
        foreach (var (key, item) in products)
        {
            if (!key.StartsWith("item:", StringComparison.Ordinal)) continue;
            int stack = item.TryGetProperty("stack_size", out var ss) && ss.ValueKind == JsonValueKind.Number ? ss.GetInt32() : 1;
            string from = Str(item, "default_import_location", "nauvis");
            var fuel = new List<string>();
            if (item.TryGetProperty("fuel_categories", out var fc) && fc.ValueKind == JsonValueKind.Array)
                fuel.AddRange(fc.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.String).Select(c => c.GetString()!));
            else if (item.TryGetProperty("fuel_category", out var f1) && f1.ValueKind == JsonValueKind.String) fuel.Add(f1.GetString()!);
            settings._items[key[5..]] = new ItemFacts(stack, from, robots.Contains(Str(item, "place_result")))
            {
                Fuel = fuel,
                Weight = item.TryGetProperty("weight", out var wt) && wt.ValueKind == JsonValueKind.Number ? wt.GetDouble() : null,
                AmmoCategory = item.TryGetProperty("ammo_category", out var ac) && ac.ValueKind == JsonValueKind.String ? ac.GetString() : null,
                PlacesEquipment = item.TryGetProperty("place_as_equipment_result", out var pe) && pe.ValueKind == JsonValueKind.String ? pe.GetString() : null,
            };
        }
        foreach (var (key, proto) in products)
        {
            string sub = Str(proto, "subgroup", key.StartsWith("fluid:", StringComparison.Ordinal) ? "fluid" : "other");
            settings._menuOrder[key] = (settings._subgroups.TryGetValue(sub, out var sgi) ? sgi.Group : "other", sub, Str(proto, "order"));
        }
        if (raw.TryGetProperty("utility-constants", out var uc) && uc.ValueKind == JsonValueKind.Object
            && uc.TryGetProperty("default", out var ucd) && ucd.ValueKind == JsonValueKind.Object
            && ucd.TryGetProperty("default_rocket_lift_weight", out var lift) && lift.ValueKind == JsonValueKind.Number)
            settings.RocketLiftWeight = lift.GetDouble();

        if (raw.TryGetProperty("recipe", out var recipes) && recipes.ValueKind == JsonValueKind.Object)
            foreach (var r in recipes.EnumerateObject())
            {
                var p = r.Value;
                if (p.ValueKind != JsonValueKind.Object) continue;
                var categories = p.TryGetProperty("categories", out var cs) ? MachineRules.Strings(cs).ToList() : [];
                if (categories.Count == 0) categories.Add(Str(p, "category", "crafting"));
                if (p.TryGetProperty("additional_categories", out var ac)) categories.AddRange(MachineRules.Strings(ac));
                var allows = new HashSet<string>(StringComparer.Ordinal);
                foreach (var effect in MachineRules.Effects)
                {
                    bool allowed = p.TryGetProperty("allow_" + effect, out var a) && a.ValueKind is JsonValueKind.True or JsonValueKind.False
                        ? a.ValueKind == JsonValueKind.True
                        : effect != "productivity";
                    if (allowed) allows.Add(effect);
                }
                JsonElement? product = null;
                string main = Str(p, "main_product");
                if (main.Length == 0 && p.TryGetProperty("results", out var results) && results.ValueKind == JsonValueKind.Array && results.GetArrayLength() == 1)
                    main = Str(results[0], "name");
                if (main.Length > 0)
                    product = products.TryGetValue("item:" + main, out var item) ? item : products.TryGetValue("fluid:" + main, out var fluid) ? fluid : null;
                string subgroup = Str(p, "subgroup", product is { } pr ? Str(pr, "subgroup", "other") : "other");
                string order = Str(p, "order", product is { } po ? Str(po, "order") : "");
                string group = settings._subgroups.TryGetValue(subgroup, out var sg) ? sg.Group : "other";
                settings._recipes[r.Name] = new RecipeInfo(r.Name, categories,
                    p.TryGetProperty("hidden", out var h) && h.ValueKind == JsonValueKind.True,
                    p.TryGetProperty("parameter", out var par) && par.ValueKind == JsonValueKind.True,
                    allows, p.TryGetProperty("allowed_module_categories", out var amc) ? MachineRules.Strings(amc) : null,
                    group, subgroup, order, Products(p, "ingredients"), Products(p, "results"))
                {
                    Amounts = Amounts(p),
                    Energy = p.TryGetProperty("energy_required", out var er) && er.ValueKind == JsonValueKind.Number ? er.GetDouble() : 0.5,
                    PasteMultiplier = p.TryGetProperty("requester_paste_multiplier", out var pm) && pm.ValueKind == JsonValueKind.Number ? pm.GetDouble() : 30,
                };
                foreach (var (type, name) in settings._recipes[r.Name].Results ?? [])
                {
                    string makerKey = (type == "fluid" ? "fluid:" : "item:") + name;
                    if (!settings._makers.TryGetValue(makerKey, out var makers)) settings._makers[makerKey] = makers = [];
                    makers.Add(r.Name);
                }
            }

        var modules = new List<(string Subgroup, string Order, ModuleInfo Module)>();
        if (raw.TryGetProperty("module", out var mods) && mods.ValueKind == JsonValueKind.Object)
            foreach (var m in mods.EnumerateObject())
            {
                var p = m.Value;
                if (p.ValueKind != JsonValueKind.Object || p.TryGetProperty("hidden", out var h) && h.ValueKind == JsonValueKind.True) continue;
                var effects = new Dictionary<string, double>(StringComparer.Ordinal);
                if (p.TryGetProperty("effect", out var eff) && eff.ValueKind == JsonValueKind.Object)
                    foreach (var e in eff.EnumerateObject())
                        if (e.Value.ValueKind == JsonValueKind.Number) effects[e.Name] = e.Value.GetDouble();
                var icon = readIcon(p);
                modules.Add((Str(p, "subgroup"), Str(p, "order"), new ModuleInfo(m.Name, Str(p, "category"), effects, icon.Count > 0 ? icon[0] : null)
                {
                    ArtStyle = Str(p, "art_style") is { Length: > 0 } art ? art : null,
                    Tier = p.TryGetProperty("tier", out var tier) && tier.ValueKind == JsonValueKind.Number ? tier.GetInt32() : 1,
                    BeaconTints = p.TryGetProperty("beacon_tint", out var tints) && tints.ValueKind == JsonValueKind.Object
                        ? tints.EnumerateObject().ToDictionary(t => t.Name, t => SpriteReader.ReadColor(t.Value), StringComparer.Ordinal)
                        : new Dictionary<string, Tint>(),
                }));
            }
        settings.Modules = modules
            .OrderBy(m => settings._subgroups.TryGetValue(m.Subgroup, out var sg) ? sg.Order : "", StringComparer.Ordinal)
            .ThenBy(m => m.Order, StringComparer.Ordinal).ThenBy(m => m.Module.Name, StringComparer.Ordinal)
            .Select(m => m.Module).ToList();
        foreach (var m in settings.Modules) settings._modules[m.Name] = m;

        var qualities = new List<QualityInfo>();
        if (raw.TryGetProperty("quality", out var qs) && qs.ValueKind == JsonValueKind.Object)
            foreach (var q in qs.EnumerateObject())
            {
                var p = q.Value;
                if (p.ValueKind != JsonValueKind.Object || p.TryGetProperty("hidden", out var h) && h.ValueKind == JsonValueKind.True) continue;
                int level = p.TryGetProperty("level", out var l) && l.ValueKind == JsonValueKind.Number ? l.GetInt32() : 0;
                var icon = readIcon(p);
                double Bonus(string key, double fallback) =>
                    p.TryGetProperty(key, out var b) && b.ValueKind == JsonValueKind.Number ? b.GetDouble() : fallback;
                double multiplier = Bonus("default_multiplier", 1 + 0.3 * level);
                qualities.Add(new QualityInfo(q.Name, level, icon.Count > 0 ? icon[0] : null,
                    Bonus("electric_pole_wire_reach_bonus", 2 * level), Bonus("electric_pole_supply_area_distance_bonus", level))
                {
                    CraftingSpeed = Bonus("crafting_machine_speed_multiplier", multiplier),
                    ModuleSpeed = Bonus("module_speed_multiplier", multiplier),
                    CargoWagonInventory = Bonus("cargo_wagon_inventory_size_multiplier", multiplier),
                    FluidWagonCapacity = Bonus("fluid_wagon_capacity_multiplier", multiplier),
                    GridWidthBonus = (int)Bonus("equipment_grid_width_bonus", level),
                    GridHeightBonus = (int)Bonus("equipment_grid_height_bonus", level),
                    BeaconReachBonus = Bonus("beacon_supply_area_distance_bonus", Math.Clamp(level, 0, BeaconAreas.MaxReach)),
                    RangeMultiplier = Bonus("range_multiplier", Math.Min(1 + 0.1 * level, 3)),
                });
            }
        settings.Qualities = qualities.OrderBy(q => q.Level).ThenBy(q => q.Name, StringComparer.Ordinal).ToList();
        return settings;
    }
}
