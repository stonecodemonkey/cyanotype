using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// The palette: the game's "Set ghost cursor" window, floating over the canvas (m4-design §3). The game's item
/// groups that hold something placeable are its tabs, each subgroup a row of ten 40 px slots, padded to fourteen
/// rows. A click selects a slot; a double-click, or the green check, puts it in hand at the pressed quality and
/// closes the window, as the game's does. It opens centred every time, at normal quality, and drags by its title bar.
/// </summary>
public partial class MainWindow
{
    private const double SlotIcon = 26, TabIcon = 36;                                  // the settings window's
    private const double PickerSlot = 40, PickerSlotIcon = 32, PickerTabIcon = 44, QualityRowIcon = 24;
    private const int PickerColumns = 10, PaletteGridRows = 14, TabsPerRow = 6;

    private int _paletteGroup;
    private bool _paletteOpen;                 // open by the user's choice (hidden while a building's window is open)
    private string? _paletteSelected;          // the selected slot, as HandKey names it
    private string _rowQuality = "normal";     // the quality row's pressed quality
    private readonly List<(Image Image, IconLayer Layer, double Size)> _paletteIcons = [];     // tabs and qualities
    private readonly List<(Image Image, IconLayer Layer, double Size)> _paletteSlotIcons = []; // the grid's, rebuilt
    private readonly List<(ToggleButton Button, string Key, PaletteItem Item)> _paletteSlots = [];
    private readonly List<(ToggleButton Button, string Quality)> _qualityButtons = [];

    private bool PaletteOpen => _paletteOpen;

    /// <summary>
    /// Opens or closes the palette, as E opens and closes the game's windows; the choice is kept between runs.
    /// Each opening starts afresh: centred, normal quality pressed, the slot of what is in hand selected.
    /// </summary>
    private void SetPaletteOpen(bool open)
    {
        if (open && SettingsOpen) return; // one window at a time: E closes the building's window first
        if (open && !_paletteOpen) ResetPalette();
        _paletteOpen = open;
        UpdatePaletteVisibility();
        UpdateBar();
        if (_settings.ShowPalette != open)
        {
            _settings.ShowPalette = open;
            _settings.Save();
        }
    }

    /// <summary>One window at a time: a building's window hides the palette; closing it shows the palette again, afresh.</summary>
    private void UpdatePaletteVisibility()
    {
        bool shown = _paletteOpen && !SettingsOpen;
        if (shown && PalettePanel.Visibility != Visibility.Visible) ResetPalette();
        PalettePanel.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ResetPalette()
    {
        PaletteOffset.X = PaletteOffset.Y = 0;
        _rowQuality = "normal";
        _paletteSelected = _print is null ? HandKey : null;
        CloseSearch();
        ShowPalette();
    }

    private void PaletteClose_Click(object sender, RoutedEventArgs e) => SetPaletteOpen(false);

    /// <summary>Fills the palette from the game data.</summary>
    private void BuildPalette()
    {
        PaletteTabs.Children.Clear();
        _paletteIcons.Clear();
        PaletteRows.Width = PickerColumns * PickerSlot;
        PaletteScroll.Height = PaletteGridRows * PickerSlot + 2;
        // The scrollbar's margin is kept whether or not the grid scrolls, as the game's frame keeps it.
        PaletteScroll.Width = PickerColumns * PickerSlot + SystemParameters.VerticalScrollBarWidth;
        if (_prototypes is null) return;
        var groups = _prototypes.Palette;
        // Six to a row; fewer, on one row, widen to fill it; a short later row is filled out with empty cells.
        PaletteTabs.Columns = Math.Min(TabsPerRow, Math.Max(1, groups.Count));
        for (int i = 0; i < groups.Count; i++)
        {
            int index = i;
            var tab = new ToggleButton
            {
                Style = (Style)FindResource("PickerTab"),
                Content = PaletteIcon(groups[i].Icon, PickerTabIcon, _paletteIcons),
                ToolTip = Pretty(groups[i].Name),
            };
            tab.Click += (_, _) =>
            {
                _paletteGroup = index;
                CloseSearch();
                ShowPalette();
            };
            PaletteTabs.Children.Add(tab);
        }
        if (groups.Count > TabsPerRow)
            for (int k = groups.Count % TabsPerRow; k is > 0 and < TabsPerRow; k++)
                PaletteTabs.Children.Add(new Border { Style = (Style)FindResource("PickerEmptySlot"), Width = double.NaN, Height = 64, Margin = new Thickness(0, 0, 1, 1) });
        BuildQualityRow();
        ShowPalette();
    }

    /// <summary>
    /// The quality row along the bottom: one button per quality, the pressed one what the next building is taken
    /// at. Hidden, with its check, when the game data has only normal quality (the quality mod off).
    /// </summary>
    private void BuildQualityRow()
    {
        PaletteQualities.Children.Clear();
        _qualityButtons.Clear();
        var qualities = _prototypes?.Settings.Qualities ?? [];
        PaletteQualityRow.Visibility = qualities.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        if (qualities.Count <= 1) return;
        foreach (var q in qualities)
        {
            var button = new ToggleButton
            {
                Style = (Style)FindResource("PaletteSlot"),
                Content = q.Icon is { } icon ? PaletteIcon([icon], QualityRowIcon, _paletteIcons) : new TextBlock { Text = q.Name[..1].ToUpperInvariant() },
                ToolTip = Pretty(q.Name),
            };
            string name = q.Name;
            button.Click += (_, _) =>
            {
                _rowQuality = name; // pressing a quality only presses it; the check (or a double-click) takes at it
                MarkPalette();
            };
            // A double-click on a quality takes the selected slot at it, as the check would (the user, 2026-12-22).
            button.MouseDoubleClick += (_, e) =>
            {
                e.Handled = true;
                _rowQuality = name;
                PaletteCheck_Click(button, e);
            };
            _qualityButtons.Add((button, name));
            PaletteQualities.Children.Add(button);
        }
    }

    /// <summary>Shows the open group's rows, or what the search finds in every group.</summary>
    private void ShowPalette()
    {
        if (_prototypes is null) return;
        var groups = _prototypes.Palette;
        string search = PaletteSearch.Visibility == Visibility.Visible ? PaletteSearch.Text.Trim() : "";
        PaletteRows.Children.Clear();
        _paletteSlots.Clear();
        _paletteSlotIcons.Clear();
        for (int i = 0; i < groups.Count && i < PaletteTabs.Children.Count; i++)
            ((ToggleButton)PaletteTabs.Children[i]).IsChecked = search.Length == 0 && i == _paletteGroup;

        IEnumerable<IReadOnlyList<PaletteItem>> rows;
        if (search.Length > 0)
        {
            var found = groups.SelectMany(g => g.Rows).SelectMany(r => r)
                .Where(item => Pretty(item.Item).Contains(search, StringComparison.OrdinalIgnoreCase)
                               || item.Entity.Contains(search, StringComparison.OrdinalIgnoreCase))
                .ToList();
            rows = found.Count > 0 ? [found] : [];
        }
        else rows = _paletteGroup < groups.Count ? groups[_paletteGroup].Rows : [];

        int lines = 0;
        foreach (var row in rows)
        {
            // Each subgroup starts a row; a long one wraps; empty slots fill the end of its last row.
            for (int start = 0; start < row.Count; start += PickerColumns)
            {
                var line = new StackPanel { Orientation = Orientation.Horizontal };
                for (int k = start; k < start + PickerColumns; k++)
                {
                    if (k >= row.Count)
                    {
                        line.Children.Add(EmptySlot());
                        continue;
                    }
                    var item = row[k];
                    string key = SlotKey(item);
                    var slot = new ToggleButton
                    {
                        Style = (Style)FindResource("PickerSlot"),
                        Content = PaletteIcon(item.Icon, PickerSlotIcon, _paletteSlotIcons),
                        ToolTip = Pretty(item.Item),
                    };
                    var picked = item;
                    slot.Click += (_, _) => SelectSlot(key);
                    slot.MouseDoubleClick += (_, e) =>
                    {
                        e.Handled = true;
                        TakeFromPalette(picked);
                    };
                    _paletteSlots.Add((slot, key, item));
                    line.Children.Add(slot);
                }
                PaletteRows.Children.Add(line);
                lines++;
            }
        }
        if (search.Length > 0 && lines == 0)
        {
            PaletteRows.Children.Add(new TextBlock { Text = "Nothing by that name.", Opacity = 0.6, Margin = new Thickness(6, 6, 0, 6) });
            lines++;
        }
        // Padded to the window's fourteen rows with empty slots, as the game draws its grid.
        for (; lines < PaletteGridRows; lines++)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            for (int k = 0; k < PickerColumns; k++) line.Children.Add(EmptySlot());
            PaletteRows.Children.Add(line);
        }
        MarkPalette();
        ResolvePaletteIcons();
    }

    private Border EmptySlot() => new() { Style = (Style)FindResource("PickerEmptySlot") };

    private void SelectSlot(string key)
    {
        _paletteSelected = key;
        MarkPalette();
    }

    /// <summary>Takes a palette item at the pressed quality and closes the palette, as the game's Set ghost cursor does.</summary>
    private void TakeFromPalette(PaletteItem item)
    {
        if (item.Module)
        {
            // A module goes in the cursor: Ctrl+click on a machine fills its empty slots; a click opens its window.
            Take(null);
            SetCursorItem((item.Item, _rowQuality));
        }
        else if (item.Tile is { } tile) TakeTile(tile);
        else Take(item.Entity, _handDirection, _handMirror, _rowQuality);
        SetPaletteOpen(false);
    }

    private void PaletteCheck_Click(object sender, RoutedEventArgs e)
    {
        if (_paletteSlots.FirstOrDefault(s => s.Key == _paletteSelected) is { Button: not null } selected)
            TakeFromPalette(selected.Item);
    }

    /// <summary>Q with the mouse over a palette slot selects it (m4-design §3). True when it was over one.</summary>
    private bool SelectSlotUnderMouse()
    {
        if (!PaletteOpen || !PalettePanel.IsMouseOver) return false;
        foreach (var (button, key, _) in _paletteSlots)
            if (button.IsMouseOver)
            {
                SelectSlot(key);
                return true;
            }
        return true; // over the palette but no slot: nothing to do, and nothing on the canvas either
    }

    /// <summary>Shows the selected slot, the pressed quality, and whether the check has something to take.</summary>
    private void MarkPalette()
    {
        foreach (var (button, key, _) in _paletteSlots) button.IsChecked = key == _paletteSelected;
        foreach (var (button, quality) in _qualityButtons) button.IsChecked = quality == _rowQuality;
        PaletteCheck.IsEnabled = _paletteSelected is not null && _paletteSlots.Any(s => s.Key == _paletteSelected);
    }

    // ---- Search: every group at once ----

    private void PaletteSearchButton_Click(object sender, RoutedEventArgs e)
    {
        if (PaletteSearchButton.IsChecked == true)
        {
            PaletteSearch.Visibility = Visibility.Visible;
            PaletteSearch.Focus();
            ShowPalette();
        }
        else CloseSearch(showAgain: true);
    }

    /// <summary>Closes the search box and clears its filter: the open tab shows again.</summary>
    private void CloseSearch(bool showAgain = false)
    {
        bool was = PaletteSearch.Visibility == Visibility.Visible;
        PaletteSearchButton.IsChecked = false;
        PaletteSearch.Visibility = Visibility.Collapsed;
        PaletteSearch.Text = "";
        if (was && Keyboard.FocusedElement == PaletteSearch) Keyboard.Focus(this);
        if (showAgain || was) ShowPalette();
    }

    private bool SearchOpen => PaletteSearch.Visibility == Visibility.Visible;

    private void PaletteSearch_TextChanged(object sender, TextChangedEventArgs e) => ShowPalette();

    // ---- Dragging by the title bar ----

    private Point? _paletteDrag;   // where the mouse was, relative to the canvas area, at the last move

    private void PaletteTitle_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && FindParent<ButtonBase>(d) is not null) return;
        _paletteDrag = e.GetPosition(Canvas);
        PaletteTitleBar.CaptureMouse();
        e.Handled = true;
    }

    private void PaletteTitle_MouseMove(object sender, MouseEventArgs e)
    {
        if (_paletteDrag is not { } from) return;
        var at = e.GetPosition(Canvas);
        PaletteOffset.X += at.X - from.X;
        PaletteOffset.Y += at.Y - from.Y;
        _paletteDrag = at;
        KeepPaletteInside();
    }

    private void PaletteTitle_MouseUp(object sender, MouseButtonEventArgs e)
    {
        _paletteDrag = null;
        PaletteTitleBar.ReleaseMouseCapture();
    }

    /// <summary>Keeps the palette inside the canvas area (it opens centred; the offset moves it from there).</summary>
    private void KeepPaletteInside()
    {
        double roomX = Math.Max(0, (Canvas.ActualWidth - PalettePanel.ActualWidth) / 2);
        double roomY = Math.Max(0, (Canvas.ActualHeight - PalettePanel.ActualHeight) / 2);
        PaletteOffset.X = Math.Clamp(PaletteOffset.X, -roomX, roomX);
        PaletteOffset.Y = Math.Clamp(PaletteOffset.Y, -roomY, roomY);
    }

    private static T? FindParent<T>(DependencyObject? d) where T : DependencyObject
    {
        for (; d is not null; d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            if (d is T found) return found;
        return null;
    }

    // ---- Icons ----

    /// <summary>A palette item as <see cref="HandKey"/> names it.</summary>
    private static string SlotKey(PaletteItem item) => item.Tile is { } t ? "tile:" + t.Tile : item.Module ? "module:" + item.Item : item.Entity;

    /// <summary>An image for an icon; filled in when the picture has loaded.</summary>
    private static Image PaletteIcon(IReadOnlyList<IconLayer> icon, double size, List<(Image, IconLayer, double)> into)
    {
        var image = new Image { Width = size, Height = size };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        if (icon.Count > 0) into.Add((image, icon[0], size));
        return image;
    }

    /// <summary>Fills in the palette's and the settings window's icons that have loaded (runs again as more arrive).</summary>
    private void ResolvePaletteIcons()
    {
        if (Canvas.Icons is not { } icons) return;
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        foreach (var list in new[] { _paletteIcons, _paletteSlotIcons, _settingsIcons, _pickerIcons, _setupIcons, _paramIcons, _buildIcons })
            foreach (var (image, layer, size) in list)
                if (image.Source is null && icons.Get(layer, size * scale) is { } source) image.Source = source;
        foreach (var (image, sprite) in _settingsSprites)
            if (image.Source is null && icons.Sprite(sprite) is { } source) image.Source = source;
    }

    /// <summary>A prototype name as words: "assembling-machine-2" reads "Assembling machine 2".</summary>
    internal static string Pretty(string name)
    {
        string words = name.Replace('-', ' ');
        return words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];
    }
}
