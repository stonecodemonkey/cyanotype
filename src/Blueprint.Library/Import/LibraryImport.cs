using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.Library.Import;

/// <summary>
/// An item of the library as an import sees it (docs/library-import.md §3): a blueprint or planner file, a book (a
/// folder with book.json) or a plain folder, with what it holds.
/// </summary>
public sealed class LibItem
{
    public required string Path { get; init; }
    /// <summary>"blueprint", "blueprint_book", "deconstruction_planner" or "upgrade_planner"; null when unreadable.</summary>
    public string? Kind { get; init; }
    /// <summary>The label as stored (null without one). A plain folder has none.</summary>
    public string? Label { get; init; }
    public bool IsPlainFolder { get; init; }
    /// <summary>A book held in one .txt file rather than a folder: it can't take additions.</summary>
    public bool IsBookFile { get; init; }
    /// <summary>Its slot in its book, or null in a plain folder or at the top.</summary>
    public int? Slot { get; init; }
    /// <summary>A blueprint's or planner's content (the object inside its holder), or a book file's.</summary>
    public JsonObject? Content { get; init; }
    /// <summary>A book folder's book.json, parsed, and its text as read.</summary>
    public JsonObject? BookFile { get; init; }
    public string? BookFileText { get; init; }
    public List<LibItem> Children { get; } = [];
    /// <summary>Why the item can't be read ("library file unreadable", ...), or null.</summary>
    public string? Unreadable { get; init; }
    /// <summary>Slot files a book's book.json names that are missing: such a book can't take additions.</summary>
    public List<string> MissingSlots { get; } = [];

    public bool IsBook => Kind == "blueprint_book";
    public string FileName => System.IO.Path.GetFileName(Path);
    public string Name => IsPlainFolder || Unreadable is not null ? FileName : LibraryImport.DisplayName(Kind, Label);

    private string? _key;
    /// <summary>Its whole content, normalised (§3.3): equal keys mean equal items.</summary>
    internal string Key => _key ??= LibraryImport.KeyOf(this);
}

/// <summary>A record of the export: a blueprint, planner or book, as the game wrote it.</summary>
public sealed class GameRecord
{
    /// <summary>The holder, without its index: what is written to the library.</summary>
    public required JsonObject Holder { get; init; }
    public required string Kind { get; init; }
    public string? Label { get; init; }
    /// <summary>Its slot in its book, or null at the top.</summary>
    public int? Slot { get; init; }
    /// <summary>Its place in the export, counted through every book: the export's order.</summary>
    public int Order { get; init; }
    public List<GameRecord> Children { get; } = [];

    public JsonObject Content => (JsonObject)Holder[Kind]!;
    public bool IsBook => Kind == "blueprint_book";
    public string Name => LibraryImport.DisplayName(Kind, Label);

    private string? _bookKey, _looseKey;
    internal string BookKey => _bookKey ??= LibraryImport.BookKey(this);
    internal string LooseKey => _looseKey ??= LibraryImport.LooseKey(this);
}

/// <summary>A place records go into: the library's top folder, a matched book, or a matched plain folder.</summary>
public sealed class ImportPlace
{
    public required string Folder { get; init; }
    /// <summary>The book there, when the place is a book with book.json: it has slots.</summary>
    public LibItem? Book { get; init; }
    /// <summary>Where it is, for the review: "top level", or the books on the way, "Book › Sub".</summary>
    public required string Text { get; init; }
    /// <summary>The slots its book uses as read (as <see cref="Library.Slots"/> counts them).</summary>
    public HashSet<int> UsedSlots { get; } = [];
    public bool HasSlots => Book is not null;
}

/// <summary>A record only the export has (§4.1).</summary>
public sealed class NewRow
{
    public required GameRecord Record { get; init; }
    public required ImportPlace Place { get; init; }
    public bool Ticked { get; set; }
    public bool DeclinedBefore { get; init; }
    /// <summary>Where an equal copy already is elsewhere in the library, or null.</summary>
    public string? EqualCopyAt { get; init; }
    /// <summary>Its whole content, normalised: what a decline is remembered by.</summary>
    public required string Key { get; init; }
}

/// <summary>Same name, different content (§4.2).</summary>
public sealed class CollisionRow
{
    public required LibItem Mine { get; init; }
    public required GameRecord Game { get; init; }
    public required ImportPlace Place { get; init; }
    public required string Differences { get; init; }
    /// <summary>A book's own fields: Keep both isn't offered.</summary>
    public bool IsBookOwn { get; init; }
    public bool KeepBoth { get; set; }
}

public sealed record SkippedRow(string Name, string Where, string Reason);

/// <summary>What an import would do, for the review window; nothing is written until <see cref="LibraryImport.Apply"/>.</summary>
public sealed class ImportPlan
{
    public required string Root { get; init; }
    public List<NewRow> New { get; } = [];
    public List<CollisionRow> Collisions { get; } = [];
    public int UpToDate { get; set; }
    public List<LibItem> LibraryOnly { get; } = [];
    public List<SkippedRow> Skipped { get; } = [];
}

/// <summary>What an import wrote.</summary>
public sealed record ImportResult(int Added, int KeptBoth, int UpToDate, int CollisionsKept, IReadOnlyList<string> BooksSkipped)
{
    public string Status
    {
        get
        {
            string s = $"Imported {Added} new, {KeptBoth} kept both; {UpToDate} up to date; {CollisionsKept} "
                + (CollisionsKept == 1 ? "collision" : "collisions") + " kept as yours.";
            if (BooksSkipped.Count > 0) s += $" {BooksSkipped.Count} {(BooksSkipped.Count == 1 ? "book" : "books")} skipped: changed since the review opened.";
            return s;
        }
    }
}

/// <summary>
/// The game's library merged into the designer's (docs/library-import.md): read the export, match it against the
/// library, and write only what the user confirms. It never deletes and never overwrites.
/// </summary>
public static class LibraryImport
{
    public const string DeclinedFile = "import-declined.json";

    public static string DisplayName(string? kind, string? label) => label ?? kind switch
    {
        "blueprint_book" => "Unnamed book",
        "blueprint" => "Unnamed blueprint",
        null => "Unreadable",
        _ => "Unnamed planner",
    };

    private static string? LabelOf(JsonObject content) =>
        content["label"] is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    // ---- Reading the export ----

    /// <summary>The export's records, one string a line; blank lines skipped, lines that don't decode reported.</summary>
    public static (List<GameRecord> Records, List<SkippedRow> Skipped) ReadExport(string text)
    {
        var records = new List<GameRecord>();
        var skipped = new List<SkippedRow>();
        int order = 0, n = 0;
        foreach (var raw in text.Split('\n'))
        {
            n++;
            string line = raw.Trim();
            if (line.Length == 0) continue;
            JsonObject? holder = null;
            try { holder = BlueprintString.Decode(line) as JsonObject; }
            catch (Exception e) when (e is FormatException or InvalidDataException or System.Text.Json.JsonException) { }
            if (holder is null || Library.KindOf(holder) is null)
            {
                skipped.Add(new SkippedRow($"Line {n}", "export", "doesn't decode as a blueprint string"));
                continue;
            }
            records.Add(Record(holder, null, ref order));
        }
        return (records, skipped);
    }

    private static GameRecord Record(JsonObject holder, int? slot, ref int order)
    {
        string kind = Library.KindOf(holder)!;
        var clean = new JsonObject();
        foreach (var (k, v) in holder)
            if (k != "index") clean[k] = v?.DeepClone();
        var content = (JsonObject)clean[kind]!;
        var record = new GameRecord { Holder = clean, Kind = kind, Label = LabelOf(content), Slot = slot, Order = order++ };
        if (kind == "blueprint_book" && content["blueprints"] is JsonArray children)
        {
            int next = 0;
            foreach (var child in children.OfType<JsonObject>())
            {
                if (Library.KindOf(child) is null) continue;
                int index = child["index"] is JsonValue iv && iv.TryGetValue(out int i) ? i : next;
                next = index + 1;
                record.Children.Add(Record(child, index, ref order));
            }
            var sorted = record.Children.OrderBy(c => c.Slot ?? 0).ToList();
            record.Children.Clear();
            record.Children.AddRange(sorted);
        }
        return record;
    }

    // ---- Reading the library ----

    /// <summary>The library's top folder, read as an import sees it.</summary>
    public static LibItem ReadLibrary(string root)
    {
        var top = new LibItem { Path = root, Kind = "blueprint_book", IsPlainFolder = true };
        foreach (var child in Library.Children(root)) top.Children.Add(ReadItem(child, null));
        return top;
    }

    private static LibItem ReadItem(string path, int? slot)
    {
        if (File.Exists(path))
        {
            try
            {
                var holder = BlueprintString.Decode(File.ReadAllText(path)) as JsonObject;
                string? kind = holder is null ? null : Library.KindOf(holder);
                if (kind is null) return new LibItem { Path = path, Slot = slot, Unreadable = "library file unreadable" };
                var content = (JsonObject)holder![kind]!;
                return new LibItem { Path = path, Kind = kind, Label = LabelOf(content), Slot = slot, Content = content, IsBookFile = kind == "blueprint_book" };
            }
            catch (Exception e) when (e is IOException or FormatException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException)
            {
                return new LibItem { Path = path, Slot = slot, Unreadable = "library file unreadable" };
            }
        }

        string bookPath = System.IO.Path.Combine(path, Library.BookFile);
        if (!File.Exists(bookPath))
        {
            var folder = new LibItem { Path = path, Kind = "blueprint_book", IsPlainFolder = true, Slot = slot };
            foreach (var child in Library.Children(path)) folder.Children.Add(ReadItem(child, null));
            return folder;
        }

        string text;
        JsonObject? file;
        try
        {
            text = File.ReadAllText(bookPath);
            file = JsonNode.Parse(text) as JsonObject;
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            text = "";
            file = null;
        }
        if (file is null)
            return new LibItem { Path = path, Kind = "blueprint_book", Slot = slot, Unreadable = "library book unreadable: its book.json doesn't parse" };

        var own = file["book"] as JsonObject;
        var book = new LibItem
        {
            Path = path, Kind = "blueprint_book", Label = own is null ? null : LabelOf(own), Slot = slot,
            BookFile = file, BookFileText = text,
        };
        if (file["slots"] is JsonObject slots)
            foreach (var (_, value) in slots)
                if (value is JsonValue v && v.TryGetValue(out string? name)
                    && !File.Exists(System.IO.Path.Combine(path, name)) && !Directory.Exists(System.IO.Path.Combine(path, name)))
                    book.MissingSlots.Add(name);
        // in the tree's order: items of one name pair up with the game's in it (docs/sorted-library.md §5)
        var at = Library.Slots(path, file).ToDictionary(s => s.Name, s => s.Index, StringComparer.OrdinalIgnoreCase);
        foreach (var child in Library.Children(path))
            book.Children.Add(ReadItem(child, at.TryGetValue(System.IO.Path.GetFileName(child), out int index) ? index : null));
        return book;
    }

    // ---- Keys: whole items normalised (§3.3, §3.4 step 5, declined records) ----

    internal static string KeyOf(LibItem item)
    {
        if (item.Unreadable is not null) return "unreadable\u0002" + item.Path;
        if (item.IsPlainFolder) return "O\u0002" + Joined(item.Children.Select(c => c.Key));
        if (item.IsBookFile) return BookKey(BookRecord(item.Content!));
        if (item.IsBook)
            return "S\u0002" + ImportCompare.BookOwn(item.BookFile!["book"] as JsonObject ?? new JsonObject()) + "\u0002"
                + Joined(item.Children.Select(c => c.Key));
        return item.Kind + "\u0002" + ImportCompare.Normal(item.Content!);
    }

    private static GameRecord BookRecord(JsonObject content)
    {
        int order = 0;
        return Record(new JsonObject { ["blueprint_book"] = content.DeepClone() }, null, ref order);
    }

    internal static string BookKey(GameRecord record) => record.IsBook
        ? "S\u0002" + ImportCompare.BookOwn(record.Content) + "\u0002" + Joined(record.Children.Select(c => c.BookKey))
        : record.Kind + "\u0002" + ImportCompare.Normal(record.Content);

    internal static string LooseKey(GameRecord record) => record.IsBook
        ? "O\u0002" + Joined(record.Children.Select(c => c.BookKey))
        : BookKey(record);

    /// <summary>A book's contents as one key, whatever their order: slots don't count (docs/sorted-library.md §5).</summary>
    private static string Joined(IEnumerable<string> keys) => string.Join("\u0003", keys.Order(StringComparer.Ordinal));

    /// <summary>The key records were declined by before books were compared whatever their order: a book's contents by slot.</summary>
    internal static string OldKey(GameRecord record) => record.IsBook
        ? "S\u0002" + ImportCompare.BookOwn(record.Content) + "\u0002" + string.Join("\u0003", record.Children.Select(c => c.Slot + ":" + OldKey(c)))
        : record.BookKey;

    /// <summary>What a declined record is remembered by: a hash of its normalised content.</summary>
    private static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    // ---- Matching ----

    /// <summary>
    /// Matches the export against the library at <paramref name="root"/> (§3) and lists what an import would do (§4).
    /// <paramref name="declined"/> holds the records left unticked before (<see cref="LoadDeclined"/>).
    /// </summary>
    public static ImportPlan Plan(string root, IReadOnlyList<GameRecord> records, ISet<string>? declined = null)
    {
        var library = ReadLibrary(root);
        var plan = new ImportPlan { Root = root };
        var context = new MatchContext(plan, declined ?? new HashSet<string>(), root);
        context.Index(library, "top level");
        context.ListUnreadable(library, "top level");
        var top = new ImportPlace { Folder = root, Text = "top level" };
        context.Match(top, library, records);
        return plan;
    }

    private sealed class MatchContext(ImportPlan plan, ISet<string> declined, string root)
    {
        /// <summary>Every readable library item's key, with where it is: the equal-copy search (§3.4 step 5).</summary>
        private readonly Dictionary<string, List<(string Folder, string Where)>> _index = new(StringComparer.Ordinal);

        public void Index(LibItem folder, string where)
        {
            foreach (var item in folder.Children)
            {
                if (item.Unreadable is not null) continue;
                string at = Where(item);
                if (!_index.TryGetValue(item.Key, out var list)) _index[item.Key] = list = [];
                list.Add((folder.Path, at));
                if (!item.IsBookFile && item.IsBook) Index(item, at);
            }
        }

        public void ListUnreadable(LibItem folder, string where)
        {
            foreach (var item in folder.Children)
            {
                if (item.Unreadable is not null)
                    plan.Skipped.Add(new SkippedRow(item.Name, where, item.Unreadable
                        + (Directory.Exists(item.Path) ? ". Fix or remove its book.json to let an import add to it." : ".")));
                else if (item.MissingSlots.Count > 0)
                    plan.Skipped.Add(new SkippedRow(item.Name, where,
                        $"library book can't take additions: its book.json names {string.Join(", ", item.MissingSlots.Select(s => "\"" + s + "\""))}, "
                        + "which is missing. Restore the file, or remove that slot's line from book.json."));
                if (item.Unreadable is null && item.IsBook && !item.IsBookFile) ListUnreadable(item, Where(item));
            }
        }

        private string Where(LibItem item)
        {
            string rel = System.IO.Path.GetRelativePath(root, item.Path);
            return string.Join(" › ", rel.Split(System.IO.Path.DirectorySeparatorChar));
        }

        private static bool Matches(GameRecord record, LibItem item)
        {
            if (item.Unreadable is not null) return false;
            if (record.Kind != item.Kind) return false;
            if (item.IsPlainFolder) return Library.SafeName(record.Label, "Unnamed book") == item.FileName;
            return record.Label == item.Label;
        }

        private static bool Same(GameRecord record, LibItem item) =>
            !record.IsBook && JsonNode.DeepEquals(record.Content, item.Content) || record.BookKey == item.Key;

        public void Match(ImportPlace place, LibItem folder, IReadOnlyList<GameRecord> records)
        {
            var left = folder.Children.Where(c => c.Unreadable is null).ToList();
            var pairs = new List<(GameRecord Record, LibItem Item)>();
            var unmatched = records.ToList();

            // 1. Content first: equal blueprints and planners are up to date (books are paired by 2 and 3 only).
            foreach (var record in records)
            {
                if (record.IsBook) continue;
                var hit = left.FirstOrDefault(i => Matches(record, i) && Same(record, i));
                if (hit is null) continue;
                left.Remove(hit);
                unmatched.Remove(record);
                plan.UpToDate++;
            }

            // 2. A name once on each side.
            foreach (var record in unmatched.ToList())
            {
                var candidates = left.Where(i => Matches(record, i)).ToList();
                if (candidates.Count != 1) continue;
                if (unmatched.Count(r => Matches(r, candidates[0])) != 1) continue;
                Pair(record, candidates[0]);
            }

            // 3. By order: the game's by slot, the library's as the tree shows them (docs/sorted-library.md §5).
            foreach (var record in unmatched.ToList())
                if (left.FirstOrDefault(i => Matches(record, i)) is { } hit)
                    Pair(record, hit);

            foreach (var (record, item) in pairs) Paired(place, record, item);

            // 4. What is left is new.
            foreach (var record in unmatched)
            {
                if (record.IsBook && folder.Children.FirstOrDefault(i => i.Unreadable is not null && Directory.Exists(i.Path)
                        && i.FileName == Library.SafeName(record.Label, "Unnamed book")) is { } blocked)
                {
                    plan.Skipped.Add(new SkippedRow(record.Name, place.Text, $"library book unreadable: \"{blocked.FileName}\" can't be compared, so this book isn't added beside it"));
                    continue;
                }
                string key = record.BookKey;
                string? copy = null;
                foreach (var k in record.IsBook ? new[] { record.BookKey, record.LooseKey } : [key])
                    if (_index.TryGetValue(k, out var hits) && hits.FirstOrDefault(h => !string.Equals(h.Folder, folder.Path, StringComparison.OrdinalIgnoreCase)) is { Where: { } w })
                    {
                        copy = w;
                        break;
                    }
                bool wasDeclined = declined.Contains(Hash(key)) || declined.Contains(Hash(OldKey(record)));
                plan.New.Add(new NewRow
                {
                    Record = record, Place = place, Key = key, EqualCopyAt = copy, DeclinedBefore = wasDeclined,
                    Ticked = copy is null && !wasDeclined,
                });
            }
            foreach (var item in left) plan.LibraryOnly.Add(item);

            void Pair(GameRecord record, LibItem item)
            {
                left.Remove(item);
                unmatched.Remove(record);
                pairs.Add((record, item));
            }
        }

        private void Paired(ImportPlace place, GameRecord record, LibItem item)
        {
            if (!record.IsBook)
            {
                if (Same(record, item)) plan.UpToDate++;
                else plan.Collisions.Add(new CollisionRow
                {
                    Mine = item, Game = record, Place = place,
                    Differences = ImportCompare.Differences(item.Content!, record.Content),
                });
                return;
            }
            if (item.IsBookFile)
            {
                if (record.BookKey == item.Key) plan.UpToDate++;
                else plan.Skipped.Add(new SkippedRow(record.Name, place.Text, $"the library's book \"{item.FileName}\" is a single file, so nothing can be added into it"));
                return;
            }
            if (item.MissingSlots.Count > 0)
            {
                plan.Skipped.Add(new SkippedRow(record.Name, place.Text, "library book can't take additions (a slot file is missing); nothing in it is imported"));
                return;
            }
            if (!item.IsPlainFolder)
            {
                string mine = ImportCompare.BookOwn(item.BookFile!["book"] as JsonObject ?? new JsonObject());
                string game = ImportCompare.BookOwn(record.Content);
                if (mine != game)
                {
                    var own = new JsonObject();
                    foreach (var (k, v) in item.BookFile!["book"] as JsonObject ?? new JsonObject())
                        if (k != "blueprints") own[k] = v?.DeepClone();
                    var theirs = new JsonObject();
                    foreach (var (k, v) in record.Content)
                        if (k != "blueprints") theirs[k] = v?.DeepClone();
                    plan.Collisions.Add(new CollisionRow
                    {
                        Mine = item, Game = record, Place = place, IsBookOwn = true,
                        Differences = ImportCompare.Differences(own, theirs),
                    });
                }
            }
            var inner = new ImportPlace
            {
                Folder = item.Path, Book = item.IsPlainFolder ? null : item,
                Text = Where(item),
            };
            if (!item.IsPlainFolder)
                foreach (var (index, _) in Library.Slots(item.Path, item.BookFile!)) inner.UsedSlots.Add(index);
            Match(inner, item, record.Children);
        }
    }

    // ---- Slots for what is added (§4.1) ----

    /// <summary>
    /// The slots a book's additions take: ticked new records at their game slot when it is free in the book as read,
    /// then the rest, then the Keep both copies, in the export's order, each after the highest slot used or reserved.
    /// </summary>
    public static Dictionary<object, int> SlotsFor(ImportPlace place, IEnumerable<NewRow> news, IEnumerable<CollisionRow> keepBoth)
    {
        var result = new Dictionary<object, int>(ReferenceEqualityComparer.Instance);
        if (!place.HasSlots) return result;
        var taken = new HashSet<int>(place.UsedSlots);
        var newRows = news.Where(r => r.Ticked && r.Place == place).OrderBy(r => r.Record.Order).ToList();
        var later = new List<object>();
        // The active number names an empty slot: nothing added may land there (docs/sorted-library.md §1).
        int active = Library.ActiveIndex(place.Book!.BookFile!);
        bool after = taken.Count > 0 && !taken.Contains(active);
        foreach (var row in newRows)
            if (!after && row.Record.Slot is { } slot && !taken.Contains(slot))
            {
                taken.Add(slot);
                result[row] = slot;
            }
            else later.Add(row);
        later.AddRange(keepBoth.Where(c => c.KeepBoth && !c.IsBookOwn && c.Place == place).OrderBy(c => c.Game.Order));
        int next = taken.Count == 0 ? 0 : (after ? Math.Max(taken.Max(), active) : taken.Max()) + 1;
        foreach (var row in later) result[row] = next++;
        return result;
    }

    // ---- Writing (§4.4) ----

    /// <summary>
    /// Writes what the user confirmed: the ticked new records, then the Keep both copies. Adds files and folders and
    /// new slot keys only; never renames, moves, deletes or overwrites. <paramref name="beforePlacing"/> runs with each
    /// path just before it is taken (for tests: a name that appears meanwhile).
    /// </summary>
    public static ImportResult Apply(ImportPlan plan, Action<string>? beforePlacing = null)
    {
        var places = plan.New.Where(r => r.Ticked).Select(r => r.Place)
            .Concat(plan.Collisions.Where(c => c.KeepBoth && !c.IsBookOwn).Select(c => c.Place))
            .Distinct().ToList();
        int added = 0, keptBoth = 0;
        var skippedBooks = new List<string>();
        foreach (var place in places)
        {
            var news = plan.New.Where(r => r.Ticked && r.Place == place).OrderBy(r => r.Record.Order).ToList();
            var both = plan.Collisions.Where(c => c.KeepBoth && !c.IsBookOwn && c.Place == place).OrderBy(c => c.Game.Order).ToList();
            string bookPath = System.IO.Path.Combine(place.Folder, Library.BookFile);
            if (place.Book is { } book)
            {
                string now;
                try { now = File.ReadAllText(bookPath); }
                catch (IOException) { now = "\u0000gone"; }
                if (now != book.BookFileText)
                {
                    skippedBooks.Add(place.Text);
                    continue;
                }
            }
            var slots = SlotsFor(place, news, both);
            var named = new List<(int Slot, string Name)>();
            foreach (var row in news)
            {
                string made = WriteRecord(row.Record.Holder, place.Folder, "", beforePlacing);
                if (slots.TryGetValue(row, out int s)) named.Add((s, System.IO.Path.GetFileName(made)));
                added++;
            }
            foreach (var row in both)
            {
                string made = WriteRecord(row.Game.Holder, place.Folder, " (game)", beforePlacing);
                if (slots.TryGetValue(row, out int s)) named.Add((s, System.IO.Path.GetFileName(made)));
                keptBoth++;
            }
            if (place.Book is not null && named.Count > 0)
            {
                var file = JsonNode.Parse(File.ReadAllText(bookPath)) as JsonObject ?? new JsonObject();
                if (file["slots"] is not JsonObject slotsJson) file["slots"] = slotsJson = new JsonObject();
                LibraryOperations.WriteShownSlots(place.Folder, file, named.Select(n => n.Name).ToList());
                foreach (var (slot, name) in named) slotsJson[slot.ToString()] = name;
                Library.WriteAllTextSafely(bookPath, file.ToJsonString(Library.IndentedOptions));
            }
        }
        int collisionsKept = plan.Collisions.Count(c => !c.KeepBoth && !c.IsBookOwn);
        return new ImportResult(added, keptBoth, plan.UpToDate, collisionsKept, skippedBooks);
    }

    /// <summary>
    /// Writes a record into <paramref name="folder"/> as <see cref="Library.Import"/> does, but never over anything:
    /// a name that has appeared since it was chosen gives the next free one.
    /// </summary>
    private static string WriteRecord(JsonObject holder, string folder, string suffix, Action<string>? beforePlacing)
    {
        string kind = Library.KindOf(holder)!;
        var content = (JsonObject)holder[kind]!;
        string? label = LabelOf(content);
        if (kind != "blueprint_book")
        {
            string fallback = kind == "blueprint" ? "Unnamed blueprint" : "Unnamed planner";
            return WriteNew(folder, Library.SafeName(label, fallback) + suffix, Library.BlueprintExtension, BlueprintString.Encode(holder), beforePlacing);
        }

        string dir;
        string stem = Library.SafeName(label, "Unnamed book") + suffix;
        while (true)
        {
            dir = Library.UniquePath(folder, stem, "");
            beforePlacing?.Invoke(dir);
            if (Directory.Exists(dir) || File.Exists(dir)) continue;
            Directory.CreateDirectory(dir);
            break;
        }
        var book = new JsonObject();
        var slots = new JsonObject();
        foreach (var (key, value) in content)
        {
            if (key != "blueprints")
            {
                book[key] = value?.DeepClone();
                continue;
            }
            book[key] = new JsonArray();
            if (value is not JsonArray children) continue;
            int next = 0;
            foreach (var child in children.OfType<JsonObject>())
            {
                int index = child["index"] is JsonValue iv && iv.TryGetValue(out int i) ? i : next;
                next = index + 1;
                var inner = new JsonObject();
                foreach (var (ck, cv) in child)
                    if (ck != "index") inner[ck] = cv?.DeepClone();
                if (Library.KindOf(inner) is null) continue;
                string made = WriteRecord(inner, dir, "", beforePlacing);
                slots[index.ToString()] = System.IO.Path.GetFileName(made);
            }
        }
        var file = new JsonObject { ["book"] = book, ["slots"] = slots };
        string bookFile = System.IO.Path.Combine(dir, Library.BookFile);
        string temp = System.IO.Path.Combine(dir, Guid.NewGuid().ToString("N") + ".tmp");
        File.WriteAllText(temp, file.ToJsonString(Library.IndentedOptions), new UTF8Encoding(false));
        File.Move(temp, bookFile, overwrite: false);
        return dir;
    }

    /// <summary>A new file under a free name, moved into place without overwriting; the next free name if it was taken meanwhile.</summary>
    private static string WriteNew(string folder, string name, string extension, string text, Action<string>? beforePlacing)
    {
        string temp = System.IO.Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
        File.WriteAllText(temp, text, new UTF8Encoding(false));
        try
        {
            while (true)
            {
                string path = Library.UniquePath(folder, name, extension);
                beforePlacing?.Invoke(path);
                try
                {
                    File.Move(temp, path, overwrite: false);
                    return path;
                }
                catch (IOException) when (File.Exists(path) || Directory.Exists(path))
                {
                    // Taken since it was chosen: try the next free name.
                }
            }
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    // ---- Declined records (§4.1) ----

    public static HashSet<string> LoadDeclined(string path)
    {
        try
        {
            if (JsonNode.Parse(File.ReadAllText(path))?["declined"] is JsonArray list)
                return list.Select(n => n?.GetValue<string>()).OfType<string>().ToHashSet(StringComparer.Ordinal);
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException or InvalidOperationException or UnauthorizedAccessException) { }
        return new HashSet<string>(StringComparer.Ordinal);
    }

    /// <summary>Remembers the rows left unticked and forgets those ticked (call after Import, never after Cancel).</summary>
    public static void SaveDeclined(string path, ISet<string> declined, ImportPlan plan)
    {
        foreach (var row in plan.New)
        {
            declined.Remove(Hash(OldKey(row.Record)));
            if (row.Ticked) declined.Remove(Hash(row.Key));
            else declined.Add(Hash(row.Key));
        }
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        var json = new JsonObject { ["declined"] = new JsonArray(declined.Order(StringComparer.Ordinal).Select(s => (JsonNode)s).ToArray()) };
        Library.WriteAllTextSafely(path, json.ToJsonString(Library.IndentedOptions));
    }
}
