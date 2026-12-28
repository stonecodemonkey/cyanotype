using System.Text.Json.Nodes;
using Blueprint.Format;
using Blueprint.Library.Import;

namespace Blueprint.Library.Tests;

/// <summary>The library import (docs/library-import.md §7 step 1's tests).</summary>
[TestClass]
public sealed class ImportTests
{
    private string _root = "";

    [TestInitialize]
    public void MakeFolder()
    {
        _root = Path.Combine(Path.GetTempPath(), "bpd-import-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TestCleanup]
    public void RemoveFolder()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    // ---- Helpers ----

    private static JsonObject Entity(int number, string name, double x, double y, int? direction = null)
    {
        var e = new JsonObject { ["entity_number"] = number, ["name"] = name, ["position"] = new JsonObject { ["x"] = x, ["y"] = y } };
        if (direction is { } d) e["direction"] = d;
        return e;
    }

    private static JsonObject Bp(string? label, params JsonObject[] entities) => Bp(label, 562949958139904L, entities);

    private static JsonObject Bp(string? label, long version, JsonObject[] entities, JsonArray? wires = null)
    {
        var bp = new JsonObject { ["item"] = "blueprint" };
        if (label is not null) bp["label"] = label;
        if (entities.Length > 0) bp["entities"] = new JsonArray(entities.Select(e => (JsonNode)e.DeepClone()).ToArray());
        if (wires is not null) bp["wires"] = wires;
        bp["version"] = version;
        return new JsonObject { ["blueprint"] = bp };
    }

    private static JsonObject Book(string? label, params (int Slot, JsonObject Holder)[] children)
    {
        var book = new JsonObject { ["item"] = "blueprint-book" };
        if (label is not null) book["label"] = label;
        var list = new JsonArray();
        foreach (var (slot, holder) in children)
        {
            var c = (JsonObject)holder.DeepClone();
            c["index"] = slot;
            list.Add(c);
        }
        book["blueprints"] = list;
        book["active_index"] = 0;
        book["version"] = 562949958139904L;
        return new JsonObject { ["blueprint_book"] = book };
    }

    private static JsonObject Planner(string kind, string label) =>
        new() { [kind] = new JsonObject { ["item"] = kind.Replace('_', '-'), ["label"] = label } };

    private static string Export(params JsonObject[] holders) => string.Join("\n", holders.Select(BlueprintString.Encode));

    private ImportPlan PlanFor(string export, ISet<string>? declined = null)
    {
        var (records, skipped) = LibraryImport.ReadExport(export);
        var plan = LibraryImport.Plan(_root, records, declined);
        plan.Skipped.InsertRange(0, skipped);
        return plan;
    }

    /// <summary>Every file under the library with its bytes: what must never change but by addition.</summary>
    private Dictionary<string, byte[]> Snapshot() =>
        Directory.GetFiles(_root, "*", SearchOption.AllDirectories).ToDictionary(p => p, File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);

    /// <summary>Nothing deleted, renamed or overwritten: every file before is still there with the same bytes (book.json excepted, checked apart).</summary>
    private void AssertOnlyAdded(Dictionary<string, byte[]> before, params string[] changedBookFiles)
    {
        foreach (var (path, bytes) in before)
        {
            Assert.IsTrue(File.Exists(path), $"{path} is gone");
            if (changedBookFiles.Contains(path, StringComparer.OrdinalIgnoreCase)) continue;
            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(path), $"{path} changed");
        }
    }

    private static string[] SlotNames(string book) =>
        Library.Slots(book, LibraryOperations.ReadBookFile(book)).Select(s => $"{s.Index}:{s.Name}").ToArray();

    private string Save(JsonObject holder, string? folder = null) => LibraryOperations.Save(holder, folder ?? _root);

    // ---- The normalised comparison ----

    [TestMethod]
    public void RenumberedAndReorderedEntitiesAndWiresAreTheSame()
    {
        var a = (JsonObject)Bp("A", 1L, [Entity(1, "small-electric-pole", 0.5, 0.5), Entity(2, "small-lamp", 2.5, 0.5)],
            new JsonArray(new JsonArray(1, 1, 2, 1)))["blueprint"]!;
        var b = (JsonObject)Bp("A", 2L, [Entity(1, "small-lamp", 2.5, 0.5), Entity(2, "small-electric-pole", 0.5, 0.5)],
            new JsonArray(new JsonArray(1, 1, 2, 1)))["blueprint"]!;
        Assert.IsTrue(ImportCompare.Same(a, b), "renumbered entities, the wire's ends swapped, another version");
        var c = (JsonObject)Bp("A", 1L, [Entity(1, "small-electric-pole", 0.5, 0.5), Entity(2, "small-lamp", 2.5, 0.5)],
            new JsonArray(new JsonArray(1, 2, 2, 2)))["blueprint"]!;
        Assert.IsFalse(ImportCompare.Same(a, c), "a green wire where a red one was");
        Assert.AreEqual(ImportCompare.Normal(JsonNode.Parse("{\"a\":1,\"b\":2.0}")!.AsObject()),
                        ImportCompare.Normal(JsonNode.Parse("{\"b\":2,\"a\":1.0}")!.AsObject()), "key order and number formats");
    }

    [TestMethod]
    public void RailCrossingsAndDuplicateEntitiesCompareCorrectly()
    {
        JsonObject Content(params JsonObject[] entities) => (JsonObject)Bp("R", entities)["blueprint"]!;
        var crossing = Content(Entity(1, "straight-rail", 1, 1, 0), Entity(2, "straight-rail", 1, 1, 4));
        var doubled = Content(Entity(1, "straight-rail", 1, 1, 0), Entity(2, "straight-rail", 1, 1, 0));
        Assert.IsFalse(ImportCompare.Same(crossing, doubled), "two rails at one place differ by direction");
        var once = Content(Entity(1, "straight-rail", 1, 1, 0));
        Assert.IsFalse(ImportCompare.Same(doubled, once), "a true duplicate counts");
        Assert.IsTrue(ImportCompare.Same(crossing, Content(Entity(7, "straight-rail", 1, 1, 4), Entity(3, "straight-rail", 1, 1, 0))));
    }

    [TestMethod]
    public void ABooksActiveIndexAndVersionAreIgnored()
    {
        Save(Book("B", (0, Bp("A"))));
        var game = Book("B", (0, Bp("A", 999L, [])));
        game["blueprint_book"]!["active_index"] = 3;
        game["blueprint_book"]!["version"] = 1L;
        var plan = PlanFor(Export(game));
        Assert.AreEqual(0, plan.New.Count);
        Assert.AreEqual(0, plan.Collisions.Count);
        Assert.AreEqual(1, plan.UpToDate);
    }

    // ---- Matching ----

    [TestMethod]
    public void MatchesByContentNameSlotAndOrder()
    {
        Save(Bp("Same", Entity(1, "small-lamp", 0.5, 0.5)));
        Save(Bp("Changed", Entity(1, "small-lamp", 0.5, 0.5)));
        Save(Bp("Twice", Entity(1, "small-lamp", 0.5, 0.5)));
        Save(Bp("Twice", Entity(1, "small-lamp", 1.5, 0.5)));
        var plan = PlanFor(Export(
            Bp("Same", Entity(9, "small-lamp", 0.5, 0.5)),
            Bp("Changed", Entity(1, "small-lamp", 4.5, 0.5)),
            Bp("Twice", Entity(1, "small-lamp", 7.5, 0.5)),
            Bp("Twice", Entity(1, "small-lamp", 1.5, 0.5)),
            Bp("Fresh")));
        Assert.AreEqual(2, plan.UpToDate, "Same, and the second Twice by content");
        Assert.AreEqual(2, plan.Collisions.Count, "Changed by name; the first Twice by order with what's left");
        Assert.AreEqual("entities 1 added, 1 removed", plan.Collisions.Single(c => c.Game.Label == "Changed").Differences);
        Assert.AreEqual("Fresh", plan.New.Single().Record.Label);
        Assert.IsTrue(plan.New.Single().Ticked);
    }

    [TestMethod]
    public void InABookNamesThatRepeatMatchInOrder()
    {
        string book = Save(Book("B", (0, Bp("X", Entity(1, "small-lamp", 0.5, 0.5))), (1, Bp("X", Entity(1, "small-lamp", 1.5, 0.5)))));
        // Both changed: no content match, the name occurs twice, so they pair up in order, the game's by slot.
        var plan = PlanFor(Export(Book("B", (1, Bp("X", Entity(1, "small-lamp", 9.5, 0.5))), (0, Bp("X", Entity(1, "small-lamp", 8.5, 0.5))))));
        Assert.AreEqual(2, plan.Collisions.Count);
        foreach (var c in plan.Collisions) Assert.AreEqual(c.Game.Slot, c.Mine.Slot);
        Assert.AreEqual("B", plan.Collisions[0].Place.Text);
        Assert.IsTrue(Directory.Exists(book));
    }

    [TestMethod]
    public void NestedAndUnnamedBooksAreMatched()
    {
        Save(Book(null, (0, Book("Inner", (0, Bp("A")))), (1, Bp(null))));
        var plan = PlanFor(Export(Book(null, (0, Book("Inner", (0, Bp("A")), (1, Bp("New inside")))), (1, Bp(null)))));
        Assert.AreEqual(2, plan.UpToDate);
        var row = plan.New.Single();
        Assert.AreEqual("New inside", row.Record.Label);
        Assert.AreEqual("Unnamed book › Inner", row.Place.Text);
        Assert.AreEqual(0, plan.Collisions.Count);
    }

    [TestMethod]
    public void NoLabelNeverMatchesTheLabelUnnamed()
    {
        Save(Bp("Unnamed blueprint"));
        var plan = PlanFor(Export(Bp(null)));
        Assert.AreEqual(1, plan.New.Count);
        Assert.AreEqual(0, plan.Collisions.Count);
        Assert.AreEqual(1, plan.LibraryOnly.Count);
    }

    [TestMethod]
    public void APlainFolderMatchesABookByItsSafeName()
    {
        string folder = Directory.CreateDirectory(Path.Combine(_root, "A B")).FullName;
        Save(Bp("In"), folder);
        var before = Snapshot();
        var plan = PlanFor(Export(Book("A/B", (0, Bp("In")), (1, Bp("Added")))));
        Assert.AreEqual(1, plan.UpToDate);
        Assert.AreEqual("A B", plan.New.Single().Place.Text);
        LibraryImport.Apply(plan);
        Assert.IsTrue(File.Exists(Path.Combine(folder, "Added.txt")));
        Assert.IsFalse(File.Exists(Path.Combine(folder, Library.BookFile)), "a matched plain folder gets no book.json");
        AssertOnlyAdded(before);
    }

    [TestMethod]
    public void KindsThatDontMatchArentPaired()
    {
        Save(Bp("X"));
        Save(Planner("deconstruction_planner", "P"));
        var plan = PlanFor(Export(Book("X", (0, Bp("Y"))), Planner("upgrade_planner", "P")));
        Assert.AreEqual(2, plan.New.Count);
        Assert.AreEqual(0, plan.Collisions.Count);
        var before = Snapshot();
        LibraryImport.Apply(plan);
        Assert.IsTrue(Directory.Exists(Path.Combine(_root, "X")), "the book is the folder X beside the blueprint X.txt");
        Assert.IsTrue(File.Exists(Path.Combine(_root, "P (2).txt")));
        AssertOnlyAdded(before);
    }

    [TestMethod]
    public void TwoEqualRecordsAgainstOneLibraryItemAddOne()
    {
        Save(Bp("A", Entity(1, "small-lamp", 0.5, 0.5)));
        var plan = PlanFor(Export(Bp("A", Entity(1, "small-lamp", 0.5, 0.5)), Bp("A", Entity(1, "small-lamp", 0.5, 0.5))));
        Assert.AreEqual(1, plan.UpToDate);
        Assert.AreEqual(1, plan.New.Count);
        Assert.IsTrue(plan.New[0].Ticked, "the copy here isn't elsewhere");
        LibraryImport.Apply(plan);
        Assert.AreEqual(2, Directory.GetFiles(_root, "*.txt").Length);
    }

    [TestMethod]
    public void AnEqualCopyElsewhereComesUnticked()
    {
        string folder = Directory.CreateDirectory(Path.Combine(_root, "Moved")).FullName;
        Save(Bp("A", Entity(1, "small-lamp", 0.5, 0.5)), folder);
        var plan = PlanFor(Export(Bp("A", Entity(1, "small-lamp", 0.5, 0.5))));
        var row = plan.New.Single();
        Assert.IsFalse(row.Ticked);
        Assert.AreEqual("Moved › A.txt", row.EqualCopyAt);
    }

    // ---- Slots ----

    [TestMethod]
    public void NewSlotsGoAtTheGameSlotWhenFreeElseAfterTheLastUsed()
    {
        string book = Save(Book("B", (0, Bp("Zero")), (5, Bp("Five"))));
        // A file book.json doesn't name: the library shows it at the first free slot, 1.
        File.WriteAllText(Path.Combine(book, "Loose.txt"), BlueprintString.Encode(Bp("Loose")));
        var before = Snapshot();
        var plan = PlanFor(Export(Book("B", (0, Bp("Zero")), (1, Bp("Wants one")), (3, Bp("Wants three")), (5, Bp("Five")))));
        var slots = LibraryImport.SlotsFor(plan.New[0].Place, plan.New, plan.Collisions);
        Assert.AreEqual(6, slots[plan.New.Single(r => r.Record.Label == "Wants one")], "slot 1 is the loose file's: after the last used");
        Assert.AreEqual(3, slots[plan.New.Single(r => r.Record.Label == "Wants three")]);
        LibraryImport.Apply(plan);
        CollectionAssert.AreEqual(new[] { "0:Zero.txt", "1:Loose.txt", "3:Wants three.txt", "5:Five.txt", "6:Wants one.txt" }, SlotNames(book));
        AssertOnlyAdded(before, Path.Combine(book, Library.BookFile));
    }

    [TestMethod]
    public void TwoNewRecordsWhoseSlotsWouldClashGetTwo()
    {
        string book = Save(Book("B", (0, Bp("Zero")), (1, Bp("One"))));
        // "Late" wants slot 2, free; "Taken" wants 1, so it goes after the highest used or reserved: 3.
        var plan = PlanFor(Export(Book("B", (0, Bp("Zero")), (1, Bp("One")), (1, Bp("Taken")), (2, Bp("Late")))));
        LibraryImport.Apply(plan);
        CollectionAssert.AreEqual(new[] { "0:Zero.txt", "1:One.txt", "2:Late.txt", "3:Taken.txt" }, SlotNames(book));
    }

    [TestMethod]
    public void NothingImportedTakesAnEmptyActiveSlot()
    {
        string book = Save(Book("B", (1, Bp("One")), (2, Bp("Two")))); // active_index 0, empty: One is shown
        string? shown = LibraryOperations.ActiveItem(book);
        var plan = PlanFor(Export(Book("B", (0, Bp("Zero")), (1, Bp("One")), (2, Bp("Two")), (5, Bp("Five")))));
        LibraryImport.Apply(plan);
        CollectionAssert.AreEqual(new[] { "1:One.txt", "2:Two.txt", "3:Zero.txt", "4:Five.txt" }, SlotNames(book));
        Assert.AreEqual(shown, LibraryOperations.ActiveItem(book));
    }

    [TestMethod]
    public void ABookPastedBackSortedIsUpToDate()
    {
        JsonObject[] own = [Bp("Zeta", Entity(1, "small-lamp", 0.5, 0.5)), Bp("Foo", Entity(1, "small-lamp", 1.5, 0.5)),
            Bp("Foo", Entity(1, "small-lamp", 2.5, 0.5)), Book("Inner", (3, Bp("B")), (7, Bp("A")))];
        string book = Save(Book("B", (0, own[0]), (4, own[1]), (6, own[2]), (9, own[3])));
        var sorted = Library.ReadForGame(book);
        var plan = PlanFor(Export(sorted));
        Assert.AreEqual(0, plan.New.Count + plan.Collisions.Count + plan.Skipped.Count);
        // The same book, equal elsewhere in the library whatever its order: not ticked.
        string away = Path.Combine(Directory.CreateDirectory(Path.Combine(_root, "Away")).FullName, "B");
        Directory.Move(book, away);
        var row = PlanFor(Export(sorted)).New.Single();
        Assert.IsNotNull(row.EqualCopyAt);
        // Both of a repeated name changed since: each still pairs with its own.
        Directory.Move(away, book);
        foreach (var item in sorted["blueprint_book"]!["blueprints"]!.AsArray())
            if (item!["blueprint"]?["label"]?.GetValue<string>() == "Foo") item["blueprint"]!["entities"]![0]!["direction"] = 4;
        var pairs = PlanFor(Export(sorted)).Collisions;
        Assert.AreEqual(2, pairs.Count);
        foreach (var c in pairs)
            Assert.AreEqual(c.Game.Content["entities"]![0]!["position"]!["x"]!.GetValue<double>(), c.Mine.Content!["entities"]![0]!["position"]!["x"]!.GetValue<double>());
    }

    [TestMethod]
    public void ABookDeclinedByItsSlotsBeforeStaysDeclinedUntilTicked()
    {
        string export = Export(Book("B", (3, Bp("Z")), (5, Bp("A"))));
        var record = PlanFor(export).New.Single().Record;
        string Hash(string key) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)));
        string own = ImportCompare.BookOwn(record.Content);
        string old = Hash("S\u0002" + own + "\u0002" + string.Join("\u0003", record.Children.Select(c => c.Slot + ":" + c.Kind + "\u0002" + ImportCompare.Normal(c.Content))));
        var declined = new HashSet<string>(StringComparer.Ordinal) { old };
        var plan = PlanFor(export, declined);
        Assert.IsTrue(plan.New.Single().DeclinedBefore);
        Assert.IsFalse(plan.New.Single().Ticked);
        plan.New.Single().Ticked = true;
        string path = _root + "-ticked-" + LibraryImport.DeclinedFile;
        try
        {
            LibraryImport.SaveDeclined(path, declined, plan);
            Assert.AreEqual(0, LibraryImport.LoadDeclined(path).Count, "both keys are forgotten");
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ---- Writing ----

    [TestMethod]
    public void KeepBothWritesTheGamesCopyBesideWithItsLabelAndASecondImportAddsNothing()
    {
        string book = Save(Book("B", (0, Bp("A", Entity(1, "small-lamp", 0.5, 0.5)))));
        string export = Export(Book("B", (0, Bp("A", Entity(1, "small-lamp", 3.5, 0.5)))));
        var before = Snapshot();
        var plan = PlanFor(export);
        plan.Collisions.Single().KeepBoth = true;
        var result = LibraryImport.Apply(plan);
        Assert.AreEqual(1, result.KeptBoth);
        string copy = Path.Combine(book, "A (game).txt");
        Assert.AreEqual("A", Library.Read(copy)["blueprint"]!["label"]!.GetValue<string>(), "the label is unchanged");
        CollectionAssert.AreEqual(new[] { "0:A.txt", "1:A (game).txt" }, SlotNames(book));
        AssertOnlyAdded(before, Path.Combine(book, Library.BookFile));

        var again = PlanFor(export);
        Assert.AreEqual(0, again.New.Count);
        Assert.AreEqual(0, again.Collisions.Count);
        Assert.AreEqual(1, again.UpToDate);
    }

    [TestMethod]
    public void ImportingTwiceAddsNothingTheSecondTime()
    {
        Save(Book("B", (0, Bp("A"))));
        string export = Export(Book("B", (0, Bp("A")), (2, Bp("C"))), Bp("Top"), Book("New book", (0, Bp("Inside"))));
        LibraryImport.Apply(PlanFor(export));
        var before = Snapshot();
        var again = PlanFor(export);
        Assert.AreEqual(0, again.New.Count);
        Assert.AreEqual(0, again.Collisions.Count);
        Assert.AreEqual(4, again.UpToDate);
        LibraryImport.Apply(again);
        AssertOnlyAdded(before);
        Assert.AreEqual(before.Count, Snapshot().Count);
    }

    [TestMethod]
    public void ADeclinedRecordComesBackUnticked()
    {
        string export = Export(Bp("No thanks"), Bp("Yes"));
        var plan = PlanFor(export);
        plan.New.Single(r => r.Record.Label == "No thanks").Ticked = false;
        LibraryImport.Apply(plan);
        string path = _root + "-" + LibraryImport.DeclinedFile;
        try
        {
            LibraryImport.SaveDeclined(path, LibraryImport.LoadDeclined(path), plan);
            var again = PlanFor(export, LibraryImport.LoadDeclined(path));
            var row = again.New.Single(r => r.Record.Label == "No thanks");
            Assert.IsFalse(row.Ticked);
            Assert.IsTrue(row.DeclinedBefore);
            Assert.AreEqual(1, again.UpToDate);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void NothingIsWrittenBeforeApply()
    {
        Save(Bp("A", Entity(1, "small-lamp", 0.5, 0.5)));
        var before = Snapshot();
        PlanFor(Export(Bp("A", Entity(1, "small-lamp", 2.5, 0.5)), Bp("B"), Book("C", (0, Bp("D")))));
        AssertOnlyAdded(before);
        Assert.AreEqual(before.Count, Snapshot().Count);
    }

    [TestMethod]
    public void TheNonOverwritingMoveTakesTheNextNameWhenTheFirstAppearsMeanwhile()
    {
        var plan = PlanFor(Export(Bp("A")));
        bool once = false;
        LibraryImport.Apply(plan, path =>
        {
            if (once) return;
            once = true;
            File.WriteAllText(path, "someone else's");
        });
        Assert.AreEqual("someone else's", File.ReadAllText(Path.Combine(_root, "A.txt")));
        Assert.IsTrue(File.Exists(Path.Combine(_root, "A (2).txt")));
        Assert.AreEqual(0, Directory.GetFiles(_root, "*.tmp").Length);
    }

    [TestMethod]
    public void ANewBooksFolderTakesTheNextNameWhenTheFirstAppearsMeanwhile()
    {
        var plan = PlanFor(Export(Book("N", (0, Bp("In")))));
        bool once = false;
        LibraryImport.Apply(plan, path =>
        {
            if (once) return;
            once = true;
            Directory.CreateDirectory(path);
        });
        Assert.AreEqual(0, Directory.GetFileSystemEntries(Path.Combine(_root, "N")).Length);
        Assert.IsTrue(File.Exists(Path.Combine(_root, "N (2)", "In.txt")));
        Assert.IsTrue(File.Exists(Path.Combine(_root, "N (2)", Library.BookFile)));
    }

    [TestMethod]
    public void ABookWhoseBookJsonChangedGetsNothingWritten()
    {
        string book = Save(Book("B", (0, Bp("A")), (1, Book("Inner", (0, Bp("I"))))));
        var plan = PlanFor(Export(Book("B", (0, Bp("A")), (1, Book("Inner", (0, Bp("I")), (1, Bp("I2")))), (2, Bp("New")))));
        // Changed since the review opened.
        string bookFile = Path.Combine(book, Library.BookFile);
        File.WriteAllText(bookFile, File.ReadAllText(bookFile) + " ");
        var result = LibraryImport.Apply(plan);
        CollectionAssert.AreEqual(new[] { "B" }, result.BooksSkipped.ToArray());
        Assert.IsFalse(File.Exists(Path.Combine(book, "New.txt")));
        Assert.IsTrue(File.Exists(Path.Combine(book, "Inner", "I2.txt")), "the book inside has its own check");
    }

    [TestMethod]
    public void BooksThatCantTakeAdditionsAreSkippedBeforeTheReview()
    {
        string missing = Save(Book("Missing", (0, Bp("A")), (1, Bp("Gone"))));
        File.Delete(Path.Combine(missing, "Gone.txt"));
        string broken = Save(Book("Broken", (0, Bp("A"))));
        File.WriteAllText(Path.Combine(broken, Library.BookFile), "{ not json");
        var before = Snapshot();
        var plan = PlanFor(Export(Book("Missing", (0, Bp("A")), (2, Bp("Add"))), Book("Broken", (0, Bp("B")))));
        Assert.AreEqual(0, plan.New.Count, "no rows into them, no duplicate beside them");
        Assert.IsTrue(plan.Skipped.Any(s => s.Name == "Missing" && s.Reason.Contains("Gone.txt")));
        Assert.IsTrue(plan.Skipped.Any(s => s.Name == "Broken" && s.Reason.Contains("unreadable")));
        Assert.AreEqual(4, plan.Skipped.Count, "each library book, and each export book paired with it");
        LibraryImport.Apply(plan);
        AssertOnlyAdded(before);
        Assert.AreEqual(before.Count, Snapshot().Count);
    }

    [TestMethod]
    public void UnreadableLibraryFilesAndExportLinesAreSkipped()
    {
        File.WriteAllText(Path.Combine(_root, "junk.txt"), "hello");
        var plan = PlanFor(Export(Bp("A")) + "\n\nnot a blueprint\n");
        Assert.IsTrue(plan.Skipped.Any(s => s.Name == "junk.txt" && s.Reason.StartsWith("library file unreadable")));
        Assert.IsTrue(plan.Skipped.Any(s => s.Name == "Line 3"));
        Assert.AreEqual(1, plan.New.Count);
        LibraryImport.Apply(plan);
        Assert.AreEqual("hello", File.ReadAllText(Path.Combine(_root, "junk.txt")));
    }

    [TestMethod]
    public void BookJsonWithExtraFieldsComesBackIdenticalButForItsNewSlots()
    {
        string book = Save(Book("B", (0, Bp("A"))));
        string bookFile = Path.Combine(book, Library.BookFile);
        var original = JsonNode.Parse(File.ReadAllText(bookFile))!.AsObject();
        original["mine"] = new JsonObject { ["note"] = "kept", ["n"] = 1.50 };
        original["book"]!["description"] = "desc";
        File.WriteAllText(bookFile, original.ToJsonString());
        var game = Book("B", (0, Bp("A")), (4, Bp("New")));
        game["blueprint_book"]!["description"] = "desc";
        var plan = PlanFor(Export(game));
        Assert.AreEqual(0, plan.Collisions.Count, "the book's own fields are equal");
        LibraryImport.Apply(plan);
        var after = JsonNode.Parse(File.ReadAllText(bookFile))!.AsObject();
        ((JsonObject)original["slots"]!)["4"] = "New.txt";
        Assert.IsTrue(JsonNode.DeepEquals(original, after), after.ToJsonString());
    }

    [TestMethod]
    public void ABooksOwnFieldsDifferingGetARowWithoutKeepBoth()
    {
        Save(Book("B", (0, Bp("A"))));
        var game = Book("B", (0, Bp("A")));
        game["blueprint_book"]!["description"] = "new";
        var plan = PlanFor(Export(game));
        var row = plan.Collisions.Single();
        Assert.IsTrue(row.IsBookOwn);
        Assert.AreEqual("description", row.Differences);
        row.KeepBoth = true; // not offered; even set, it writes nothing
        var before = Snapshot();
        var result = LibraryImport.Apply(plan);
        Assert.AreEqual(0, result.KeptBoth);
        AssertOnlyAdded(before);
        Assert.AreEqual(before.Count, Snapshot().Count);
    }
}
