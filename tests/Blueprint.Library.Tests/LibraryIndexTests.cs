using System.Text.Json.Nodes;
using Blueprint.Format;
using Blueprint.Library;

namespace Blueprint.Library.Tests;

/// <summary>The library index and what is learned from it (docs/mod-support.md §5).</summary>
[TestClass]
public sealed class LibraryIndexTests
{
    private string _root = "";

    [TestInitialize]
    public void Init()
    {
        _root = Path.Combine(Path.GetTempPath(), "bpd-index-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private static string Blueprint(params string[] entities) =>
        BlueprintString.Encode(JsonNode.Parse("{\"blueprint\":{\"item\":\"blueprint\",\"entities\":[" + string.Join(",", entities) + "]}}")!);

    private string Write(string name, string text, DateTime? time = null)
    {
        string path = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        File.SetLastWriteTimeUtc(path, time ?? new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        return path;
    }

    private const string Plain = """{"name":"ratio-combinator"}""";

    private static string Tagged(string tags) => $$"""{"name":"ratio-combinator","tags":{{tags}}}""";

    [TestMethod]
    public void BooksAndBlueprintsAreCounted()
    {
        var book = JsonNode.Parse("""
            {"blueprint_book":{"blueprints":[
              {"index":0,"blueprint":{"entities":[{"name":"a"},{"name":"a","tags":{"x":1}}]}},
              {"index":1,"blueprint_book":{"blueprints":[{"index":0,"blueprint":{"entities":[{"name":"b"}]}}]}}]}}
            """);
        var entry = LibraryIndex.Entry(book, 0);
        Assert.AreEqual(2, entry.Names["a"]);
        Assert.AreEqual(1, entry.Names["b"]);
        Assert.HasCount(1, entry.Tagged);
        Assert.AreEqual("a", entry.Tagged[0].Name);
    }

    [TestMethod]
    public void KindsHowOftenAndValuesAreLearned()
    {
        Write("one.txt", Blueprint(Tagged("""{"src":"-- a\nb","alerts":true,"n":2}"""), Plain));
        Write("two.txt", Blueprint(Tagged("""{"src":"x","n":2.5,"deep":{"k":"v","list":[1,2]}}""")));
        var index = LibraryIndex.Refresh(LibraryIndex.Empty, _root, out _);
        var fields = index.Learn("ratio-combinator").ToDictionary(f => f.Path);

        var src = fields["tags.src"];
        Assert.AreEqual(2, src.Seen);
        Assert.AreEqual(3, src.Of, "three ratio combinators in the library");
        CollectionAssert.AreEquivalent(new[] { "multiline", "text" }, src.Kinds.ToArray());

        Assert.AreEqual(1, fields["tags.alerts"].Seen);
        Assert.AreEqual(2, fields["tags.n"].Min);
        Assert.AreEqual(2.5, fields["tags.n"].Max);
        Assert.AreEqual("tags.deep", fields["tags.deep.k"].Parent, "nested objects are walked");
        Assert.IsTrue(fields.ContainsKey("tags.deep.list"));
        Assert.IsFalse(fields.Keys.Any(k => k.StartsWith("tags.deep.list.")), "a list is a field, not looked into");
    }

    [TestMethod]
    public void AWholeNumberNeedsThreeWholeValues()
    {
        Write("a.txt", Blueprint(Tagged("""{"n":5}"""), Tagged("""{"n":5}""")));
        var two = LibraryIndex.Refresh(LibraryIndex.Empty, _root, out _).Learn("ratio-combinator").Single();
        Assert.IsFalse(two.Whole, "seen twice: 5 may still take decimals");

        Write("b.txt", Blueprint(Tagged("""{"n":7}""")));
        var three = LibraryIndex.Refresh(LibraryIndex.Empty, _root, out _).Learn("ratio-combinator").Single();
        Assert.IsTrue(three.Whole);

        Write("c.txt", Blueprint(Tagged("""{"n":1.5}""")));
        Assert.IsFalse(LibraryIndex.Refresh(LibraryIndex.Empty, _root, out _).Learn("ratio-combinator").Single().Whole);
    }

    [TestMethod]
    public void TheMostCommonValueComesFirstAndInFull()
    {
        string longText = new('x', 300);
        Write("a.txt", Blueprint(Tagged($$"""{"s":"{{longText}}"}"""), Tagged($$"""{"s":"{{longText}}"}"""), Tagged("""{"s":"short"}""")));
        var s = LibraryIndex.Refresh(LibraryIndex.Empty, _root, out _).Learn("ratio-combinator").Single();
        Assert.AreEqual(longText, s.Common!.GetValue<string>(), "in full, for Add field");
        Assert.AreEqual(201, s.Values[0].Length, "cut to 200 characters and an ellipsis, for the hint");
        Assert.AreEqual("short", s.Values[1]);
    }

    [TestMethod]
    public void OnlyChangedFilesAreReadAgain()
    {
        string a = Write("a.txt", Blueprint(Plain));
        Write("sub/b.txt", Blueprint(Tagged("""{"x":1}""")));
        var first = LibraryIndex.Refresh(LibraryIndex.Empty, _root, out bool changed);
        Assert.IsTrue(changed);

        var same = LibraryIndex.Refresh(first, _root, out changed);
        Assert.IsFalse(changed);
        Assert.AreSame(first.Files[a], same.Files[a], "unchanged: the entry is kept, not read again");

        Write("a.txt", Blueprint(Plain, Plain), new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc));
        var after = LibraryIndex.Refresh(same, _root, out changed);
        Assert.IsTrue(changed);
        Assert.AreEqual(2, after.Files[a].Names["ratio-combinator"]);
    }

    [TestMethod]
    public void DeletedAndMovedFilesLoseTheirEntry()
    {
        string a = Write("a.txt", Blueprint(Plain));
        string b = Write("b.txt", Blueprint(Plain));
        var first = LibraryIndex.Refresh(LibraryIndex.Empty, _root, out _);
        File.Delete(a);
        Directory.CreateDirectory(Path.Combine(_root, "moved"));
        string moved = Path.Combine(_root, "moved", "b.txt");
        File.Move(b, moved);
        var after = LibraryIndex.Refresh(first, _root, out bool changed);
        Assert.IsTrue(changed);
        CollectionAssert.AreEquivalent(new[] { moved }, after.Files.Keys.ToArray());
    }

    [TestMethod]
    public void TheIndexIsKeptAndAnotherFormatIsThrownAway()
    {
        Write("a.txt", Blueprint(Tagged("""{"x":"y"}"""), Plain));
        var index = LibraryIndex.Refresh(LibraryIndex.Empty, _root, out _);
        string file = Path.Combine(_root, "learned.json");
        index.Save(file);
        var back = LibraryIndex.Load(file);
        Assert.AreEqual(2, back.NameCounts()["ratio-combinator"].Buildings);
        Assert.AreEqual("y", back.Learn("ratio-combinator").Single().Common!.GetValue<string>());

        File.WriteAllText(file, File.ReadAllText(file).Replace($"\"format\":{LibraryIndex.Format}", "\"format\":999"));
        Assert.IsEmpty(LibraryIndex.Load(file).Files);
        File.WriteAllText(file, "not json");
        Assert.IsEmpty(LibraryIndex.Load(file).Files);
    }

    [TestMethod]
    public void AFileThatIsntABlueprintCountsAsHoldingNothing()
    {
        Write("broken.txt", "0not a blueprint");
        var index = LibraryIndex.Refresh(LibraryIndex.Empty, _root, out _);
        Assert.IsEmpty(index.Files.Single().Value.Names);
    }

    /// <summary>For the schedule editor (m5-schedules §5.1, §7.1, §8): stops' names, trains' groups, interrupts by kind.</summary>
    [TestMethod]
    public void StationsGroupsAndInterruptsAreLearned()
    {
        const string first = """
            {"blueprint":{"entities":[
              {"entity_number":1,"name":"train-stop","station":"Iron"},
              {"entity_number":2,"name":"locomotive"},
              {"entity_number":3,"name":"space-platform-hub"}],
             "schedules":[
              {"locomotives":[2],"schedule":{"records":[],"group":"Ore",
                "interrupts":[{"name":"Refuel","conditions":[{"type":"fuel_item_count_all","compare_type":"and"}],"inside_interrupt":false}]}},
              {"locomotives":[3],"schedule":{"group":"Not a train's",
                "interrupts":[{"name":"Refuel","inside_interrupt":true}]}}]}}
            """;
        const string second = """
            {"blueprint":{"entities":[{"entity_number":1,"name":"train-stop","station":"Coal"},{"entity_number":2,"name":"train-stop","station":"Iron"}],
             "schedules":[{"locomotives":[9],"schedule":{"group":"Ore","interrupts":[{"name":"Refuel","inside_interrupt":true},{"name":"Depot"}]}}]}}
            """;
        Write("a.txt", BlueprintString.Encode(JsonNode.Parse(first)!));
        Write("b.txt", BlueprintString.Encode(JsonNode.Parse(second)!));
        string learned = Path.Combine(_root, "learned.json");
        LibraryIndex.Refresh(LibraryIndex.Empty, _root, out _).Save(learned);
        var index = LibraryIndex.Load(learned); // what is learned survives learned.json

        CollectionAssert.AreEqual(new[] { "Iron", "Coal" }, index.StationNames().ToArray());
        CollectionAssert.AreEqual(new[] { "Ore" }, index.GroupNames().ToArray()); // a hub's group is no train group
        var trains = index.Interrupts(platform: false);
        CollectionAssert.AreEqual(new[] { "Refuel", "Depot" }, trains.Select(i => i.Name).ToArray());
        Assert.IsNotNull(trains[0].Interrupt["conditions"], "the first found, in the tree's order, keeps its definition");
        var platforms = index.Interrupts(platform: true);
        Assert.AreEqual("Refuel", platforms.Single().Name);
        Assert.IsTrue(platforms[0].Interrupt["inside_interrupt"]!.GetValue<bool>());
    }
}
