using System.IO;
using System.Windows;
using System.Windows.Threading;
using Blueprint.App.Dev;

namespace Blueprint.App;

public partial class App : Application
{
    /// <summary>Where unexpected errors are written: next to the settings, on this PC.</summary>
    public static string CrashLogPath { get; } = AppPaths.In("errors.log");

    private bool _unattended;

    public App()
    {
        // An error the code didn't expect shows a message and is logged, and the app keeps
        // running: one failed action, not a lost session.
        DispatcherUnhandledException += (_, e) =>
        {
            if (_unattended)
            {
                // A dev run nobody watches (a picture or a timing): it says why on its own output and ends, no message on the screen.
                Console.Error.WriteLine(e.Exception);
                e.Handled = true;
                Shutdown(1);
                return;
            }
            Log(e.Exception);
            MessageBox.Show($"Something went wrong: {e.Exception.Message}\n\nThe details are in {CrashLogPath}.",
                "Cyanotype", MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) Log(ex); // a background thread: the app can't go on, but the log keeps why
        };
    }

    /// <summary>
    /// The startup check first, then the designer with what it found. Runs for tools and tests
    /// (a blueprint file, --screenshot, --bench, --generate, --import, --install, --dump) go
    /// straight to the designer, which finds what it needs itself.
    /// </summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // A failed move of the old app folder (docs/name-and-icon.md §1) is logged in the folder this run uses.
        if (AppPaths.MoveError is { } moveError)
            Log(new IOException($"Couldn't move {AppPaths.OldFolder} to {AppPaths.NewFolder}; using {AppPaths.Folder} this run.", moveError));
        var options = StartupOptions.Parse(e.Args);
        _unattended = options.Screenshot is not null || options.TimePan is not null || options.TimeEdits is not null || options.Flicker is not null;
        StartClock.On = options.TimeStart is not null;
        StartClock.Mark(".NET and WPF up");
        bool tool = options.BlueprintFile is not null || options.Screenshot is not null || options.Bench || options.Generate is not null
                    || options.Import is not null || options.InstallPath is not null || options.DumpPath is not null;
        var settings = Settings.Load();
        var early = tool ? null : new EarlyGameData(settings); // the slowest part of a start, begun first
        // The theme before any window (docs/theme.md §8 step 1): --theme for this run, else the setting, else Cyanotype.
        Themes.Start(Themes.Parse(options.Theme ?? settings.Theme));
        if (tool)
        {
            new MainWindow().Show();
            return;
        }
        StartClock.Mark("theme");
        var check = new StartupWindow(settings, early: early);
        check.Ready += result =>
        {
            var designer = new MainWindow(result);
            StartClock.Mark("designer window built");
            MainWindow = designer;
            designer.Show();
            StartClock.Mark("designer window shown");
            check.Close();
        };
        MainWindow = check;
        check.Show();
    }

    internal static void Log(Exception e)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CrashLogPath)!);
            File.AppendAllText(CrashLogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {e}\n\n");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Logging must never be what brings the app down.
        }
    }
}
