using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.Library;

/// <summary>What a library file or folder holds, for the tree's icon and what clicking it does.</summary>
public enum ItemKind { Folder, Book, Blueprint, DeconstructionPlanner, UpgradePlanner, Unreadable }

/// <summary>
/// Changes to the library that keep books whole: each one updates the slots in the book.json of
/// the books it touches. Paths are full paths; folder and file names come from labels.
/// </summary>
public static class LibraryOperations
{
    /// <summary>Whether a folder is a book (it has a book.json).</summary>
    public static bool IsBook(string folder) => File.Exists(Path.Combine(folder, Library.BookFile));

    /// <summary>A book's book.json, or an empty one when it can't be read.</summary>
    public static JsonObject ReadBookFile(string book)
    {
        try
        {
            return JsonNode.Parse(File.ReadAllText(Path.Combine(book, Library.BookFile))) as JsonObject ?? new JsonObject();
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException)
        {
            return new JsonObject();
        }
    }

    public static void WriteBookFile(string book, JsonObject file) =>
        Library.WriteAllTextSafely(Path.Combine(book, Library.BookFile), file.ToJsonString(Library.IndentedOptions));

    /// <summary>The kind of a file or folder, reading no more of a file than its first bytes.</summary>
    public static ItemKind KindOf(string path)
    {
        if (Directory.Exists(path)) return IsBook(path) ? ItemKind.Book : ItemKind.Folder;
        try
        {
            // The JSON starts {"blueprint": or {"deconstruction_planner": ...: inflate only its first bytes.
            string? head = JsonStart(path, 64);
            if (head is null) return ItemKind.Unreadable;
            string start = head.Replace(" ", "");
            if (start.StartsWith("{\"blueprint_book\"", StringComparison.Ordinal)) return ItemKind.Book;
            if (start.StartsWith("{\"blueprint\"", StringComparison.Ordinal)) return ItemKind.Blueprint;
            if (start.StartsWith("{\"deconstruction_planner\"", StringComparison.Ordinal)) return ItemKind.DeconstructionPlanner;
            if (start.StartsWith("{\"upgrade_planner\"", StringComparison.Ordinal)) return ItemKind.UpgradePlanner;
            return ItemKind.Unreadable;
        }
        catch (Exception e) when (e is IOException or FormatException or InvalidDataException or UnauthorizedAccessException)
        {
            return ItemKind.Unreadable;
        }
    }

    /// <summary>
    /// The first <paramref name="bytes"/> bytes of a blueprint file's JSON, inflating no more of
    /// it than that; null when the file isn't a blueprint string.
    /// </summary>
    private static string? JsonStart(string path, int bytes)
    {
        string text;
        // Base64 grows by 4/3 and zlib shrinks JSON several times over, so this much text is plenty.
        using (var reader = new StreamReader(path)) text = ReadUpTo(reader, Math.Max(4096, bytes * 2)).Trim();
        if (text.Length < 2 || text[0] != BlueprintString.VersionByte) return null;
        string body = text[1..];
        body = body[..(body.Length / 4 * 4)];
        using var zlib = new ZLibStream(new MemoryStream(Convert.FromBase64String(body)), CompressionMode.Decompress);
        var head = new byte[bytes];
        int n = 0, got;
        try
        {
            while (n < head.Length && (got = zlib.Read(head, n, head.Length - n)) > 0) n += got;
        }
        catch (InvalidDataException) when (n > 0)
        {
            // The text read ends mid-stream: what came out so far is still good.
        }
        return Encoding.UTF8.GetString(head, 0, n);
    }

    /// <summary>
    /// The icons a library item shows, in order: (signal type, name, quality), the type null for items and the quality
    /// null for normal. A book folder's come from its book.json; a file's from the start of its JSON, where the game
    /// writes them, so the blueprint is rarely decoded whole: past a long description (which comes first) it reads
    /// further, and only when neither the icons nor the entities have come by then does it decode the string
    /// (docs/blueprint-setup.md §3.4). Empty when it has none.
    /// </summary>
    public static IReadOnlyList<(string? Type, string Name, string? Quality)> ReadIcons(string path)
    {
        try
        {
            JsonNode? icons = null;
            if (Directory.Exists(path))
            {
                if (!IsBook(path)) return [];
                icons = ReadBookFile(path)["book"]?["icons"];
            }
            else
            {
                foreach (int bytes in new[] { 4096, 65536 })
                {
                    string? json = JsonStart(path, bytes);
                    if (json is null) return [];
                    if (IconsIn(json) is { } found)
                    {
                        icons = found;
                        break;
                    }
                    if (json.Contains("\"entities\"", StringComparison.Ordinal) || json.Length < bytes) break; // none, in the game's order
                }
                if (icons is null)
                {
                    var holder = Library.Read(path);
                    icons = Library.KindOf(holder) is { } kind && holder[kind] is JsonObject item
                        ? item["icons"] ?? item["settings"]?["icons"] : null;
                }
            }
            if (icons is not JsonArray list) return [];
            return list.OfType<JsonObject>()
                .OrderBy(i => i["index"] is JsonValue v && v.TryGetValue(out int n) ? n : 0)
                .Select(i => i["signal"] as JsonObject)
                .Where(sig => sig?["name"] is JsonValue)
                .Select(sig => (sig!["type"]?.GetValue<string>() is { } t && t != "item" ? t : null, sig["name"]!.GetValue<string>(),
                    sig["quality"]?.GetValue<string>() is { } q && q != "normal" ? q : null))
                .ToList();
        }
        catch (Exception e) when (e is IOException or FormatException or InvalidDataException or System.Text.Json.JsonException
                                      or InvalidOperationException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>The first <c>"icons"</c> array in a JSON start, or null when it isn't there whole.</summary>
    private static JsonNode? IconsIn(string json)
    {
        int at = json.IndexOf("\"icons\"", StringComparison.Ordinal);
        if (at < 0) return null;
        int open = json.IndexOf('[', at);
        int close = open < 0 ? -1 : MatchingBracket(json, open);
        return close < 0 ? null : JsonNode.Parse(json[open..(close + 1)]);
    }

    /// <summary>The index of the ']' closing the '[' at <paramref name="open"/>, skipping strings; -1 when cut off.</summary>
    private static int MatchingBracket(string json, int open)
    {
        int depth = 0;
        bool inString = false;
        for (int i = open; i < json.Length; i++)
        {
            char c = json[i];
            if (inString)
            {
                if (c == '\\') i++;
                else if (c == '"') inString = false;
            }
            else if (c == '"') inString = true;
            else if (c == '[') depth++;
            else if (c == ']' && --depth == 0) return i;
        }
        return -1;
    }

    private static string ReadUpTo(StreamReader reader, int count)
    {
        var buffer = new char[count];
        int n = reader.ReadBlock(buffer, 0, count);
        return new string(buffer, 0, n);
    }

    /// <summary>A folder's children in the tree's order: a book's by slot, a plain folder's as Explorer sorts.</summary>
    public static IReadOnlyList<string> ChildrenInOrder(string folder) =>
        IsBook(folder)
            ? Library.Slots(folder, ReadBookFile(folder)).Select(s => Path.Combine(folder, s.Name)).ToList()
            : Library.Children(folder).ToList();

    /// <summary>The file or folder in a book's selected slot (its active_index), or null.</summary>
    public static string? ActiveItem(string book)
    {
        var file = ReadBookFile(book);
        int active = file["book"]?["active_index"] is JsonValue v && v.TryGetValue(out int i) ? i : 0;
        var slots = Library.Slots(book, file);
        var hit = slots.FirstOrDefault(s => s.Index == active);
        if (hit.Name is null && slots.Count > 0) hit = slots[0];
        return hit.Name is null ? null : Path.Combine(book, hit.Name);
    }

    /// <summary>
    /// Makes a blueprint, planner or book its book's active blueprint (the book's active_index:
    /// what the game hands you when you pick the book up). False when its folder isn't a book.
    /// </summary>
    public static bool SetActive(string path)
    {
        string book = Path.GetDirectoryName(path)!;
        if (!IsBook(book) || SlotOf(path) is not { } slot) return false;
        var file = ReadBookFile(book);
        if (file["book"] is not JsonObject fields) file["book"] = fields = new JsonObject();
        if (fields["active_index"] is JsonValue v && v.TryGetValue(out int now) && now == slot) return true;
        fields["active_index"] = slot;
        WriteBookFile(book, file);
        return true;
    }

    /// <summary>Saves a decoded string into a folder (into the first free slot when it is a book). Returns the path made.</summary>
    public static string Save(JsonObject holder, string folder, string? unnamed = null)
    {
        string made = Library.Import(holder, folder, unnamed);
        AddToBook(folder, Path.GetFileName(made));
        return made;
    }

    /// <summary>A new, empty book in <paramref name="parent"/>.</summary>
    public static string NewBook(string parent, string label, long? version = null)
    {
        string dir = Library.UniquePath(parent, Library.SafeName(label, "New book"), "");
        Directory.CreateDirectory(dir);
        var book = new JsonObject
        {
            ["item"] = "blueprint-book",
            ["label"] = label,
            ["blueprints"] = new JsonArray(),
            ["active_index"] = 0,
        };
        if (version is { } v) book["version"] = v; // a new book is stamped as it is made (docs/small-functions.md §3a)
        WriteBookFile(dir, new JsonObject { ["book"] = book, ["slots"] = new JsonObject() });
        AddToBook(parent, Path.GetFileName(dir));
        return dir;
    }

    /// <summary>A new plain folder in <paramref name="parent"/>.</summary>
    public static string NewFolder(string parent, string name)
    {
        string dir = Library.UniquePath(parent, Library.SafeName(name, "New folder"), "");
        Directory.CreateDirectory(dir);
        AddToBook(parent, Path.GetFileName(dir));
        return dir;
    }

    /// <summary>
    /// Renames a blueprint, planner or book: its label inside, and its file or folder name to
    /// match. A plain folder just gets the new name. Returns the new path.
    /// </summary>
    public static string Rename(string path, string label)
    {
        string parent = Path.GetDirectoryName(path)!;
        string oldName = Path.GetFileName(path);
        string newPath;
        if (Directory.Exists(path))
        {
            string name = Library.SafeName(label, IsBook(path) ? "Unnamed book" : "New folder");
            newPath = SamePlaceOrUnique(path, parent, name, "");
            if (!string.Equals(newPath, path, StringComparison.Ordinal)) Directory.Move(path, newPath);
            if (IsBook(newPath))
            {
                var file = ReadBookFile(newPath);
                if (file["book"] is JsonObject book)
                {
                    book["label"] = label;
                    WriteBookFile(newPath, file);
                }
            }
        }
        else
        {
            var holder = Library.Read(path);
            string kind = Library.KindOf(holder) ?? throw new FormatException("Not a blueprint.");
            ((JsonObject)holder[kind]!)["label"] = label;
            newPath = SamePlaceOrUnique(path, parent, Library.SafeName(label, "Unnamed blueprint"), Library.BlueprintExtension);
            if (PathsEqual(newPath, path))
            {
                // The same file (a change of case only, on a file system that ignores case): write it
                // in place, then give it the new case. Deleting "the old path" would delete it.
                Library.WriteAllTextSafely(path, BlueprintString.Encode(holder));
                if (!string.Equals(newPath, path, StringComparison.Ordinal)) File.Move(path, newPath);
            }
            else
            {
                Library.WriteAllTextSafely(newPath, BlueprintString.Encode(holder));
                File.Delete(path);
            }
        }
        RenameInBook(parent, oldName, Path.GetFileName(newPath));
        return newPath;
    }

    /// <summary>
    /// Gives a blueprint or planner file the name its label asks for, moving it without rewriting it (the label is
    /// already in it), and its slot with it (docs/blueprint-setup.md §3.1). Nothing moves for an empty label, nor when
    /// the name already matches: the label made safe for a file name, or that with " (n)", in the same case. Otherwise
    /// the first free name of those is taken, the file's own counting as free, so "Foo (2)" relabelled "foo" becomes
    /// "foo" when it can. Returns the path it ends up at.
    /// </summary>
    public static string FollowLabel(string path, string? label)
    {
        if (string.IsNullOrEmpty(label)) return path;
        string parent = Path.GetDirectoryName(path)!;
        string extension = Path.GetExtension(path);
        string current = Path.GetFileNameWithoutExtension(path);
        string stem = Library.SafeName(label, "Unnamed blueprint");
        if (current == stem || (current.StartsWith(stem + " (", StringComparison.Ordinal) && current.EndsWith(')')
                && int.TryParse(current[(stem.Length + 2)..^1], out _)))
            return path;
        string target = Path.Combine(parent, stem + extension);
        for (int n = 2; (File.Exists(target) || Directory.Exists(target)) && !PathsEqual(target, path); n++)
            target = Path.Combine(parent, $"{stem} ({n}){extension}");
        if (string.Equals(target, path, StringComparison.Ordinal)) return path;
        File.Move(path, target); // a change of case only is a move too
        RenameInBook(parent, Path.GetFileName(path), Path.GetFileName(target));
        return target;
    }

    /// <summary>Moves a file or folder into another folder, out of its old book's slots and into the new one's first free slot.</summary>
    public static string Move(string path, string target)
    {
        string parent = Path.GetDirectoryName(path)!;
        if (PathsEqual(parent, target)) return path;
        if (Directory.Exists(path) && IsInside(target, path))
            throw new IOException("A folder can't go inside itself.");
        bool isDir = Directory.Exists(path);
        string name = isDir ? Path.GetFileName(path) : Path.GetFileNameWithoutExtension(path);
        string newPath = Library.UniquePath(target, name, isDir ? "" : Path.GetExtension(path));
        if (isDir) Directory.Move(path, newPath);
        else File.Move(path, newPath);
        Forget(parent, Path.GetFileName(path));
        AddToBook(target, Path.GetFileName(newPath));
        return newPath;
    }

    /// <summary>The slot a file or folder sits in, or null when its folder isn't a book.</summary>
    public static int? SlotOf(string path)
    {
        string parent = Path.GetDirectoryName(path)!;
        if (!IsBook(parent)) return null;
        string name = Path.GetFileName(path);
        foreach (var (index, slotName) in Library.Slots(parent, ReadBookFile(parent)))
            if (string.Equals(slotName, name, StringComparison.OrdinalIgnoreCase)) return index;
        return null;
    }

    /// <summary>
    /// Moves a file or folder into a slot of a book, from the same book or anywhere else. Onto a
    /// full slot the two swap, as in the game: what was there goes where the moved one came from
    /// (its slot, or its plain folder). Returns the moved item's new path.
    /// </summary>
    public static string MoveToSlot(string path, string book, int slot)
    {
        if (!IsBook(book)) throw new IOException("Only a book has slots.");
        if (Directory.Exists(path) && IsInside(book, path))
            throw new IOException("A folder can't go inside itself.");
        string parent = Path.GetDirectoryName(path)!;
        int? from = SlotOf(path);
        var file = ReadBookFile(book);
        var slots = SlotsAsShown(book, file);
        string? there = slots.GetValueOrDefault(slot);

        if (PathsEqual(parent, book))
        {
            string name = Path.GetFileName(path);
            if (from is { } f) slots.Remove(f);
            if (there is not null && from is { } back) slots[back] = there;
            slots[slot] = name;
            WriteSlots(book, file, slots);
            return path;
        }

        // From elsewhere: the one in the slot goes back where the moved one came from.
        if (there is not null && string.Equals(Path.Combine(book, there), path, StringComparison.OrdinalIgnoreCase)) return path;
        string moved = MoveFile(path, book);
        Forget(parent, Path.GetFileName(path));
        if (there is not null)
        {
            slots.Remove(slot);
            string swapped = MoveFile(Path.Combine(book, there), parent);
            if (from is { } back && IsBook(parent)) PutInSlot(parent, Path.GetFileName(swapped), back);
            else AddToBook(parent, Path.GetFileName(swapped));
        }
        slots[slot] = Path.GetFileName(moved);
        WriteSlots(book, file, slots);
        return moved;
    }

    /// <summary>Copies a file or folder into a slot of a book; onto a full slot, into the first free one instead.</summary>
    public static string CopyToSlot(string path, string book, int slot)
    {
        string made = Copy(path, book);
        var file = ReadBookFile(book);
        var slots = SlotsAsShown(book, file);
        if (slots.ContainsKey(slot)) return made;
        PutInSlot(book, Path.GetFileName(made), slot);
        return made;
    }

    /// <summary>Puts a file or folder already in a book into a free slot.</summary>
    private static void PutInSlot(string book, string name, int slot)
    {
        var file = ReadBookFile(book);
        var slots = SlotsAsShown(book, file);
        foreach (var key in slots.Where(p => string.Equals(p.Value, name, StringComparison.OrdinalIgnoreCase)).Select(p => p.Key).ToList())
            slots.Remove(key);
        slots[slot] = name;
        WriteSlots(book, file, slots);
    }

    /// <summary>A book's slots as the tree shows them (files it doesn't name included), to change and write back.</summary>
    private static SortedDictionary<int, string> SlotsAsShown(string book, JsonObject file) =>
        new(Library.Slots(book, file).ToDictionary(s => s.Index, s => s.Name));

    private static void WriteSlots(string book, JsonObject file, SortedDictionary<int, string> slots)
    {
        var json = new JsonObject();
        foreach (var (index, name) in slots) json[index.ToString()] = name;
        file["slots"] = json;
        WriteBookFile(book, file);
    }

    /// <summary>Moves a file or folder into a folder under a free name, touching no slots.</summary>
    private static string MoveFile(string path, string target)
    {
        bool isDir = Directory.Exists(path);
        string name = isDir ? Path.GetFileName(path) : Path.GetFileNameWithoutExtension(path);
        string newPath = Library.UniquePath(target, name, isDir ? "" : Path.GetExtension(path));
        if (isDir) Directory.Move(path, newPath);
        else File.Move(path, newPath);
        return newPath;
    }

    /// <summary>Copies a file or folder into another folder, as a move does but leaving the original.</summary>
    public static string Copy(string path, string target)
    {
        if (Directory.Exists(path) && IsInside(target, path))
            throw new IOException("A folder can't be copied inside itself.");
        // Through JSON, so a copied book gets fresh file names and slots that match them.
        return Save(Library.Read(path), target);
    }

    /// <summary>Takes a deleted file or folder out of its book's slots (call after deleting it).</summary>
    public static void Forget(string path) => Forget(Path.GetDirectoryName(path)!, Path.GetFileName(path));

    private static void Forget(string parent, string name)
    {
        if (!IsBook(parent)) return;
        var file = ReadBookFile(parent);
        if (file["slots"] is not JsonObject slots) return;
        foreach (var key in slots.Where(p => p.Value is JsonValue v && v.TryGetValue(out string? s) && s == name).Select(p => p.Key).ToList())
            slots.Remove(key);
        WriteBookFile(parent, file);
    }

    private static void AddToBook(string folder, string name)
    {
        if (!IsBook(folder)) return;
        var file = ReadBookFile(folder);
        if (file["slots"] is not JsonObject slots) file["slots"] = slots = new JsonObject();
        if (slots.Any(p => p.Value is JsonValue v && v.TryGetValue(out string? s) && s == name)) return;
        int free = 0;
        while (slots.ContainsKey(free.ToString())) free++;
        slots[free.ToString()] = name;
        WriteBookFile(folder, file);
    }

    private static void RenameInBook(string folder, string oldName, string newName)
    {
        if (!IsBook(folder) || oldName == newName) return;
        var file = ReadBookFile(folder);
        if (file["slots"] is not JsonObject slots) return;
        foreach (var key in slots.Where(p => p.Value is JsonValue v && v.TryGetValue(out string? s) && s == oldName).Select(p => p.Key).ToList())
            slots[key] = newName;
        WriteBookFile(folder, file);
    }

    /// <summary>The path for a new name: the same path when only the case or nothing changes, else a free one.</summary>
    private static string SamePlaceOrUnique(string path, string parent, string name, string extension)
    {
        string wanted = Path.Combine(parent, name + extension);
        return PathsEqual(wanted, path) ? wanted : Library.UniquePath(parent, name, extension);
    }

    private static bool PathsEqual(string a, string b) =>
        string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether <paramref name="path"/> is <paramref name="folder"/> or inside it.</summary>
    public static bool IsInside(string path, string folder)
    {
        string p = Path.GetFullPath(path).TrimEnd('\\') + "\\", f = Path.GetFullPath(folder).TrimEnd('\\') + "\\";
        return p.StartsWith(f, StringComparison.OrdinalIgnoreCase);
    }
}
