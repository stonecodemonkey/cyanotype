using System.IO;
using System.Text.Json;

namespace Blueprint.App;

/// <summary>The designer's own settings, in %APPDATA%\Cyanotype\settings.json (AppPaths) (on this PC, never in OneDrive).</summary>
public sealed class Settings
{
    /// <summary>The root of the blueprint library.</summary>
    public string? LibraryFolder { get; set; }

    /// <summary>The Factorio folder the user chose, when it isn't where the designer looks by itself (Steam, Program Files).</summary>
    public string? InstallFolder { get; set; }

    /// <summary>When the game data last read was written, and the mods and their settings then (see GameCheck.ModsFingerprint).</summary>
    public DateTime? DumpWritten { get; set; }

    public string? DumpMods { get; set; }

    /// <summary>Whether the library panel is shown (docs/library-panel.md §1); shown at first.</summary>
    public bool ShowLibrary { get; set; } = true;

    /// <summary>The library's width, as last dragged; null for the first 280.</summary>
    public double? LibraryWidth { get; set; }

    /// <summary>The game version new blueprints were last stamped with ("2.1.28.4"), for when the game's log has no map build (docs/small-functions.md §3a).</summary>
    public string? LastGameVersion { get; set; }

    /// <summary>The bar's deconstruction planner, as a string: kept between uses as a quickbar slot keeps its planner.</summary>
    public string? BarDeconstructionPlanner { get; set; }

    /// <summary>The bar's upgrade planner, as a string, kept the same way.</summary>
    public string? BarUpgradePlanner { get; set; }

    /// <summary>The library item last selected, shown again at start.</summary>
    public string? LastSelected { get; set; }

    /// <summary>Whether the palette is open (E opens and closes it, as the game's inventory). Closed at first, as in the game.</summary>
    public bool ShowPalette { get; set; }

    /// <summary>Whether alt mode is on (Alt turns it on and off, as in the game). Off at first, as in the game.</summary>
    public bool AltMode { get; set; }

    /// <summary>The theme, "Cyanotype" or "Dark" (docs/theme.md §7); missing or unknown means Cyanotype.</summary>
    public string? Theme { get; set; }

    /// <summary>The tile brush's size, shared by every tile and kept as the game keeps it; 8 at first, about the game's own start.</summary>
    public int TileBrush { get; set; } = 8;

    /// <summary>The surface picked for a blueprint file ("nauvis", "space-platform", ...), by its path; the rest are worked out.</summary>
    public Dictionary<string, string> Surfaces { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whose names the lists offer (docs/world-export.md §3): null for the last exported, "none", or "save" for the one below.</summary>
    public string? World { get; set; }

    /// <summary>With <see cref="World"/> "save": that save's ID and name, as its export has them.</summary>
    public string? WorldId { get; set; }

    public string? WorldName { get; set; }

    /// <summary>Where captures of the canvas are saved (docs/capture.md §3); null until the user is asked.</summary>
    public string? CaptureFolder { get; set; }

    public static string FilePath { get; } = AppPaths.In("settings.json");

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
