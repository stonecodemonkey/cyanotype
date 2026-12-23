using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Blueprint.App;

/// <summary>Asks for a name: Enter accepts, Escape cancels.</summary>
public sealed class NameDialog : Window
{
    private readonly TextBox _box;

    private NameDialog(Window owner, string title, string prompt, string initial)
    {
        Owner = owner;
        Title = title;
        SetResourceReference(StyleProperty, typeof(Window)); // the theme's window style (WPF applies it only to plain Window)
        DarkTitleBar.Use(this);
        Width = 420;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;

        _box = new TextBox { Text = initial, Margin = new Thickness(0, 6, 0, 12) };
        var ok = new Button { Content = "OK", IsDefault = true, Width = 80, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => DialogResult = true;
        var cancel = new Button { Content = "Cancel", IsCancel = true, Width = 80 };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        var panel = new StackPanel { Margin = new Thickness(12) };
        panel.Children.Add(new TextBlock { Text = prompt });
        panel.Children.Add(_box);
        panel.Children.Add(buttons);
        Content = panel;
        Loaded += (_, _) =>
        {
            _box.Focus();
            _box.SelectAll();
        };
    }

    /// <summary>The name typed, trimmed, or null when cancelled or left empty.</summary>
    public static string? Ask(Window owner, string title, string prompt, string initial)
    {
        var dialog = new NameDialog(owner, title, prompt, initial);
        return dialog.ShowDialog() == true && dialog._box.Text.Trim() is { Length: > 0 } name ? name : null;
    }
}

/// <summary>A question with two answers, as buttons: true for the first, false for the second, null when closed unanswered.</summary>
public sealed class ChoiceDialog : Window
{
    private bool? _answer;

    private ChoiceDialog(Window owner, string title, string prompt, string first, string second)
    {
        Owner = owner;
        Title = title;
        SetResourceReference(StyleProperty, typeof(Window)); // the theme's window style (WPF applies it only to plain Window)
        DarkTitleBar.Use(this);
        Width = 420;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;

        var one = new Button { Content = first, IsDefault = true, MinWidth = 80, Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 8, 0) };
        one.Click += (_, _) => { _answer = true; Close(); };
        var two = new Button { Content = second, MinWidth = 80, Padding = new Thickness(10, 2, 10, 2) };
        two.Click += (_, _) => { _answer = false; Close(); };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(one);
        buttons.Children.Add(two);
        var panel = new StackPanel { Margin = new Thickness(12) };
        panel.Children.Add(new TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
        panel.Children.Add(buttons);
        Content = panel;
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }

    public static bool? Ask(Window owner, string title, string prompt, string first, string second)
    {
        var dialog = new ChoiceDialog(owner, title, prompt, first, second);
        dialog.ShowDialog();
        return dialog._answer;
    }
}

/// <summary>A blueprint's JSON, indented and read-only, with a copy button.</summary>
public sealed class JsonWindow : Window
{
    public JsonWindow(Window owner, string title, string json)
    {
        Owner = owner;
        Title = title + " (JSON)";
        SetResourceReference(StyleProperty, typeof(Window)); // the theme's window style (WPF applies it only to plain Window)
        DarkTitleBar.Use(this);
        Width = 900;
        Height = 700;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var text = new TextBox
        {
            Text = json,
            IsReadOnly = true,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            BorderThickness = new Thickness(0),
        };
        var copy = new Button { Content = "Copy JSON", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(6) };
        copy.Click += (_, _) => Clipboard.SetText(json);
        var close = new Button { Content = "Close", IsCancel = true, Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 6, 6, 6) };
        close.Click += (_, _) => Close();
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        bar.Children.Add(copy);
        bar.Children.Add(close);
        var dock = new DockPanel();
        DockPanel.SetDock(bar, Dock.Bottom);
        dock.Children.Add(bar);
        dock.Children.Add(text);
        Content = dock;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
        };
    }
}
