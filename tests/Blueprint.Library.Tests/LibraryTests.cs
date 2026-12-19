using System.Text.Json.Nodes;
using Blueprint.Format;
using Blueprint.Library;

namespace Blueprint.Library.Tests;

[TestClass]
public sealed class LibraryTests
{
    private string _root = "";

    [TestInitialize]
    public void MakeFolder()
    {
        _root = Path.Combine(Path.GetTempPath(), "bpd-library-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TestCleanup]
    public void RemoveFolder()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private static string SamplesFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string samples = Path.Combine(dir.FullName, "samples");
            if (Directory.Exists(samples)) return samples;
        }
        throw new DirectoryNotFoundException("samples folder not found");
    }

    private static JsonObject Sample(string name) =>
        (JsonObject)BlueprintString.Decode(File.ReadAllText(Path.Combine(SamplesFolder(), name)));

    [TestMethod]
    public void ABookComesBackUnchanged()
    {
        var original = Sample("starships.txt");
        string dir = Library.Import(Sample("starships.txt"), _root);
        Assert.AreEqual("Starships", Path.GetFileName(dir));
        Assert.IsTrue(File.Exists(Path.Combine(dir, Library.BookFile)));
        Assert.IsNull(JsonTree.FirstDifference(original, Library.Read(dir)));
    }

    [TestMethod]
    public void ABookKeepsItsSlots()
    {
        string dir = Library.Import(Sample("starships.txt"), _root);
        var file = (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(dir, Library.BookFile)))!;
        int[] slots = Library.Slots(dir, file).Select(s => s.Index).ToArray();
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 9, 10, 11, 12, 13, 14, 17, 18, 19, 20, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 36 }, slots);
        Assert.IsTrue(File.Exists(Path.Combine(dir, "Crusher.txt")) && File.Exists(Path.Combine(dir, "Crusher (2).txt")), "two blueprints share a name");
    }

    [TestMethod]
    public void ABlueprintComesBackUnchanged()
    {
        var original = Sample("simple-platform.txt");
        string path = Library.Import(Sample("simple-platform.txt"), _root);
        Assert.AreEqual(Library.BlueprintExtension, Path.GetExtension(path));
        Assert.IsNull(JsonTree.FirstDifference(original, Library.Read(path)));
    }

    [TestMethod]
    public void NestedBooksBecomeSubfolders()
    {
        var inner = new JsonObject { ["blueprint_book"] = new JsonObject { ["item"] = "blueprint-book", ["label"] = "Inner", ["blueprints"] = new JsonArray(Holder("A", 0)), ["active_index"] = 0, ["version"] = 562949958139904L }, ["index"] = 4 };
        var planner = new JsonObject { ["deconstruction_planner"] = new JsonObject { ["item"] = "deconstruction-planner", ["label"] = "Clear" }, ["index"] = 1 };
        var outer = new JsonObject { ["blueprint_book"] = new JsonObject { ["item"] = "blueprint-book", ["label"] = "Outer", ["blueprints"] = new JsonArray(Holder("B", 0), planner, inner), ["active_index"] = 0, ["version"] = 562949958139904L } };
        var copy = outer.DeepClone();
        string dir = Library.Import(outer, _root);
        Assert.IsTrue(File.Exists(Path.Combine(dir, "Inner", "A.txt")));
        Assert.IsTrue(File.Exists(Path.Combine(dir, "Clear.txt")), "planners are kept");
        Assert.IsNull(JsonTree.FirstDifference(copy, Library.Read(dir)));
    }

    [TestMethod]
    public void FilesAddedOrRemovedOutsideKeepTheBookWhole()
    {
        var book = new JsonObject { ["blueprint_book"] = new JsonObject { ["item"] = "blueprint-book", ["label"] = "Book", ["blueprints"] = new JsonArray(Holder("A", 0), Holder("B", 2)), ["active_index"] = 0 } };
        string dir = Library.Import(book, _root);
        File.Delete(Path.Combine(dir, "A.txt"));
        File.WriteAllText(Path.Combine(dir, "C.txt"), BlueprintString.Encode(Holder("C", null)));
        var file = (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(dir, Library.BookFile)))!;
        CollectionAssert.AreEqual(new[] { (0, "C.txt"), (2, "B.txt") }, Library.Slots(dir, file).ToArray());
    }

    [TestMethod]
    public void APlainFolderReadsAsABookInTreeOrder()
    {
        Directory.CreateDirectory(Path.Combine(_root, "Plain", "Sub"));
        foreach (var name in new[] { "Crusher 10", "Crusher 2" })
            File.WriteAllText(Path.Combine(_root, "Plain", name + ".txt"), BlueprintString.Encode(Holder(name, null)));
        var read = (JsonObject)Library.Read(Path.Combine(_root, "Plain"))["blueprint_book"]!;
        var labels = read["blueprints"]!.AsArray().Select(h => h!["blueprint"]?["label"]?.GetValue<string>() ?? h!["blueprint_book"]!["label"]!.GetValue<string>()).ToArray();
        CollectionAssert.AreEqual(new[] { "Sub", "Crusher 2", "Crusher 10" }, labels);
    }

    [TestMethod]
    public void NamesAreSafeForWindows()
    {
        Assert.AreEqual("a b c", Library.SafeName("a/b:c", "x"));
        Assert.AreEqual("x", Library.SafeName(" ... ", "x"));
        Assert.AreEqual("x", Library.SafeName(null, "x"));
        Assert.AreEqual("_CON", Library.SafeName("CON", "x"));
        Assert.AreEqual("[item=iron-plate] Smelting", Library.SafeName("[item=iron-plate] Smelting", "x"));
        Assert.AreEqual(120, Library.SafeName(new string('a', 300), "x").Length);
    }

    private static JsonObject Holder(string label, int? index)
    {
        var h = new JsonObject { ["blueprint"] = new JsonObject { ["item"] = "blueprint", ["label"] = label, ["version"] = 562949958139904L } };
        if (index is int i) h["index"] = i;
        return h;
    }
}
