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

    private static void WriteBookFile(string book, JsonObject file) =>
        Library.WriteAllTextSafely(Path.Combine(book, Library.BookFile), file.ToJsonString(Library.IndentedOptions));

    /// <summary>The kind of a file or folder, reading no more of a file than its first bytes.</summary>
    public static ItemKind KindOf(string path)
    {
        if (Directory.Exists(path)) return IsBook(path) ? ItemKind.Book : ItemKind.Folder;
        try
        {
            // The JSON starts {"blueprint": or {"deconstruction_planner": ...: inflate only its first bytes.
            string text;
            using (var reader = new StreamReader(path)) text = ReadUpTo(reader, 4096).Trim();
            if (text.Length < 2 || text[0] != BlueprintString.VersionByte) return ItemKind.Unreadable;
            string body = text[1..];
            body = body[..(body.Length / 4 * 4)];
            using var zlib = new ZLibStream(new MemoryStream(Convert.FromBase64String(body)), CompressionMode.Decompress);
            var head = new byte[64];
            int n = 0, got;
            while (n < head.Length && (got = zlib.Read(head, n, head.Length - n)) > 0) n += got;
            string start = Encoding.UTF8.GetString(head, 0, n).Replace(" ", "");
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

    /// <summary>Saves a decoded string into a folder (into the first free slot when it is a book). Returns the path made.</summary>
    public static string Save(JsonObject holder, string folder)
    {
        string made = Library.Import(holder, folder);
        AddToBook(folder, Path.GetFileName(made));
        return made;
    }

    /// <summary>A new, empty book in <paramref name="parent"/>.</summary>
    public static string NewBook(string parent, string label)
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
            Library.WriteAllTextSafely(newPath, BlueprintString.Encode(holder));
            if (!string.Equals(newPath, path, StringComparison.Ordinal)) File.Delete(path);
        }
        RenameInBook(parent, oldName, Path.GetFileName(newPath));
        return newPath;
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
