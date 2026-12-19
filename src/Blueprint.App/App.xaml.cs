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

    private static void Log(Exception e)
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
