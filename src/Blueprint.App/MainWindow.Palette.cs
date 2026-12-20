using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// The palette under the library: the game's item groups as tabs, each subgroup a row of
/// buildings; a click puts one in hand. A search box finds buildings across every group.
/// </summary>
public partial class MainWindow
{
    private const double SlotIcon = 26, TabIcon = 36;

    private int _paletteGroup;
    private readonly List<(Image Image, IconLayer Layer, double Size)> _paletteIcons = [];
    private readonly List<(ToggleButton Button, string Entity)> _paletteSlots = [];

    private GridLength _paletteHeight = new(300);

    /// <summary>Opens or closes the palette, as E opens and closes the game's inventory; the choice is kept.</summary>
    private void SetPaletteOpen(bool open)
    {
        if (!open && PalettePanel.Visibility == Visibility.Visible && PaletteRow.ActualHeight > 0)
            _paletteHeight = new GridLength(PaletteRow.ActualHeight);
        PalettePanel.Visibility = PaletteSplitter.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        PaletteRow.MinHeight = open ? 80 : 0;
        PaletteRow.Height = open ? _paletteHeight : new GridLength(0);
        PaletteButton.IsChecked = open;
        if (_settings.ShowPalette != open)
        {
            _settings.ShowPalette = open;
            _settings.Save();
        }
    }

    private bool PaletteOpen => PalettePanel.Visibility == Visibility.Visible;

    private void PaletteButton_Click(object sender, RoutedEventArgs e) => SetPaletteOpen(PaletteButton.IsChecked == true);

    /// <summary>Fills the palette from the game data.</summary>
    private void BuildPalette()
    {
        PaletteTabs.Children.Clear();
        if (_prototypes is null) return;
        var groups = _prototypes.Palette;
        for (int i = 0; i < groups.Count; i++)
        {
            int index = i;
            var tab = new ToggleButton
            {
                Style = (Style)FindResource("PaletteTab"),
                Content = IconImage(groups[i].Icon, TabIcon),
                ToolTip = Pretty(groups[i].Name),
            };
            tab.Click += (_, _) =>
            {
                _paletteGroup = index;
                PaletteSearch.Text = "";
                ShowPalette();
            };
            PaletteTabs.Children.Add(tab);
        }
        ShowPalette();
    }

    /// <summary>Shows the chosen group's rows, or what the search finds.</summary>
    private void ShowPalette()
    {
        if (_prototypes is null) return;
        var groups = _prototypes.Palette;
        string search = PaletteSearch.Text.Trim();
        PaletteRows.Children.Clear();
        _paletteSlots.Clear();
        _paletteIcons.RemoveAll(p => p.Size == SlotIcon);
        for (int i = 0; i < PaletteTabs.Children.Count; i++)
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

        foreach (var row in rows)
        {
            var panel = new WrapPanel();
            foreach (var item in row)
            {
                var slot = new ToggleButton
                {
                    Style = (Style)FindResource("PaletteSlot"),
                    Content = IconImage(item.Icon, SlotIcon),
                    ToolTip = Pretty(item.Item),
                    IsChecked = SlotKey(item) == HandKey,
                };
                var picked = item;
                slot.Click += (_, _) =>
                {
                    if (SlotKey(picked) == HandKey) Take(null);
                    else if (picked.Tile is { } tile) TakeTile(tile);
                    else Take(picked.Entity, _handDirection, _handMirror);
                };
                _paletteSlots.Add((slot, SlotKey(item)));
                panel.Children.Add(slot);
            }
            PaletteRows.Children.Add(panel);
        }
        if (search.Length > 0 && PaletteRows.Children.Count == 0)
            PaletteRows.Children.Add(new TextBlock { Text = "Nothing by that name.", Opacity = 0.6, Margin = new Thickness(2, 4, 0, 0) });
        ResolvePaletteIcons();
    }

    private void PaletteSearch_TextChanged(object sender, TextChangedEventArgs e) => ShowPalette();

    /// <summary>Shows which building is in hand.</summary>
    private void MarkPaletteHand()
    {
        foreach (var (button, key) in _paletteSlots) button.IsChecked = key == HandKey;
    }

    /// <summary>A palette item as <see cref="HandKey"/> names it.</summary>
    private static string SlotKey(PaletteItem item) => item.Tile is { } t ? "tile:" + t.Tile : item.Entity;

    /// <summary>An image for an icon; filled in when the picture has loaded.</summary>
    private Image IconImage(IReadOnlyList<IconLayer> icon, double size)
    {
        var image = new Image { Width = size, Height = size };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        if (icon.Count > 0) _paletteIcons.Add((image, icon[0], size));
        return image;
    }

    /// <summary>Fills in the palette's icons that have loaded (runs again as more arrive).</summary>
    private void ResolvePaletteIcons()
    {
        if (Canvas.Icons is not { } icons) return;
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        foreach (var (image, layer, size) in _paletteIcons)
            if (image.Source is null && icons.Get(layer, size * scale) is { } source) image.Source = source;
        foreach (var (image, layer, size) in _settingsIcons)
            if (image.Source is null && icons.Get(layer, size * scale) is { } source) image.Source = source;
    }

    /// <summary>A prototype name as words: "assembling-machine-2" reads "Assembling machine 2".</summary>
    private static string Pretty(string name)
    {
        string words = name.Replace('-', ' ');
        return words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];
    }
}
