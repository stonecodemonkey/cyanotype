using System.Runtime.InteropServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.Library;

/// <summary>
/// The library on disk: a blueprint (or planner) is a .txt file holding the game's string; a book
/// is a folder with a book.json holding the book's own fields and its slots; a plain folder groups
/// things without being a book. See docs/m2-plan.md.
/// </summary>
public static class Library
{
    public const string BookFile = "book.json";
    public const string BlueprintExtension = ".txt";

    /// <summary>The kinds of thing a blueprint string or a book slot can hold.</summary>
    public static readonly string[] Kinds = ["blueprint", "blueprint_book", "deconstruction_planner", "upgrade_planner"];

    /// <summary>Indented JSON that keeps labels readable (no \u escapes).</summary>
    public static readonly JsonSerializerOptions IndentedOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>The kind a holder object holds ("blueprint", "blueprint_book", ...), or null.</summary>
    public static string? KindOf(JsonObject holder) => Kinds.FirstOrDefault(k => holder[k] is JsonObject);

    /// <summary>
    /// Saves a decoded blueprint string into <paramref name="folder"/>: a blueprint or planner
    /// becomes a file, a book a folder (its books subfolders). Returns the path made.
    /// </summary>
    public static string Import(JsonObject holder, string folder, string? unnamed = null)
    {
        Directory.CreateDirectory(folder);
        string kind = KindOf(holder) ?? throw new FormatException("That string holds no blueprint, book or planner.");
        var content = (JsonObject)holder[kind]!;
        string? label = content["label"] is JsonValue v && v.TryGetValue(out string? s) ? s : null;

        if (kind != "blueprint_book")
        {
            string fallback = unnamed ?? (kind == "blueprint" ? "Unnamed blueprint" : "Unnamed planner");
            string path = UniquePath(folder, SafeName(label, fallback), BlueprintExtension);
            WriteAllTextSafely(path, BlueprintString.Encode(holder));
            return path;
        }

        string dir = UniquePath(folder, SafeName(label, "Unnamed book"), "");
        Directory.CreateDirectory(dir);
        // The book's own fields in their order; "blueprints" stays in place, empty, so the order comes back.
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
            foreach (var child in children.OfType<JsonObject>())
            {
                int index = child["index"] is JsonValue iv && iv.TryGetValue(out int i) ? i : FirstFree(slots);
                var inner = new JsonObject();
                foreach (var (ck, cv) in child)
                    if (ck != "index") inner[ck] = cv?.DeepClone();
                if (KindOf(inner) is null) continue; // an empty slot entry: nothing to keep
                string made = Import(inner, dir);
                slots[index.ToString()] = Path.GetFileName(made);
            }
        }
        var file = new JsonObject { ["book"] = book, ["slots"] = slots };
        WriteAllTextSafely(Path.Combine(dir, BookFile), file.ToJsonString(IndentedOptions));
        return dir;
    }

    /// <summary>
    /// Reads a file or folder back as the game's JSON: a file as its holder ({"blueprint": ...});
    /// a book folder as {"blueprint_book": ...} with its slots; a plain folder as a book of its
    /// contents in tree order.
    /// </summary>
    public static JsonObject Read(string path) => Read(path, sorted: false);

    /// <summary>
    /// Reads a file or folder as it is copied out to the game (docs/sorted-library.md §2): as <see cref="Read(string)"/>,
    /// but a book's contents, books inside it too, are numbered 0, 1, 2, ... in the tree's order, its active blueprint the same item.
    /// </summary>
    public static JsonObject ReadForGame(string path) => Read(path, sorted: true);

    /// <summary>
    /// A decoded string as it is copied out: a book's contents in the tree's order, by their labels made into file names
    /// (docs/sorted-library.md §2). Anything else is a plain copy. <paramref name="holder"/> isn't changed.
    /// </summary>
    public static JsonObject SortedForGame(JsonObject holder)
    {
        var copy = (JsonObject)holder.DeepClone();
        if (copy["blueprint_book"] is not JsonObject book || book["blueprints"] is not JsonArray children) return copy;
        var items = new List<(JsonObject Holder, int Slot, string Kind, string Name)>();
        foreach (var child in children.ToList())
        {
            children.Remove(child);
            if (child is not JsonObject inner || KindOf(inner) is not { } kind) continue; // an empty slot
            int slot = IntOf(inner["index"]) ?? items.Count;
            items.Add((SortedForGame(inner), slot, kind, NameOf((JsonObject)inner[kind]!, kind)));
        }
        if (items.Count == 0) return copy;
        int active = IntOf(book["active_index"]) ?? 0;
        var chosen = items.Any(i => i.Slot == active) ? items.First(i => i.Slot == active) : items.MinBy(i => i.Slot);
        var sorted = items.OrderBy(i => i.Kind == "blueprint_book" ? 0 : 1)
            .ThenBy(i => i.Name, Comparer<string>.Create(CompareNames)).ThenBy(i => i.Slot).ToList();
        for (int n = 0; n < sorted.Count; n++)
        {
            sorted[n].Holder["index"] = n;
            children.Add(sorted[n].Holder);
        }
        SetActiveIndex(book, sorted.FindIndex(i => ReferenceEquals(i.Holder, chosen.Holder)));
        return copy;
    }

    private static int? IntOf(JsonNode? node) => node is JsonValue v && v.TryGetValue(out int i) ? i : null;

    /// <summary>The file or folder name an item gets from its label.</summary>
    private static string NameOf(JsonObject content, string kind) =>
        SafeName(content["label"] is JsonValue v && v.TryGetValue(out string? s) ? s : null,
            kind switch { "blueprint" => "Unnamed blueprint", "blueprint_book" => "Unnamed book", _ => "Unnamed planner" });

    /// <summary>Writes a book's active_index; a book without one keeps none when it would say 0, which is what it means.</summary>
    private static void SetActiveIndex(JsonObject book, int index)
    {
        if (index != 0 || book.ContainsKey("active_index")) book["active_index"] = index;
    }

    private static JsonObject Read(string path, bool sorted)
    {
        if (File.Exists(path))
        {
            var holder = BlueprintString.Decode(File.ReadAllText(path)) as JsonObject
                ?? throw new FormatException($"{path} holds no blueprint.");
            return sorted ? SortedForGame(holder) : holder;
        }
        if (!Directory.Exists(path)) throw new FileNotFoundException("No such file or folder.", path);

        string bookPath = Path.Combine(path, BookFile);
        if (!File.Exists(bookPath))
        {
            var entries = new JsonArray();
            int n = 0;
            foreach (var child in Children(path))
            {
                var holder = Read(child, sorted);
                holder["index"] = n++;
                entries.Add(holder);
            }
            var plain = new JsonObject
            {
                ["item"] = "blueprint-book",
                ["label"] = Path.GetFileName(path),
                ["blueprints"] = entries,
                ["active_index"] = 0,
            };
            AddVersion(plain);
            return new JsonObject { ["blueprint_book"] = plain };
        }

        var file = JsonNode.Parse(File.ReadAllText(bookPath)) as JsonObject ?? throw new FormatException($"{bookPath} is not a JSON object.");
        var book = (file["book"] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject { ["item"] = "blueprint-book" };
        var list = new JsonArray();
        var slots = Slots(path, file);
        if (sorted)
        {
            string? active = LibraryOperations.ActiveItem(path);
            slots = Children(path).Select((p, n) => (n, Path.GetFileName(p))).ToList();
            int at = slots.ToList().FindIndex(s => string.Equals(Path.Combine(path, s.Name), active, StringComparison.OrdinalIgnoreCase));
            if (at >= 0) SetActiveIndex(book, at);
        }
        foreach (var (index, name) in slots)
        {
            var holder = Read(Path.Combine(path, name), sorted);
            holder["index"] = index;
            list.Add(holder);
        }
        book["blueprints"] = list;
        AddVersion(book);
        return new JsonObject { ["blueprint_book"] = book };
    }

    /// <summary>
    /// A book the designer made has no version; the game's books carry one. Give it the newest
    /// of its contents' versions (books from the game keep theirs untouched).
    /// </summary>
    private static void AddVersion(JsonObject book)
    {
        if (book.ContainsKey("version") || book["blueprints"] is not JsonArray children) return;
        long newest = 0;
        foreach (var child in children.OfType<JsonObject>())
            if (KindOf(child) is { } kind && child[kind]?["version"] is JsonValue v && v.TryGetValue(out long version))
                newest = Math.Max(newest, version);
        if (newest > 0) book["version"] = newest;
    }

    /// <summary>
    /// A book's slots in order: those book.json names whose file or folder is still there, then
    /// anything in the folder it doesn't name, each in the slot <see cref="FreeSlot"/> gives, but for
    /// <paramref name="except"/> (names just added, whose slots are still to be chosen).
    /// </summary>
    public static IReadOnlyList<(int Index, string Name)> Slots(string folder, JsonObject bookFile, IReadOnlyCollection<string>? except = null)
    {
        var result = new SortedDictionary<int, string>();
        var named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (bookFile["slots"] is JsonObject slots)
            foreach (var (key, value) in slots)
                if (int.TryParse(key, out int index) && value is JsonValue v && v.TryGetValue(out string? name)
                    && (File.Exists(Path.Combine(folder, name)) || Directory.Exists(Path.Combine(folder, name))))
                {
                    result[index] = name;
                    named.Add(name);
                }
        if (except is not null) named.UnionWith(except);
        int active = ActiveIndex(bookFile);
        foreach (var child in Children(folder))
        {
            string name = Path.GetFileName(child);
            if (named.Contains(name)) continue;
            result[FreeSlot(result.Keys, active)] = name;
        }
        return result.Select(p => (p.Key, p.Value)).ToList();
    }

    /// <summary>The slot number a book.json names as active; 0 when it names none.</summary>
    public static int ActiveIndex(JsonObject bookFile) => IntOf((bookFile["book"] as JsonObject)?["active_index"]) ?? 0;

    /// <summary>
    /// The slot the next item added to a book takes: the first free one. When the active number names an empty slot of a
    /// book that isn't empty, the one after both the last used and that number, so what is added never becomes the
    /// active blueprint by itself (docs/sorted-library.md §1).
    /// </summary>
    public static int FreeSlot(ICollection<int> used, int active)
    {
        if (used.Count > 0 && !used.Contains(active)) return Math.Max(used.Max(), active) + 1;
        int free = 0;
        while (used.Contains(free)) free++;
        return free;
    }

    /// <summary>
    /// A folder's contents in the tree's order (docs/sorted-library.md §1): books and folders, a book kept as a single
    /// file among them, then blueprints and planners, each by the name shown, as Explorer sorts.
    /// </summary>
    public static IEnumerable<string> Children(string folder)
    {
        var items = Directory.GetDirectories(folder).Select(d => (Path: d, Name: Path.GetFileName(d), Book: true))
            .Concat(Directory.GetFiles(folder, "*" + BlueprintExtension)
                .Select(f => (Path: f, Name: Path.GetFileNameWithoutExtension(f), Book: LibraryOperations.KindOf(f) == ItemKind.Book)));
        return items.OrderBy(i => i.Book ? 0 : 1).ThenBy(i => i.Name, Comparer<string>.Create(CompareNames))
            .ThenBy(i => i.Path, StringComparer.Ordinal).Select(i => i.Path).ToList();
    }

    /// <summary>
    /// Compares names as Explorer does: case ignored, numbers by value ("2" before "10"). The names come without ".txt":
    /// with it, "Foo (2)" sorts before "Foo".
    /// </summary>
    public static int CompareNames(string a, string b) => StrCmpLogicalW(a, b);

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int StrCmpLogicalW(string a, string b);

    private static int FirstFree(JsonObject slots)
    {
        int i = 0;
        while (slots.ContainsKey(i.ToString())) i++;
        return i;
    }

    private static readonly string[] Reserved =
        ["CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
         "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"];

    /// <summary>
    /// A file or folder name from a label: characters Windows refuses become spaces, runs of
    /// spaces shrink to one, trailing dots and spaces go, reserved names get an underscore, at
    /// most 120 characters. An empty result gives <paramref name="fallback"/>.
    /// </summary>
    public static string SafeName(string? label, string fallback)
    {
        var sb = new StringBuilder();
        foreach (char c in label ?? "")
            sb.Append(c < 32 || "\\/:*?\"<>|".Contains(c) ? ' ' : c);
        string name = string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (name.Length > 120) name = name[..120];
        name = name.TrimEnd('.', ' ');
        if (name.Length == 0) return fallback;
        string stem = name.Split('.')[0];
        if (Reserved.Contains(stem, StringComparer.OrdinalIgnoreCase)) name = "_" + name;
        return name;
    }

    /// <summary>A path in <paramref name="folder"/> nothing uses yet: the name, else "name (2)", "name (3)", ...</summary>
    public static string UniquePath(string folder, string name, string extension)
    {
        string path = Path.Combine(folder, name + extension);
        for (int n = 2; File.Exists(path) || Directory.Exists(path); n++)
            path = Path.Combine(folder, $"{name} ({n}){extension}");
        return path;
    }

    /// <summary>Writes to a temporary file first, then moves it into place, so a crash never leaves half a file.</summary>
    public static void WriteAllTextSafely(string path, string text)
    {
        string temp = path + ".tmp";
        File.WriteAllText(temp, text, new UTF8Encoding(false));
        File.Move(temp, path, overwrite: true);
    }
}
