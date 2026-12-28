using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.Library.Tests;

/// <summary>The library sorted by name, and books copied out in that order (docs/sorted-library.md).</summary>
[TestClass]
public class SortedLibraryTests
{
    private string _root = "";

    [TestInitialize]
    public void MakeFolder() => Directory.CreateDirectory(_root = Path.Combine(Path.GetTempPath(), "bp-sorted-" + Guid.NewGuid().ToString("N")));

    [TestCleanup]
    public void RemoveFolder()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private static JsonObject Bp(string label) =>
        new() { ["blueprint"] = new JsonObject { ["item"] = "blueprint", ["label"] = label, ["version"] = 562949958139904L } };

    private static JsonObject Book(string label, int? active, params (int Slot, JsonObject Holder)[] children)
    {
        var list = new JsonArray();
        foreach (var (slot, holder) in children)
        {
            var c = (JsonObject)holder.DeepClone();
            c["index"] = slot;
            list.Add(c);
        }
        var book = new JsonObject { ["item"] = "blueprint-book", ["label"] = label, ["blueprints"] = list };
        if (active is { } a) book["active_index"] = a;
        book["version"] = 562949958139904L;
        return new JsonObject { ["blueprint_book"] = book };
    }

    private void Put(string folder, string name) => File.WriteAllText(Path.Combine(folder, name + ".txt"), BlueprintString.Encode(Bp(name)));

    /// <summary>A book string's contents as "index:label", a book's own in brackets.</summary>
    private static string Shape(JsonObject holder) =>
        string.Join(" ", holder["blueprint_book"]!["blueprints"]!.AsArray().Select(c => $"{c!["index"]}:"
            + (c["blueprint_book"] is { } b ? $"{b["label"]}[{Shape((JsonObject)c)}]" : (c["blueprint"] ?? c["deconstruction_planner"])!["label"])));

    private static string[] SlotNames(string book) =>
        Library.Slots(book, LibraryOperations.ReadBookFile(book)).Select(s => $"{s.Index}:{s.Name}").ToArray();

    [TestMethod]
    public void ContentsComeBooksFirstThenByName()
    {
        foreach (var name in new[] { "mk10", "Foo (2)", "foo bar", "mk2", "Foo" }) Put(_root, name);
        Directory.CreateDirectory(Path.Combine(_root, "Zinc v1.5"));
        LibraryOperations.NewBook(_root, "Zinc v1.10");
        File.WriteAllText(Path.Combine(_root, "Alloy.txt"), BlueprintString.Encode(Book("Alloy", 0, (0, Bp("A")))));
        CollectionAssert.AreEqual(new[] { "Alloy.txt", "Zinc v1.5", "Zinc v1.10", "Foo.txt", "Foo (2).txt", "foo bar.txt", "mk2.txt", "mk10.txt" },
            Library.Children(_root).Select(Path.GetFileName).ToArray());
    }

    [TestMethod]
    public void ABookIsCopiedOutInNameOrderWithItsActiveBlueprint()
    {
        var planner = new JsonObject { ["deconstruction_planner"] = new JsonObject { ["item"] = "deconstruction-planner", ["label"] = "Clear" } };
        var source = Book("Book", 5, (0, Bp("mk10")), (3, planner), (5, Bp("mk2")), (8, Book("Inner", 4, (1, Bp("B")), (4, Bp("A")))));
        string expected = "0:Inner[0:A 1:B] 1:Clear 2:mk2 3:mk10";
        string dir = Library.Import((JsonObject)source.DeepClone(), _root);
        string json = File.ReadAllText(Path.Combine(dir, Library.BookFile));
        foreach (var sorted in new[] { Library.ReadForGame(dir), Library.SortedForGame(source) })
        {
            Assert.AreEqual(expected, Shape(sorted));
            Assert.AreEqual(2, (int)sorted["blueprint_book"]!["active_index"]!, "mk2 stays active");
            Assert.AreEqual(0, (int)sorted["blueprint_book"]!["blueprints"]![0]!["blueprint_book"]!["active_index"]!);
        }
        Assert.IsNull(JsonTree.FirstDifference(Library.ReadForGame(dir), Library.SortedForGame(source)), "a folder and a string sort alike");
        Assert.AreEqual(json, File.ReadAllText(Path.Combine(dir, Library.BookFile)), "book.json isn't touched");
        Assert.IsNull(JsonTree.FirstDifference(source, Library.Read(dir)), "Read is exact still");
        // Kept as a single file.
        string file = Path.Combine(_root, "File.txt");
        File.WriteAllText(file, BlueprintString.Encode(source));
        Assert.AreEqual(expected, Shape(Library.ReadForGame(file)));
    }

    [TestMethod]
    public void AnActiveNumberThatNamesNothingGivesTheItemShown()
    {
        string dir = Library.Import(Book("Book", 9, (2, Bp("Z")), (4, Bp("A"))), _root);
        Assert.AreEqual("Z.txt", Path.GetFileName(LibraryOperations.ActiveItem(dir)));
        Assert.AreEqual(1, (int)Library.ReadForGame(dir)["blueprint_book"]!["active_index"]!);
        // None written: 0 is what that means, so it is written only when the first in slot 0 moves.
        Assert.AreEqual(1, (int)Library.SortedForGame(Book("B", null, (0, Bp("Z")), (1, Bp("A"))))["blueprint_book"]!["active_index"]!);
        Assert.IsFalse(((JsonObject)Library.SortedForGame(Book("B", null, (0, Bp("A")), (1, Bp("Z"))))["blueprint_book"]!).ContainsKey("active_index"));
        Assert.AreEqual("", Shape(Library.SortedForGame(Book("B", 0))));
    }

    [TestMethod]
    public void ABlueprintIsCopiedOutAsItIs()
    {
        var bp = Bp("One");
        Assert.IsNull(JsonTree.FirstDifference(bp, Library.SortedForGame(bp)));
    }

    [TestMethod]
    public void AddingNeverChangesTheActiveBlueprint()
    {
        // The active slot is empty from the start (the first item is shown).
        string one = Library.Import(Book("One", 0, (1, Bp("B")), (2, Bp("C"))), _root);
        LibraryOperations.Save(Bp("A"), one);
        CollectionAssert.AreEqual(new[] { "1:B.txt", "2:C.txt", "3:A.txt" }, SlotNames(one));
        Assert.AreEqual("B.txt", Path.GetFileName(LibraryOperations.ActiveItem(one)));

        // The active one was the last, and is deleted.
        string two = Library.Import(Book("Two", 2, (0, Bp("A")), (1, Bp("B")), (2, Bp("C"))), _root);
        string c = Path.Combine(two, "C.txt");
        File.Delete(c);
        LibraryOperations.Forget(c);
        foreach (var name in new[] { "D", "E" }) LibraryOperations.Move(LibraryOperations.Save(Bp(name), _root), two);
        CollectionAssert.AreEqual(new[] { "0:A.txt", "1:B.txt", "3:D.txt", "4:E.txt" }, SlotNames(two));
        Assert.AreEqual("A.txt", Path.GetFileName(LibraryOperations.ActiveItem(two)));
    }

    [TestMethod]
    public void FilesFromExplorerKeepTheirPlace()
    {
        // Active by being first, though book.json doesn't name it.
        string book = LibraryOperations.NewBook(_root, "Book");
        Put(book, "M");
        LibraryOperations.Save(Bp("A"), book);
        Assert.AreEqual("M.txt", Path.GetFileName(LibraryOperations.ActiveItem(book)));
        CollectionAssert.AreEqual(new[] { "0:M.txt", "1:A.txt" }, SlotNames(book));

        // Set as active, then a file that sorts before it is dropped in.
        string other = LibraryOperations.NewBook(_root, "Other");
        Put(other, "M");
        Put(other, "N");
        Assert.IsTrue(LibraryOperations.SetActive(Path.Combine(other, "N.txt")));
        Put(other, "A");
        Assert.AreEqual("N.txt", Path.GetFileName(LibraryOperations.ActiveItem(other)));

        // The active slot empty: a file dropped in doesn't take it.
        string gap = Library.Import(Book("Gap", 0, (1, Bp("Z"))), _root);
        Put(gap, "A");
        Assert.AreEqual("Z.txt", Path.GetFileName(LibraryOperations.ActiveItem(gap)));
    }

    /// <summary>Every book in the library on this PC, read only: the same contents, sorted, the same one active.</summary>
    [TestMethod]
    public void EveryBookInTheUsersLibraryHoldsTheSameSorted()
    {
        const string library = @"C:\My\factorio\blueprints";
        if (!Directory.Exists(library)) Assert.Inconclusive("no library here");
        int books = 0;
        foreach (var dir in Directory.GetDirectories(library, "*", SearchOption.AllDirectories).Where(LibraryOperations.IsBook))
        {
            var before = (JsonObject)Library.Read(dir)["blueprint_book"]!;
            var after = (JsonObject)Library.ReadForGame(dir)["blueprint_book"]!;
            List<string> Items(JsonObject b) => b["blueprints"]!.AsArray().Select(c =>
            {
                var item = (JsonObject)c!.DeepClone();
                item.Remove("index");
                return Library.SortedForGame(item).ToJsonString();
            }).ToList();
            CollectionAssert.AreEquivalent(Items(before), Items(after), dir);
            CollectionAssert.AreEqual(Enumerable.Range(0, Items(after).Count).ToArray(), after["blueprints"]!.AsArray().Select(c => (int)c!["index"]!).ToArray(), dir);
            if (LibraryOperations.ActiveItem(dir) is { } active)
                Assert.AreEqual(Library.Children(dir).ToList().IndexOf(active), (int)after["active_index"]!, dir);
            foreach (var b in new[] { before, after })
            {
                b.Remove("blueprints");
                b.Remove("active_index");
            }
            Assert.IsNull(JsonTree.FirstDifference(before, after), dir);
            books++;
        }
        Assert.IsGreaterThan(0, books);
    }
}
