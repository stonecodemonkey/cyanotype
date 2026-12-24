using System.Text.Json.Nodes;

namespace Blueprint.GameData;

/// <summary>
/// The game's copy and paste of settings (Shift+right click, Shift+left click), as docs/m4-design-step6.md §2 lays it
/// out from the game's own pastes (tools/m4-probe-6 and -6b): which buildings take what from which, written onto the
/// target's blueprint JSON. A paste replaces: what the pair shares is written to match the source and cleared where
/// the source has none, except a <c>control_behavior</c>, which a source without one leaves alone. A circuit condition
/// also crosses types, onto a target that already has a <c>control_behavior</c>. The result a built building gets is
/// the one given, as a pasted blueprint is built. Modules a new recipe refuses are left for the caller to take out
/// (<see cref="Result.RecipeChanged"/>), as the settings window does.
/// </summary>
public static class SettingsPaste
{
    /// <summary>What a paste did: whether the target takes anything from this source, and whether its recipe changed.</summary>
    public readonly record struct Result(bool Takes, bool RecipeChanged);

    /// <summary>
    /// Pastes <paramref name="source"/>'s settings onto <paramref name="target"/>, in place. <paramref name="planet"/> is the
    /// surface's planet, for a request's <c>import_from</c>. Takes is false when the pair has nothing in common, and the
    /// target is then unchanged.
    /// </summary>
    public static Result Paste(JsonObject source, EntityInfo from, JsonObject target, EntityInfo to, MachineSettings settings, string planet)
    {
        if (ReferenceEquals(source, target)) return default;
        // A prototype the game won't paste to or from (allow_copy_paste: false, mod-support §7) neither gives nor takes.
        if (!from.AllowCopyPaste || !to.AllowCopyPaste) return default;

        bool takes = false, recipeChanged = false;
        string a = from.Type, b = to.Type;

        // Recipes, between crafting machines.
        if (from.Machine is { } fm && to.Machine is { PicksRecipe: true } tm && IsCrafter(a))
        {
            string? recipe = fm.PicksRecipe ? Str(source, "recipe") : null; // a silo's fixed recipe isn't pasted: it clears
            var info = recipe is null ? null : settings.Recipe(recipe);
            if (recipe is null || info is not null && MachineSettings.Makes(tm, info))
            {
                takes = true;
                string? before = Str(target, "recipe");
                if (recipe is null)
                {
                    target.Remove("recipe");
                    target.Remove("recipe_quality");
                }
                else
                {
                    target["recipe"] = recipe;
                    Copy(source, target, "recipe_quality");
                }
                recipeChanged = before != recipe;
            }
        }

        // A machine's recipe as requests, and as inserter filters.
        if (IsCrafter(a) && SourceRecipe(source, from, settings) is var made)
        {
            if (to.Logistic?.Mode is "requester" or "buffer")
            {
                takes = true;
                target["request_filters"] = RecipeRequests(source, from, made, settings, planet);
            }
            else if (b == "inserter" && made is not null)
            {
                var filters = new JsonArray();
                int slots = to.FilterCount > 0 ? to.FilterCount : 5;
                foreach (var (type, name) in made.Ingredients ?? [])
                {
                    if (type != "item" || filters.Count >= slots) continue;
                    filters.Add(new JsonObject { ["index"] = filters.Count + 1, ["name"] = name, ["quality"] = "normal", ["comparator"] = "=" });
                }
                if (filters.Count > 0)
                {
                    takes = true;
                    target["use_filters"] = true;
                    target["filters"] = filters;
                }
            }
        }

        // Every container's limit.
        if (IsContainer(a) && IsContainer(b))
        {
            takes = true;
            Copy(source, target, "bar");
        }
        if (from.Logistic?.Mode is "requester" or "buffer" && to.Logistic?.Mode is "requester" or "buffer")
        {
            takes = true;
            target["request_filters"] = source["request_filters"]?.DeepClone() ?? EmptySections();
            if (to.Logistic.Mode == "requester") Copy(source, target, "request_from_buffers");
        }
        if (from.Logistic?.Mode == "storage" && to.Logistic?.Mode == "storage")
        {
            takes = true;
            Copy(source, target, "request_filters");
        }

        // Rolling stock (m5-plan §5 B6, the session's item 9): cargo wagon to cargo wagon its filters and limit; locomotive to
        // locomotive its colour; a train stop to a locomotive the stop's colour, turning copy colour off.
        if (a == "cargo-wagon" && b == "cargo-wagon")
        {
            takes = true;
            target["inventory"] = source["inventory"]?.DeepClone();
        }
        if (b == "locomotive" && a is "locomotive" or "train-stop")
        {
            takes = true;
            if (a == "train-stop") SetVehicleField(target, "copy_color_from_train_stop", false);
            if (source["color"] is JsonObject color) SetVehicleField(target, "color", color.DeepClone());
            else target.Remove("color");
        }

        // The same kind: its own fields and its whole control behaviour.
        // (Between crafting machines only circuit settings are left: their recipe is above.)
        if (Group(from) is { } group && group == Group(to) && (group != "assembling-machine" || source["control_behavior"] is JsonObject))
        {
            takes = true;
            foreach (var key in OwnFields(group, target)) Copy(source, target, key);
            if (source["control_behavior"] is JsonObject behavior) target["control_behavior"] = behavior.DeepClone();
            if (group == "signal") FitSignalKind(target, b);
        }
        // Another kind: only an enable condition, and only onto a target with circuit settings.
        else if (HasEnable(from) && HasEnable(to) && source["control_behavior"] is JsonObject sb && sb["circuit_condition"] is JsonObject condition
                 && target["control_behavior"] is JsonObject tb)
        {
            takes = true;
            tb["circuit_condition"] = condition.DeepClone();
            SetEnable(tb, to, EnableOf(sb, from));
        }
        return new(takes, recipeChanged);
    }

    /// <summary>
    /// Fits a signal's circuit settings to its kind, as the game does on fast replace and settings paste between the two
    /// (m5-plan C8 item 15): a chain signal has a blue output, given its default (<c>signal-blue</c>) where missing; a rail
    /// signal has none. A signal with no circuit settings is left as it is.
    /// </summary>
    public static void FitSignalKind(JsonObject signal, string type)
    {
        if (signal["control_behavior"] is not JsonObject behavior) return;
        if (type == "rail-chain-signal" && !behavior.ContainsKey("blue_output_signal"))
            behavior["blue_output_signal"] = new JsonObject { ["type"] = "virtual", ["name"] = "signal-blue" };
        else if (type == "rail-signal") behavior.Remove("blue_output_signal");
    }

    /// <summary>A vehicle's field, written where the game writes it: in place if it is there, else before its inventory and items.</summary>
    private static void SetVehicleField(JsonObject vehicle, string key, JsonNode value)
    {
        if (vehicle.ContainsKey(key))
        {
            vehicle[key] = value;
            return;
        }
        int at = vehicle.Count;
        foreach (var later in new[] { "color", "inventory", "artillery_auto_targeting", "items" })
            if (later != key && vehicle.IndexOf(later) is >= 0 and var i && i < at) at = i;
        vehicle.Insert(at, key, value);
    }

    // ---- Kinds ----

    private static bool IsCrafter(string type) => type is "assembling-machine" or "rocket-silo";

    private static bool IsContainer(string type) => type is "container" or "logistic-container";

    /// <summary>The kinds whose own settings paste between them; null for a building that keeps its settings to itself.</summary>
    private static string? Group(EntityInfo info) => info.Type switch
    {
        "inserter" => "inserter",
        "transport-belt" => "belt",
        "splitter" => "splitter",
        "assembling-machine" => "assembling-machine", // its recipe is pasted above; its circuit settings here
        "mining-drill" or "pump" or "offshore-pump" or "roboport" or "power-switch" or "accumulator"
            or "constant-combinator" or "arithmetic-combinator" or "decider-combinator" or "selector-combinator"
            or "programmable-speaker" or "display-panel" or "lamp" or "train-stop" or "artillery-turret" or "rocket-silo" => info.Type,
        "storage-tank" or "pipe" or "pipe-to-ground" or "infinity-pipe" => "fluid",
        "rail-signal" or "rail-chain-signal" => "signal", // between and within the two kinds (m5-plan C8 item 15)
        "ammo-turret" or "electric-turret" or "fluid-turret" or "turret" => "turret",
        _ => null,
    };

    /// <summary>A kind's own fields, besides <c>control_behavior</c>.</summary>
    private static IEnumerable<string> OwnFields(string group, JsonObject target) => group switch
    {
        "inserter" => ["filters", "use_filters", "filter_mode", "spoil_priority", "override_stack_size"],
        "splitter" => ["input_priority", "output_priority", "filter"],
        "power-switch" => ["switch_state"],
        "constant-combinator" or "arithmetic-combinator" or "decider-combinator" or "selector-combinator" => ["player_description"],
        "programmable-speaker" => ["parameters", "alert_parameters"],
        // A panel showing messages keeps its own text and icon.
        "display-panel" => target["control_behavior"]?["parameters"] is JsonArray { Count: > 0 }
            ? ["always_show", "show_in_chart"]
            : ["text", "icon", "always_show", "show_in_chart"],
        "lamp" => ["color", "always_on"],
        "train-stop" => ["station", "manual_trains_limit", "color"],
        "turret" => ["priority-list", "ignore-unprioritised"],
        "signal" => [],
        "artillery-turret" => ["artillery_auto_targeting"],
        "rocket-silo" => ["launch_to_orbit_automatically"],
        _ => [],
    };

    /// <summary>Whether a building's circuit panel has an enable condition (the API's generic on/off behaviours, and the requester chest).</summary>
    private static bool HasEnable(EntityInfo info) => info.Type switch
    {
        "inserter" or "transport-belt" or "lamp" or "train-stop" or "power-switch" or "mining-drill" or "pump" or "offshore-pump"
            or "assembling-machine" or "furnace" or "agricultural-tower" or "asteroid-collector" or "boiler" or "loader" or "loader-1x1"
            or "ammo-turret" or "electric-turret" or "fluid-turret" or "turret" or "artillery-turret" => true,
        "logistic-container" => info.Logistic?.Mode == "requester",
        _ => false,
    };

    /// <summary>The enable flag of a building's circuit settings: a power switch, which has none, gives false.</summary>
    private static bool EnableOf(JsonObject behavior, EntityInfo info) =>
        info.Type != "power-switch" && behavior[info.Logistic?.Mode == "requester" ? "circuit_condition_enabled" : "circuit_enabled"] is JsonValue v
        && v.TryGetValue(out bool on) && on;

    /// <summary>Writes the enable flag as the game exports it: a requester writes it always, the rest only when on.</summary>
    private static void SetEnable(JsonObject behavior, EntityInfo info, bool on)
    {
        if (info.Logistic?.Mode == "requester") behavior["circuit_condition_enabled"] = on;
        else if (on) behavior["circuit_enabled"] = true;
        else behavior.Remove("circuit_enabled");
    }

    // ---- Recipes as requests ----

    /// <summary>The recipe a crafting machine pastes as requests and filters: its own, or a silo's fixed one.</summary>
    private static RecipeInfo? SourceRecipe(JsonObject source, EntityInfo from, MachineSettings settings) =>
        (Str(source, "recipe") ?? from.Machine?.FixedRecipe) is { } name ? settings.Recipe(name) : null;

    /// <summary>
    /// The requests a crafting machine pastes (§2.3): each item ingredient, amount × multiplier × the source's speed ÷ the recipe's
    /// time, rounded down, and at least the amount. No recipe: one empty section.
    /// </summary>
    private static JsonObject RecipeRequests(JsonObject source, EntityInfo from, RecipeInfo? recipe, MachineSettings settings, string planet)
    {
        if (recipe is null) return EmptySections();
        double speed = CraftingSpeed(source, from, settings);
        var filters = new JsonArray();
        var ingredients = recipe.Ingredients ?? [];
        for (int i = 0; i < ingredients.Count; i++)
        {
            if (ingredients[i].Type != "item") continue;
            double amount = i < recipe.Amounts.Count ? recipe.Amounts[i] : 1;
            double count = Math.Max(Math.Floor(amount * recipe.PasteMultiplier * speed / recipe.Energy), amount);
            filters.Add(new JsonObject
            {
                ["index"] = filters.Count + 1,
                ["name"] = ingredients[i].Name,
                ["quality"] = "normal",
                ["comparator"] = "=",
                ["count"] = (long)count,
                ["import_from"] = planet,
            });
        }
        var section = new JsonObject { ["index"] = 1 };
        if (filters.Count > 0) section["filters"] = filters;
        return new JsonObject { ["sections"] = new JsonArray(section) };
    }

    /// <summary>A machine's crafting speed: its prototype's, at its quality, with its modules' speed (each at its own quality).</summary>
    public static double CraftingSpeed(JsonObject entity, EntityInfo info, MachineSettings settings)
    {
        string quality = Str(entity, "quality") ?? "normal";
        double speed = info.Machine?.CraftingSpeed ?? 1;
        double multiplier = info.Machine?.SpeedByQuality is { } own && own.TryGetValue(quality, out var m) ? m
            : settings.Quality(quality)?.CraftingSpeed ?? 1;
        double bonus = 0;
        foreach (var (name, moduleQuality) in Modules(entity, AltIcons.ModuleInventory(info.Type)))
            if (settings.Module(name)?.Effects.TryGetValue("speed", out var s) == true)
                bonus += s > 0 ? s * (settings.Quality(moduleQuality)?.ModuleSpeed ?? 1) : s;
        return speed * multiplier * (1 + Math.Max(bonus, -0.8));
    }

    /// <summary>The modules in a building's module inventory, one entry a module, from its <c>items</c>.</summary>
    private static IEnumerable<(string Name, string Quality)> Modules(JsonObject entity, int inventory)
    {
        if (entity["items"] is not JsonArray items) yield break;
        foreach (var request in items.OfType<JsonObject>())
        {
            string? name = Str(request["id"] as JsonObject, "name");
            string quality = Str(request["id"] as JsonObject, "quality") ?? "normal";
            if (name is null || request["items"]?["in_inventory"] is not JsonArray slots) continue;
            foreach (var slot in slots.OfType<JsonObject>())
                if (slot["inventory"] is JsonValue v && v.TryGetValue(out int inv) && inv == inventory) yield return (name, quality);
        }
    }

    private static JsonObject EmptySections() => new() { ["sections"] = new JsonArray(new JsonObject { ["index"] = 1 }) };

    // ---- JSON ----

    private static string? Str(JsonObject? o, string key) => o?[key] is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    /// <summary>Makes the target's field the source's, or takes it away when the source has none.</summary>
    private static void Copy(JsonObject source, JsonObject target, string key)
    {
        if (source[key] is { } value) target[key] = value.DeepClone();
        else target.Remove(key);
    }
}
