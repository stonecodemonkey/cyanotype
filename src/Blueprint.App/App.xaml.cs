using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace Blueprint.App;

public partial class App : Application
{
    /// <summary>Where unexpected errors are written: next to the settings, on this PC.</summary>
    public static string CrashLogPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BlueprintDesigner", "errors.log");

    public App()
    {
        // An error the code didn't expect shows a message and is logged, and the app keeps
        // running: one failed action, not a lost session.
        DispatcherUnhandledException += (_, e) =>
        {
            Log(e.Exception);
            MessageBox.Show($"Something went wrong: {e.Exception.Message}\n\nThe details are in {CrashLogPath}.",
                "Blueprint Designer", MessageBoxButton.OK, MessageBoxImage.Warning);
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
        var options = StartupOptions.Parse(e.Args);
        // The theme before any window (docs/theme.md §8 step 1): --theme for this run, else the setting, else Cyanotype.
        Themes.Start(Themes.Parse(options.Theme ?? Settings.Load().Theme));
        bool tool = options.BlueprintFile is not null || options.Screenshot is not null || options.Bench || options.Generate is not null
                    || options.Import is not null || options.InstallPath is not null || options.DumpPath is not null;
        if (tool)
        {
            new MainWindow().Show();
            return;
        }
        var check = new StartupWindow(Settings.Load());
        check.Ready += result =>
        {
            var designer = new MainWindow(result);
            MainWindow = designer;
            designer.Show();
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
