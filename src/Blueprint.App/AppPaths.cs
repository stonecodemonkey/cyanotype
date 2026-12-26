using System.IO;

namespace Blueprint.App;

/// <summary>
/// The app's own folder, %APPDATA%\Cyanotype (docs/name-and-icon.md §1). Worked out once, on first
/// use, before any path in it is read: the crash log, the settings, the learned fields and the
/// declined imports all come from here. A folder left by the old name, BlueprintDesigner, is moved
/// to the new one the first time.
/// </summary>
internal static class AppPaths
{
    static readonly string AppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    /// <summary>The folder before the rename.</summary>
    internal static readonly string OldFolder = Path.Combine(AppData, "BlueprintDesigner");

    /// <summary>The folder by the app's name.</summary>
    internal static readonly string NewFolder = Path.Combine(AppData, "Cyanotype");

    /// <summary>The folder this run uses.</summary>
    internal static string Folder { get; }

    /// <summary>Why the move failed this run, for the log once the app is up; null when it didn't fail.</summary>
    internal static Exception? MoveError { get; private set; }

    static AppPaths() => Folder = Choose(OldFolder, NewFolder, e => MoveError = e);

    /// <summary>
    /// The new folder if it exists (an old folder beside it is left alone); else the old one moved to
    /// the new; else, if the move failed, the new one if another copy of the app moved it meanwhile,
    /// otherwise the old one for this run, and the move is tried again next start.
    /// </summary>
    internal static string Choose(string oldFolder, string newFolder, Action<Exception> failed)
    {
        if (Directory.Exists(newFolder) || !Directory.Exists(oldFolder)) return newFolder;
        try
        {
            Directory.Move(oldFolder, newFolder);
            return newFolder;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (Directory.Exists(newFolder)) return newFolder;
            failed(e);
            return Directory.Exists(oldFolder) ? oldFolder : newFolder;
        }
    }

    internal static string In(string name) => Path.Combine(Folder, name);
}
