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

    private LibraryNode(string path, ItemKind kind, LibraryNode? parent)
    {
        Path = path;
        Kind = kind;
        Parent = parent;
        IsDirectory = Directory.Exists(path);
    }

    public string Path { get; }
    public ItemKind Kind { get; }
    public LibraryNode? Parent { get; }
    public bool IsDirectory { get; }
    public ObservableCollection<LibraryNode> Children { get; } = [];

    /// <summary>The name shown: a folder's name, or a file's without ".txt".</summary>
    public string Name => IsDirectory ? System.IO.Path.GetFileName(Path) : System.IO.Path.GetFileNameWithoutExtension(Path);

    /// <summary>A Segoe Fluent Icons / MDL2 glyph for the kind.</summary>
    public string Glyph => Kind switch
    {
        ItemKind.Folder => "\uE8B7",                // folder
        ItemKind.Book => "\uE82D",                  // book
        ItemKind.Blueprint => "\uE7C3",             // page
        ItemKind.DeconstructionPlanner => "\uE74D", // bin
        ItemKind.UpgradePlanner => "\uE74A",        // up arrow
        _ => "\uE783",                              // error
    };

    public string ToolTip => Kind switch
    {
        ItemKind.Unreadable => "Not a blueprint string: " + Path,
        _ => Path,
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
    public string TargetFolder => IsDirectory ? Path : System.IO.Path.GetDirectoryName(Path)!;

    /// <summary>The tree under a folder: its children in the library's order (books by slot), and theirs. Safe off the UI thread.</summary>
    public static List<LibraryNode> Load(string folder, LibraryNode? parent = null)
    {
        var result = new List<LibraryNode>();
        IReadOnlyList<string> children;
        try
        {
            children = LibraryOperations.ChildrenInOrder(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return result;
        }
        foreach (var path in children)
        {
            var node = new LibraryNode(path, LibraryOperations.KindOf(path), parent);
            if (node.IsDirectory)
                foreach (var child in Load(path, node)) node.Children.Add(child);
            result.Add(node);
        }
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
