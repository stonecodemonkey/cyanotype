using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>
/// Makes the designer's side of the upgrade planner module check (docs/upgrade-modules.md §8 step 4): a blueprint of
/// machines, beacons and underground pairs, a planner made with the window's writers, and the blueprint after the
/// designer's box (<see cref="UpgradeBox"/>) over each region in turn. Runs only when BPD_PLANNER_CHECK names the
/// data.lua to write for tools/planner-modules-check; the designer's result goes beside it as .txt, its original as
/// .original.txt.
/// </summary>
[TestClass]
public sealed class UpgradeModulesGameCheck
{
    private const string S1 = "speed-module", S2 = "speed-module-2", S3 = "speed-module-3",
        E1 = "efficiency-module", E2 = "efficiency-module-2", P1 = "productivity-module";

    /// <summary>A region: its name and box, relative to the iron chest's centre, and what it asks (§8.4).</summary>
    private sealed record Region(string Name, double Left, double Top, double Right, double Bottom);

    [TestMethod]
    public void MakeTheCheck()
    {
        string? file = Environment.GetEnvironmentVariable("BPD_PLANNER_CHECK");
        if (file is null) Assert.Inconclusive("Only for tools/planner-modules-check.");
        if (Prototypes.DefaultDumpPath is not { } dump) { Assert.Inconclusive("No prototype dump."); return; }
        var protos = Prototypes.Load(dump);
        int Level(string q) => protos.Settings.Quality(q)?.Level ?? 0;

        // ---- The blueprint: one row per region, the iron chest at (0.5, 0.5) as the anchor ----
        var entities = new JsonArray();
        var regions = new List<Region>();
        int number = 0;
        BlueprintEntity Add(string name, double x, double y, string? quality = null, Action<JsonObject>? more = null)
        {
            var json = new JsonObject { ["entity_number"] = ++number, ["name"] = name, ["position"] = new JsonObject { ["x"] = x, ["y"] = y } };
            more?.Invoke(json);
            var e = new BlueprintEntity(json);
            if (quality is not null) e.Quality = quality;
            entities.Add(json);
            return e;
        }
        void Modules(BlueprintEntity e, params string?[] slots)
        {
            int inventory = AltIcons.ModuleInventory(protos.Find(e.Name)!.Type);
            for (int k = 0; k < slots.Length; k++)
                if (slots[k] is { } s)
                {
                    var p = s.Split(':');
                    e.SetSlot(inventory, k, p[0], p.Length > 1 ? p[1] : null);
                }
            UpgradeEntities.SortItems(e.Json, protos.Settings.MenuKey, q => protos.Settings.Quality(q)?.Level);
        }
        BlueprintEntity Machine(string name, double x, double y, string? quality, params string?[] slots)
        {
            var e = Add(name, x, y, quality, j => { j["recipe"] = "iron-gear-wheel"; j["recipe_quality"] = "normal"; });
            Modules(e, slots);
            return e;
        }
        void Underground(string name, double x, double y, bool exit, string? quality = null) =>
            Add(name, x, y, quality, j => { j["direction"] = 4; j["type"] = exit ? "output" : "input"; });
        // A machine's region: its 3×3 box with a margin.
        Region Around(string name, double x, double y, double half = 1.5) => new(name, x - half - 0.3, y - half - 0.3, x + half + 0.3, y + half + 0.3);
        // A tile's region: inside the tile only.
        Region Tile(string name, double x, double y) => new(name, x - 0.4, y - 0.4, x + 0.4, y + 0.4);

        Add("iron-chest", 0.5, 0.5);
        // R1, H: a rare AM2 re-moduled by AM2 → AM2 rare with Module slots.
        Machine("assembling-machine-2", 4.5, 4.5, "rare", S1, S1);
        regions.Add(Around("remodule", 4.5, 4.5));
        // R2, AC: a normal AM2 → AM3, with speed 1 → speed 2 filtered to a normal AM2 (the building before).
        Machine("assembling-machine-2", 10.5, 4.5, null, S1, S1);
        regions.Add(Around("filter-before", 10.5, 4.5));
        // R3, AH: an uncommon AM3 → AM2 (no To quality: normal), four modules, two kept.
        Machine("assembling-machine-3", 16.5, 4.5, "uncommon", S1 + ":rare", E1, P1, S2 + ":epic");
        regions.Add(Around("fewer-slots", 16.5, 4.5));
        // R4, T/AD/AK: mixed qualities under a limit to an uncommon To, and an empty slot filled.
        Machine("assembling-machine-3", 22.5, 4.5, null, S1 + ":rare", S1, S1 + ":legendary", null);
        regions.Add(Around("limit-and-fill", 22.5, 4.5));
        // R5, X/M: a beacon, efficiency 1 → rare efficiency 2, limit 1, filtered to the beacon.
        Modules(Add("beacon", 28.5, 4.5), E1, E1);
        regions.Add(Around("beacon", 28.5, 4.5));
        // R6, AJ: speed 2 out of a normal AM3 (Empty module slot as a To, filtered to a normal AM3).
        Machine("assembling-machine-3", 34.5, 4.5, null, S2, E2, S2, E2);
        regions.Add(Around("take-out", 34.5, 4.5));
        // R7, O and a weave: a basic pair with a fast pair inside it, the box over the basic entrance.
        Underground("underground-belt", 0.5, 10.5, exit: false);
        Underground("fast-underground-belt", 1.5, 10.5, exit: false);
        Underground("fast-underground-belt", 3.5, 10.5, exit: true);
        Underground("underground-belt", 5.5, 10.5, exit: true);
        regions.Add(Tile("weave", 0.5, 10.5));
        // R8, AG: a normal fast entrance and a rare fast exit, normal "=" fast → express, the box over the entrance.
        Underground("fast-underground-belt", 10.5, 10.5, exit: false);
        Underground("fast-underground-belt", 13.5, 10.5, exit: true, quality: "rare");
        regions.Add(Tile("mixed-pair", 10.5, 10.5));
        // R9, AI: an express pair 7 apart downgraded to basic (reach 5), the box over the exit.
        Underground("express-underground-belt", 18.5, 10.5, exit: false);
        Underground("express-underground-belt", 25.5, 10.5, exit: true);
        regions.Add(Tile("long-pair", 25.5, 10.5));
        // R10, AC again: AM2 → AM3 with efficiency 1 → 3 filtered to AM3 at any quality (the building after).
        Machine("assembling-machine-2", 4.5, 16.5, null, E1, E1);
        regions.Add(Around("any-filter-after", 4.5, 16.5));
        // R11: AM2 → AM3 with quality 1 → 2 filtered to AM2 at any quality (the building before).
        Machine("assembling-machine-2", 10.5, 16.5, null, "quality-module", "quality-module");
        regions.Add(Around("any-filter-before", 10.5, 16.5));
        // R12: a basic pair around a turbo pair no mapper takes, the box over the basic entrance.
        Underground("underground-belt", 0.5, 22.5, exit: false);
        Underground("turbo-underground-belt", 1.5, 22.5, exit: false);
        Underground("turbo-underground-belt", 3.5, 22.5, exit: true);
        Underground("underground-belt", 5.5, 22.5, exit: true);
        regions.Add(Tile("weave-untaken", 0.5, 22.5));
        // The probe's BA to BF, each with its own planner (built below): one factor at a time from region 2.
        string[] bCases = ["BA-r2", "BB-from-any", "BC-filter-any", "BD-efficiency", "BE-r2-plus-any", "BF-r10"];
        string?[][] bModules = [[S1, S1], [S1, S1], [S1, S1], [E1, E1], [S1, E1], [E1, E1]];
        for (int k = 0; k < bCases.Length; k++)
        {
            Machine("assembling-machine-2", 4.5 + 6 * k, 28.5, null, bModules[k]);
            regions.Add(Around(bCases[k], 4.5 + 6 * k, 28.5));
        }
        // BA's variants, one change each: the building pair at index 1; an unrelated pair 0 without, then with, Module
        // slots; no filter on the speed pair.
        string[] gCases = ["BG-index-1", "BH-pair0-plain", "BI-pair0-slots", "BJ-speed-unfiltered"];
        for (int k = 0; k < gCases.Length; k++)
        {
            Machine("assembling-machine-2", 4.5 + 6 * k, 34.5, null, S1, S1);
            regions.Add(Around(gCases[k], 4.5 + 6 * k, 34.5));
        }

        var blueprint = new JsonObject
        {
            ["item"] = "blueprint", ["label"] = "planner modules check", ["entities"] = entities, ["version"] = Format.Blueprint.DefaultVersion,
        };
        string original = BlueprintString.Encode(new JsonObject { ["blueprint"] = blueprint.DeepClone() });

        // ---- The planner, through the window's writers ----
        var planner = new JsonObject { ["settings"] = null, ["item"] = "upgrade-planner", ["label"] = "Module check", ["version"] = Format.Blueprint.DefaultVersion };
        void Pair(int index, string type, string from, string? fromQuality, string to, string? toQuality)
        {
            UpgradeSettings.SetSide(planner, index, "from", type, from, fromQuality);
            UpgradeSettings.SetSide(planner, index, "to", type, to, toQuality);
        }
        Pair(0, "entity", "assembling-machine-2", "rare", "assembling-machine-2", "rare");
        UpgradeSettings.SetModuleSlots(planner, 0, [(E1, null), (S2, "uncommon")]);
        Pair(1, "entity", "assembling-machine-2", "normal", "assembling-machine-3", null);
        Pair(2, "entity", "assembling-machine-3", "uncommon", "assembling-machine-2", null);
        Pair(3, "item", S1, null, S3, "uncommon");
        UpgradeSettings.SetModuleLimit(planner, 3, 2);
        UpgradeSettings.SetModuleFilter(planner, 3, ItemFilter.Of("assembling-machine-3", "normal", "="));
        Pair(4, "item", UpgradeSettings.EmptyModuleSlot, null, P1, null);
        UpgradeSettings.SetModuleLimit(planner, 4, 1);
        UpgradeSettings.SetModuleFilter(planner, 4, ItemFilter.Of("assembling-machine-3", "normal", "="));
        Pair(5, "item", S1, null, S2, null);
        UpgradeSettings.SetModuleFilter(planner, 5, ItemFilter.Of("assembling-machine-2", "normal", "="));
        Pair(6, "item", E1, null, E2, "rare");
        UpgradeSettings.SetModuleLimit(planner, 6, 1);
        UpgradeSettings.SetModuleFilter(planner, 6, ItemFilter.Of("beacon", null));
        Pair(7, "item", S2, null, UpgradeSettings.EmptyModuleSlot, null);
        UpgradeSettings.SetModuleFilter(planner, 7, ItemFilter.Of("assembling-machine-3", "normal", "="));
        Pair(8, "entity", "underground-belt", null, "fast-underground-belt", null);
        Pair(9, "entity", "fast-underground-belt", "normal", "express-underground-belt", null);
        Pair(10, "entity", "express-underground-belt", null, "underground-belt", null);
        Pair(11, "item", E1, null, "efficiency-module-3", null);
        UpgradeSettings.SetModuleFilter(planner, 11, ItemFilter.Of("assembling-machine-3", null));
        Pair(12, "item", "quality-module", null, "quality-module-2", null);
        UpgradeSettings.SetModuleFilter(planner, 12, ItemFilter.Of("assembling-machine-2", null));
        string plannerString = BlueprintString.Encode(new JsonObject { ["upgrade_planner"] = planner });

        // The B cases' planners, as the probe made them.
        var own = new Dictionary<string, JsonObject>();
        JsonObject Fresh() => new() { ["settings"] = null, ["item"] = "upgrade-planner", ["version"] = Format.Blueprint.DefaultVersion };
        void Building(JsonObject p, int i, string? fromQuality)
        {
            UpgradeSettings.SetSide(p, i, "from", "entity", "assembling-machine-2", fromQuality);
            UpgradeSettings.SetSide(p, i, "to", "entity", "assembling-machine-3", null);
        }
        void ModulePair(JsonObject p, int i, string from, string to, string? toQuality, int? limit, ItemFilter? filter)
        {
            UpgradeSettings.SetSide(p, i, "from", "item", from, null);
            UpgradeSettings.SetSide(p, i, "to", "item", to, toQuality);
            UpgradeSettings.SetModuleLimit(p, i, limit);
            UpgradeSettings.SetModuleFilter(p, i, filter);
        }
        var am3Normal = ItemFilter.Of("assembling-machine-3", "normal", "=");
        var am3Any = ItemFilter.Of("assembling-machine-3", null);
        void S(JsonObject p, int i, ItemFilter? f) => ModulePair(p, i, S1, S3, "uncommon", 2, f);
        void F(JsonObject p, int i) => ModulePair(p, i, UpgradeSettings.EmptyModuleSlot, P1, null, 1, am3Normal);
        void Ea(JsonObject p, int i) => ModulePair(p, i, E1, "efficiency-module-3", null, null, am3Any);
        var ba = Fresh(); Building(ba, 0, "normal"); S(ba, 1, am3Normal); F(ba, 2); own["BA-r2"] = ba;
        var bb = Fresh(); Building(bb, 0, null); S(bb, 1, am3Normal); F(bb, 2); own["BB-from-any"] = bb;
        var bc = Fresh(); Building(bc, 0, "normal"); S(bc, 1, am3Any); F(bc, 2); own["BC-filter-any"] = bc;
        var bd = Fresh(); Building(bd, 0, "normal"); ModulePair(bd, 1, E1, "efficiency-module-3", "uncommon", 2, am3Normal); F(bd, 2); own["BD-efficiency"] = bd;
        var be = Fresh(); Building(be, 0, "normal"); S(be, 1, am3Normal); F(be, 2); Ea(be, 3); own["BE-r2-plus-any"] = be;
        var bf = Fresh(); Building(bf, 0, "normal"); F(bf, 1); ModulePair(bf, 2, E1, E2, "rare", 1, ItemFilter.Of("beacon", null)); Ea(bf, 3); own["BF-r10"] = bf;
        void RarePair(JsonObject p, bool slots)
        {
            UpgradeSettings.SetSide(p, 0, "from", "entity", "assembling-machine-2", "rare");
            UpgradeSettings.SetSide(p, 0, "to", "entity", "assembling-machine-2", "rare");
            if (slots) UpgradeSettings.SetModuleSlots(p, 0, [(E1, null), (S2, "uncommon")]);
        }
        var bg = Fresh(); Building(bg, 1, "normal"); S(bg, 2, am3Normal); F(bg, 3); own["BG-index-1"] = bg;
        var bh = Fresh(); RarePair(bh, false); Building(bh, 1, "normal"); S(bh, 2, am3Normal); F(bh, 3); own["BH-pair0-plain"] = bh;
        var bi = Fresh(); RarePair(bi, true); Building(bi, 1, "normal"); S(bi, 2, am3Normal); F(bi, 3); own["BI-pair0-slots"] = bi;
        var bj = Fresh(); Building(bj, 0, "normal"); S(bj, 1, null); F(bj, 2); own["BJ-speed-unfiltered"] = bj;

        // ---- The designer's box over each region in turn ----
        var file2 = new BlueprintFile(new JsonObject { ["blueprint"] = blueprint });
        var bp = file2.Blueprints[0].Blueprint;
        var settings = UpgradeSettings.Read(planner);
        var history = new EditHistory(bp);
        var log = new StringBuilder();
        foreach (var r in regions)
        {
            var inBox = bp.Entities.Where(e => e.X > r.Left && e.X < r.Right && e.Y > r.Top && e.Y < r.Bottom).ToList();
            var changes = UpgradeBox.Choose(bp, inBox, own.TryGetValue(r.Name, out var ownPlanner) ? UpgradeSettings.Read(ownPlanner) : settings, protos, down: false);
            log.AppendLine($"-- {r.Name}: {string.Join("; ", changes.Select(c => $"{c.Entity.Name}@{c.Entity.X},{c.Entity.Y} -> {c.Name} {c.Quality}"))}");
            if (changes.Count > 0)
                history.Apply(new UpgradeEntities(r.Name, changes, protos.Settings.MenuKey, q => protos.Settings.Quality(q)?.Level));
        }
        string designer = BlueprintString.Encode(file2.Root);

        static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        var lua = new StringBuilder();
        lua.Append($"return {{\n  original = [==[{original}]==],\n  planner = [==[{plannerString}]==],\n  regions = {{\n");
        foreach (var r in regions)
        {
            string ownString = own.TryGetValue(r.Name, out var o) ? $", planner = [==[{BlueprintString.Encode(new JsonObject { ["upgrade_planner"] = o })}]==]" : "";
            lua.Append($"    {{ name = \"{r.Name}\", area = {{ {{ {N(r.Left)}, {N(r.Top)} }}, {{ {N(r.Right)}, {N(r.Bottom)} }} }}{ownString} }},\n");
        }
        lua.Append("  },\n}\n");
        File.WriteAllText(file, lua.ToString());
        File.WriteAllText(Path.ChangeExtension(file, ".txt"), designer);
        File.WriteAllText(Path.ChangeExtension(file, ".original.txt"), original);
        File.WriteAllText(Path.ChangeExtension(file, ".log.txt"), log.ToString());
    }
}
