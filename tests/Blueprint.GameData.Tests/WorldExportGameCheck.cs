using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>
/// Makes the blueprint for the done check of docs/world-export.md §7: every station, train group, interrupt and
/// logistic group of the last exported save, taken as the windows take them. Runs only when BPD_WORLD_CHECK names the
/// file to write, for tools/world-names-done-check. The result holds the save's names: keep it out of the repo.
/// </summary>
[TestClass]
public sealed class WorldExportGameCheck
{
    [TestMethod]
    public void MakeTheCheck()
    {
        string? file = Environment.GetEnvironmentVariable("BPD_WORLD_CHECK");
        if (file is null) Assert.Inconclusive("Only for tools/world-names-done-check.");
        var world = WorldExport.Choose(new WorldExport(FactorioInstall.DefaultUserDataPath).Saves(), WorldChoice.Last);
        if (world is null) { Assert.Inconclusive("No world export on this machine."); return; }

        var entities = new JsonArray();
        var schedules = new JsonArray();
        JsonObject Add(string name, double x, double y)
        {
            var e = new JsonObject { ["entity_number"] = entities.Count + 1, ["name"] = name, ["position"] = new JsonObject { ["x"] = x, ["y"] = y } };
            entities.Add(e);
            return e;
        }

        int row = 0;
        void Train(JsonObject schedule)
        {
            int y = 1 + 6 * row++;
            for (int x = 1; x < 17; x += 2) Add("straight-rail", x, y)["direction"] = 4;
            var loco = Add("locomotive", 8, y);
            loco["orientation"] = 0.25;
            schedules.Add(new JsonObject { ["locomotives"] = new JsonArray((int)loco["entity_number"]!), ["schedule"] = schedule });
        }
        foreach (string group in world.TrainGroups)
        {
            var mine = new JsonObject();
            ScheduleEdits.JoinGroup([mine], mine, group, world.Schedule(group));
            Train(mine);
        }
        foreach (var interrupt in world.Interrupts.Values)
        {
            var mine = new JsonObject();
            ScheduleEdits.AddRecord(mine, ScheduleEdits.Records, "Cyanotype check");
            ScheduleEdits.AddInterrupt(mine, interrupt);
            Train(mine);
        }

        void Join(JsonObject entity, WorldLogisticGroup group)
        {
            var filters = Requests.JoinFilters([entity], entity, 0, group.Name, group.Filters);
            if (Requests.Sections(entity) is null) Requests.AddSection(entity);
            Requests.SetGroup(entity, 0, group.Name, 1);
            Requests.SetFilters(entity, 0, filters);
        }
        int at = 0;
        foreach (var group in world.LogisticGroups)
        {
            // Two tiles of room each; a roboport needs four, so those go in a column of their own.
            Join(group.Roboport ? Add("roboport", 60, 2 + 5 * at) : Add("requester-chest", 24.5 + 2 * (at % 8), 0.5 + 2 * (at / 8)), group);
            at++;
        }
        if (world.LogisticGroups.FirstOrDefault(g => !g.Roboport && g.Filters.Count > 0) is { } one)
        {
            var combinator = Add("constant-combinator", 44.5, 0.5);
            Requests.CombinatorSections(combinator);
            Join(combinator, one);
        }
        for (int i = 0; i < world.Stations.Count; i++) Add("train-stop", 71 + 4 * (i % 12), 1 + 4 * (i / 12))["station"] = world.Stations[i];

        var holder = new JsonObject
        {
            ["blueprint"] = new JsonObject { ["item"] = "blueprint", ["label"] = "World names check", ["entities"] = entities, ["schedules"] = schedules, ["version"] = 562954250452996 },
        };
        File.WriteAllText(file, BlueprintString.Encode(holder));
    }
}
