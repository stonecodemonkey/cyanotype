using System.Text.Json.Nodes;

namespace Blueprint.Format.Tests;

/// <summary>
/// A hub's route plan (top-level <c>schedules</c>, m4-design-space §4) stays tied to its hub: dropped with it, carried
/// by copy and paste under the new number, kept through fast replace; undo puts everything back as it was.
/// </summary>
[TestClass]
public sealed class ScheduleTests
{
    /// <summary>The user's platforms that carry a plan.</summary>
    private static IEnumerable<Blueprint> Planned()
    {
        var file = BlueprintFile.Decode(File.ReadAllText(Path.Combine(RoundTripTests.SamplesFolder(), "starships.txt")));
        return file.Blueprints.Select(b => b.Blueprint).Where(b => b.Json["schedules"] is JsonArray);
    }

    private static BlueprintEntity Hub(Blueprint bp) => bp.Entities.First(e => e.Name == "space-platform-hub");

    private static int[] Locomotives(JsonNode? schedules) =>
        ((JsonArray)schedules!).SelectMany(s => ((JsonArray)s!["locomotives"]!).Select(n => n!.GetValue<int>())).ToArray();

    [TestMethod]
    public void TheUsersBookHasPlansTiedToItsHubs()
    {
        var planned = Planned().ToList();
        Assert.IsNotEmpty(planned);
        foreach (var bp in planned) CollectionAssert.AreEqual(new[] { Hub(bp).EntityNumber }, Locomotives(bp.Json["schedules"]));
    }

    [TestMethod]
    public void RemovingTheHubDropsItsPlanAndUndoPutsItBackInPlace()
    {
        var bp = Planned().First();
        string before = bp.Json.ToJsonString();
        var history = new EditHistory(bp);
        history.Apply(new RemoveEntities([Hub(bp)]));
        Assert.IsNull(bp.Json["schedules"]);
        history.Undo();
        Assert.AreEqual(before, bp.Json.ToJsonString());
    }

    [TestMethod]
    public void RemovingOtherBuildingsLeavesThePlan()
    {
        var bp = Planned().First();
        string plan = bp.Json["schedules"]!.ToJsonString();
        new EditHistory(bp).Apply(new RemoveEntities([bp.Entities.First(e => e.Name != "space-platform-hub")]));
        Assert.AreEqual(plan, bp.Json["schedules"]!.ToJsonString());
    }

    [TestMethod]
    public void ACopiedHubCarriesItsPlanUnderItsNewNumber()
    {
        var source = Planned().First();
        var held = HeldBlueprint.Copy(source, [Hub(source)], []);
        Assert.HasCount(1, held.Schedules);

        // Pasted into another blueprint: the hub takes the next number there, and the plan follows it.
        var target = new Blueprint((JsonObject)JsonNode.Parse("""{"entities":[{"entity_number":1,"name":"iron-chest","position":{"x":20.5,"y":20.5}}],"item":"blueprint","version":1}""")!);
        var history = new EditHistory(target);
        history.Apply(new AddEntities(target, held.Fragment));
        CollectionAssert.AreEqual(new[] { 2 }, Locomotives(target.Json["schedules"]));
        CollectionAssert.AreEqual(new[] { "entities", "schedules", "item", "version" }, target.Json.Select(p => p.Key).ToArray());
        Assert.AreEqual(source.Json["schedules"]![0]!["schedule"]!.ToJsonString(), target.Json["schedules"]![0]!["schedule"]!.ToJsonString());
        history.Undo();
        Assert.IsNull(target.Json["schedules"]);

        // As a string for the game: numbered from 1, as the game's own copy writes it (m4-design-space §6 B1).
        var encoded = BlueprintString.Decode(held.Encode())["blueprint"]!;
        CollectionAssert.AreEqual(new[] { 1 }, Locomotives(encoded["schedules"]));
    }

    [TestMethod]
    public void CopyingWithoutTheHubLeavesThePlanBehind()
    {
        var source = Planned().First();
        var held = HeldBlueprint.Copy(source, source.Entities.Where(e => e.Name != "space-platform-hub").Take(3), []);
        Assert.IsEmpty(held.Schedules);
    }

    [TestMethod]
    public void FastReplaceKeepsThePlanUnderTheNewNumber()
    {
        var bp = Planned().First();
        var hub = Hub(bp);
        string before = bp.Json.ToJsonString();
        var add = new AddEntities(bp, new Fragment([(JsonObject)hub.Json.DeepClone()], []));
        int number = new BlueprintEntity(add.Added[0]).EntityNumber;
        var history = new EditHistory(bp);
        history.Apply(new CombinedEdit("replace", new RenumberSchedules(hub.EntityNumber, number), new RemoveEntities([hub]), add));
        CollectionAssert.AreEqual(new[] { number }, Locomotives(bp.Json["schedules"]));
        history.Undo();
        Assert.AreEqual(before, bp.Json.ToJsonString());
    }
}
