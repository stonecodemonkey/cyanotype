using System.IO;
using System.Windows;
using System.Windows.Controls;
using Blueprint.GameData;
using Blueprint.Library.Import;
using Microsoft.Win32;

namespace Blueprint.App;

/// <summary>The game's library merged into the designer's (docs/library-import.md): exported by the game, or from a file.</summary>
public partial class MainWindow
{
    private static readonly string DeclinedPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BlueprintDesigner", LibraryImport.DeclinedFile);

    /// <summary>§2.1: with the user's leave, Factorio starts, exports "My blueprints", and closes; then the review opens.</summary>
    private async void ImportFromFactorio_Click(object sender, RoutedEventArgs e)
    {
        if (_libraryFolder is null)
        {
            Message("Choose a library folder first (Library ▸ Library folder…)");
            return;
        }
        if (_install is null)
        {
            Message("Factorio wasn't found, so it can't export its library (About your Factorio shows what the designer found)");
            return;
        }
        if (GameCheck.GameRunning())
        {
            MessageBox.Show(this, "Factorio is running. Close it, then choose Import from Factorio again.\n\nThe designer never closes Factorio for you.",
                "Import from Factorio", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (MessageBox.Show(this,
                "Blueprint Designer will start Factorio with your mods, have it export your blueprint library (\"My blueprints\"), "
                + "and close it again. This takes about a minute; please don't use the game meanwhile.\n\n"
                + "Nothing in your library changes until you review what was found and choose Import.\n\nStart Factorio now?",
                "Import from Factorio", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK)
            return;

        var outcome = await ExportWindow.RunAsync(this, _install.InstallPath);
        if (outcome.LibraryFile is null)
        {
            string text = outcome.Failure ?? "The export didn't finish.";
            if (outcome.Report is { Length: > 0 } report) text += "\n\nThe game's report:\n" + Trim(report);
            MessageBox.Show(this, text, "Import from Factorio", MessageBoxButton.OK, MessageBoxImage.Warning);
            Message(outcome.Failure ?? "The export didn't finish: nothing was imported");
            return;
        }
        string strings;
        try
        {
            strings = File.ReadAllText(outcome.LibraryFile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message($"Can't read the export: {ex.Message}");
            return;
        }
        await ReviewAndImportAsync(strings, "your Factorio library", outcome.Report);
    }

    private static string Trim(string report)
    {
        var lines = report.Split('\n');
        return lines.Length <= 12 ? report : string.Join("\n", lines.Take(12)) + $"\n… and {lines.Length - 12} more lines";
    }

    /// <summary>§2.2: a text file of blueprint strings, one a line.</summary>
    private async void ImportFromFile_Click(object sender, RoutedEventArgs e)
    {
        if (_libraryFolder is null)
        {
            Message("Choose a library folder first (Library ▸ Library folder…)");
            return;
        }
        var dialog = new OpenFileDialog
        {
            Title = "Import blueprint strings, one a line",
            Filter = "Blueprint strings (*.txt)|*.txt|All files (*.*)|*.*",
        };
        if (dialog.ShowDialog(this) != true) return;

        string text;
        try
        {
            text = File.ReadAllText(dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message($"Can't read {Path.GetFileName(dialog.FileName)}: {ex.Message}");
            return;
        }
        await ReviewAndImportAsync(text, Path.GetFileName(dialog.FileName), null);
    }

    /// <summary>Matches the strings against the library, shows the review, and writes what the user confirms.</summary>
    private async Task ReviewAndImportAsync(string text, string source, string? report)
    {
        if (_libraryFolder is not { } root) return;
        FlushSave(); // §3.1: the blueprint being edited is compared as the user left it
        Message("Reading the export and your library…");
        var declined = LibraryImport.LoadDeclined(DeclinedPath);
        ImportPlan plan;
        try
        {
            plan = await Task.Run(() =>
            {
                var (records, skipped) = LibraryImport.ReadExport(text);
                var p = LibraryImport.Plan(root, records, declined);
                p.Skipped.InsertRange(0, skipped);
                if (report is not null) p.Skipped.InsertRange(0, GameSkipped(report));
                return p;
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message($"Can't read the library: {ex.Message}");
            return;
        }
        Message("");

        if (!ImportWindow.Review(this, plan, source, _prototypes, Canvas.Icons, Canvas.Sprites))
        {
            Message("Import cancelled: nothing was written");
            return;
        }
        ImportResult result;
        try
        {
            result = LibraryImport.Apply(plan);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await RefreshLibraryAsync();
            Message($"The import stopped: {ex.Message}. What was written before stays; nothing was overwritten.");
            return;
        }
        try { LibraryImport.SaveDeclined(DeclinedPath, declined, plan); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // only the unticked marks are lost
        await RefreshLibraryAsync();
        Message(result.Status);
    }

    /// <summary>The records the game didn't export (previews, errors), from its report's "N skipped: …" lines.</summary>
    private static IEnumerable<SkippedRow> GameSkipped(string report)
    {
        foreach (var raw in report.Split('\n'))
        {
            string line = raw.Trim();
            int at = line.IndexOf(" skipped: ", StringComparison.Ordinal);
            if (at <= 0 || !int.TryParse(line[..at], out int n)) continue;
            yield return new SkippedRow($"Record {n} of My blueprints", "the game", "the game didn't export it: " + line[(at + 10)..]);
        }
    }
}

/// <summary>"Factorio is exporting your library…" with Cancel, open while the export runs (§2.1 step 4).</summary>
public sealed class ExportWindow : Window
{
    private readonly TextBlock _text = new() { Text = "Starting Factorio…", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
    private readonly CancellationTokenSource _cancel = new();
    private bool _finished;

    private ExportWindow(Window owner)
    {
        Owner = owner;
        Title = "Import from Factorio";
        SetResourceReference(StyleProperty, typeof(Window));
        DarkTitleBar.Use(this);
        Width = 420;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 90, HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(10, 3, 10, 3) };
        cancel.Click += (_, _) => Cancel();
        var panel = new StackPanel { Margin = new Thickness(14) };
        panel.Children.Add(_text);
        panel.Children.Add(cancel);
        Content = panel;
        Closing += (_, e) =>
        {
            if (_finished) return;
            e.Cancel = true; // the game the run started is closed first
            Cancel();
        };
    }

    private void Cancel()
    {
        if (_cancel.IsCancellationRequested) return;
        _cancel.Cancel();
        _text.Text = "Cancelling: closing Factorio…";
    }

    /// <summary>Runs the export with this window open; it closes itself when the run ends.</summary>
    public static async Task<ExportOutcome> RunAsync(Window owner, string installPath)
    {
        var window = new ExportWindow(owner);
        var run = LibraryExport.RunAsync(installPath,
            status => window.Dispatcher.BeginInvoke(() => { if (!window._cancel.IsCancellationRequested) window._text.Text = status; }),
            window._cancel.Token);
        _ = run.ContinueWith(_ => window.Dispatcher.BeginInvoke(() =>
        {
            window._finished = true;
            window.Close();
        }), TaskScheduler.Default);
        window.ShowDialog();
        return await run;
    }
}
