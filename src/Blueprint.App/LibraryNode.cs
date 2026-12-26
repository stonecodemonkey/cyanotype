using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using Blueprint.GameData;
using Blueprint.Library;

namespace Blueprint.App;

/// <summary>What a row of the Mods folder is (docs/mod-support.md §4); None for files and folders.</summary>
public enum ModRow { None, Folder, Mod, Other, Building, NotInstalled, Missing }

/// <summary>A file or folder in the library tree, or a row of the virtual Mods folder.</summary>
public sealed class LibraryNode : INotifyPropertyChanged
{
    private bool _isExpanded;
    private bool _isSelected;

    private LibraryNode(string path, ItemKind kind, LibraryNode? parent, int? slot)
    {
        Path = path;
        Kind = kind;
        Parent = parent;
        Slot = slot;
        IsDirectory = Directory.Exists(path);
        Signals = kind == ItemKind.Unreadable ? [] : IconsOf(path);
    }

    /// <summary>A book's empty slot, shown so a blueprint can be dropped or pasted into it.</summary>
    private LibraryNode(string book, int slot, LibraryNode? parent)
    {
        // '<' can't be in a file name, so this path never names a real file.
        Path = System.IO.Path.Combine(book, $"<empty slot {slot}>");
        Kind = ItemKind.Folder;
        Parent = parent;
        Slot = slot;
        Book = book;
        Signals = [];
    }

    /// <summary>A plain folder's slot, at its end while an unsaved blueprint is in hand (blueprint-tool §5.1).</summary>
    private LibraryNode(string folder, LibraryNode? parent)
    {
        Path = System.IO.Path.Combine(folder, "<empty slot>");
        Kind = ItemKind.Folder;
        Parent = parent;
        Book = folder;
        Signals = [];
    }

    /// <summary>A row of the Mods folder: nothing on disk. Its path starts with '&lt;', which no file name can.</summary>
    private LibraryNode(ModRow row, string path, string label, LibraryNode? parent, IReadOnlyList<(string? Type, string Name, string? Quality)> signals)
    {
        Path = path;
        Kind = ItemKind.Folder;
        Parent = parent;
        Mod = row;
        _label = label;
        Signals = signals;
    }

    private readonly string? _label;

    /// <summary>Which Mods row it is; None for a file, folder or empty slot.</summary>
    public ModRow Mod { get; }

    /// <summary>A row of the Mods folder, which nothing on disk backs.</summary>
    public bool IsVirtual => Mod != ModRow.None;

    /// <summary>A Mods building row's entity.</summary>
    public string? Entity { get; private init; }

    /// <summary>Whether a Mods building can be taken: the palette offers it (rails through a planner wait for M5).</summary>
    public bool Takeable { get; private init; }

    /// <summary>A Mods mod row's mod.</summary>
    public ModInfo? ModInfo { get; private init; }

    public const string ModsPath = "<mods>";

    /// <summary>
    /// The Mods folder (mod-support §4): each enabled mod with buildings, in load order, holding its buildings; then
    /// Other mods. <paramref name="names"/> gives a building's name; <paramref name="takeable"/> whether the palette has it.
    /// </summary>
    public static LibraryNode ModsFolder(ModCatalog catalog, IReadOnlyDictionary<string, string> items,
        Func<string, string> names, Func<string, bool> takeable, IReadOnlyList<(string Name, int Buildings, int Files)> notInstalled)
    {
        var folder = new LibraryNode(ModRow.Folder, ModsPath, "Mods", null, []);
        void AddBuildings(LibraryNode parent, IEnumerable<string> buildings)
        {
            foreach (var b in buildings.OrderBy(names, StringComparer.CurrentCultureIgnoreCase))
                parent.Children.Add(new LibraryNode(ModRow.Building, parent.Path + "/" + b, names(b), parent,
                    items.TryGetValue(b, out var item) ? [(null, item, null)] : [])
                { Entity = b, Takeable = takeable(b) });
        }
        foreach (var mod in catalog.Mods)
        {
            var node = new LibraryNode(ModRow.Mod, ModsPath + "/" + mod.Name, $"{mod.Title} {mod.Version}", folder, []) { ModInfo = mod };
            AddBuildings(node, mod.Buildings);
            folder.Children.Add(node);
        }
        if (catalog.OtherBuildings.Count > 0)
        {
            var other = new LibraryNode(ModRow.Other, ModsPath + "/<other>", "Other mods", folder, []);
            AddBuildings(other, catalog.OtherBuildings);
            folder.Children.Add(other);
        }
        // Names the library uses that the game data lacks (§4): what a tester without a mod sees. Nothing here can be taken.
        if (notInstalled.Count > 0)
        {
            var missing = new LibraryNode(ModRow.NotInstalled, ModsPath + "/<missing>", "Not installed", folder, []);
            foreach (var (name, buildings, files) in notInstalled.OrderBy(n => n.Name, StringComparer.Ordinal))
                missing.Children.Add(new LibraryNode(ModRow.Missing, missing.Path + "/" + name,
                    $"{name}  ·  {buildings} in {files} {(files == 1 ? "blueprint" : "blueprints")}", missing, []) { Entity = name });
            folder.Children.Add(missing);
        }
        return folder;
    }

    /// <summary>
    /// An item's icons; a book with none of its own shows its selected item's, as the game does
    /// (Starships shows the foundation tile of its first blueprint).
    /// </summary>
    private static IReadOnlyList<(string? Type, string Name, string? Quality)> IconsOf(string path)
    {
        for (int depth = 0; depth < 8; depth++)
        {
            var icons = LibraryOperations.ReadIcons(path);
            if (icons.Count > 0 || !Directory.Exists(path) || !LibraryOperations.IsBook(path)) return icons;
            if (LibraryOperations.ActiveItem(path) is not { } active) return icons;
            path = active;
        }
        return [];
    }

    /// <summary>The icons the game shows for it (up to 4 signals), as (type, name); type null for items.</summary>
    public IReadOnlyList<(string? Type, string Name, string? Quality)> Signals { get; }

    /// <summary>The icons, once loaded: the window fills this in as the game's images arrive.</summary>
    public ObservableCollection<System.Windows.Media.ImageSource> IconImages { get; } = [];

    /// <summary>Whether every icon that can be shown is in <see cref="IconImages"/>.</summary>
    public bool IconsDone { get; set; }

    public string Path { get; }
    public ItemKind Kind { get; }

    /// <summary>Its slot in its book, or null in a plain folder.</summary>
    public int? Slot { get; }

    /// <summary>For an empty slot, its book; null for anything else.</summary>
    public string? Book { get; }

    public bool IsEmptySlot => Book is not null;

    /// <summary>A plain folder's slot (no slot number): what is put there goes into the folder.</summary>
    public bool IsFolderSlot => IsEmptySlot && Slot is null;

    /// <summary>Whether it is its book's active blueprint (what the book shows, and what the game hands you).</summary>
    public bool IsActive { get; private set; }
    public LibraryNode? Parent { get; }
    public bool IsDirectory { get; }
    public ObservableCollection<LibraryNode> Children { get; } = [];

    /// <summary>The name shown: a folder's name, or a file's without ".txt".</summary>
    public string Name => _label ?? (IsEmptySlot ? "Empty slot" : IsDirectory ? System.IO.Path.GetFileName(Path) : System.IO.Path.GetFileNameWithoutExtension(Path));

    /// <summary>A Segoe Fluent Icons / MDL2 glyph for the kind.</summary>
    public string Glyph => Mod switch
    {
        ModRow.Folder or ModRow.Mod or ModRow.Other => "\uEA86", // puzzle piece
        ModRow.Building => "\uE713",                          // gear
        ModRow.NotInstalled or ModRow.Missing => "\uE7BA",   // warning
        _ => IsEmptySlot ? "\uE739" : KindGlyph,               // an empty square
    };

    private string KindGlyph => Kind switch
    {
        ItemKind.Folder => "\uE8B7",                // folder
        ItemKind.Book => "\uE82D",                  // book
        ItemKind.Blueprint => "\uE7C3",             // page
        ItemKind.DeconstructionPlanner => "\uE74D", // bin
        ItemKind.UpgradePlanner => "\uE74A",        // up arrow
        _ => "\uE783",                              // error
    };

    // ---- The library's search (docs/library-search.md) ----

    private bool _isShown = true;
    private IReadOnlyList<LibrarySearch.Span> _matchSpans = [];
    private string? _matchNote;
    private IReadOnlyList<string> _innerMatches = [];
    private LibrarySearch.Folded? _foldedName;

    /// <summary>A book folder's description, from its book.json (files' descriptions are in the library index).</summary>
    public string? Description { get; private set; }

    /// <summary>The name folded for the search, once.</summary>
    public LibrarySearch.Folded FoldedName => _foldedName ??= LibrarySearch.Folded.Of(Name);

    /// <summary>The folded description and, for a book string, its items: filled in by the window from the index, once.</summary>
    public LibrarySearch.Folded? FoldedDescription { get; set; }
    public IReadOnlyList<LibrarySearch.InnerItem>? InnerItems { get; set; }
    public bool SearchPrepared { get; set; }

    /// <summary>Whether the search shows this row (always, with no search).</summary>
    public bool IsShown
    {
        get => _isShown;
        set
        {
            if (_isShown == value) return;
            _isShown = value;
            Changed(nameof(IsShown));
        }
    }

    /// <summary>The places in <see cref="Name"/> the search found its words, highlighted.</summary>
    public IReadOnlyList<LibrarySearch.Span> MatchSpans
    {
        get => _matchSpans;
        set
        {
            if (_matchSpans.SequenceEqual(value)) return;
            _matchSpans = value;
            Changed(nameof(MatchSpans));
        }
    }

    /// <summary>A muted note after the name: "in description", "holds 3 matches"; null for none.</summary>
    public string? MatchNote
    {
        get => _matchNote;
        set
        {
            if (_matchNote == value) return;
            _matchNote = value;
            Changed(nameof(MatchNote));
        }
    }

    /// <summary>A book string's items the search found, listed in its tooltip.</summary>
    public IReadOnlyList<string> InnerMatches
    {
        get => _innerMatches;
        set
        {
            if (_innerMatches.SequenceEqual(value)) return;
            _innerMatches = value;
            Changed(nameof(InnerMatches));
            Changed(nameof(ToolTip));
        }
    }

    private void Changed(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));

    public string ToolTip => InnerMatches.Count > 0 ? BaseToolTip + "\nFound inside:\n" + string.Join("\n", InnerMatches) : BaseToolTip;

    private string BaseToolTip => Mod switch
    {
        ModRow.Folder => "Your enabled mods' buildings, from the game data (nothing on disk here)",
        ModRow.Mod => $"{ModInfo?.Name} {ModInfo?.Version}\n{ModInfo?.Location}\nClick or Enter: what the designer knows of it",
        ModRow.Other => "Buildings no mod's locale or art claims",
        ModRow.Building => Takeable ? $"{Entity}\nClick or Enter: the fields its mod writes for it" : $"{Entity}\nPlaced with the rail planner (M5)",
        ModRow.NotInstalled => "Buildings your blueprints use that the game data doesn't have:\ntheir mods aren't installed or enabled. They can't be drawn or placed,\nand come back as they are on export.",
        ModRow.Missing => $"{Entity}\nNot in the game data: its mod isn't installed or enabled",
        _ => FileToolTip,
    };

    private string FileToolTip => IsFolderSlot ? "Click to put what is in hand in this folder"
        : IsEmptySlot ? $"Slot {Slot + 1}: drag or paste a blueprint here" : Kind switch
    {
        ItemKind.Unreadable => "Not a blueprint string: " + Path,
        _ => IsActive ? Path + "\nActive blueprint of its book" : Path,
    };

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded == value) return;
            _isExpanded = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsExpanded)));
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The folder a paste or drop onto this node goes into: itself if a folder, else its folder.</summary>
    public string? TargetFolder => IsVirtual ? null : Book ?? (IsDirectory ? Path : System.IO.Path.GetDirectoryName(Path)!);

    /// <summary>
    /// The tree under a folder: its children in the library's order (books by slot), and theirs.
    /// With <paramref name="emptySlots"/>, a book also shows its empty slots: the gaps, and one
    /// after the last; with <paramref name="folderSlots"/>, a plain folder (the root too) one slot at its end
    /// (blueprint-tool §5.1). Safe off the UI thread.
    /// </summary>
    public static List<LibraryNode> Load(string folder, bool emptySlots, bool folderSlots = false, LibraryNode? parent = null)
    {
        var result = new List<LibraryNode>();
        IReadOnlyList<(int? Slot, string Path)> children;
        bool book = LibraryOperations.IsBook(folder);
        try
        {
            var bookFile = book ? LibraryOperations.ReadBookFile(folder) : null;
            // the search reads a book folder's description (docs/library-search.md §3.1)
            if (parent is not null && bookFile?["book"]?["description"] is System.Text.Json.Nodes.JsonValue d
                && d.GetValueKind() == System.Text.Json.JsonValueKind.String) parent.Description = d.GetValue<string>();
            children = book
                ? Library.Library.Slots(folder, bookFile!)
                    .Select(s => ((int?)s.Index, System.IO.Path.Combine(folder, s.Name))).ToList()
                : Library.Library.Children(folder).Select(p => ((int?)null, p)).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return result;
        }
        string? active = book ? LibraryOperations.ActiveItem(folder) : null;
        int next = 0;
        foreach (var (slot, path) in children)
        {
            if (emptySlots && slot is { } s)
            {
                for (; next < s; next++) result.Add(new LibraryNode(folder, next, parent));
                next = s + 1;
            }
            var node = new LibraryNode(path, LibraryOperations.KindOf(path), parent, slot)
            {
                IsActive = string.Equals(path, active, StringComparison.OrdinalIgnoreCase),
            };
            if (node.IsDirectory)
                foreach (var child in Load(path, emptySlots, folderSlots, node)) node.Children.Add(child);
            result.Add(node);
        }
        if (emptySlots && book) result.Add(new LibraryNode(folder, next, parent));
        else if (folderSlots && !book) result.Add(new LibraryNode(folder, parent));
        return result;
    }

    /// <summary>This node and everything under it.</summary>
    public IEnumerable<LibraryNode> SelfAndDescendants()
    {
        yield return this;
        foreach (var child in Children)
            foreach (var n in child.SelfAndDescendants()) yield return n;
    }
}
