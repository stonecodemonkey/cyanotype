using System.Linq;
using System.Windows;

namespace Blueprint.App;

/// <summary>View ▸ Theme (docs/theme.md §7): Cyanotype or Dark, at once, saved; greyed while a panel built in code is open.</summary>
public partial class MainWindow
{
    /// <summary>A panel built with the old theme's brushes, or holding typing not yet committed, is open (§7).</summary>
    private bool ThemePanelOpen =>
        SettingsOpen || SetupOpen || PickerOpen || PaletteOpen || ParamOpen || BuildOpen
        || Application.Current.Windows.OfType<JsonWindow>().Any();

    /// <summary>Called as the View menu opens: the current theme ticked, the items greyed while a panel is open.</summary>
    private void ViewMenu_Opened(object sender, RoutedEventArgs e)
    {
        ShowLibraryItem.IsChecked = LibraryShown; // docs/library-panel.md §1
        ShowCaptureItems();
        bool free = !ThemePanelOpen;
        ThemeCyanotypeItem.IsChecked = Themes.Current == ThemeName.Cyanotype;
        ThemeDarkItem.IsChecked = Themes.Current == ThemeName.Dark;
        foreach (var item in new[] { ThemeCyanotypeItem, ThemeDarkItem })
        {
            item.IsEnabled = free;
            item.ToolTip = free ? null : "Close the open window to change the theme";
        }
    }

    private void ThemeCyanotype_Click(object sender, RoutedEventArgs e) => SwitchTheme(ThemeName.Cyanotype);
    private void ThemeDark_Click(object sender, RoutedEventArgs e) => SwitchTheme(ThemeName.Dark);

    /// <summary>The palette replaced, the canvas's grid and every title bar set again, the choice saved (§7).</summary>
    private void SwitchTheme(ThemeName theme, bool save = true)
    {
        if (ThemePanelOpen || theme == Themes.Current) return;
        if (!Themes.Set(theme, out var error))
        {
            Message($"The {theme} theme couldn't be loaded: {error!.Message}");
            return;
        }
        ApplyThemeToCanvas();
        foreach (Window window in Application.Current.Windows) TitleBar.Apply(window);
        if (save)
        {
            _settings.Theme = theme.ToString();
            _settings.Save();
        }
        Message($"{theme} theme.");
    }

    /// <summary>The main canvas's grid lines in the theme's colour (§5).</summary>
    private void ApplyThemeToCanvas() => Canvas.GridColor = Themes.GridColor;
}
