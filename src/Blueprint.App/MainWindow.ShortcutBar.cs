using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// The game's shortcut bar at the bottom right of the canvas (docs/toolbar-design.md §2, §6 step 1): the game's own
/// buttons, icons and names, read from the user's install and game data; filled column by column, top then bottom,
/// in the prototypes' order; the palette's button in a column of its own after a gap.
/// </summary>
public partial class MainWindow
{
    /// <summary>The game's shortcuts the designer has, in the bar's order (the rest are left out, toolbar-design §2).</summary>
    private static readonly HashSet<string> BarShortcuts =
    [
        "toggle-alt-mode", "undo", "redo", "copy", "cut", "paste", "give-blueprint",
        "give-deconstruction-planner", "give-upgrade-planner",
        "give-copper-wire", "give-green-wire", "give-red-wire",
    ];

    /// <summary>The game's default keys for them (toolbar-design §5).</summary>
    private static readonly Dictionary<string, string> BarKeys = new()
    {
        ["toggle-alt-mode"] = "Alt", ["undo"] = "Ctrl+Z", ["redo"] = "Ctrl+Y", ["copy"] = "Ctrl+C", ["cut"] = "Ctrl+X",
        ["paste"] = "Ctrl+V", ["give-blueprint"] = "Alt+B", ["give-deconstruction-planner"] = "Alt+D", ["give-upgrade-planner"] = "Alt+U",
        ["give-copper-wire"] = "Alt+C", ["give-green-wire"] = "Alt+G", ["give-red-wire"] = "Alt+R",
    };

    private readonly Dictionary<string, ShortcutButton> _bar = [];
    private readonly Dictionary<string, string> _barNames = [];
    private ShortcutButton? _paletteBarButton;
    private GuiSprites? _gui;
    private GameLocale? _locale;

    /// <summary>Builds the bar once the game data is read.</summary>
    private void BuildShortcutBar()
    {
        if (_prototypes is null) return;
        if (_install is not null)
        {
            _gui ??= new GuiSprites(_install);
            _locale ??= GameLocale.Load(_install);
        }
        _bar.Clear();
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        int index = 0;
        foreach (var shortcut in _prototypes.Shortcuts.Where(s => BarShortcuts.Contains(s.Name)))
        {
            var icon = shortcut.Icon;
            var button = new ShortcutButton(_gui, shortcut.Style)
            {
                Picture = icon is null ? null : pixels => Canvas.Icons?.Get(icon, pixels),
            };
            string name = shortcut.LocaleKey is { } key && _locale?.Get(key) is { } text ? text : Pretty(shortcut.Name);
            _barNames[shortcut.Name] = name;
            string id = shortcut.Name;
            button.Click += () => BarClicked(id);
            button.RightClick += () => BarRightClicked(id);
            if (grid.ColumnDefinitions.Count <= index / 2) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(button, index / 2);
            Grid.SetRow(button, index % 2);
            grid.Children.Add(button);
            _bar[id] = button;
            index++;
        }
        // The palette: the designer's own, in a column of its own after a gap, in the top cell (toolbar-design §4).
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _paletteBarButton = new ShortcutButton(_gui, null) { Glyph = "\uE71D", ToolTip = "Palette (E)" };
        _paletteBarButton.Click += () => SetPaletteOpen(!PaletteOpen);
        Grid.SetColumn(_paletteBarButton, grid.ColumnDefinitions.Count - 1);
        grid.Children.Add(_paletteBarButton);

        // shortcut_bar_window_frame (padding 4 left and bottom) round shortcut_bar_inner_panel (the deep slot background).
        ShortcutBarHost.Child = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x31, 0x30, 0x31)),
            Padding = new Thickness(4, 4, 0, 4),
            Child = new Border { Background = new SolidColorBrush(Color.FromRgb(0x1F, 0x1E, 0x1F)), Child = grid },
        };
        if (Canvas.Icons is { } icons) icons.IconLoaded += () => Dispatcher.BeginInvoke(RepaintBar);
        UpdateBar();
    }

    private void RepaintBar()
    {
        foreach (var b in _bar.Values) b.InvalidateVisual();
    }

    private void BarClicked(string id)
    {
        switch (id)
        {
            case "toggle-alt-mode": SetAltMode(!Canvas.AltMode); break;
            case "undo": Undo(); break;
            case "redo": Redo(); break;
            case "copy": if (_tool == Tool.Copy) SetTool(Tool.None); else StartTool(cut: false); break;
            case "cut": if (_tool == Tool.Cut) SetTool(Tool.None); else StartTool(cut: true); break;
            case "paste": PasteIntoHand(); break;
            case "give-blueprint": ToggleBlueprintTool(); break;
            case "give-deconstruction-planner": ToggleDeconstruct(); break;
            case "give-upgrade-planner": ToggleUpgrade(); break;
            case "give-copper-wire": ToggleWire(Tool.CopperWire); break;
            case "give-green-wire": ToggleWire(Tool.GreenWire); break;
            case "give-red-wire": ToggleWire(Tool.RedWire); break;
        }
        Canvas.Focus();
    }

    /// <summary>The bar's lit and faint buttons and their tooltips, as things change (toolbar-design §2.1).</summary>
    private void UpdateBar()
    {
        if (_bar.Count == 0) return;
        bool open = _history is not null;
        void Set(string id, bool lit, bool faint, string? extra = null)
        {
            if (!_bar.TryGetValue(id, out var b)) return;
            b.Lit = lit && !faint;
            b.Faint = faint;
            string tip = (_locale ?? new GameLocale()).WithKey(_barNames.GetValueOrDefault(id) ?? id, BarKeys.GetValueOrDefault(id));
            b.ToolTip = extra is null ? tip : tip + "\n" + extra;
        }
        Set("toggle-alt-mode", Canvas.AltMode, false);
        var undo = _history?.NextUndo;
        var redo = _history?.NextRedo;
        Set("undo", false, undo is null, undo?.Description);
        Set("redo", false, redo is null, redo?.Description);
        string? closed = open ? null : "Open a blueprint first";
        Set("copy", _tool == Tool.Copy, !open, closed);
        Set("cut", _tool == Tool.Cut, !open, closed);
        Set("paste", false, !open, closed);
        Set("give-blueprint", _tool == Tool.Blueprint || DraftOpen, !open, closed);
        Set("give-copper-wire", _tool == Tool.CopperWire, !open, closed);
        Set("give-green-wire", _tool == Tool.GreenWire, !open, closed);
        Set("give-red-wire", _tool == Tool.RedWire, !open, closed);
        Set("give-deconstruction-planner", _tool == Tool.Deconstruct, !open, closed ?? "Right click: its filters");
        Set("give-upgrade-planner", _tool == Tool.Upgrade, !open, closed ?? "Right click: its mappers");
        if (_paletteBarButton is not null) _paletteBarButton.Lit = PaletteOpen;
    }

    /// <summary>The item a tool in hand shows by the cursor, as the game's (toolbar-design §2.1).</summary>
    private string? ToolItem => _tool switch
    {
        Tool.Copy => "copy-paste-tool",
        Tool.Cut => "cut-paste-tool",
        Tool.Blueprint => "blueprint",
        Tool.CopperWire => "copper-wire",
        Tool.RedWire => "red-wire",
        Tool.GreenWire => "green-wire",
        Tool.Deconstruct => "deconstruction-planner",
        Tool.Upgrade => "upgrade-planner",
        _ => null,
    };

    /// <summary>Shows the tool in hand by the cursor, unless a module or copied settings are there (they drop the tool).</summary>
    private void ShowToolCursor()
    {
        if (_cursorItem is not null || _copied is not null) return;
        var icon = ToolIcon();
        CursorItem.Source = icon;
        CursorItem.Visibility = icon is null ? Visibility.Collapsed : Visibility.Visible;
        if (icon is not null) MoveCursorItem();
        // While it loads (the first time a tool is taken) MoveCursorItem takes it on a later mouse move.
    }

    /// <summary>The icon of the tool in hand, or null with none, or while it loads.</summary>
    private ImageSource? ToolIcon() =>
        ToolItem is { } item && _prototypes?.SignalIcon("item", item) is { } layer && Canvas.Icons is { } icons
            ? icons.Get(layer, 32 * VisualTreeHelper.GetDpi(this).DpiScaleX)
            : null;
}
