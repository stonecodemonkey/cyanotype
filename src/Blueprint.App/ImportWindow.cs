using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Library.Import;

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

    public ImportWindow(Window owner, ImportPlan plan, string source)
    {
        _plan = plan;
        Owner = owner;
        Title = "Import into your library";
        SetResourceReference(StyleProperty, typeof(Window)); // the theme's window style (WPF applies it only to plain Window)
        DarkTitleBar.Use(this);
        Width = 900;
        Height = 720;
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

        var dock = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Bottom);
        dock.Children.Add(buttons);
        dock.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = dock;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) DialogResult = false;
        };
        UpdatePlaces();
    }

    /// <summary>Shows the review; true when the user chose Import (the plan's ticks and choices are set).</summary>
    public static bool Review(Window owner, ImportPlan plan, string source) => new ImportWindow(owner, plan, source).ShowDialog() == true;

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
            var text = new StackPanel { Margin = new Thickness(8, 3, 0, 5) };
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
            panel.Children.Add(text);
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
