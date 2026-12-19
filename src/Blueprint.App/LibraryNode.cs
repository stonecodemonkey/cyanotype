using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using Blueprint.Library;

namespace Blueprint.App;

/// <summary>A file or folder in the library tree.</summary>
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

    /// <summary>
    /// An item's icons; a book with none of its own shows its selected item's, as the game does
    /// (Starships shows the foundation tile of its first blueprint).
    /// </summary>
    private static IReadOnlyList<(string? Type, string Name)> IconsOf(string path)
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
    public IReadOnlyList<(string? Type, string Name)> Signals { get; }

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

    /// <summary>Whether it is its book's active blueprint (what the book shows, and what the game hands you).</summary>
    public bool IsActive { get; private set; }
    public LibraryNode? Parent { get; }
    public bool IsDirectory { get; }
    public ObservableCollection<LibraryNode> Children { get; } = [];

    /// <summary>The name shown: a folder's name, or a file's without ".txt".</summary>
    public string Name => IsEmptySlot ? "Empty slot" : IsDirectory ? System.IO.Path.GetFileName(Path) : System.IO.Path.GetFileNameWithoutExtension(Path);

    /// <summary>A Segoe Fluent Icons / MDL2 glyph for the kind.</summary>
    public string Glyph => IsEmptySlot ? "\uE739" : Kind switch // an empty square
    {
        ItemKind.Folder => "\uE8B7",                // folder
        ItemKind.Book => "\uE82D",                  // book
        ItemKind.Blueprint => "\uE7C3",             // page
        ItemKind.DeconstructionPlanner => "\uE74D", // bin
        ItemKind.UpgradePlanner => "\uE74A",        // up arrow
        _ => "\uE783",                              // error
    };

    public string ToolTip => IsEmptySlot ? $"Slot {Slot + 1}: drag or paste a blueprint here" : Kind switch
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
    public string TargetFolder => Book ?? (IsDirectory ? Path : System.IO.Path.GetDirectoryName(Path)!);

    /// <summary>
    /// The tree under a folder: its children in the library's order (books by slot), and theirs.
    /// With <paramref name="emptySlots"/>, a book also shows its empty slots: the gaps, and one
    /// after the last. Safe off the UI thread.
    /// </summary>
    public static List<LibraryNode> Load(string folder, bool emptySlots, LibraryNode? parent = null)
    {
        var result = new List<LibraryNode>();
        IReadOnlyList<(int? Slot, string Path)> children;
        bool book = LibraryOperations.IsBook(folder);
        try
        {
            children = book
                ? Library.Library.Slots(folder, LibraryOperations.ReadBookFile(folder))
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
                foreach (var child in Load(path, emptySlots, node)) node.Children.Add(child);
            result.Add(node);
        }
        if (emptySlots && book) result.Add(new LibraryNode(folder, next, parent));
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
