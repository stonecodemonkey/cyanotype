using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Text.Json.Nodes;
using Blueprint.GameData;
using Blueprint.Library.Import;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// The import's review (docs/library-import.md §4): what is new, what collides, what is up to date, what only the
/// library has, and what was skipped. Modal, so the library holds still; nothing is written before Import.
/// </summary>
public sealed class ImportWindow : Window
{
    private readonly ImportPlan _plan;
    private readonly List<(NewRow Row, TextBlock Place)> _newRows = [];
    private readonly List<(CollisionRow Row, RadioButton Mine, RadioButton Both)> _collisionRows = [];
    private readonly Prototypes? _prototypes;
    private readonly BlueprintCanvas _mine, _game;
    private readonly TextBlock _mineTitle = new(), _gameTitle = new(), _pictureNote = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Grid _pictures;
    private Border? _selected;
    private bool _syncing;

    public ImportWindow(Window owner, ImportPlan plan, string source, Prototypes? prototypes, IconCache? icons, SpriteCache? sprites)
    {
        _plan = plan;
        _prototypes = prototypes;
        _mine = new BlueprintCanvas { Icons = icons, Sprites = sprites, GridColor = Themes.GridColor }; // docs/theme.md §5
        _game = new BlueprintCanvas { Icons = icons, Sprites = sprites, GridColor = Themes.GridColor };
        _mine.ViewChanged += (_, _) => Follow(_mine, _game);
        _game.ViewChanged += (_, _) => Follow(_game, _mine);
        _pictures = PicturePanel();
        Owner = owner;
        Title = "Import into your library";
        SetResourceReference(StyleProperty, typeof(Window)); // the theme's window style (WPF applies it only to plain Window)
        TitleBar.Use(this);
        Width = 1000;
        Height = 860;
        MinWidth = 520;
        MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;

        var body = new StackPanel { Margin = new Thickness(14, 10, 14, 10) };
        body.Children.Add(new TextBlock
        {
            Text = $"From {source}. Nothing in your library is deleted or overwritten: an import only adds.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6),
        });
        body.Children.Add(NewSection());
        body.Children.Add(CollisionSection());
        body.Children.Add(Heading($"Up to date: {plan.UpToDate}", "The same in both, in the same place"));
        body.Children.Add(LibraryOnlySection());
        body.Children.Add(SkippedSection());

        var import = new Button { Content = "Import", IsDefault = true, MinWidth = 90, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(10, 3, 10, 3) };
        import.Click += (_, _) => DialogResult = true;
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 90, Padding = new Thickness(10, 3, 10, 3) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(12, 8, 12, 10) };
        buttons.Children.Add(import);
        buttons.Children.Add(cancel);

        // The list above, the pictures below, sharing the window's height; the splitter between them moves.
        var root = new Grid();
        bool pictures = _firstCollision is not null;
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 120 });
        root.RowDefinitions.Add(new RowDefinition { Height = pictures ? new GridLength(6) : new GridLength(0) });
        root.RowDefinitions.Add(new RowDefinition { Height = pictures ? new GridLength(1, GridUnitType.Star) : new GridLength(0), MinHeight = pictures ? 160 : 0 });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var list = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var splitter = new GridSplitter
        {
            Height = 6, HorizontalAlignment = HorizontalAlignment.Stretch, ResizeDirection = GridResizeDirection.Rows,
            Visibility = pictures ? Visibility.Visible : Visibility.Collapsed, ToolTip = "Drag to give the pictures more room or less",
        };
        splitter.SetResourceReference(BackgroundProperty, "NormalBorderBrush");
        Grid.SetRow(list, 0);
        Grid.SetRow(splitter, 1);
        Grid.SetRow(_pictures, 2);
        Grid.SetRow(buttons, 3);
        root.Children.Add(list);
        root.Children.Add(splitter);
        root.Children.Add(_pictures);
        root.Children.Add(buttons);
        Content = root;
        _mine.SizeChanged += (_, _) => { if (_selected is not null && _selectedRow is not null) Fit(); };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) DialogResult = false;
        };
        UpdatePlaces();
        Loaded += (_, _) => { if (_firstCollision is { } first) Select(first.Border, first.Row); };
    }

    private (Border Border, CollisionRow Row)? _firstCollision;

    /// <summary>Shows the review; true when the user chose Import (the plan's ticks and choices are set).</summary>
    public static bool Review(Window owner, ImportPlan plan, string source, Prototypes? prototypes, IconCache? icons, SpriteCache? sprites) =>
        new ImportWindow(owner, plan, source, prototypes, icons, sprites).ShowDialog() == true;

    // ---- The pictures (§4.2): the selected collision's two versions side by side ----

    private Grid PicturePanel()
    {
        var grid = new Grid { Margin = new Thickness(14, 6, 14, 0), Visibility = Visibility.Collapsed };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition());
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _mineTitle.FontWeight = FontWeights.SemiBold;
        _gameTitle.FontWeight = FontWeights.SemiBold;
        Place(grid, _mineTitle, 0, 0);
        Place(grid, _gameTitle, 0, 2);
        Place(grid, Framed(_mine), 1, 0);
        Place(grid, Framed(_game), 1, 2);
        var note = _pictureNote;
        note.SetResourceReference(TextBlock.ForegroundProperty, "MutedForegroundBrush");
        note.Margin = new Thickness(0, 4, 0, 0);
        Grid.SetColumnSpan(note, 3);
        Place(grid, note, 2, 0);
        return grid;

        static void Place(Grid g, UIElement e, int row, int column)
        {
            Grid.SetRow(e, row);
            Grid.SetColumn(e, column);
            g.Children.Add(e);
        }
    }

    private Border Framed(UIElement child)
    {
        var border = new Border { BorderThickness = new Thickness(1), Child = child, Margin = new Thickness(0, 3, 0, 0) };
        border.SetResourceReference(Border.BorderBrushProperty, "NormalBorderBrush");
        return border;
    }

    /// <summary>A collision row picked: its row is marked and its two versions drawn, at one scale and one place.</summary>
    private void Select(Border border, CollisionRow row)
    {
        if (_selected is not null) _selected.Background = Brushes.Transparent;
        _selected = border;
        border.SetResourceReference(Border.BackgroundProperty, "SelectedBackgroundBrush");
        _pictures.Visibility = Visibility.Visible;
        _mineTitle.Text = "Yours: " + System.IO.Path.GetFileName(row.Mine.Path);
        _gameTitle.Text = "The game's";
        if (row.IsBookOwn || row.Mine.Content is null || row.Game.IsBook)
        {
            _mine.Scene = null;
            _game.Scene = null;
            _pictureNote.Text = "A book's own fields (label, description, icons) have no picture: " + row.Differences;
            return;
        }
        _pictureNote.Text = "What differs: " + row.Differences + ". Scroll to zoom and drag to move: both follow.";
        _mine.Scene = Build(row.Mine.Content);
        _game.Scene = Build(row.Game.Content);
        _selectedRow = row;
        Dispatcher.BeginInvoke(Fit, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private CollisionRow? _selectedRow;

    /// <summary>
    /// Fits both pictures, each on its own blueprint (the game moves a blueprint's coordinates when it exports it, so
    /// the two can lie far apart), at one scale so they compare at a glance. Again whenever the pictures change size.
    /// </summary>
    private void Fit()
    {
        if (_mine.ActualWidth <= 0 || _mine.ActualHeight <= 0) return;
        double scale = BlueprintCanvas.PixelsPerTile * 2;
        foreach (var canvas in new[] { _mine, _game })
            if (canvas.Scene is { Bounds.IsEmpty: false } s)
                scale = Math.Min(scale, Math.Min(canvas.ActualWidth / (s.Bounds.Width + 4), canvas.ActualHeight / (s.Bounds.Height + 4)));
        _syncing = true;
        try
        {
            _mine.CenterOn(Centre(_mine), scale);
            _game.CenterOn(Centre(_game), scale);
        }
        finally
        {
            _syncing = false;
        }
    }

    /// <summary>The middle of a picture's blueprint, which the two pictures line up on.</summary>
    private static Point Centre(BlueprintCanvas canvas) =>
        canvas.Scene is { Bounds.IsEmpty: false } s ? new Point(s.Bounds.X + s.Bounds.Width / 2, s.Bounds.Y + s.Bounds.Height / 2) : new Point(0, 0);

    private Scene? Build(JsonObject content)
    {
        try
        {
            return Scene.Build(new Format.Blueprint((JsonObject)content.DeepClone()), _prototypes);
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException or ArgumentException or KeyNotFoundException)
        {
            return null; // drawn empty: the row's text still says what differs
        }
    }

    /// <summary>Panning or zooming one picture moves the other the same way, measured from each one's own blueprint.</summary>
    private void Follow(BlueprintCanvas from, BlueprintCanvas to)
    {
        if (_syncing || from.ActualWidth <= 0 || from.Scene is null || to.Scene is null) return;
        _syncing = true;
        try
        {
            var looking = new Point(from.Origin.X + from.ActualWidth / 2 / from.Scale, from.Origin.Y + from.ActualHeight / 2 / from.Scale);
            Vector offset = looking - Centre(from);
            to.CenterOn(Centre(to) + offset, from.Scale);
        }
        finally
        {
            _syncing = false;
        }
    }

    // ---- Sections ----

    private UIElement NewSection()
    {
        var panel = new StackPanel();
        panel.Children.Add(Heading($"New: {_plan.New.Count}", "In the export only. Untick what you don't want; it is remembered as declined."));
        foreach (var row in _plan.New)
        {
            var box = new CheckBox { IsChecked = row.Ticked, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 6, 0) };
            var place = Muted("");
            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = $"{row.Record.Name}  ({KindWord(row.Record.Kind)})", TextWrapping = TextWrapping.Wrap });
            text.Children.Add(place);
            if (row.EqualCopyAt is { } at) text.Children.Add(Muted($"An equal copy is at {at}"));
            if (row.DeclinedBefore) text.Children.Add(Muted("Declined before"));
            box.Checked += (_, _) => { row.Ticked = true; UpdatePlaces(); };
            box.Unchecked += (_, _) => { row.Ticked = false; UpdatePlaces(); };
            var line = new DockPanel { Margin = new Thickness(8, 3, 0, 3) };
            DockPanel.SetDock(box, Dock.Left);
            line.Children.Add(box);
            line.Children.Add(text);
            panel.Children.Add(line);
            _newRows.Add((row, place));
        }
        return panel;
    }

    private UIElement CollisionSection()
    {
        var panel = new StackPanel();
        panel.Children.Add(Heading($"Collisions: {_plan.Collisions.Count}", "Same name, different content. Keep mine writes nothing; Keep both saves the game's beside yours as \"Name (game)\"."));
        if (_plan.Collisions.Any(c => !c.IsBookOwn))
        {
            var all = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 4) };
            var mine = new Button { Content = "Keep mine for all", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(0, 0, 8, 0) };
            var both = new Button { Content = "Keep both for all", Padding = new Thickness(8, 2, 8, 2) };
            mine.Click += (_, _) => { foreach (var c in _collisionRows) c.Mine.IsChecked = true; };
            both.Click += (_, _) => { foreach (var c in _collisionRows) c.Both.IsChecked = true; };
            all.Children.Add(mine);
            all.Children.Add(both);
            panel.Children.Add(all);
        }
        int group = 0;
        foreach (var row in _plan.Collisions)
        {
            var text = new StackPanel { Margin = new Thickness(8, 3, 4, 5) };
            text.Children.Add(new TextBlock { Text = $"{row.Game.Name}  ({(row.IsBookOwn ? "the book's own fields" : KindWord(row.Game.Kind))})", TextWrapping = TextWrapping.Wrap });
            text.Children.Add(Muted($"In {row.Place.Text}; yours is {System.IO.Path.GetFileName(row.Mine.Path)}"));
            text.Children.Add(Muted("What differs: " + row.Differences));
            if (row.IsBookOwn)
                text.Children.Add(Muted("The library's book is kept; its contents are matched one by one."));
            else
            {
                string name = "collision" + group++;
                var mine = new RadioButton { Content = "Keep mine", GroupName = name, IsChecked = !row.KeepBoth, Margin = new Thickness(0, 2, 14, 0) };
                var both = new RadioButton { Content = "Keep both", GroupName = name, IsChecked = row.KeepBoth, Margin = new Thickness(0, 2, 0, 0) };
                mine.Checked += (_, _) => { row.KeepBoth = false; UpdatePlaces(); };
                both.Checked += (_, _) => { row.KeepBoth = true; UpdatePlaces(); };
                var choice = new StackPanel { Orientation = Orientation.Horizontal };
                choice.Children.Add(mine);
                choice.Children.Add(both);
                text.Children.Add(choice);
                _collisionRows.Add((row, mine, both));
            }
            // A click on the row draws its two versions below (§4.2).
            var frame = new Border { Child = text, Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = "Show both versions below" };
            frame.MouseLeftButtonDown += (_, _) => Select(frame, row);
            _firstCollision ??= (frame, row);
            panel.Children.Add(frame);
        }
        return panel;
    }

    private UIElement LibraryOnlySection()
    {
        var panel = new StackPanel();
        panel.Children.Add(Heading($"In the library only: {_plan.LibraryOnly.Count}", "Not in the export. Kept, always."));
        if (_plan.LibraryOnly.Count == 0) return panel;
        var list = new StackPanel { Margin = new Thickness(8, 0, 0, 0) };
        foreach (var item in _plan.LibraryOnly)
            list.Children.Add(Muted(System.IO.Path.GetRelativePath(_plan.Root, item.Path).Replace("\\", " › ")));
        panel.Children.Add(new Expander { Header = "Show them", Content = list, Margin = new Thickness(8, 0, 0, 0) });
        return panel;
    }

    private UIElement SkippedSection()
    {
        var panel = new StackPanel();
        panel.Children.Add(Heading($"Skipped: {_plan.Skipped.Count}", "Not imported, and never written."));
        foreach (var row in _plan.Skipped)
        {
            var text = new StackPanel { Margin = new Thickness(8, 3, 0, 3) };
            text.Children.Add(new TextBlock { Text = $"{row.Name}  ({row.Where})", TextWrapping = TextWrapping.Wrap });
            text.Children.Add(Muted(row.Reason));
            panel.Children.Add(text);
        }
        return panel;
    }

    /// <summary>Each new row's place and slot, worked out again as ticks change (§4.1: slots depend on what is ticked).</summary>
    private void UpdatePlaces()
    {
        var slots = new Dictionary<object, int>(ReferenceEqualityComparer.Instance);
        foreach (var place in _plan.New.Select(r => r.Place).Distinct())
            foreach (var (row, slot) in LibraryImport.SlotsFor(place, _plan.New, _plan.Collisions)) slots[row] = slot;
        foreach (var (row, text) in _newRows)
            text.Text = "In " + row.Place.Text + (slots.TryGetValue(row, out int s) ? $", slot {s + 1}" : "");
    }

    // ---- Pieces ----

    private static string KindWord(string kind) => kind switch
    {
        "blueprint_book" => "book",
        "deconstruction_planner" => "deconstruction planner",
        "upgrade_planner" => "upgrade planner",
        _ => "blueprint",
    };

    private static FrameworkElement Heading(string title, string note)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 12, 0, 4) };
        panel.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 14 });
        panel.Children.Add(Muted(note));
        return panel;
    }

    private static TextBlock Muted(string text)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        block.SetResourceReference(TextBlock.ForegroundProperty, "MutedForegroundBrush");
        return block;
    }
}
