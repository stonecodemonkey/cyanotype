using System.IO;
using System.Text.Json;

namespace Blueprint.App;

/// <summary>The designer's own settings, in %APPDATA%\BlueprintDesigner\settings.json (on this PC, never in OneDrive).</summary>
public sealed class Settings
{
    /// <summary>The root of the blueprint library.</summary>
    public string? LibraryFolder { get; set; }

    /// <summary>The library item last selected, shown again at start.</summary>
    public string? LastSelected { get; set; }

    /// <summary>Whether books show their empty slots in the tree.</summary>
    public bool ShowEmptySlots { get; set; }

    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BlueprintDesigner", "settings.json");

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static Settings Load()
    {
        try
        {
            return File.Exists(FilePath) ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Options) ?? new() : new();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Options));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Settings are a convenience: losing one write is not worth stopping for.
        }
    }
}
