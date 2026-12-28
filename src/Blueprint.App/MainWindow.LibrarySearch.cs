using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Blueprint.Library;

namespace Blueprint.App;

/// <summary>
/// The library's search (docs/library-search.md): a magnifier on the library's title opens a box that filters the tree
/// as you type. The tree keeps its nodes; rows the search leaves out collapse (<see cref="LibraryNode.IsShown"/>).
/// </summary>
public partial class MainWindow
{
    private LibrarySearch.Query _searchQuery = LibrarySearch.Query.Parse("");
    private HashSet<string>? _savedExpansion;                    // the user's own expansion, saved when a search starts (§5.3)
    private readonly HashSet<string> _keptShown = new(StringComparer.OrdinalIgnoreCase);      // rows made or moved while searching (§5.2)
    private readonly Dictionary<string, bool> _handExpansion = new(StringComparer.OrdinalIgnoreCase); // opened or closed by hand while searching
    private readonly HashSet<string> _filterExpanded = new(StringComparer.OrdinalIgnoreCase); // what the search itself expanded
    private string? _selectedPath;                                // the selection, kept in the model (§5.2)
    private LibraryNode? _selectedModel;

    private bool Searching => !_searchQuery.IsEmpty;

    // ---- The box ----

    private void LibrarySearchButton_Click(object sender, RoutedEventArgs e)
    {
        if (LibrarySearchButton.IsChecked == true) OpenLibrarySearch();
        else CloseLibrarySearch();
    }

    private void OpenLibrarySearch()
    {
        ShowLibraryIfHidden(); // docs/library-panel.md §1
        LibrarySearchButton.IsChecked = true;
        LibrarySearchPanel.Visibility = Visibility.Visible;
        LibrarySearchBox.Focus();
        LibrarySearchBox.SelectAll();
    }

    /// <summary>Closes the box; closing clears the search (§2.1).</summary>
    private void CloseLibrarySearch()
    {
        LibrarySearchButton.IsChecked = false;
        LibrarySearchPanel.Visibility = Visibility.Collapsed;
        bool focused = LibrarySearchBox.IsKeyboardFocusWithin;
        LibrarySearchBox.Text = ""; // clears the filter (TextChanged)
        if (focused) FocusSelectedRow();
    }

    private void LibrarySearchClear_Click(object sender, RoutedEventArgs e)
    {
        LibrarySearchBox.Text = "";
        LibrarySearchBox.Focus();
    }

    private void LibrarySearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        bool empty = LibrarySearchBox.Text.Length == 0;
        LibrarySearchPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        LibrarySearchClear.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        var query = LibrarySearch.Query.Parse(LibrarySearchBox.Text);
        bool was = Searching;
        if (!was && !query.IsEmpty)
            _savedExpansion = AllNodes.Where(n => n.IsExpanded).Select(n => n.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _searchQuery = query;
        _keptShown.Clear();
        _handExpansion.Clear();
        if (Searching) ApplySearch();
        else if (was) ClearSearch();
    }

    /// <summary>Down or Enter in the box: the first match is selected (and opens, as any selection does), the focus goes to the tree.</summary>
    private void LibrarySearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Down or Key.Enter) || Keyboard.Modifiers != ModifierKeys.None) return;
        e.Handled = true;
        var target = LibraryTree.SelectedItem is LibraryNode { IsShown: true } shown ? shown
            : AllNodes.FirstOrDefault(n => n.IsShown && (n.MatchSpans.Count > 0 || n.MatchNote is not null || !Searching));
        if (target is null) return;
        if (!target.IsSelected) target.IsSelected = true;
        FocusRow(target);
    }

    /// <summary>
    /// Ctrl+F (§2.2): the search of the window under the mouse (a picker over a building window wins), else the one
    /// whose search has the focus, else the library's. A window under the mouse with no search toggle is skipped.
    /// </summary>
    private bool SearchKey(KeyEventArgs e)
    {
        if (e.Key != Key.F || Keyboard.Modifiers != ModifierKeys.Control) return false;
        if (PickerOpen && PickerPanel.IsMouseOver && PickerSearchButton.Visibility == Visibility.Visible) OpenSearchOf(PickerSearchButton, PickerSearch, () => PickerSearch_Click(PickerSearchButton, new RoutedEventArgs()));
        else if (PalettePanel.Visibility == Visibility.Visible && PalettePanel.IsMouseOver) OpenSearchOf(PaletteSearchButton, PaletteSearch, () => PaletteSearchButton_Click(PaletteSearchButton, new RoutedEventArgs()));
        else if (SettingsOpen && BuildingWindow.IsMouseOver && BuildingSearchButton.Visibility == Visibility.Visible) OpenSearchOf(BuildingSearchButton, BuildingSearchBox, () => BuildingSearch_Click(BuildingSearchButton, new RoutedEventArgs()));
        else if (Keyboard.FocusedElement is TextBox focused && (focused == PickerSearch || focused == PaletteSearch || focused == BuildingSearchBox || focused == LibrarySearchBox)) focused.SelectAll();
        else OpenLibrarySearch();
        return true;
    }

    /// <summary>Opens a window's search as a click on its toggle does, or focuses it when it is open.</summary>
    private static void OpenSearchOf(System.Windows.Controls.Primitives.ToggleButton toggle, TextBox box, Action click)
    {
        if (box.Visibility != Visibility.Visible)
        {
            toggle.IsChecked = true;
            click();
        }
        box.Focus();
        box.SelectAll();
    }

    /// <summary>Esc in the library's box: with text, clears it; empty, closes the box (§2.2).</summary>
    private bool LibrarySearchEscape(KeyEventArgs e)
    {
        if (e.Key != Key.Escape || Keyboard.FocusedElement != LibrarySearchBox) return false;
        if (LibrarySearchBox.Text.Length > 0) LibrarySearchBox.Text = "";
        else CloseLibrarySearch();
        return true;
    }

    // ---- The filter ----

    /// <summary>The description and, for a book string, the items each row is searched by: read from the index once.</summary>
    private void PrepareForSearch(LibraryNode node)
    {
        if (node.SearchPrepared) return;
        node.SearchPrepared = true;
        if (node.IsVirtual || node.IsSaveRow) return;
        if (node.IsDirectory)
        {
            if (node.Description is { } d) node.FoldedDescription = LibrarySearch.Folded.Of(d);
            return;
        }
        if (_learned?.Files.TryGetValue(node.Path, out var entry) != true || entry is null) return;
        if (entry.Description is { } description) node.FoldedDescription = LibrarySearch.Folded.Of(description);
        if (entry.Inner is { Count: > 0 } inner) node.InnerItems = LibrarySearch.InnerItems(inner);
    }

    /// <summary>Filters the tree by the box's text (§3, §4), then the rows kept shown and the expansion made by hand.</summary>
    private void ApplySearch()
    {
        if (LibraryTree.ItemsSource is not IEnumerable<LibraryNode> roots) return;
        var all = roots.SelectMany(n => n.SelfAndDescendants()).ToList();
        foreach (var node in all) PrepareForSearch(node);
        var results = LibrarySearch.Filter(_searchQuery, roots, n => n.Children, n => !n.IsSaveRow && !n.IsVirtual,
            n => n.FoldedName, n => n.FoldedDescription, n => n.InnerItems, out int count);
        _filterExpanded.Clear();
        foreach (var node in all)
        {
            var r = results.GetValueOrDefault(node) ?? LibrarySearch.Result.Hidden;
            bool matched = r.State == LibrarySearch.State.Matched;
            node.IsShown = r.State != LibrarySearch.State.Hidden || node.IsSaveRow;
            node.MatchSpans = matched ? r.Spans : [];
            node.InnerMatches = matched ? r.Inner : [];
            node.MatchNote = !matched ? null
                : r.InDescription ? "in description"
                : r.Spans.Count == 0 && r.Inner.Count > 0 ? $"holds {r.Inner.Count} {(r.Inner.Count == 1 ? "match" : "matches")}"
                : null;
            node.IsExpanded = r.Expanded;
            if (r.Expanded) _filterExpanded.Add(node.Path);
        }
        foreach (var node in all)
        {
            if (!_keptShown.Contains(node.Path)) continue;
            node.IsShown = true;
            for (var p = node.Parent; p is not null; p = p.Parent)
            {
                p.IsShown = true;
                p.IsExpanded = true;
            }
        }
        foreach (var node in all)
            if (_handExpansion.TryGetValue(node.Path, out bool open)) node.IsExpanded = open;
        LibrarySearchCount.Text = count == 0 ? "Nothing by that name." : $"{count} found";
        LibrarySearchCount.Visibility = Visibility.Visible;
    }

    /// <summary>The search cleared: every row shows, the user's expansion comes back, the selection stays in view (§5.3).</summary>
    private void ClearSearch()
    {
        var saved = _savedExpansion ?? [];
        _savedExpansion = null;
        _filterExpanded.Clear();
        LibrarySearchCount.Visibility = Visibility.Collapsed;
        LibraryNode? selected = null;
        foreach (var node in AllNodes)
        {
            node.IsShown = true;
            node.MatchSpans = [];
            node.InnerMatches = [];
            node.MatchNote = null;
            node.IsExpanded = saved.Contains(node.Path);
            if (_selectedPath is not null && string.Equals(node.Path, _selectedPath, StringComparison.OrdinalIgnoreCase)) selected = node;
        }
        if (selected is null) return;
        for (var p = selected.Parent; p is not null; p = p.Parent) p.IsExpanded = true;
        // set again, so the tree selects it now that it has a container (no change, no event: so false first)
        bool restoring = _restoring;
        _restoring = true;
        try
        {
            selected.IsSelected = false;
            selected.IsSelected = true;
        }
        finally { _restoring = restoring; }
        Dispatcher.BeginInvoke(() => ContainerOf(selected)?.BringIntoView(), DispatcherPriority.Loaded);
    }

    /// <summary>
    /// Before a refresh while searching: the rows the user opened or closed by hand (they differ from what the search
    /// expanded) are remembered, so the rebuilt tree keeps them (§5.3).
    /// </summary>
    private void NoteHandExpansion()
    {
        if (!Searching) return;
        foreach (var node in AllNodes)
            if (node.IsShown && node.IsExpanded != _filterExpanded.Contains(node.Path)) _handExpansion[node.Path] = node.IsExpanded;
    }

    /// <summary>The selection, kept in the model: at most one node selected (§5.2).</summary>
    private void NoteSelection(LibraryNode node)
    {
        if (_selectedModel is { } old && old != node && old.IsSelected) old.IsSelected = false;
        _selectedModel = node;
        _selectedPath = node.Path;
    }

    // ---- Rows on screen ----

    private TreeViewItem? ContainerOf(LibraryNode node)
    {
        var chain = new Stack<LibraryNode>();
        for (var n = node; n is not null; n = n.Parent) chain.Push(n);
        ItemsControl parent = LibraryTree;
        TreeViewItem? item = null;
        while (chain.Count > 0)
        {
            var next = chain.Pop();
            item = parent.ItemContainerGenerator.ContainerFromItem(next) as TreeViewItem;
            if (item is null) return null;
            parent = item;
        }
        return item;
    }

    private void FocusRow(LibraryNode node) => Dispatcher.BeginInvoke(() =>
    {
        if (ContainerOf(node) is { } item)
        {
            item.BringIntoView();
            item.Focus();
        }
        else LibraryTree.Focus();
    }, DispatcherPriority.Loaded);

    private void FocusSelectedRow()
    {
        if (LibraryTree.SelectedItem is LibraryNode node) FocusRow(node);
        else LibraryTree.Focus();
    }
}

/// <summary>A row's name with the search's words highlighted: the accent colour, SemiBold (docs/library-search.md §4.2).</summary>
public static class LibraryHighlight
{
    public static readonly DependencyProperty NodeProperty = DependencyProperty.RegisterAttached(
        "Node", typeof(LibraryNode), typeof(LibraryHighlight), new PropertyMetadata(null, NodeChanged));

    public static LibraryNode? GetNode(DependencyObject d) => (LibraryNode?)d.GetValue(NodeProperty);
    public static void SetNode(DependencyObject d, LibraryNode? value) => d.SetValue(NodeProperty, value);

    // which text block shows which node, so a node's change redraws only its own text
    private static readonly ConditionalWeakTable<LibraryNode, List<WeakReference<TextBlock>>> Shown = new();

    private static void NodeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock text) return;
        if (e.NewValue is LibraryNode node)
        {
            var list = Shown.GetOrCreateValue(node);
            if (list.Count == 0) PropertyChangedEventManager.AddHandler(node, Redraw, nameof(LibraryNode.MatchSpans));
            list.Add(new WeakReference<TextBlock>(text));
        }
        Draw(text, e.NewValue as LibraryNode);
    }

    private static void Redraw(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not LibraryNode node || !Shown.TryGetValue(node, out var list)) return;
        list.RemoveAll(w => !w.TryGetTarget(out var t) || GetNode(t) != node);
        foreach (var w in list)
            if (w.TryGetTarget(out var t)) Draw(t, node);
    }

    private static void Draw(TextBlock text, LibraryNode? node)
    {
        text.Inlines.Clear();
        if (node is null) return;
        string name = node.Name;
        int at = 0;
        foreach (var span in node.MatchSpans)
        {
            if (span.Start < at || span.Start + span.Length > name.Length) continue; // overlapping words: the first wins
            if (span.Start > at) text.Inlines.Add(new Run(name[at..span.Start]));
            var hit = new Run(name.Substring(span.Start, span.Length)) { FontWeight = FontWeights.SemiBold };
            hit.SetResourceReference(TextElement.ForegroundProperty, "AccentBrush");
            text.Inlines.Add(hit);
            at = span.Start + span.Length;
        }
        if (at < name.Length) text.Inlines.Add(new Run(name[at..]));
    }
}
