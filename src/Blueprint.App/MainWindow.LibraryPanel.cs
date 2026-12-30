using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Blueprint.App;

/// <summary>
/// Hiding the library and closing the blueprint (docs/library-panel.md). The library is only hidden, never rebuilt:
/// its selection, expanded rows and search stay as they were. A close empties the canvas and the library's selection,
/// and keeps the hand, as the game's cursor keeps what it holds.
/// </summary>
public partial class MainWindow
{
    private const double LibraryStripWidth = 28, LibraryMinWidth = 120, LibraryDefaultWidth = 280, SplitterWidth = 5;

    /// <summary>The width the library had while shown, restored when it is shown again.</summary>
    private double _libraryWidth = LibraryDefaultWidth;

    private bool LibraryShown => LibraryPanel.Visibility == Visibility.Visible;

    /// <summary>The library's width, as remembered, within 120 and half the window (§1).</summary>
    public static double ClampLibraryWidth(double? width, double windowWidth) =>
        Math.Max(LibraryMinWidth, Math.Min(width ?? LibraryDefaultWidth, Math.Max(LibraryMinWidth, windowWidth / 2)));

    /// <summary>At start: the library as it was left, at the width it was dragged to.</summary>
    private void ApplyLibrarySettings()
    {
        _libraryWidth = ClampLibraryWidth(_settings.LibraryWidth, ActualWidth > 0 ? ActualWidth : 1600);
        LibraryColumn.Width = new GridLength(_libraryWidth);
        if (!_settings.ShowLibrary) SetLibraryShown(false, keepView: false, save: false);
    }

    /// <summary>
    /// Shows or hides the library. The buildings stay still on screen: the canvas's view moves by as much as its
    /// left edge does (§1).
    /// </summary>
    private void SetLibraryShown(bool shown, bool keepView = true, bool save = true)
    {
        if (shown == LibraryShown) return;
        double before = keepView ? Canvas.TranslatePoint(new Point(0, 0), this).X : 0;
        if (shown)
        {
            LibraryColumn.MinWidth = LibraryMinWidth;
            LibraryColumn.Width = new GridLength(_libraryWidth);
            SplitterColumn.Width = new GridLength(SplitterWidth);
            LibrarySplitter.Visibility = Visibility.Visible;
            LibraryPanel.Visibility = Visibility.Visible;
            LibraryStrip.Visibility = Visibility.Collapsed;
        }
        else
        {
            if (LibraryColumn.ActualWidth >= LibraryMinWidth) _libraryWidth = LibraryColumn.ActualWidth;
            LibraryColumn.MinWidth = 0;
            LibraryColumn.Width = new GridLength(LibraryStripWidth);
            SplitterColumn.Width = new GridLength(0);
            LibrarySplitter.Visibility = Visibility.Collapsed;
            LibraryPanel.Visibility = Visibility.Collapsed;
            LibraryStrip.Visibility = Visibility.Visible;
            Canvas.Focus(); // not a search box or the tree: W, A, S, D pan only off a text box
        }
        if (keepView)
        {
            UpdateLayout();
            double dx = Canvas.TranslatePoint(new Point(0, 0), this).X - before;
            if (dx != 0) Canvas.SetView(new Point(Canvas.Origin.X + dx / Canvas.Scale, Canvas.Origin.Y), Canvas.Scale);
        }
        if (save && _settings.ShowLibrary != shown)
        {
            _settings.ShowLibrary = shown;
            _settings.Save();
        }
    }

    /// <summary>The library shown again when what the user is doing needs it (§1); nothing when it is shown.</summary>
    private void ShowLibraryIfHidden()
    {
        if (!LibraryShown) SetLibraryShown(true);
    }

    /// <summary>Nothing selected in the library; its expanded rows and scroll position stay.</summary>
    private void ClearLibrarySelection()
    {
        if (_selectedModel is { } selected) selected.IsSelected = false;
        _selectedPath = null;
        _selectedModel = null;
    }

    private void HideLibrary_Click(object sender, RoutedEventArgs e) => SetLibraryShown(false);
    private void ShowLibrary_Click(object sender, RoutedEventArgs e) => SetLibraryShown(true);
    private void LibraryStrip_MouseUp(object sender, MouseButtonEventArgs e) => SetLibraryShown(true);
    private void ShowLibraryItem_Click(object sender, RoutedEventArgs e) => SetLibraryShown(!LibraryShown);

    private void LibrarySplitter_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        _libraryWidth = LibraryColumn.ActualWidth;
        _settings.LibraryWidth = Math.Round(_libraryWidth);
        _settings.Save();
    }

    /// <summary>Ctrl+L and Ctrl+W, beside Ctrl+F: they work while typing and with a panel open (§3).</summary>
    private bool LibraryPanelKey(KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control) return false;
        if (e.Key == Key.L)
        {
            SetLibraryShown(!LibraryShown);
            return true;
        }
        if (e.Key == Key.W)
        {
            CloseBlueprint();
            return true;
        }
        return false;
    }

    // ---- Close the blueprint (§2) ----

    private void LibraryTopMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, sender)) return; // a submenu's own opening bubbles up here
        CloseBlueprintItem.IsEnabled = _blueprint is not null;
        FillWorldMenu();
    }

    private void CloseBlueprint_Click(object sender, RoutedEventArgs e) => CloseBlueprint();

    /// <summary>Closes the open blueprint: its edits saved, its panels closed, the canvas and the library's selection emptied; the hand kept.</summary>
    private void CloseBlueprint(bool save = true)
    {
        if (_blueprint is null) return;
        string name = _blueprint.Label is { Length: > 0 } label ? label : _shownPath is { } path ? System.IO.Path.GetFileNameWithoutExtension(path) : "the blueprint";
        // 1. typing committed, edits saved
        CommitSetupText();
        CommitPendingField();
        _history?.EndGroup();
        FlushSave();
        // 2. the blueprint's own panels, and nothing else
        if (_setup?.Kind == SetupKind.Blueprint) CloseSetup(commit: false);
        if (_newDraft is not null) CloseDraft();
        if (ParamOpen) CloseParametrise();
        if (SettingsOpen && _settingsOf is not null) CloseSettings();
        // 3. state that points into it
        StopRailPlan();
        _railDragFrom = null;
        _wireFrom = null;
        _selectBox = null;
        if (_tool is Tool.Copy or Tool.Cut or Tool.Blueprint) SetTool(Tool.None);
        // 4. its fields
        _file = null;
        _blueprint = null;
        _shownPath = null;
        _shownNode = null;
        _editFile = null;
        _editPath = null;
        _history = null;
        _surface = null;
        _showToken++;
        // 5. the canvas and the status bar
        ShowScene(null, null);
        Canvas.GridCell = null;
        Canvas.Problems = [];
        BlueprintHeader.Visibility = Visibility.Collapsed;
        EntitiesText.Text = "No blueprint";
        EntitiesText.ToolTip = null;
        UpdateUndoButtons();
        CommandManager.InvalidateRequerySuggested();
        UpdateGhost();
        // 6. nothing selected in the library, and nothing opened at the next start
        ClearLibrarySelection();
        if (save && _settings.LastSelected is not null)
        {
            _settings.LastSelected = null;
            _settings.Save();
        }
        Message($"Closed {name}.");
    }
}
