using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.Format.Tests;

/// <summary>The schedule editor's edits (docs/m5-schedules.md §3.1, §6 to §9), checked against the game's export run E1.</summary>
[TestClass]
public sealed class ScheduleEditsTests
{
    private const string ProbeE = @"C:\Users\stone\AppData\Roaming\Factorio\script-output\bpd-m5-probe-e\results.txt";

    private static Blueprint Make(string schedules = "") =>
        new(JsonNode.Parse("""{"item":"blueprint","entities":[{"entity_number":1,"name":"locomotive","position":{"x":0,"y":0}}]"""
            + (schedules.Length > 0 ? ",\"schedules\":" + schedules : "") + ""","version":1}""")!.AsObject());

    private static string Json(JsonNode? node) => node?.ToJsonString() ?? "null";

    private static void Apply(Blueprint bp, ScheduleDraft draft) => new SetSchedules("test", draft.Finish()).Do(bp);

    [TestMethod]
    public void AFirstEditMakesTheEntryAfterTheEntities()
    {
        var bp = Make();
        var draft = new ScheduleDraft(bp.Json, [3, 1]);
        Assert.IsNull(draft.Schedule);
        ScheduleEdits.AddRecord(draft.Edit(), ScheduleEdits.Records, "Iron");
        var edit = new SetSchedules("test", draft.Finish());
        string before = Json(bp.Json);
        edit.Do(bp);
        Assert.AreEqual("""[{"locomotives":[1,3],"schedule":{"records":[{"station":"Iron"}]}}]""", Json(bp.Json["schedules"]));
        Assert.AreEqual(bp.Json.IndexOf("entities") + 1, bp.Json.IndexOf("schedules"));
        edit.Undo(bp);
        Assert.AreEqual(before, Json(bp.Json));
    }

    [TestMethod]
    public void TheShownEntryIsThatOfTheLowestNumberedLocomotiveWithOne()
    {
        var bp = Make("""[{"locomotives":[7],"schedule":{"records":[{"station":"B"}]}},{"locomotives":[2],"schedule":{"records":[{"station":"A"}]}}]""");
        var draft = new ScheduleDraft(bp.Json, [7, 2]);
        Assert.AreEqual("A", draft.Schedule!["records"]![0]!["station"]!.GetValue<string>());
    }

    [TestMethod]
    public void AnEntrySpanningTwoTrainsIsSplitOnTheFirstEdit()
    {
        // A split train exports as one entry for both halves (m5-plan §5, B7 7c): editing one half gives it its own.
        var bp = Make("""[{"locomotives":[1,5],"schedule":{"records":[{"station":"A"}]}}]""");
        var draft = new ScheduleDraft(bp.Json, [1]);
        ScheduleEdits.AddRecord(draft.Edit(), ScheduleEdits.Records, "B");
        Apply(bp, draft);
        Assert.AreEqual("""[{"locomotives":[5],"schedule":{"records":[{"station":"A"}]}},{"locomotives":[1],"schedule":{"records":[{"station":"A"},{"station":"B"}]}}]""",
            Json(bp.Json["schedules"]));
    }

    [TestMethod]
    public void ATrainSpreadOverEntriesIsGatheredIntoTheShownOne()
    {
        var bp = Make("""[{"locomotives":[1],"schedule":{"records":[{"station":"A"}]}},{"locomotives":[2],"schedule":{"records":[{"station":"Z"}]}}]""");
        var draft = new ScheduleDraft(bp.Json, [1, 2]);
        ScheduleEdits.AddRecord(draft.Edit(), ScheduleEdits.Records, "B");
        Apply(bp, draft);
        Assert.AreEqual("""[{"locomotives":[1,2],"schedule":{"records":[{"station":"A"},{"station":"B"}]}}]""", Json(bp.Json["schedules"]));
    }

    [TestMethod]
    public void NewConditionsCarryTheGamesDefaults()
    {
        // E1: add_wait_condition writes the type and "and", plus 30 s, 5 s and 1000 damage; nothing else.
        Assert.AreEqual("""{"type":"time","compare_type":"and","ticks":1800}""", Json(ScheduleEdits.NewCondition("time")));
        Assert.AreEqual("""{"type":"inactivity","compare_type":"and","ticks":300}""", Json(ScheduleEdits.NewCondition("inactivity")));
        Assert.AreEqual("""{"type":"damage_taken","compare_type":"and","damage":1000}""", Json(ScheduleEdits.NewCondition("damage_taken")));
        Assert.AreEqual("""{"type":"item_count","compare_type":"and"}""", Json(ScheduleEdits.NewCondition("item_count")));
    }

    [TestMethod]
    public void KeysGoWhereTheGameWritesThem()
    {
        var record = JsonNode.Parse("""{"station":"nauvis"}""")!.AsObject();
        ScheduleEdits.SetUnloading(record, false);
        var c = ScheduleEdits.AddCondition(record, ScheduleEdits.WaitConditions, "circuit");
        ScheduleEdits.ToggleCompare(c);
        Assert.AreEqual("""{"station":"nauvis","wait_conditions":[{"type":"circuit","compare_type":"or"}],"allows_unloading":false}""", Json(record));
        ScheduleEdits.SetUnloading(record, true);
        ScheduleEdits.RemoveAt(record, ScheduleEdits.WaitConditions, 0);
        Assert.AreEqual("""{"station":"nauvis"}""", Json(record));

        var schedule = JsonNode.Parse("""{"interrupts":[{"name":"I","inside_interrupt":false}]}""")!.AsObject();
        ScheduleEdits.SetGroup(schedule, "G");
        ScheduleEdits.AddRecord(schedule, ScheduleEdits.Records, "A");
        Assert.AreEqual("""{"records":[{"station":"A"}],"group":"G","interrupts":[{"name":"I","inside_interrupt":false}]}""", Json(schedule));

        var interrupt = ScheduleEdits.NewInterrupt("Refuel");
        ScheduleEdits.AddRecord(interrupt, ScheduleEdits.Targets, "Fuel");
        ScheduleEdits.AddCondition(interrupt, ScheduleEdits.Conditions, "full");
        Assert.AreEqual("""{"name":"Refuel","conditions":[{"type":"full","compare_type":"and"}],"targets":[{"station":"Fuel"}],"inside_interrupt":false}""", Json(interrupt));

        var planet = ScheduleEdits.NewCondition("any_planet_import_zero");
        ScheduleEdits.SetPlanet(planet, "gleba");
        Assert.AreEqual("""{"type":"any_planet_import_zero","compare_type":"and","planet":{"name":"gleba"}}""", Json(planet));
    }

    [TestMethod]
    public void AScheduleEmptiedOfEverythingLeavesNoEntry()
    {
        var bp = Make("""[{"locomotives":[1],"schedule":{"records":[{"station":"A"}]}}]""");
        var draft = new ScheduleDraft(bp.Json, [1]);
        ScheduleEdits.RemoveAt(draft.Edit(), ScheduleEdits.Records, 0);
        Apply(bp, draft);
        Assert.IsNull(bp.Json["schedules"]);

        // A group alone keeps its entry (E1: {"group": "Lonely group"}).
        bp = Make("""[{"locomotives":[1],"schedule":{"records":[{"station":"A"}],"group":"Lonely group"}}]""");
        draft = new ScheduleDraft(bp.Json, [1]);
        ScheduleEdits.RemoveAt(draft.Edit(), ScheduleEdits.Records, 0);
        Apply(bp, draft);
        Assert.AreEqual("""[{"locomotives":[1],"schedule":{"group":"Lonely group"}}]""", Json(bp.Json["schedules"]));
    }

    [TestMethod]
    public void AGroupSharesEditsButEachKeepsItsTemporaryRecords()
    {
        var bp = Make("""
            [{"locomotives":[1],"schedule":{"records":[{"station":"A"},{"station":"B"}],"group":"G"}},
             {"locomotives":[9],"schedule":{"records":[{"station":"A"},{"station":"T","temporary":true},{"station":"B"}],"group":"G"}},
             {"locomotives":[4],"schedule":{"records":[{"station":"X"}],"group":"H"}}]
            """);
        var draft = new ScheduleDraft(bp.Json, [1]);
        ScheduleEdits.RemoveAt(draft.Edit(), ScheduleEdits.Records, 0);
        ScheduleEdits.AddRecord(draft.Edit(), ScheduleEdits.Records, "C");
        Apply(bp, draft);
        var all = (JsonArray)bp.Json["schedules"]!;
        Assert.AreEqual("""{"records":[{"station":"B"},{"station":"C"}],"group":"G"}""", Json(all[0]!["schedule"]));
        Assert.AreEqual("""{"records":[{"station":"B"},{"station":"T","temporary":true},{"station":"C"}],"group":"G"}""", Json(all[1]!["schedule"]));
        Assert.AreEqual("""{"records":[{"station":"X"}],"group":"H"}""", Json(all[2]!["schedule"]));
    }

    [TestMethod]
    public void AnInterruptIsUniqueInAScheduleAndSavedEverywhereByName()
    {
        var a = JsonNode.Parse("""{"interrupts":[{"name":"Refuel","inside_interrupt":false}]}""")!.AsObject();
        var b = JsonNode.Parse("""{"interrupts":[{"name":"Other","inside_interrupt":false},{"name":"Refuel","inside_interrupt":false}]}""")!.AsObject();
        Assert.IsFalse(ScheduleEdits.AddInterrupt(a, ScheduleEdits.NewInterrupt("Refuel")));
        var saved = ScheduleEdits.NewInterrupt("Refuel 2");
        ScheduleEdits.SetInsideInterrupt(saved, true);
        ScheduleEdits.SaveInterrupt([a, b], "Refuel", saved);
        Assert.AreEqual("""{"interrupts":[{"name":"Refuel 2","inside_interrupt":true}]}""", Json(a));
        Assert.AreEqual("""{"interrupts":[{"name":"Other","inside_interrupt":false},{"name":"Refuel 2","inside_interrupt":true}]}""", Json(b));
    }

    [TestMethod]
    public void APasteReplacesTheScheduleWholeOrClearsIt()
    {
        var target = JsonNode.Parse("""{"records":[{"station":"Q"}],"interrupts":[{"name":"Q","inside_interrupt":false}]}""")!.AsObject();
        var source = JsonNode.Parse("""{"records":[{"station":"P"}],"group":"G"}""")!.AsObject();
        ScheduleEdits.Paste(source, target);
        Assert.AreEqual(Json(source), Json(target));
        ScheduleEdits.Paste(null, target);
        Assert.IsTrue(ScheduleEdits.IsEmpty(target));
    }

    [TestMethod]
    public void EditsWriteWhatTheGameExportedForTheSameSchedule()
    {
        // E1's "group" case: built with LuaSchedule, exported by the game. The same schedule made with these edits.
        if (!File.Exists(ProbeE)) Assert.Inconclusive("The stage E export run's results are not on this machine.");
        string line = File.ReadLines(ProbeE).First(l => l.StartsWith("BP group "));
        var game = BlueprintFile.Decode(line["BP group ".Length..]).Root["blueprint"]!["schedules"]![0]!["schedule"]!;

        var s = new JsonObject();
        var load = ScheduleEdits.AddRecord(s, ScheduleEdits.Records, "G-load");
        ScheduleEdits.AddCondition(load, ScheduleEdits.WaitConditions, "full");
        var unload = ScheduleEdits.AddRecord(s, ScheduleEdits.Records, "G-unload");
        ScheduleEdits.AddCondition(unload, ScheduleEdits.WaitConditions, "empty");
        var time = ScheduleEdits.AddCondition(unload, ScheduleEdits.WaitConditions, "time");
        ScheduleEdits.ToggleCompare(time);
        ScheduleEdits.SetField(time, "ticks", 600);
        var refuel = ScheduleEdits.NewInterrupt("G-refuel");
        var fuel = ScheduleEdits.AddCondition(refuel, ScheduleEdits.Conditions, "fuel_item_count_any");
        ScheduleEdits.SetField(fuel, "condition", JsonNode.Parse("""{"first_signal":{"name":"coal"},"constant":10,"comparator":"<"}"""));
        var target = ScheduleEdits.AddRecord(refuel, ScheduleEdits.Targets, "G-fuel");
        var wait = ScheduleEdits.AddCondition(target, ScheduleEdits.WaitConditions, "inactivity");
        ScheduleEdits.SetField(wait, "ticks", 120);
        Assert.IsTrue(ScheduleEdits.AddInterrupt(s, refuel));
        ScheduleEdits.SetGroup(s, "Probe group");
        Assert.AreEqual(Json(game), Json(s));
    }

    /// <summary>The stage E check: the game exports Request satisfied's item at normal quality without its quality.</summary>
    [TestMethod]
    public void RequestItemLeavesNormalQualityOut()
    {
        var condition = ScheduleEdits.NewCondition("request_satisfied");
        ScheduleEdits.SetRequestItem(condition, "iron-plate", "normal");
        Assert.AreEqual("""{"name":"iron-plate"}""", condition["condition"]!.ToJsonString());
        ScheduleEdits.SetRequestItem(condition, "iron-plate", "rare");
        Assert.AreEqual("""{"name":"iron-plate","quality":"rare"}""", condition["condition"]!.ToJsonString());
        ScheduleEdits.SetRequestItem(condition, null, null);
        Assert.IsNull(condition["condition"]);
    }

    // ---- Joining a group (§8; docs/world-export.md §2) ----

    private static JsonObject Going(string station, string? group = null)
    {
        var s = new JsonObject();
        ScheduleEdits.AddRecord(s, ScheduleEdits.Records, station);
        ScheduleEdits.SetGroup(s, group);
        return s;
    }

    private static string? FirstStop(JsonObject s) => ScheduleEdits.List(s, ScheduleEdits.Records)[0]["station"]!.GetValue<string>();

    [TestMethod]
    public void JoiningAGroupTakesTheBlueprintsCopyBeforeTheSaves()
    {
        var (mine, other, save) = (Going("Mine"), Going("Other", "Iron"), Going("Save", "Iron"));
        ScheduleEdits.JoinGroup([mine, other], mine, "Iron", save);
        Assert.AreEqual("Other", FirstStop(mine));
        Assert.AreEqual("Iron", ScheduleEdits.Group(mine));
    }

    [TestMethod]
    public void JoiningAGroupOnlyTheSaveHasBringsItsSchedule()
    {
        var mine = Going("Mine", "Copper");
        var temporary = ScheduleEdits.AddRecord(mine, ScheduleEdits.Records, "For now");
        temporary["temporary"] = true;
        var save = Going("Save", "Iron");
        ScheduleEdits.AddInterrupt(save, ScheduleEdits.NewInterrupt("Refuel"));
        ScheduleEdits.JoinGroup([mine], mine, "Iron", save);
        Assert.AreEqual("""{"records":[{"station":"Save"},{"station":"For now","temporary":true}],"group":"Iron","interrupts":[{"name":"Refuel","inside_interrupt":false}]}""",
            mine.ToJsonString());
    }

    [TestMethod]
    public void NamingTheGroupATrainIsInAlreadyChangesNothing()
    {
        // Change train group opens with the group's name in its box, so Enter there must not take the save's schedule.
        var mine = Going("Mine", "Iron");
        ScheduleEdits.JoinGroup([mine], mine, "Iron", Going("Save", "Iron"));
        Assert.AreEqual("Mine", FirstStop(mine));
    }

    [TestMethod]
    public void AGroupNobodyKnowsKeepsTheTrainsOwnStops()
    {
        var mine = Going("Mine");
        ScheduleEdits.JoinGroup([mine], mine, "New");
        Assert.AreEqual("Mine", FirstStop(mine));
        Assert.AreEqual("New", ScheduleEdits.Group(mine));
        ScheduleEdits.JoinGroup([mine], mine, null, Going("Save"));
        Assert.AreEqual("""{"records":[{"station":"Mine"}]}""", mine.ToJsonString());
    }
}
