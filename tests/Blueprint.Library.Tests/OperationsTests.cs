using System.Text.Json.Nodes;
using Blueprint.Format;
using Blueprint.Library;

namespace Blueprint.Library.Tests;

[TestClass]
public sealed class OperationsTests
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

    private static JsonObject Blueprint(string label) =>
        new() { ["blueprint"] = new JsonObject { ["item"] = "blueprint", ["label"] = label, ["version"] = 562949958139904L } };

    private static string[] SlotNames(string book) =>
        Library.Slots(book, LibraryOperations.ReadBookFile(book)).Select(s => $"{s.Index}:{s.Name}").ToArray();

    [TestMethod]
    public void KindsAreReadFromTheFirstBytes()
    {
        string bp = LibraryOperations.Save(Blueprint("A"), _root);
        string planner = LibraryOperations.Save(new JsonObject { ["deconstruction_planner"] = new JsonObject { ["item"] = "deconstruction-planner", ["label"] = "D" } }, _root);
        string book = LibraryOperations.NewBook(_root, "Book");
        string folder = LibraryOperations.NewFolder(_root, "Folder");
        File.WriteAllText(Path.Combine(_root, "junk.txt"), "hello");
        Assert.AreEqual(ItemKind.Blueprint, LibraryOperations.KindOf(bp));
        Assert.AreEqual(ItemKind.DeconstructionPlanner, LibraryOperations.KindOf(planner));
        Assert.AreEqual(ItemKind.Book, LibraryOperations.KindOf(book));
        Assert.AreEqual(ItemKind.Folder, LibraryOperations.KindOf(folder));
        Assert.AreEqual(ItemKind.Unreadable, LibraryOperations.KindOf(Path.Combine(_root, "junk.txt")));
    }

    [TestMethod]
    public void SavingIntoABookTakesTheFirstFreeSlot()
    {
        string book = LibraryOperations.NewBook(_root, "Book");
        LibraryOperations.Save(Blueprint("A"), book);
        LibraryOperations.Save(Blueprint("B"), book);
        CollectionAssert.AreEqual(new[] { "0:A.txt", "1:B.txt" }, SlotNames(book));
        var read = (JsonObject)Library.Read(book)["blueprint_book"]!;
        Assert.AreEqual(562949958139904L, read["version"]!.GetValue<long>(), "a new book takes its contents' version");
    }

    [TestMethod]
    public void SetActiveSetsTheBooksActiveIndex()
    {
        string book = LibraryOperations.NewBook(_root, "Book");
        string a = LibraryOperations.Save(Blueprint("A"), book);
        string b = LibraryOperations.Save(Blueprint("B"), book);
        LibraryOperations.MoveToSlot(b, book, 4);
        Assert.AreEqual(a, LibraryOperations.ActiveItem(book));
        Assert.IsTrue(LibraryOperations.SetActive(b));
        Assert.AreEqual(b, LibraryOperations.ActiveItem(book));
        Assert.AreEqual(4, ((JsonObject)Library.Read(book)["blueprint_book"]!)["active_index"]!.GetValue<int>());
        // Outside a book there's nothing to set.
        Assert.IsFalse(LibraryOperations.SetActive(LibraryOperations.Save(Blueprint("Loose"), _root)));
    }

    [TestMethod]
    public void MovingWithinABookToAnEmptySlotLeavesAGap()
    {
        string book = LibraryOperations.NewBook(_root, "Book");
        LibraryOperations.Save(Blueprint("A"), book);
        string b = LibraryOperations.Save(Blueprint("B"), book);
        LibraryOperations.MoveToSlot(b, book, 5);
        CollectionAssert.AreEqual(new[] { "0:A.txt", "5:B.txt" }, SlotNames(book));
        Assert.AreEqual(5, LibraryOperations.SlotOf(b));
    }

    [TestMethod]
    public void MovingOntoAFullSlotSwaps()
    {
        string book = LibraryOperations.NewBook(_root, "Book");
        string a = LibraryOperations.Save(Blueprint("A"), book);
        LibraryOperations.Save(Blueprint("B"), book);
        LibraryOperations.MoveToSlot(a, book, 1);
        CollectionAssert.AreEqual(new[] { "0:B.txt", "1:A.txt" }, SlotNames(book));
    }

    [TestMethod]
    public void MovingOntoAFullSlotInAnotherBookSwapsBetweenTheBooks()
    {
        string one = LibraryOperations.NewBook(_root, "One");
        string two = LibraryOperations.NewBook(_root, "Two");
        LibraryOperations.Save(Blueprint("A"), one);
        string b = LibraryOperations.Save(Blueprint("B"), one);
        LibraryOperations.Save(Blueprint("C"), two);
        LibraryOperations.Save(Blueprint("D"), two);
        string moved = LibraryOperations.MoveToSlot(b, two, 0);
        Assert.AreEqual(Path.Combine(two, "B.txt"), moved);
        CollectionAssert.AreEqual(new[] { "0:B.txt", "1:D.txt" }, SlotNames(two));
        CollectionAssert.AreEqual(new[] { "0:A.txt", "1:C.txt" }, SlotNames(one), "C takes B's old slot");
    }

    [TestMethod]
    public void MovingFromAPlainFolderIntoASlot()
    {
        string book = LibraryOperations.NewBook(_root, "Book");
        LibraryOperations.Save(Blueprint("A"), book);
        string loose = LibraryOperations.Save(Blueprint("Loose"), _root);
        LibraryOperations.MoveToSlot(loose, book, 3);
        CollectionAssert.AreEqual(new[] { "0:A.txt", "3:Loose.txt" }, SlotNames(book));
        Assert.IsFalse(File.Exists(loose));

        // Onto a full slot, what was there goes to the plain folder.
        string other = LibraryOperations.Save(Blueprint("Other"), _root);
        LibraryOperations.MoveToSlot(other, book, 0);
        CollectionAssert.AreEqual(new[] { "0:Other.txt", "3:Loose.txt" }, SlotNames(book));
        Assert.IsTrue(File.Exists(Path.Combine(_root, "A.txt")));
    }

    [TestMethod]
    public void CopyingIntoASlot()
    {
        string book = LibraryOperations.NewBook(_root, "Book");
        string a = LibraryOperations.Save(Blueprint("A"), book);
        LibraryOperations.CopyToSlot(a, book, 4);
        CollectionAssert.AreEqual(new[] { "0:A.txt", "4:A (2).txt" }, SlotNames(book));
        // Onto a full slot a copy takes the first free one: nothing moves out for it.
        LibraryOperations.CopyToSlot(a, book, 0);
        CollectionAssert.AreEqual(new[] { "0:A.txt", "1:A (3).txt", "4:A (2).txt" }, SlotNames(book));
    }

    [TestMethod]
    public void ABookCantGoIntoItsOwnSlot()
    {
        string outer = LibraryOperations.NewBook(_root, "Outer");
        string inner = LibraryOperations.NewBook(outer, "Inner");
        Assert.ThrowsExactly<IOException>(() => LibraryOperations.MoveToSlot(outer, inner, 0));
    }

    [TestMethod]
    public void RenamingChangesTheLabelTheFileAndTheSlot()
    {
        string book = LibraryOperations.NewBook(_root, "Book");
        string a = LibraryOperations.Save(Blueprint("A"), book);
        string renamed = LibraryOperations.Rename(a, "Smelting: iron");
        Assert.AreEqual("Smelting iron.txt", Path.GetFileName(renamed));
        Assert.IsFalse(File.Exists(a));
        Assert.AreEqual("Smelting: iron", Library.Read(renamed)["blueprint"]!["label"]!.GetValue<string>());
        CollectionAssert.AreEqual(new[] { "0:Smelting iron.txt" }, SlotNames(book));

        string newBook = LibraryOperations.Rename(book, "Renamed");
        Assert.AreEqual("Renamed", Path.GetFileName(newBook));
        Assert.AreEqual("Renamed", LibraryOperations.ReadBookFile(newBook)["book"]!["label"]!.GetValue<string>());
    }

    [TestMethod]
    public void RenamingToAnotherCaseKeepsTheFile()
    {
        string book = LibraryOperations.NewBook(_root, "Book");
        string a = LibraryOperations.Save(Blueprint("Smelter"), book);
        string renamed = LibraryOperations.Rename(a, "smelter");
        Assert.IsTrue(File.Exists(renamed));
        Assert.AreEqual("smelter.txt", Path.GetFileName(Directory.GetFiles(book, "*.txt").Single()));
        Assert.AreEqual("smelter", Library.Read(renamed)["blueprint"]!["label"]!.GetValue<string>());
        CollectionAssert.AreEqual(new[] { "0:smelter.txt" }, SlotNames(book));

        string folder = LibraryOperations.NewBook(_root, "Folder");
        string moved = LibraryOperations.Rename(folder, "folder");
        Assert.IsTrue(Directory.Exists(moved));
        Assert.AreEqual("folder", Path.GetFileName(Directory.GetDirectories(_root).Single(d => d.EndsWith("older"))));
    }

    [TestMethod]
    public void MovingKeepsBothBooksWhole()
    {
        string from = LibraryOperations.NewBook(_root, "From");
        string to = LibraryOperations.NewBook(_root, "To");
        string a = LibraryOperations.Save(Blueprint("A"), from);
        LibraryOperations.Save(Blueprint("A"), to);
        string moved = LibraryOperations.Move(a, to);
        Assert.AreEqual("A (2).txt", Path.GetFileName(moved));
        Assert.IsEmpty(SlotNames(from));
        CollectionAssert.AreEqual(new[] { "0:A.txt", "1:A (2).txt" }, SlotNames(to));
        Assert.ThrowsExactly<IOException>(() => LibraryOperations.Move(from, from));
    }

    [TestMethod]
    public void CopyingABookMakesANewOne()
    {
        string book = LibraryOperations.NewBook(_root, "Book");
        LibraryOperations.Save(Blueprint("A"), book);
        string target = LibraryOperations.NewFolder(_root, "Target");
        string copy = LibraryOperations.Copy(book, target);
        Assert.IsTrue(File.Exists(Path.Combine(copy, "A.txt")));
        Assert.IsTrue(File.Exists(Path.Combine(book, "A.txt")), "the original stays");
    }

    [TestMethod]
    public void ForgettingEmptiesTheSlot()
    {
        string book = LibraryOperations.NewBook(_root, "Book");
        string a = LibraryOperations.Save(Blueprint("A"), book);
        LibraryOperations.Save(Blueprint("B"), book);
        File.Delete(a);
        LibraryOperations.Forget(a);
        CollectionAssert.AreEqual(new[] { "1:B.txt" }, SlotNames(book));
    }

    [TestMethod]
    public void ABookShowsItsSelectedBlueprint()
    {
        var source = (JsonObject)BlueprintString.Decode(File.ReadAllText(Path.Combine(SamplesFolder(), "starships.txt")));
        string book = LibraryOperations.Save(source, _root);
        Assert.AreEqual("64x64.txt", Path.GetFileName(LibraryOperations.ActiveItem(book)));
        var children = LibraryOperations.ChildrenInOrder(book).Select(Path.GetFileName).ToArray();
        Assert.AreEqual("64x64.txt", children[0]);
        Assert.HasCount(29, children);
    }

    [TestMethod]
    public void IconsAreReadWithoutDecodingTheWholeBlueprint()
    {
        var source = (JsonObject)BlueprintString.Decode(File.ReadAllText(Path.Combine(SamplesFolder(), "starships.txt")));
        string book = LibraryOperations.Save(source, _root);
        int withIcons = 0;
        foreach (var file in Directory.GetFiles(book, "*.txt"))
        {
            var full = Library.Read(file)["blueprint"]?["icons"] as JsonArray;
            var expected = full?.OfType<JsonObject>().OrderBy(i => i["index"]!.GetValue<int>())
                .Select(i => (i["signal"]!["type"]?.GetValue<string>() is { } t && t != "item" ? t : null, i["signal"]!["name"]!.GetValue<string>()))
                .ToArray() ?? [];
            CollectionAssert.AreEqual(expected, LibraryOperations.ReadIcons(file).ToArray(), Path.GetFileName(file));
            if (expected.Length > 0) withIcons++;
        }
        Assert.IsGreaterThan(20, withIcons, "most of the book's blueprints have icons");
        var hub = LibraryOperations.Save(new JsonObject { ["blueprint_book"] = new JsonObject { ["item"] = "blueprint-book", ["label"] = "B", ["blueprints"] = new JsonArray(), ["icons"] = new JsonArray(new JsonObject { ["signal"] = new JsonObject { ["type"] = "virtual", ["name"] = "signal-A" }, ["index"] = 1 }) } }, _root);
        CollectionAssert.AreEqual(new (string?, string)[] { ("virtual", "signal-A") }, LibraryOperations.ReadIcons(hub).ToArray(), "a book's icons come from book.json");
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
}
