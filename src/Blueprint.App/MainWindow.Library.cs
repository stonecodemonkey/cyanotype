using System.Diagnostics;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Blueprint.Format;
using Blueprint.Library;
using Microsoft.Win32;

namespace Blueprint.App;

/// <summary>The library tree: books are folders, blueprints files (docs/m2-plan.md).</summary>
public partial class MainWindow
{
    private const string DragFormat = "BlueprintDesigner.LibraryPath";

    private readonly Settings _settings = Settings.Load();
    private string? _libraryFolder;
    private FileSystemWatcher? _watcher;
    private DispatcherTimer? _refreshTimer;
    private string? _shownPath;     // the library file now on the canvas
    private int _showToken;         // newer selections win over slower loads
    private string? _shownNode;     // the tree item now shown (a book shows its active blueprint)
    private bool _restoring;        // selection set by a refresh, not the user
    private Point _dragStart;
    private LibraryNode? _dragNode;
    private bool _iconsHooked;
    private DispatcherTimer? _iconTimer;

    // The toolbar asks whether Copy is available while the window is still being built, before the tree exists.
    /// <summary>The selected file or folder; null when nothing is, or an empty slot is.</summary>
    /// A row the search hides counts as no selection (docs/library-search.md §5.2).
    private LibraryNode? SelectedNode => LibraryTree?.SelectedItem is LibraryNode { IsEmptySlot: false, IsVirtual: false, IsShown: true } node ? node : null;

    /// <summary>The selected row, an empty slot included; null when the search hides it.</summary>
    private LibraryNode? SelectedRow => LibraryTree?.SelectedItem is LibraryNode { IsShown: true } node ? node : null;

    private IEnumerable<LibraryNode> AllNodes =>
        LibraryTree?.ItemsSource is IEnumerable<LibraryNode> roots ? roots.SelectMany(n => n.SelfAndDescendants()) : [];

    /// <summary>Opens the library at start: the folder from the command line, else the settings, else asks.</summary>
    /// <param name="ask">Ask for a folder when none is set (the startup check has asked already).</param>
    private async Task OpenLibraryAsync(bool ask = true)
    {
        string? folder = _options.LibraryFolder ?? _settings.LibraryFolder;
        if (folder is null && ask)
        {
            MessageBox.Show(this, "Choose a folder for your blueprint library. Books become folders in it, and blueprints files.",
                "Cyanotype", MessageBoxButton.OK, MessageBoxImage.Information);
            folder = AskForLibraryFolder();
        }
        if (folder is null)
        {
            LibraryTitle.Text = "No library: use Library folder…";
            return;
        }
        await SetLibraryFolderAsync(folder, _options.Select ?? _settings.LastSelected);
    }

    private async void ShowEmptySlots_Click(object sender, RoutedEventArgs e)
    {
        _settings.ShowEmptySlots = !_settings.ShowEmptySlots;
        _settings.Save();
        await RefreshLibraryAsync();
    }

    /// <summary>The menu follows the selection and the settings.</summary>
    private void LibraryMenu_Opened(object sender, RoutedEventArgs e)
    {
        ShowEmptySlotsItem.IsChecked = _settings.ShowEmptySlots;
        AboutModItem.Visibility = AboutModSeparator.Visibility = SelectedRow is { Mod: ModRow.Mod } ? Visibility.Visible : Visibility.Collapsed;
        SetActiveItem.IsEnabled = SelectedNode is { Slot: not null, IsActive: false };
        NewPlatformItem.Visibility = _prototypes?.Starter is not null ? Visibility.Visible : Visibility.Collapsed;
        // a selection the search hides: the row's own commands are off (docs/library-search.md §5.2)
        bool hidden = LibraryTree.SelectedItem is LibraryNode { IsShown: false };
        EditInfoItem.Visibility = SelectedNode is { Kind: ItemKind.Blueprint or ItemKind.Book or ItemKind.DeconstructionPlanner or ItemKind.UpgradePlanner }
            ? Visibility.Visible : Visibility.Collapsed;
        foreach (var item in new[] { CopyStringItem, RevealItem, RenameItem, EditInfoItem, DeleteItem, ViewJsonItem }) item.IsEnabled = !hidden;
        if (hidden) SetActiveItem.IsEnabled = false;
    }

    /// <summary>The selected item becomes its book's active blueprint (what the game hands you when you pick the book up).</summary>
    private async void SetActive_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedNode is not { Slot: not null } node) return;
        try
        {
            if (!LibraryOperations.SetActive(node.Path)) return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message($"Couldn't change the book: {ex.Message}");
            return;
        }
        await RefreshLibraryAsync(node.Path);
        Message($"{node.Name} is now the active blueprint of {Path.GetFileName(Path.GetDirectoryName(node.Path))}");
    }

    private string? AskForLibraryFolder()
    {
        var dialog = new OpenFolderDialog { Title = "Choose your blueprint library folder" };
        if (_libraryFolder is not null) dialog.InitialDirectory = _libraryFolder;
        return dialog.ShowDialog(this) == true ? dialog.FolderName : null;
    }

    private async void ChooseLibrary_Click(object sender, RoutedEventArgs e)
    {
        if (AskForLibraryFolder() is { } folder) await SetLibraryFolderAsync(folder, null);
    }

    private async Task SetLibraryFolderAsync(string folder, string? select)
    {
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Message($"Can't open the library folder {folder}: {e.Message}");
            return;
        }
        _libraryFolder = folder;
        _settings.LibraryFolder = folder;
        _settings.Save();
        LibraryTitle.Text = Path.GetFileName(folder.TrimEnd('\\'));
        LibraryTitle.ToolTip = folder;
        WatchLibrary(folder);
        await RefreshLibraryAsync(select, show: select is not null);
    }

    /// <summary>Changes made outside the app (Explorer, another program) show up straight away.</summary>
    private void WatchLibrary(string folder)
    {
        _watcher?.Dispose();
        _refreshTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(400), DispatcherPriority.Background, async (_, _) =>
        {
            _refreshTimer!.Stop();
            await RefreshLibraryAsync();
        }, Dispatcher);
        _watcher = new FileSystemWatcher(folder)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite,
        };
        void Changed(object _, FileSystemEventArgs e)
        {
            if (e.FullPath.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) return; // our own safe writes
            Dispatcher.BeginInvoke(() =>
            {
                _refreshTimer.Stop();
                _refreshTimer.Start();
            });
        }
        _watcher.Created += Changed;
        _watcher.Deleted += Changed;
        _watcher.Renamed += Changed;
        _watcher.Changed += Changed;
        _watcher.EnableRaisingEvents = true;
    }

    /// <summary>
    /// Reloads the tree, keeping what was open and selected. <paramref name="select"/> picks a new
    /// selection; <paramref name="show"/> draws it even when it is already on the canvas.
    /// </summary>
    private async Task RefreshLibraryAsync(string? select = null, bool show = false)
    {
        if (_libraryFolder is not { } root) return;
        NoteHandExpansion();
        var expanded = AllNodes.Where(n => n.IsExpanded).Select(n => n.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // the selection from the model: a row the search hides keeps it (docs/library-search.md §5.2)
        string? selected = select ?? _selectedPath ?? SelectedRow?.Path;
        if (select is not null && Searching) _keptShown.Add(select); // made or moved while searching: shown until the text changes
        bool emptySlots = _settings.ShowEmptySlots || UnsavedInHand; // blueprint-tool §5: where the new blueprint can go
        bool folderSlots = UnsavedInHand; // blueprint-tool §5.1: plain folders and the root get a slot too
        var load = Task.Run(() => LibraryNode.Load(root, emptySlots, folderSlots));
        var learn = RefreshLearnedAsync(root); // mod-support §5.1: the whole library, read again only where it changed
        var nodes = await load;
        await learn;
        if (!string.Equals(root, _libraryFolder, StringComparison.OrdinalIgnoreCase)) return; // the folder changed meanwhile
        // toolbar-design §3: the Planners folder first after the Mods folder, above the folders sorted by name.
        if (nodes.FindIndex(n => n.IsDirectory && string.Equals(n.Path, Path.Combine(root, PlannersFolderName), StringComparison.OrdinalIgnoreCase)) is int at and > 0)
        {
            var planners = nodes[at];
            nodes.RemoveAt(at);
            nodes.Insert(0, planners);
        }
        // planners only in the Planners folder: no slot for a blueprint there; one for a pasted planner (small-functions §2)
        if (!UnsavedPlanner && nodes.FirstOrDefault(n => n.IsDirectory && SamePath(n.Path, Path.Combine(root, PlannersFolderName))) is { } plannerFolder)
            foreach (var slot in plannerFolder.Children.Where(c => c.IsFolderSlot).ToList()) plannerFolder.Children.Remove(slot);
        if (ModsFolder() is { } mods) nodes.Insert(0, mods); // mod-support §4: first, above Planners and the folders

        _restoring = !show;
        try
        {
            LibraryTree.ItemsSource = nodes;
            LibraryNode? hit = null;
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var node in nodes.SelectMany(n => n.SelfAndDescendants()))
            {
                paths.Add(node.Path);
                if (!Searching && expanded.Contains(node.Path)) node.IsExpanded = true;
                if (selected is not null && string.Equals(node.Path, selected, StringComparison.OrdinalIgnoreCase)) hit = node;
            }
            if (Searching)
            {
                // the search's text as it is now (it may have changed during the awaits); the saved expansion loses rows gone
                _searchQuery = LibrarySearch.Query.Parse(LibrarySearchBox.Text);
                _savedExpansion?.RemoveWhere(p => !paths.Contains(p));
                if (Searching) ApplySearch();
            }
            if (hit is not null)
            {
                for (var p = hit.Parent; p is not null; p = p.Parent) p.IsExpanded = true;
                hit.IsSelected = true;
                NoteSelection(hit);
            }
        }
        finally
        {
            _restoring = false;
        }
        ResolveIcons();
        ShowModThumbnails(nodes.SelectMany(n => n.SelfAndDescendants()));
        if (show && SelectedRow is { IsVirtual: false } now) await ShowNodeAsync(now);
    }

    /// <summary>
    /// Fills in the tree's icons from the game's images. Images load in the background, so this
    /// runs again as they arrive, until every icon that can be shown is.
    /// </summary>
    private void ResolveIcons()
    {
        if (_prototypes is null || Canvas.Icons is not { } icons) return;
        ResolvePaletteIcons();
        if (!_iconsHooked)
        {
            _iconsHooked = true;
            _iconTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(150), DispatcherPriority.Background, (_, _) =>
            {
                _iconTimer!.Stop();
                ResolveIcons();
            }, Dispatcher);
            icons.IconLoaded += () => Dispatcher.BeginInvoke(() =>
            {
                if (!_iconTimer.IsEnabled) _iconTimer.Start();
            });
        }
        double pixels = 16 * VisualTreeHelper.GetDpi(this).DpiScaleX;
        foreach (var node in AllNodes)
        {
            if (node.IconsDone || node.Signals.Count == 0) continue;
            var images = new List<ImageSource>();
            bool waiting = false;
            foreach (var (type, name, _) in node.Signals)
            {
                if (_prototypes.SignalIcon(type, name) is not { } layer) continue; // unknown here (a mod not loaded): leave it out
                if (icons.Get(layer, pixels) is { } image) images.Add(image);
                else waiting = true;
            }
            // Show what has arrived (an icon that never loads must not hold the others back).
            if (images.Count != node.IconImages.Count)
            {
                node.IconImages.Clear();
                foreach (var image in images) node.IconImages.Add(image);
            }
            node.IconsDone = !waiting;
        }
    }

    private async void LibraryTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is not LibraryNode node) return;
        NoteSelection(node); // before any return: the selection is kept in the model (docs/library-search.md §5.2)
        if (_restoring) return;
        if (node.IsVirtual) return; // a Mods row: the canvas stays as it is (mod-support §4)
        // A refresh (after an auto-save, say) selects the same item again once the tree is built,
        // later than _restoring covers: showing it again would read the file afresh and lose the undo.
        if (string.Equals(node.Path, _shownNode, StringComparison.OrdinalIgnoreCase)) return;
        _settings.LastSelected = node.Path;
        _settings.Save();
        await ShowNodeAsync(node);
    }

    /// <summary>Draws a library item: a blueprint itself; a book its selected blueprint, as the game does.</summary>
    private async Task ShowNodeAsync(LibraryNode node)
    {
        int token = ++_showToken;
        _shownNode = node.Path;
        if (node.IsFolderSlot)
        {
            Message($"Click to put the blueprint in {(SamePath(node.Book!, _libraryFolder!) ? "the library" : Path.GetFileName(node.Book))}.");
            return;
        }
        if (node.IsEmptySlot)
        {
            Message($"Slot {node.Slot + 1} of {Path.GetFileName(node.Book)} is empty: drag a blueprint here, or paste one (Ctrl+V)");
            return;
        }
        string? path = node.Path;
        for (int depth = 0; path is not null && Directory.Exists(path) && depth < 16; depth++)
        {
            if (!LibraryOperations.IsBook(path))
            {
                Message($"{Path.GetFileName(path)}: a folder");
                return;
            }
            path = LibraryOperations.ActiveItem(path);
        }
        if (path is null || Directory.Exists(path))
        {
            Message($"{node.Name}: an empty book");
            return;
        }
        switch (LibraryOperations.KindOf(path))
        {
            case ItemKind.DeconstructionPlanner:
                if (!Mouse.LeftButton.HasFlag(MouseButtonState.Pressed)) // selected by the keyboard: Enter takes it
                    Message($"{Path.GetFileNameWithoutExtension(path)}: a deconstruction planner. Enter or a click takes it in hand; a right click opens its settings");
                return;
            case ItemKind.UpgradePlanner:
                if (!Mouse.LeftButton.HasFlag(MouseButtonState.Pressed))
                    Message($"{Path.GetFileNameWithoutExtension(path)}: an upgrade planner. Enter or a click takes it in hand; a right click opens its settings");
                return;
        }
        BlueprintFile file;
        try
        {
            file = await Task.Run(() => BlueprintFile.Decode(File.ReadAllText(path)));
        }
        catch (Exception e) when (e is IOException or FormatException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            if (token == _showToken) Message($"{Path.GetFileName(path)}: not a blueprint string ({e.Message})");
            return;
        }
        if (token != _showToken) return; // the user has moved on
        if (file.Blueprints.Count == 0)
        {
            Message($"{Path.GetFileNameWithoutExtension(path)}: nothing to draw");
            return;
        }
        _file = file;
        _shownPath = path;
        ShowBlueprint(file.Blueprints[0].Blueprint);
        Message(path == node.Path ? "" : $"{node.Name}: showing its selected blueprint, {Path.GetFileNameWithoutExtension(path)}");
        CommandManager.InvalidateRequerySuggested();
    }

    /// <summary>The folder a paste or new item goes into: the selected folder, the selected file's folder, or the root.</summary>
    private string? TargetFolder => SelectedRow?.TargetFolder ?? _libraryFolder;

    /// <summary>Saves a pasted string into the library and selects it. False when there is no library.</summary>
    private async Task<bool> PasteIntoLibraryAsync(string text)
    {
        if (TargetFolder is not { } folder) return false;
        JsonObject holder;
        try
        {
            holder = BlueprintString.Decode(text) as JsonObject ?? throw new FormatException("not a JSON object");
        }
        catch (Exception e) when (e is FormatException or System.Text.Json.JsonException)
        {
            Message($"Not a blueprint string: {e.Message}");
            return true;
        }
        if (Library.Library.KindOf(holder) is null)
        {
            Message("That string holds no blueprint, book or planner.");
            return true;
        }
        await SaveIntoLibraryAsync(holder, folder);
        return true;
    }

    /// <summary>A new, empty blueprint in the selected folder or book (into the empty slot selected), shown at once.</summary>
    private async void NewBlueprint_Click(object sender, RoutedEventArgs e)
    {
        if (TargetFolder is not { } folder)
        {
            Message("Choose a library folder first.");
            return;
        }
        if (NameDialog.Ask(this, "New blueprint", "Name of the blueprint:", "New blueprint") is not { } name) return;
        await SaveIntoLibraryAsync(Format.Blueprint.CreateFile(name, _newVersion).Root, folder);
    }

    /// <summary>A new blueprint holding what the game's starter pack makes: the hub at the centre on its foundation.</summary>
    private async void NewPlatform_Click(object sender, RoutedEventArgs e)
    {
        if (_prototypes?.Starter is not { } starter) return;
        if (TargetFolder is not { } folder)
        {
            Message("Choose a library folder first.");
            return;
        }
        if (NameDialog.Ask(this, "New space platform", "Name of the platform:", "New platform") is not { } name) return;
        var file = Format.Blueprint.CreateFile(name, _newVersion);
        var blueprint = file.Blueprints[0].Blueprint;
        // As the game's starter pack writes its hub (m4-design-space §6 B3): two sections, the second inactive;
        // requests from buffers; missing construction materials requested; not providing to other platforms.
        var hub = new JsonObject
        {
            ["entity_number"] = 1, ["name"] = starter.Hub, ["position"] = new JsonObject { ["x"] = 0, ["y"] = 0 },
            ["request_filters"] = new JsonObject
            {
                ["sections"] = new JsonArray(new JsonObject { ["index"] = 1 }, new JsonObject { ["index"] = 2, ["active"] = false }),
                ["request_from_buffers"] = true,
            },
            ["request_missing_construction_materials"] = true,
            ["providing_to_other_platforms"] = false,
        };
        new AddEntities(blueprint, new Fragment([hub], [])).Do(blueprint);
        new SetTiles(starter.Tiles.Select(t => new BlueprintTile(t.Tile, t.X, t.Y))).Do(blueprint);
        await SaveIntoLibraryAsync(file.Root, folder);
    }

    /// <summary>Saves a blueprint, book or planner into the library, then selects and shows it.</summary>
    private async Task SaveIntoLibraryAsync(JsonObject holder, string folder)
    {
        string made;
        var slot = SelectedRow is { IsEmptySlot: true } empty ? empty : null;
        try
        {
            made = await Task.Run(() =>
            {
                string saved = LibraryOperations.Save(holder, folder);
                // Into the empty slot selected, else the book's first free one.
                return slot is { Book: { } book, Slot: { } index } ? LibraryOperations.MoveToSlot(saved, book, index) : saved;
            });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Message($"Couldn't save it: {e.Message}");
            return;
        }
        await RefreshLibraryAsync(made, show: true);
        Message($"Saved as {Path.GetRelativePath(_libraryFolder!, made)}");
    }

    /// <summary>The string for a library item: a file's own text, or a folder as a book.</summary>
    private static string StringOf(LibraryNode node) =>
        node.IsDirectory ? BlueprintString.Encode(Library.Library.Read(node.Path)) : File.ReadAllText(node.Path).Trim();

    private void LibraryTree_KeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.None) return;
        switch (e.Key)
        {
            case Key.Enter when UnsavedInHand && SelectedRow is { IsEmptySlot: true }:
                PutIntoSlot(SelectedRow);
                e.Handled = true;
                break;
            case Key.Enter when SelectedRow is { Mod: ModRow.Mod or ModRow.Building or ModRow.Missing } building:
                OpenModRow(building);
                e.Handled = true;
                break;
            case Key.Enter when IsPlannerFile(SelectedRow):
                Run(TakePlannerFileAsync(SelectedRow!.Path!));
                e.Handled = true;
                break;
            case Key.F2:
                Rename_Click(sender, e);
                e.Handled = true;
                break;
            case Key.Delete:
                Delete_Click(sender, e);
                e.Handled = true;
                break;
        }
    }

    private async void Rename_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedNode is not { } node) return;
        // The open blueprint: through its undo, as a label edit in its panel (blueprint-setup §3.1); a book string open
        // in the canvas: in the open file, so the next save writes nothing stale (§2).
        if (!node.IsDirectory && SamePath(node.Path, _editPath) && _editFile is not null && _history is not null)
        {
            CommitSetupText();
            if (!_editFile.IsBook)
            {
                if (NameDialog.Ask(this, "Rename", "New name:", _history.Blueprint.Label ?? "") is { } label) SetBlueprintLabel(label.Trim());
                return;
            }
            if (BookFields(node.Path) is { } open
                && NameDialog.Ask(this, "Rename", "New name:", BlueprintSetup.Label(open.Fields) ?? "") is { } bookLabel)
                SetBookField(node.Path, "label", BlueprintSetup.TextNode(bookLabel.Trim(), BlueprintSetup.LabelLimit));
            return;
        }
        string current = node.Name;
        try
        {
            // The label inside (it may hold characters a file name can't), else the name shown.
            if (node.Kind == ItemKind.Book && node.IsDirectory)
                current = LibraryOperations.ReadBookFile(node.Path)["book"]?["label"]?.GetValue<string>() ?? current;
            else if (!node.IsDirectory && Library.Library.Read(node.Path) is { } holder && Library.Library.KindOf(holder) is { } kind)
                current = holder[kind]?["label"]?.GetValue<string>() ?? current;
        }
        catch (Exception ex) when (ex is IOException or FormatException or System.Text.Json.JsonException or InvalidOperationException)
        {
        }
        if (NameDialog.Ask(this, "Rename", "New name:", current) is not { } name || name == current) return;
        try
        {
            FlushSave();
            string renamed = LibraryOperations.Rename(node.Path, name);
            EditedFileMoved(node.Path, renamed);
            await RefreshLibraryAsync(renamed);
            if (string.Equals(_shownPath, node.Path, StringComparison.OrdinalIgnoreCase)) _shownPath = renamed;
        }
        catch (Exception ex) when (ex is IOException or FormatException or UnauthorizedAccessException)
        {
            Message($"Couldn't rename it: {ex.Message}");
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedNode is not { } node) return;
        if (node.IsDirectory)
        {
            int files = node.SelfAndDescendants().Count(n => !n.IsDirectory && !n.IsEmptySlot);
            string what = node.Kind == ItemKind.Book ? "book" : "folder";
            if (MessageBox.Show(this, $"Delete the {what} \"{node.Name}\" and the {files} blueprint{(files == 1 ? "" : "s")} in it? It goes to the Recycle Bin.",
                    "Delete", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        }
        FlushSave();
        // Select a neighbour, so the tree doesn't jump to the top.
        // only rows the search shows (docs/library-search.md §5.2)
        var siblings = (node.Parent?.Children ?? (LibraryTree.ItemsSource as IList<LibraryNode>))?.Where(n => n.IsShown || n == node).ToList();
        int at = siblings?.IndexOf(node) ?? -1;
        string? next = siblings is not null && siblings.Count > 1 ? siblings[at + 1 < siblings.Count ? at + 1 : at - 1].Path : node.Parent?.Path;
        try
        {
            if (node.IsDirectory)
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(node.Path,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            else
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(node.Path,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            LibraryOperations.Forget(node.Path);
            EditedFileMoved(node.Path, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            Message($"Couldn't delete it: {ex.Message}");
            return;
        }
        // docs/library-panel.md §2: the open blueprint, or a book or folder holding it, deleted: closed now; the
        // neighbour selected below opens if it is a blueprint or book.
        if (_shownPath is { } shown && (SamePath(shown, node.Path) || shown.StartsWith(node.Path.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)))
            CloseBlueprint();
        Message($"{node.Name} went to the Recycle Bin");
        await RefreshLibraryAsync(next, show: true);
    }

    private async void NewBook_Click(object sender, RoutedEventArgs e)
    {
        if (TargetFolder is not { } folder) return;
        if (NameDialog.Ask(this, "New book", "Name of the book:", "New book") is not { } name) return;
        await RefreshLibraryAsync(LibraryOperations.NewBook(folder, name, _newVersion));
    }

    private async void NewFolder_Click(object sender, RoutedEventArgs e)
    {
        if (TargetFolder is not { } folder) return;
        if (NameDialog.Ask(this, "New folder", "Name of the folder (a plain folder, not a book):", "New folder") is not { } name) return;
        await RefreshLibraryAsync(LibraryOperations.NewFolder(folder, name));
    }

    private void ViewJson_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedNode is not { } node) return;
        try
        {
            var json = Library.Library.Read(node.Path).ToJsonString(Library.Library.IndentedOptions);
            new JsonWindow(this, node.Name, json).Show();
        }
        catch (Exception ex) when (ex is IOException or FormatException or System.Text.Json.JsonException)
        {
            Message($"Couldn't read it: {ex.Message}");
        }
    }

    private void ShowInExplorer_Click(object sender, RoutedEventArgs e)
    {
        if (RevealMod(SelectedRow)) return;
        string? path = SelectedNode?.Path ?? SelectedRow?.Book ?? _libraryFolder;
        // An empty slot or anything else without a file of its own: the nearest folder that exists, selected in its parent.
        while (path is not null && !File.Exists(path) && !Directory.Exists(path)) path = Path.GetDirectoryName(path);
        if (path is null) return;
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
    }

    /// <summary>A right click selects what it is on, so the menu acts on that.</summary>
    private void LibraryTree_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (DrillRow(e.OriginalSource) is not null) return; // opened on the button's release, the selection kept (blueprint-tool §5.1)
        if (ItemAt(e.OriginalSource) is { } item)
        {
            item.IsSelected = true;
            item.Focus();
        }
    }

    /// <summary>Whether a click landed on a row's expander arrow (the arrow's own drawing included).</summary>
    private static bool OnExpander(object source) =>
        source is DependencyObject d && FindParent<System.Windows.Controls.Primitives.ToggleButton>(d) is not null;

    /// <summary>About this mod, on a mod's right-click menu: its window (mod-support §4).</summary>
    private void AboutMod_Click(object sender, RoutedEventArgs e) => OpenModRow(SelectedRow);

    private void LibraryTree_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(LibraryTree);
        var row = ItemAt(e.OriginalSource)?.DataContext as LibraryNode;
        _downSlot = row is { IsEmptySlot: true } && !OnExpander(e.OriginalSource) ? row : null;
        // A click on a mod opens and closes it, as on a folder (its window: Enter, or About this mod on its right-click menu).
        if (row is { Mod: ModRow.Mod or ModRow.Folder or ModRow.Other or ModRow.NotInstalled } group && !OnExpander(e.OriginalSource))
        {
            group.IsExpanded = !group.IsExpanded;
            if (ItemAt(e.OriginalSource) is { } groupItem) groupItem.IsSelected = true;
            e.Handled = true;
            _dragNode = null;
            return;
        }
        // A click on a Mods building opens its window, and leaves the tree's selection where it was (mod-support §4).
        if (row is { Mod: ModRow.Building or ModRow.Missing } && !OnExpander(e.OriginalSource) && OpenModRow(row))
        {
            e.Handled = true;
            _dragNode = null;
            return;
        }
        _dragNode = row is { IsEmptySlot: false, IsVirtual: false } node ? node : null;
    }

    private void LibraryTree_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragNode is null) return;
        var moved = e.GetPosition(LibraryTree) - _dragStart;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        var node = _dragNode;
        _dragNode = null;
        DragDrop.DoDragDrop(LibraryTree, new DataObject(DragFormat, node.Path), DragDropEffects.Move | DragDropEffects.Copy);
    }

    /// <summary>
    /// Where a drop would go, or null when it can't: onto an empty slot, into that slot; onto a
    /// blueprint in a book, into its slot (the two swap); onto a folder or book, inside it; else
    /// into the folder of what it lands on. A folder can't go inside itself, nor move to where it is.
    /// </summary>
    private string? DropTarget(DragEventArgs e, out string? source, out bool copy, out int? slot)
    {
        source = e.Data.GetData(DragFormat) as string;
        copy = (e.KeyStates & DragDropKeyStates.ControlKey) != 0;
        slot = null;
        if (source is null) return null;
        var on = ItemAt(e.OriginalSource)?.DataContext as LibraryNode;
        if (on is { IsVirtual: true }) return null; // nothing can be dropped into the Mods folder
        string? target = on?.TargetFolder ?? _libraryFolder;
        if (on is { IsDirectory: false, Slot: { } s }) slot = s;
        if (target is null) return null;
        if (on is not null && string.Equals(on.Path, source, StringComparison.OrdinalIgnoreCase)) return null;
        if (Directory.Exists(source) && LibraryOperations.IsInside(target, source)) return null;
        if (slot is null && !copy && string.Equals(Path.GetDirectoryName(source), target, StringComparison.OrdinalIgnoreCase)) return null;
        return target;
    }

    private void LibraryTree_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = DropTarget(e, out _, out bool copy, out _) is null ? DragDropEffects.None : copy ? DragDropEffects.Copy : DragDropEffects.Move;
        e.Handled = true;
    }

    private async void LibraryTree_Drop(object sender, DragEventArgs e)
    {
        if (DropTarget(e, out string? source, out bool copy, out int? slot) is not { } target || source is null) return;
        e.Handled = true;
        try
        {
            FlushSave();
            string made = (copy, slot) switch
            {
                (true, { } s) => LibraryOperations.CopyToSlot(source, target, s),
                (false, { } s) => LibraryOperations.MoveToSlot(source, target, s),
                (true, null) => LibraryOperations.Copy(source, target),
                (false, null) => LibraryOperations.Move(source, target),
            };
            if (!copy && string.Equals(_shownPath, source, StringComparison.OrdinalIgnoreCase)) _shownPath = made;
            if (!copy) EditedFileMoved(source, made);
            await RefreshLibraryAsync(made);
            string where = LibraryOperations.SlotOf(made) is { } at
                ? $"slot {at + 1} of {Path.GetFileName(target)}"
                : Path.GetRelativePath(_libraryFolder!, made);
            Message($"{(copy ? "Copied" : "Moved")} to {where}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
        {
            Message($"Couldn't {(copy ? "copy" : "move")} it: {ex.Message}");
        }
    }

    /// <summary>The tree item an event came from, if any.</summary>
    private static TreeViewItem? ItemAt(object source)
    {
        for (var d = source as DependencyObject; d is not null; d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            if (d is TreeViewItem item) return item;
        return null;
    }

    /// <summary>
    /// The editor's keys (R, Q, Escape, Ctrl+Z, Ctrl+Y); and W, A, S, D pan the canvas wherever
    /// the focus is (not while typing), as in the game.
    /// </summary>
    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (IsAlt(e))
        {
            // The left Alt on its own turns alt mode on and off when let go, as the game's LALT; Alt+Tab and Alt+F4 leave
            // it be. Handled (either Alt), so Alt doesn't move the focus to the menu bar.
            if (!e.IsRepeat) _altAlone = e.SystemKey == Key.LeftAlt;
            e.Handled = true;
            return;
        }
        _altAlone = false;
        if (SearchKey(e)) // Ctrl+F: a search box (docs/library-search.md §2.2)
        {
            e.Handled = true;
            return;
        }
        if (LibraryPanelKey(e)) // Ctrl+L, Ctrl+W (docs/library-panel.md §3)
        {
            e.Handled = true;
            return;
        }
        if (BarKey(e))
        {
            e.Handled = true;
            return;
        }
        if (IsBuildModifier(e)) UpdateGhost(); // Shift and Ctrl+Shift change what a click would build
        if (EditorKey(e))
        {
            e.Handled = true;
            return;
        }
        if (Keyboard.FocusedElement is TextBox || Keyboard.FocusedElement == Canvas) return;
        if (e.Key is Key.W or Key.A or Key.S or Key.D && Canvas.StartPan(e.Key)) e.Handled = true;
    }

    private void Window_PreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (IsAlt(e))
        {
            if (_altAlone) SetAltMode(!Canvas.AltMode);
            _altAlone = false;
            e.Handled = true;
            return;
        }
        if (IsBuildModifier(e)) UpdateGhost();
    }

    private bool _altAlone; // Alt is down and no other key has been pressed since

    /// <summary>A mouse press while Alt is down: an Alt drag doesn't turn alt mode on or off when Alt is let go.</summary>
    private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e) => _altAlone = false;

    /// <summary>
    /// The bar's Alt keys, the game's (toolbar-design §5): Alt+C, Alt+G and Alt+R take copper, green and red wire,
    /// anywhere in the window but a text box; a building window stays open.
    /// </summary>
    private bool BarKey(KeyEventArgs e)
    {
        if (e.Key != Key.System || Keyboard.Modifiers != ModifierKeys.Alt || Keyboard.FocusedElement is TextBox) return false;
        switch (e.SystemKey)
        {
            case Key.C: ToggleWire(Tool.CopperWire); return true;
            case Key.G: ToggleWire(Tool.GreenWire); return true;
            case Key.R: ToggleWire(Tool.RedWire); return true;
            case Key.D: ToggleDeconstruct(); return true;
            case Key.U: ToggleUpgrade(); return true;
            case Key.B: ToggleBlueprintTool(); return true;
            default: return false;
        }
    }

    private static bool IsAlt(KeyEventArgs e) => e.Key == Key.System && e.SystemKey is Key.LeftAlt or Key.RightAlt;

    /// <summary>Turns alt mode on or off, and remembers it, as the game does.</summary>
    private void SetAltMode(bool on)
    {
        Canvas.AltMode = on;
        UpdateBar();
        if (_settings.AltMode != on)
        {
            _settings.AltMode = on;
            _settings.Save();
        }
    }

    private static bool IsBuildModifier(KeyEventArgs e) =>
        (e.Key == Key.System ? e.SystemKey : e.Key) is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl;
}
