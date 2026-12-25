using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.Format.Tests;

[TestClass]
public sealed class RoundTripTests
{
    [TestMethod]
    public void WiresAreRead()
    {
        var bp = new BlueprintFile(BlueprintString.Decode(File.ReadAllText(Path.Combine(SamplesFolder(), "simple-platform.txt")))).Blueprints[0].Blueprint;
        Assert.HasCount(113, bp.Wires);
        Assert.AreEqual(new BlueprintWire(1, 1, 2, 1), bp.Wires[0]);
    }

    public static IEnumerable<object[]> Samples() =>
        Directory.GetFiles(SamplesFolder(), "*.txt").Select(f => new object[] { Path.GetFileName(f) });

    /// <summary>
    /// The user's whole library (stage D check, m5-plan section 7: the raised track blueprints paste as they were):
    /// every blueprint file, read into the model with every typed property written back, comes back with the same JSON.
    /// </summary>
    [TestMethod]
    public void TheWholeLibraryComesBackUnchanged()
    {
        const string library = @"C:\My\factorio\blueprints";
        if (!Directory.Exists(library)) { Assert.Inconclusive("No library at " + library); return; }
        int files = 0;
        foreach (string path in Directory.EnumerateFiles(library, "*.txt", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(path).Trim();
            JsonNode original;
            try { original = BlueprintString.Decode(text); }
            catch (FormatException) { continue; } // not a blueprint string
            var model = new BlueprintFile(BlueprintString.Decode(text));
            foreach (var entry in model.Blueprints)
                foreach (var e in entry.Blueprint.Entities)
                {
                    e.Name = e.Name;
                    e.X = e.X;
                    e.Y = e.Y;
                    e.Direction = e.Direction;
                    e.Quality = e.Quality;
                    if (e.Orientation is { } o) e.Orientation = o;
                }
            Assert.IsNull(JsonTree.FirstDifference(original, BlueprintString.Decode(model.Encode())), path);
            files++;
        }
        Assert.IsGreaterThan(0, files);
    }

    [TestMethod]
    [DynamicData(nameof(Samples))]
    public void SampleComesBackUnchanged(string file)
    {
        string text = File.ReadAllText(Path.Combine(SamplesFolder(), file));
        JsonNode original = BlueprintString.Decode(text);

        // Build the model from a second copy and write every typed property back.
        var model = new BlueprintFile(BlueprintString.Decode(text));
        int entities = 0;
        foreach (var entry in model.Blueprints)
        {
            foreach (var e in entry.Blueprint.Entities)
            {
                e.Name = e.Name;
                e.X = e.X;
                e.Y = e.Y;
                e.Direction = e.Direction;
                e.Quality = e.Quality;
                entities++;
            }
        }
        Assert.IsGreaterThan(0, entities, "the sample should have entities");

        JsonNode again = BlueprintString.Decode(model.Encode());
        Assert.IsNull(JsonTree.FirstDifference(original, again));
    }

    [TestMethod]
    public void NumbersKeepTheirText()
    {
        var root = BlueprintString.Decode("""{"blueprint":{"entities":[{"entity_number":1,"name":"pipe","position":{"x":110.5,"y":-3}}],"version":562949958139904}}""");
        string again = BlueprintString.Decode(BlueprintString.Encode(root)).ToJsonString();
        StringAssert.Contains(again, "\"x\":110.5");
        StringAssert.Contains(again, "\"y\":-3");
        StringAssert.Contains(again, "562949958139904");
    }

    [TestMethod]
    public void UnknownFieldsSurviveAnEdit()
    {
        var file = BlueprintFile.Decode("""{"blueprint":{"entities":[{"entity_number":1,"name":"inserter","position":{"x":1.5,"y":2.5},"direction":0,"mystery":{"a":[1,2]}}]}}""");
        var e = file.Blueprints[0].Blueprint.Entities[0];
        e.Direction = 0; // unchanged: the explicit 0 stays
        StringAssert.Contains(file.Root.ToJsonString(), "\"direction\":0");

        e.X = 3.5;
        e.Direction = 4;
        string json = file.Root.ToJsonString();
        StringAssert.Contains(json, "\"x\":3.5");
        StringAssert.Contains(json, "\"direction\":4");
        StringAssert.Contains(json, "\"mystery\":{\"a\":[1,2]}");
    }

    [TestMethod]
    public void ReadsTiles()
    {
        var file = BlueprintFile.Decode("""{"blueprint":{"tiles":[{"name":"refined-concrete","position":{"x":-3,"y":4}}]}}""");
        Assert.AreEqual(new BlueprintTile("refined-concrete", -3, 4), file.Blueprints[0].Blueprint.Tiles.Single());
        Assert.IsEmpty(Blueprint.CreateFile("x").Blueprints[0].Blueprint.Tiles);
    }

    [TestMethod]
    public void BookListsItsBlueprintsInIndexOrder()
    {
        var file = BlueprintFile.Decode("""
            {"blueprint_book":{"label":"Book","blueprints":[
              {"index":1,"blueprint":{"label":"second","entities":[]}},
              {"index":0,"blueprint":{"label":"first"}},
              {"index":2,"blueprint_book":{"label":"Inner","blueprints":[{"index":0,"blueprint":{"label":"deep"}}]}},
              {"index":3,"deconstruction_planner":{}}
            ],"active_index":0}}
            """);
        Assert.IsTrue(file.IsBook);
        CollectionAssert.AreEqual(
            new[] { "Book / first", "Book / second", "Book / Inner / deep" },
            file.Blueprints.Select(b => b.Title).ToArray());
    }

    [TestMethod]
    public void EncodedStringStartsWithVersionByte()
    {
        var file = Blueprint.CreateFile("test");
        file.Blueprints[0].Blueprint.AddEntity("pipe", 0.5, 0.5);
        string s = file.Encode();
        Assert.AreEqual('0', s[0]);
        Assert.AreEqual("pipe", BlueprintFile.Decode(s).Blueprints[0].Blueprint.Entities[0].Name);
    }

    [TestMethod]
    public void BadStringsGiveFormatErrors()
    {
        Assert.ThrowsExactly<FormatException>(() => BlueprintString.Decode(""));
        Assert.ThrowsExactly<FormatException>(() => BlueprintString.Decode("1abc"));
        Assert.ThrowsExactly<FormatException>(() => BlueprintString.Decode("0!!!not base64"));
        Assert.ThrowsExactly<FormatException>(() => BlueprintString.Decode("0" + Convert.ToBase64String([1, 2, 3, 4])));
        Assert.ThrowsExactly<FormatException>(() => BlueprintFile.Decode("""{"something":1}"""));
    }

    internal static string SamplesFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "samples");
            if (Directory.Exists(candidate) && File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
                return candidate;
        }
        throw new DirectoryNotFoundException("Could not find the repository's samples folder.");
    }
}
