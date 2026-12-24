using System.Diagnostics;
using System.Text.Json.Nodes;
using Blueprint.Format;
using Blueprint.Library;
using static Blueprint.Library.LibrarySearch;

namespace Blueprint.Library.Tests;

/// <summary>The library's search: folding, matching and the filter over a tree (docs/library-search.md §9).</summary>
[TestClass]
public sealed class LibrarySearchTests
{
    /// <summary>A plain tree node for the filter: a name, maybe a description, maybe items inside (a book string).</summary>
    private sealed class Node(string name, params Node[] children)
    {
        public string Name { get; } = name;
        public Node[] Children { get; } = children;
        public string? Description { get; init; }
        public bool Searchable { get; init; } = true;
        public IReadOnlyList<InnerItem>? Inner { get; init; }
        public Folded FoldedName { get; } = Folded.Of(name);
        public override string ToString() => Name;
    }

    private static Dictionary<Node, Result> Run(string text, out int count, params Node[] roots) =>
        Filter(Query.Parse(text), roots, n => n.Children, n => n.Searchable, n => n.FoldedName,
            n => n.Description is { } d ? Folded.Of(d) : null, n => n.Inner, out count);

    private static string Highlighted(Node node, Result r) => string.Join("|", r.Spans.Select(s => node.Name.Substring(s.Start, s.Length)));

    [TestMethod]
    public void CaseAndAccentsFold()
    {
        var q = Query.Parse("  ÉTA  ");
        Assert.AreEqual("eta", q.Words.Single());
        Assert.IsTrue(q.Match(Folded.Of("Zéta station"), null, out var spans, out _));
        Assert.AreEqual(new Span(1, 3), spans.Single()); // "éta" in the original
        Assert.IsTrue(Query.Parse("zeta").Match(Folded.Of("ZÉTA"), null, out _, out _));
    }

    [TestMethod]
    public void BlankTextHidesNothingAndMatchesNothing()
    {
        Assert.IsTrue(Query.Parse("   ").IsEmpty);
        Assert.IsFalse(Query.Parse("").Match(Folded.Of("anything"), null, out _, out _));
    }

    [TestMethod]
    public void EveryWordIsNeededInAnyOrder()
    {
        var name = Folded.Of("Max Green Circuits");
        Assert.IsTrue(Query.Parse("green max").Match(name, null, out var spans, out _));
        CollectionAssert.AreEqual(new[] { new Span(0, 3), new Span(4, 5) }, spans.ToArray());
        Assert.IsFalse(Query.Parse("green red").Match(name, null, out _, out _));
    }

    [TestMethod]
    public void SpansStayInTheOriginalsPlaces()
    {
        // each accented letter folds to one character, so the spans after it are not shifted
        var name = Folded.Of("Ünder Ébène belt");
        Assert.IsTrue(Query.Parse("belt ebene").Match(name, null, out var spans, out _));
        Assert.AreEqual("Ébène", "Ünder Ébène belt".Substring(spans[0].Start, spans[0].Length));
        Assert.AreEqual("belt", "Ünder Ébène belt".Substring(spans[1].Start, spans[1].Length));
    }

    [TestMethod]
    public void RichTextIsMatchedAsWritten()
    {
        var name = Folded.Of("[item=iron-plate] smelting");
        Assert.IsTrue(Query.Parse("iron-plate").Match(name, null, out _, out _));
        Assert.IsTrue(Query.Parse("iron plate").Match(Folded.Of("[item=iron-plate]"), null, out _, out _)); // both words are in the tag text
        Assert.IsFalse(Query.Parse("iron plates").Match(Folded.Of("[item=iron-plate]"), null, out _, out _)); // no icon names
        Assert.IsFalse(Query.Parse("gear").Match(name, null, out _, out _));
    }

    [TestMethod]
    public void ADescriptionCanSupplyWords()
    {
        Assert.IsTrue(Query.Parse("smelter outpost").Match(Folded.Of("Smelter column"), Folded.Of("for the iron outpost"), out var spans, out bool inDescription));
        Assert.IsTrue(inDescription);
        Assert.AreEqual(new Span(0, 7), spans.Single()); // only the name's word is highlighted
        Assert.IsTrue(Query.Parse("smelter").Match(Folded.Of("Smelter column"), Folded.Of("x"), out _, out bool none));
        Assert.IsFalse(none);
    }

    [TestMethod]
    public void AMatchDeepInABookShowsItsBooksAndFoldersExpanded()
    {
        var target = new Node("Oil refinery");
        var sibling = new Node("Belts");
        var book = new Node("Production", target, sibling);
        var folder = new Node("Base", book);
        var other = new Node("Trains", new Node("Station"));
        var r = Run("refinery", out int count, folder, other);
        Assert.AreEqual(1, count);
        Assert.AreEqual(State.Matched, r[target].State);
        Assert.AreEqual(State.Shown, r[book].State);
        Assert.IsTrue(r[book].Expanded);
        Assert.IsTrue(r[folder].Expanded);
        Assert.AreEqual(State.Hidden, r[sibling].State);
        Assert.AreEqual(State.Hidden, r[other].State);
        Assert.AreEqual(State.Hidden, r[other.Children[0]].State);
        Assert.AreEqual("refinery", Highlighted(target, r[target]));
    }

    [TestMethod]
    public void AMatchingFolderShowsAllItsContentsCollapsedAndUncounted()
    {
        var inside = new Node("Station", new Node("Stop"));
        var folder = new Node("Trains", inside);
        var r = Run("trains", out int count, folder);
        Assert.AreEqual(1, count);
        Assert.AreEqual(State.Matched, r[folder].State);
        Assert.IsFalse(r[folder].Expanded);
        Assert.AreEqual(State.Shown, r[inside].State);
        Assert.IsFalse(r[inside].Expanded);
        Assert.AreEqual(State.Shown, r[inside.Children[0]].State);
    }

    [TestMethod]
    public void AMatchingFolderIsExpandedWhenARowInsideMatchesToo()
    {
        var inside = new Node("Train station");
        var folder = new Node("Trains", inside, new Node("Other"));
        var r = Run("train", out int count, folder);
        Assert.AreEqual(2, count);
        Assert.IsTrue(r[folder].Expanded);
        Assert.AreEqual(State.Matched, r[inside].State);
        Assert.AreEqual(State.Shown, r[folder.Children[1]].State); // under a matching folder
    }

    [TestMethod]
    public void UnsearchableNodesNeverMatchAndHideWithAllUnderThem()
    {
        var slot = new Node("Empty slot") { Searchable = false };
        var mods = new Node("Mods", new Node("Ratio combinator")) { Searchable = false };
        var book = new Node("Slots book", slot);
        var r = Run("slot", out int count, book, mods);
        Assert.AreEqual(1, count); // the book only
        Assert.AreEqual(State.Hidden, r[slot].State);
        r = Run("ratio", out count, book, mods);
        Assert.AreEqual(0, count);
        Assert.AreEqual(State.Hidden, r[mods].State);
        Assert.AreEqual(State.Hidden, r[mods.Children[0]].State);
    }

    [TestMethod]
    public void ABookStringMatchesByItsItemsCountedOnceWordsNeverMixed()
    {
        var items = InnerItems([
            new LibraryIndex.InnerEntry([0], [], "Iron smelting", null),
            new LibraryIndex.InnerEntry([1], [], "Copper smelting", "for the copper outpost"),
            new LibraryIndex.InnerEntry([2, 0], ["Extras"], "Smelting spare", null),
        ]);
        var book = new Node("My book") { Inner = items };
        var r = Run("smelting", out int count, book);
        Assert.AreEqual(1, count);
        Assert.AreEqual(State.Matched, r[book].State);
        Assert.IsEmpty(r[book].Spans);
        CollectionAssert.AreEqual(new[] { "Iron smelting", "Copper smelting", "Extras \u25B8 Smelting spare" }, r[book].Inner.ToArray());

        Assert.AreEqual("Copper smelting", Run("outpost copper", out _, book)[book].Inner.Single()); // by its description
        Assert.AreEqual(State.Hidden, Run("book iron", out _, book)[book].State); // "book" from the book, "iron" from an item: not mixed
    }

    [TestMethod]
    public void TheIndexKeepsDescriptionsAndABookStringsItems()
    {
        var book = JsonNode.Parse("""
            {"blueprint_book":{"item":"blueprint-book","label":"Outer","description":"the outer book","blueprints":[
              {"index":0,"blueprint":{"item":"blueprint","label":"First","description":"one"}},
              {"index":3,"blueprint_book":{"item":"blueprint-book","label":"Inner","blueprints":[
                {"index":1,"upgrade_planner":{"item":"upgrade-planner","label":"Up","settings":{"description":"planner text"}}}]}}]}}
            """);
        var entry = LibraryIndex.Entry(book, 1);
        Assert.AreEqual("the outer book", entry.Description);
        Assert.HasCount(3, entry.Items);
        Assert.AreEqual("First", entry.Items[0].Label);
        Assert.AreEqual("one", entry.Items[0].Description);
        CollectionAssert.AreEqual(new[] { 3 }, entry.Items[1].Place.ToArray());
        CollectionAssert.AreEqual(new[] { 3, 1 }, entry.Items[2].Place.ToArray());
        CollectionAssert.AreEqual(new[] { "Inner" }, entry.Items[2].Trail.ToArray());
        Assert.AreEqual("planner text", entry.Items[2].Description);

        var planner = LibraryIndex.Entry(JsonNode.Parse("""{"deconstruction_planner":{"item":"deconstruction-planner","settings":{"description":"clear trees"}}}"""), 1);
        Assert.AreEqual("clear trees", planner.Description);
        Assert.IsNull(planner.Inner);
    }

    [TestMethod]
    public void TheIndexRoundTripsDescriptionsAndItems()
    {
        string root = Path.Combine(Path.GetTempPath(), "bpd-search-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "book.txt"), BlueprintString.Encode(JsonNode.Parse("""
                {"blueprint_book":{"item":"blueprint-book","description":"d","blueprints":[{"index":2,"blueprint":{"item":"blueprint","label":"L","description":"x"}}]}}
                """)!));
            var index = LibraryIndex.Refresh(LibraryIndex.Empty, root, out _);
            string file = Path.Combine(root, "learned.json");
            index.Save(file);
            var back = LibraryIndex.Load(file).Files.Single().Value;
            Assert.AreEqual("d", back.Description);
            var item = back.Items.Single();
            Assert.AreEqual("L", item.Label);
            Assert.AreEqual("x", item.Description);
            CollectionAssert.AreEqual(new[] { 2 }, item.Place.ToArray());

            // an index of the old format is thrown away, to be rebuilt
            File.WriteAllText(file, File.ReadAllText(file).Replace($"\"format\":{LibraryIndex.Format}", "\"format\":1"));
            Assert.IsEmpty(LibraryIndex.Load(file).Files);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [TestMethod]
    public void ThirtyThousandRowsFilterQuickly()
    {
        // a benchmark: prints the time, asserts only a loose bound so a busy machine never fails it (target 16 ms)
        var random = new Random(7);
        string[] words = ["iron", "copper", "smelter", "train", "station", "belt", "green", "red", "circuit", "oil", "Éclair", "plastic"];
        string Name() => string.Join(" ", Enumerable.Range(0, 3).Select(_ => words[random.Next(words.Length)])) + " " + random.Next(1000);
        var folders = Enumerable.Range(0, 300).Select(_ => new Node(Name(),
            Enumerable.Range(0, 99).Select(_ => new Node(Name()) { Description = random.Next(4) == 0 ? Name() + " long description text" : null }).ToArray())).ToArray();
        var query = Query.Parse("green station");
        Filter(query, folders, n => n.Children, n => n.Searchable, n => n.FoldedName, n => null, n => n.Inner, out _); // warm up
        var descriptions = folders.SelectMany(f => f.Children).ToDictionary(n => n, n => n.Description is { } d ? Folded.Of(d) : null);
        // the best of three, so other tests running alongside don't decide it
        double best = double.MaxValue;
        Dictionary<Node, Result> r = [];
        int count = 0;
        for (int run = 0; run < 3; run++)
        {
            var watch = Stopwatch.StartNew();
            r = Filter(query, folders, n => n.Children, n => n.Searchable, n => n.FoldedName,
                n => descriptions.GetValueOrDefault(n), n => n.Inner, out count);
            watch.Stop();
            best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
        }
        Console.WriteLine($"30,000 rows: {best:F1} ms, {count} found");
        Assert.AreEqual(30_000, r.Count);
        Assert.IsLessThan(100, best);
    }
}
